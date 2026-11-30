using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Argent et nourriture au fil des phases et des manches, production des banques et fermes, limites.</summary>
public class EconomyFlowTest
{
    private GameObject root;
    private GameRules rules;
    private Money money;
    private PlayerEconomy economy;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Economy Test");
        rules = new GameObject("Rules").AddComponent<GameRules>();
        rules.transform.SetParent(root.transform);
        rules.setMaxRounds(5);
        rules.NextPhase();

        GameObject resources = new GameObject("Resources");
        resources.transform.SetParent(root.transform);
        money = resources.AddComponent<Money>();
        economy = resources.AddComponent<PlayerEconomy>();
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

    [UnityTest]
    public IEnumerator ResourcesFollowThePhases()
    {
        yield return null;
        economy.Bind(rules);
        CreateProducer("Banque", 1, 80, 0);
        CreateProducer("Ferme", 1, 0, 50);
        CreateProducer("Ferme", 2, 0, 50); // ferme adverse : ne produit pas pour le joueur 1

        Assert.AreEqual(1000, money.getBuildingMoney(), "Argent de départ.");
        Assert.AreEqual(0, money.GetFood(), "Pas de nourriture pendant la construction.");

        rules.NextPhase();
        Assert.AreEqual(350, money.GetFood(), "Ration 300 + 1 ferme.");

        money.LoseFood(100);
        rules.NextPhase();
        Assert.AreEqual(0, money.GetFood(), "La nourriture restante est perdue à l'attaque.");

        rules.NextRound(2);
        Assert.AreEqual(1000 + 300 + 80 + 100, money.getBuildingMoney(), "Dotation + banque + bonus du perdant.");

        rules.NextPhase();
        Assert.AreEqual(350 + 50 + 50, money.GetFood(), "Ration de la manche 2 + ferme + bonus du perdant.");

        rules.NextPhase();
        rules.NextRound(1);
        Assert.AreEqual(1480 + 300 + 80, money.getBuildingMoney(), "Le gagnant n'a pas de bonus.");

        rules.NextPhase();
        Assert.AreEqual(400 + 50, money.GetFood(), "Ration de la manche 3 + ferme.");
    }

    [UnityTest]
    public IEnumerator DestroyedProducerStopsProducing()
    {
        yield return null;
        economy.Bind(rules);
        BaseBuilding farm = CreateProducer("Ferme", 1, 0, 50);
        farm.TakeDamage(100);
        yield return null;

        rules.NextPhase();
        Assert.AreEqual(300, money.GetFood());
    }

    [UnityTest]
    public IEnumerator DestroyedProducerSkipsOnePaymentThenProducesAgain()
    {
        yield return null;
        economy.Bind(rules);
        BaseBuilding bank = CreateProducer("Banque", 1, 80, 0);

        rules.NextPhase();
        rules.NextPhase();
        bank.TakeDamage(100);
        rules.NextRound(GameRules.Draw);
        Assert.IsFalse(bank.IsRuined, "La banque est reconstruite.");
        Assert.AreEqual(1000 + 300, money.getBuildingMoney(), "Versement sauté.");

        rules.NextPhase();
        rules.NextPhase();
        rules.NextRound(GameRules.Draw);
        Assert.AreEqual(1300 + 300 + 80, money.getBuildingMoney(), "La banque produit de nouveau.");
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
