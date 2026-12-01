using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Achat de l'armée en préparation.</summary>
public class ArmyTest
{
    private readonly List<GameObject> created = new List<GameObject>();
    private Money money;
    private UnitInventory army;

    [SetUp]
    public void SetUp()
    {
        GameObject resources = Create("Resources");
        money = resources.AddComponent<Money>();
        army = resources.AddComponent<UnitInventory>();
        money.SetFood(300);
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

    private T CreateUnit<T>(int price) where T : UnitObject
    {
        T unit = Create(typeof(T).Name).AddComponent<T>();
        unit.SetPrice(price);
        return unit;
    }

    [Test]
    public void RecruitingSpendsFoodAndAddsTroops()
    {
        Archer archer = CreateUnit<Archer>(50);
        Paladin paladin = CreateUnit<Paladin>(80);

        Assert.IsTrue(army.TryRecruit(archer, money));
        Assert.IsTrue(army.TryRecruit(archer, money));
        Assert.IsTrue(army.TryRecruit(paladin, money));

        Assert.AreEqual(300 - 50 - 50 - 80, money.GetFood());
        Assert.AreEqual(2, army.CountOf(archer));
        Assert.AreEqual(1, army.CountOf(paladin));
        Assert.AreEqual(3, army.getNumberOfUnitsInInventory());
    }

    [Test]
    public void CannotRecruitWithoutEnoughFood()
    {
        Paladin paladin = CreateUnit<Paladin>(400);
        Assert.IsFalse(army.TryRecruit(paladin, money));
        Assert.AreEqual(300, money.GetFood());
        Assert.AreEqual(0, army.CountOf(paladin));
    }

    [Test]
    public void DismissingRefundsTheFood()
    {
        Archer archer = CreateUnit<Archer>(50);
        army.TryRecruit(archer, money);

        Assert.IsTrue(army.TryDismiss(archer, money));
        Assert.AreEqual(300, money.GetFood());
        Assert.AreEqual(0, army.CountOf(archer));
        Assert.IsFalse(army.TryDismiss(archer, money), "Rien à rendre.");
        Assert.AreEqual(300, money.GetFood());
    }

}
