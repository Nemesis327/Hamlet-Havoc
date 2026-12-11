using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Chaque bâtiment de troupe débloque sa troupe au recrutement.</summary>
public class TrainingBuildingTest
{
    private readonly List<GameObject> created = new List<GameObject>();
    private Money money;
    private UnitInventory army;
    private PlayerEconomy economy;
    private Transform village;

    [SetUp]
    public void SetUp()
    {
        GameObject resources = Create("Resources");
        money = resources.AddComponent<Money>();
        army = resources.AddComponent<UnitInventory>();
        economy = resources.AddComponent<PlayerEconomy>();
        village = Create("Village").transform;
        economy.SetVillageRoot(village);
        money.SetFood(1000);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
    }

    private GameObject Create(string name)
    {
        GameObject go = new GameObject(name);
        created.Add(go);
        return go;
    }

    private T CreateUnit<T>(string building) where T : UnitObject
    {
        T unit = Create(typeof(T).Name).AddComponent<T>();
        unit.SetPrice(100);
        unit.SetRequiredBuilding(building);
        return unit;
    }

    private TrainingBuilding Build(string buildingName)
    {
        GameObject go = Create(buildingName);
        go.transform.SetParent(village);
        TrainingBuilding building = go.AddComponent<TrainingBuilding>();
        building.SetName(buildingName);
        return building;
    }

    [Test]
    public void TroopsWithoutBuildingAreAlwaysAvailable()
    {
        Paladin paladin = CreateUnit<Paladin>("");
        Assert.IsFalse(paladin.NeedsBuilding);
        Assert.IsTrue(army.TryRecruit(paladin, money));
    }

    [Test]
    public void EachBuildingUnlocksOnlyItsOwnTroop()
    {
        Clown clown = CreateUnit<Clown>("Chapiteau");
        Ninja ninja = CreateUnit<Ninja>("Dojo");

        Assert.IsFalse(army.TryRecruit(clown, money), "Sans Chapiteau.");
        Assert.AreEqual(1000, money.GetFood(), "Un refus ne coûte rien.");

        Build("Chapiteau");
        Assert.IsTrue(army.TryRecruit(clown, money));
        Assert.IsFalse(army.TryRecruit(ninja, money), "Le Chapiteau ne débloque pas le Ninja.");

        Build("Dojo");
        Assert.IsTrue(army.TryRecruit(ninja, money));
    }

    [Test]
    public void SellingTheBuildingLocksItsTroopAgain()
    {
        Clown clown = CreateUnit<Clown>("Chapiteau");
        TrainingBuilding chapiteau = Build("Chapiteau");
        Assert.IsTrue(army.IsUnlocked(clown));

        Object.DestroyImmediate(chapiteau.gameObject);
        Assert.IsFalse(army.IsUnlocked(clown));
    }

    [Test]
    public void BuildingsOfAHiddenVillageStillCount()
    {
        Build("Dojo");
        village.gameObject.SetActive(false);
        CollectionAssert.Contains(economy.TrainingBuildings, "Dojo");
    }

    [Test]
    public void TrainingBuildingsHaveTheirOwnTab()
    {
        Assert.AreEqual(SelectionCategory.Training, SelectionCategories.Of(Build("Chapelle")));
    }
}
