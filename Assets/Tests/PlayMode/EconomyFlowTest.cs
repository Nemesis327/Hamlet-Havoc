using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Argent et nourriture d'un joueur au fil des tours et des manches 1v1, production des banques et fermes,
/// manche rejouée (ni dotation ni bonus, même ration), limites.
/// </summary>
public class EconomyFlowTest
{
    private GameObject root;
    private GameRules rules;
    private Money money;
    private UnitInventory army;
    private PlayerEconomy economy;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Economy Test");
        rules = new GameObject("Rules").AddComponent<GameRules>();
        rules.transform.SetParent(root.transform);
        rules.setMaxRounds(5);

        GameObject resources = new GameObject("Resources");
        resources.transform.SetParent(root.transform);
        money = resources.AddComponent<Money>();
        army = resources.AddComponent<UnitInventory>();
        economy = resources.AddComponent<PlayerEconomy>();
        economy.Configure(1, 1);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(root);

    private BaseBuilding CreateProducer(string name, int team, int moneyPerRound, int foodPerRound)
    {
        BaseBuilding building = new GameObject(name).AddComponent<BaseBuilding>();
        building.transform.SetParent(root.transform);
        building.SetHpMax(10);
        building.SetHp(10);
        building.SetTeamId(team);
        building.SetMoneyPerRound(moneyPerRound);
        building.SetFoodPerRound(foodPerRound);
        return building;
    }

    private Paladin CreateTroopPrefab()
    {
        Paladin paladin = new GameObject("Paladin").AddComponent<Paladin>();
        paladin.transform.SetParent(root.transform);
        paladin.SetPrice(50);
        return paladin;
    }

    [UnityTest]
    public IEnumerator ResourcesFollowTheTurns()
    {
        yield return null;
        economy.Bind(rules);
        CreateProducer("Banque", 1, 80, 0);
        CreateProducer("Ferme", 1, 0, 50);
        CreateProducer("Ferme", 2, 0, 50); // ferme adverse : ne produit pas pour le joueur 1
        rules.StartGame();

        Assert.AreEqual(1000, money.getBuildingMoney(), "Argent de départ.");
        Assert.AreEqual(0, money.GetFood(), "Pas de nourriture pendant la construction.");

        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(450, money.GetFood(), "Ration 400 + 1 ferme.");
        army.TryRecruit(CreateTroopPrefab(), money);
        army.TryRecruit(CreateTroopPrefab(), money);

        rules.NextTurn();
        Assert.AreEqual(0, money.GetFood(), "La nourriture restante est perdue à la fin de sa préparation.");
        Assert.AreEqual(2, army.getNumberOfUnitsInInventory(), "L'armée achetée attend l'attaque.");

        TestTurns.AdvanceTo(rules, GameRules.AttackPhase, 2);
        Assert.AreEqual(0, army.getNumberOfUnitsInInventory(), "Les troupes non posées sont perdues après son attaque.");

        rules.NextRound(2);
        Assert.AreEqual(1000 + 400 + 80 + 150, money.getBuildingMoney(), "Dotation + banque + bonus du perdant.");

        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(450 + 50 + 50, money.GetFood(), "Ration de la manche 2 + ferme + bonus du perdant.");

        rules.NextRound(1);
        Assert.AreEqual(1630 + 400 + 80, money.getBuildingMoney(), "Le gagnant n'a pas de bonus.");

        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(500 + 50, money.GetFood(), "Ration de la manche 3 + ferme.");
    }

    [UnityTest]
    public IEnumerator ReplayedRoundGivesNoMoneyAndTheSameFood()
    {
        yield return null;
        economy.Bind(rules);
        CreateProducer("Banque", 1, 80, 0);
        rules.StartGame();
        rules.NextRound(2); // le joueur 1 perd la manche 1
        Assert.AreEqual(1630, money.getBuildingMoney());

        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        int foodOfTheDraw = money.GetFood();
        Assert.AreEqual(450 + 50, foodOfTheDraw, "Ration 2 + bonus du perdant.");
        money.LoseBuildingMoney(80);

        rules.NextRound(GameRules.Draw);
        Assert.IsTrue(rules.IsReplay);
        Assert.AreEqual(1550, money.getBuildingMoney(), "Manche rejouée : l'argent restant est gardé, sans dotation.");

        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(foodOfTheDraw, money.GetFood(), "Même ration qu'à la manche nulle.");
        Assert.AreEqual(2, economy.RoundNumber, "La ration n'augmente pas.");

        rules.NextRound(1);
        Assert.AreEqual(1550 + 400 + 80, money.getBuildingMoney(), "Après la manche rejouée, la dotation reprend.");
        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(500, money.GetFood(), "Ration de la 3e manche décisive, sans bonus.");
    }

    [UnityTest]
    public IEnumerator DestroyedProducerStopsProducing()
    {
        yield return null;
        economy.Bind(rules);
        BaseBuilding farm = CreateProducer("Ferme", 1, 0, 50);
        farm.TakeDamage(100);
        yield return null;
        rules.StartGame();

        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(400, money.GetFood(), "Une ferme en ruine ne produit rien.");
    }

    [UnityTest]
    public IEnumerator FarmBoughtDuringAReplayAddsItsFood()
    {
        yield return null;
        economy.Bind(rules);
        CreateProducer("Ferme", 1, 0, 50);
        rules.StartGame();
        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(450, money.GetFood());

        rules.NextRound(GameRules.Draw);
        CreateProducer("Ferme", 1, 0, 50); // achetée pendant la manche rejouée
        TestTurns.AdvanceTo(rules, GameRules.PreparationPhase, 1);
        Assert.AreEqual(500, money.GetFood(), "Même ration, plus la nouvelle ferme.");
    }

    [UnityTest]
    public IEnumerator DestroyedProducerPaysHalfOnceThenFullAgain()
    {
        yield return null;
        economy.Bind(rules);
        BaseBuilding bank = CreateProducer("Banque", 1, 80, 0);
        rules.StartGame();

        bank.TakeDamage(100);
        rules.NextRound(1);
        Assert.IsFalse(bank.IsRuined, "La banque est reconstruite.");
        Assert.AreEqual(1000 + 400 + 40, money.getBuildingMoney(), "Versement réduit de moitié.");

        rules.NextRound(1);
        Assert.AreEqual(1440 + 400 + 80, money.getBuildingMoney(), "La banque produit de nouveau.");
    }

    [UnityTest]
    public IEnumerator BuildingsAreCountedPerTypeAndTeam()
    {
        BaseBuilding prefabLike = CreateProducer("Ferme", 3, 0, 50);
        CreateProducer("Ferme", 1, 0, 50);
        CreateProducer("Ferme", 1, 0, 50);
        CreateProducer("Banque", 1, 80, 0);
        CreateProducer("Ferme", 2, 0, 50);
        yield return null;

        Assert.AreEqual(2, BuildingObject.CountInTeam(prefabLike, 1));
        Assert.AreEqual(1, BuildingObject.CountInTeam(prefabLike, 2));
    }
}
