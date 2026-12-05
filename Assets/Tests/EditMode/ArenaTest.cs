using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Les arènes débloquent des troupes au recrutement.</summary>
public class ArenaTest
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

    private T CreateUnit<T>(int arenas) where T : UnitObject
    {
        T unit = Create(typeof(T).Name).AddComponent<T>();
        unit.SetPrice(100);
        unit.SetRequiredArenas(arenas);
        return unit;
    }

    private ArenaBuilding BuildArena()
    {
        GameObject go = Create("Arene");
        go.transform.SetParent(village);
        return go.AddComponent<ArenaBuilding>();
    }

    [Test]
    public void EachArenaUnlocksTheNextTroops()
    {
        Paladin free = CreateUnit<Paladin>(0);
        Clown first = CreateUnit<Clown>(1);
        Ninja second = CreateUnit<Ninja>(2);

        Assert.IsTrue(army.TryRecruit(free, money));
        Assert.IsFalse(army.TryRecruit(first, money), "Sans arène.");
        Assert.AreEqual(900, money.GetFood(), "Un refus ne coûte rien.");

        BuildArena();
        Assert.AreEqual(1, economy.ArenaCount);
        Assert.IsTrue(army.TryRecruit(first, money));
        Assert.IsFalse(army.TryRecruit(second, money), "Il faut deux arènes.");

        BuildArena();
        Assert.IsTrue(army.TryRecruit(second, money));
    }

    [Test]
    public void SellingAnArenaLocksItsTroopsAgain()
    {
        Clown clown = CreateUnit<Clown>(1);
        ArenaBuilding arena = BuildArena();
        Assert.IsTrue(army.IsUnlocked(clown));

        Object.DestroyImmediate(arena.gameObject);
        Assert.IsFalse(army.IsUnlocked(clown));
    }

    [Test]
    public void ArenasOfAHiddenVillageStillCount()
    {
        BuildArena();
        village.gameObject.SetActive(false);
        Assert.AreEqual(1, economy.ArenaCount);
    }

    [Test]
    public void ArenaGoesToTheUtilityTab()
    {
        Assert.AreEqual(SelectionCategory.Utility, SelectionCategories.Of(BuildArena()));
    }
}
