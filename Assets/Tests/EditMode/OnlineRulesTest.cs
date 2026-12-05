using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Règles de la partie en ligne calculées sur des données : coût d'un village, nourriture, argent.</summary>
public class OnlineRulesTest
{
    private readonly List<GameObject> created = new List<GameObject>();
    private readonly Dictionary<string, BuildingObject> prefabs = new Dictionary<string, BuildingObject>();
    private readonly EconomySettings settings = new EconomySettings();

    [SetUp]
    public void SetUp()
    {
        Add("Maison", 0, central: true);
        Add("Canon", 200);
        Add("Banque", 150, money: 120);
        Add("Ferme", 120, food: 70);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created) Object.DestroyImmediate(go);
        created.Clear();
    }

    private void Add(string name, int price, bool central = false, int money = 0, int food = 0)
    {
        GameObject go = new GameObject(name);
        created.Add(go);
        BaseBuilding building = go.AddComponent<BaseBuilding>();
        building.SetPrice(price);
        building.SetCentral(central);
        building.SetMoneyPerRound(money);
        building.SetFoodPerRound(food);
        prefabs[name] = building;
    }

    private BuildingObject Prefab(string name) =>
        prefabs.TryGetValue(VillageSerializer.CleanName(name), out BuildingObject prefab) ? prefab : null;

    private static VillageData Village(params string[] names)
    {
        VillageBuildingData[] entries = new VillageBuildingData[names.Length];
        for (int i = 0; i < names.Length; i++)
            entries[i] = new VillageBuildingData { prefabName = names[i], cell = new Vector2Int(i * 4, 0), hasCell = true };
        return new VillageData { buildings = entries };
    }

    private List<BaseBuilding> Producers(params string[] names) => OnlineRules.Producers(Village(names), Prefab);

    // ------------------------------------------------------------------ coût

    [Test]
    public void NewBuildingsArePaidAndTheHouseIsFree()
    {
        Assert.AreEqual(2 * 200 + 150, OnlineRules.VillageCost(Village(), Village("Maison", "Canon", "Canon", "Banque"), Prefab));
    }

    [Test]
    public void MovingABuildingIsFree()
    {
        VillageData before = Village("Maison", "Canon");
        VillageData after = Village("Canon", "Maison"); // autres cases
        Assert.AreEqual(0, OnlineRules.VillageCost(before, after, Prefab));
    }

    [Test]
    public void SellingAnOldBuildingRefundsHalf()
    {
        Assert.AreEqual(-100, OnlineRules.VillageCost(Village("Maison", "Canon"), Village("Maison"), Prefab));
        Assert.AreEqual(150 - 100, OnlineRules.VillageCost(Village("Maison", "Canon"), Village("Maison", "Banque"), Prefab),
            "Vendre un Canon (100) et acheter une Banque (150).");
    }

    [Test]
    public void BuildingNamesMayCarryClone()
    {
        Assert.AreEqual(0, OnlineRules.VillageCost(Village("Canon"), Village("Canon(Clone)"), Prefab));
    }

    // ------------------------------------------------------------------ nourriture

    [Test]
    public void FoodIsTheRationPlusFarmsPlusLoserBonus()
    {
        EtatRation ration = new EtatRation { manche = 2, perdant = true };
        int food = OnlineRules.Food(ration, Producers("Maison", "Ferme", "Ferme"), settings, out int capacity, out Reduit[] left);
        Assert.AreEqual(settings.GetFoodRation(2) + 2 * 70 + settings.loserBonusFood, food);
        Assert.AreEqual(140, capacity);
        Assert.IsEmpty(left);
    }

    [Test]
    public void ADestroyedFarmPaysHalfOnce()
    {
        EtatRation ration = new EtatRation { manche = 1, reduits = new[] { new Reduit { type = "Ferme", nombre = 1 } } };
        int food = OnlineRules.Food(ration, Producers("Ferme", "Ferme"), settings, out _, out Reduit[] left);
        Assert.AreEqual(settings.GetFoodRation(1) + 70 + settings.GetReducedProduction(70), food);
        Assert.IsEmpty(left, "La réduction est consommée.");
    }

    [Test]
    public void AReplayedRoundGivesTheSameFoodPlusNewFarms()
    {
        EtatRation ration = new EtatRation
        {
            manche = 2, rejouee = true, derniereNourriture = 520, capaciteFermes = 70,
            reduits = new[] { new Reduit { type = "Ferme", nombre = 1 } }
        };
        int food = OnlineRules.Food(ration, Producers("Ferme", "Ferme"), settings, out int capacity, out Reduit[] left);
        Assert.AreEqual(520 + 70, food, "Une ferme achetée depuis la manche nulle.");
        Assert.AreEqual(140, capacity);
        Assert.AreEqual(1, left.Length, "Pas de versement : la réduction est gardée.");
    }

    // ------------------------------------------------------------------ argent

    [Test]
    public void NextRoundMoneyCountsBanksAndLoserBonus()
    {
        int money = OnlineRules.NextRoundMoney(Village("Maison", "Banque", "Banque"), new Reduit[0],
            new Dictionary<string, int>(), replay: false, lost: true, Prefab, settings, out Reduit[] left);
        Assert.AreEqual(settings.GetRoundMoney(240, true), money);
        Assert.IsEmpty(left);
    }

    [Test]
    public void ABankDestroyedThisRoundPaysHalfAtTheNextRound()
    {
        Dictionary<string, int> destroyed = new Dictionary<string, int> { { "Banque", 1 }, { "Ferme", 3 } };
        int money = OnlineRules.NextRoundMoney(Village("Banque", "Banque", "Ferme"), new Reduit[0],
            destroyed, replay: false, lost: false, Prefab, settings, out Reduit[] left);
        Assert.AreEqual(settings.GetRoundMoney(120 + settings.GetReducedProduction(120), false), money);
        Assert.AreEqual(1, left.Length, "Reste la ferme détruite, une seule : il n'y en a qu'une.");
        Assert.AreEqual("Ferme", left[0].type);
        Assert.AreEqual(1, left[0].nombre);
    }

    [Test]
    public void AReplayedRoundGivesNoMoneyAndKeepsReductions()
    {
        int money = OnlineRules.NextRoundMoney(Village("Banque"), new Reduit[0],
            new Dictionary<string, int> { { "Banque", 1 } }, replay: true, lost: false, Prefab, settings, out Reduit[] left);
        Assert.AreEqual(0, money);
        Assert.AreEqual(1, left.Length);
    }
}
