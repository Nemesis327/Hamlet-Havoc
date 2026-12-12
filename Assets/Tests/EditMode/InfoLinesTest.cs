using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Fiches de survol : caractéristiques réelles (pictogramme + valeur) et passifs, sans description.</summary>
public class InfoLinesTest
{
    private readonly List<GameObject> created = new List<GameObject>();

    private T Create<T>() where T : Component
    {
        var go = new GameObject(typeof(T).Name);
        created.Add(go);
        return go.AddComponent<T>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created) Object.DestroyImmediate(go);
        created.Clear();
    }

    private static List<InfoLine> Stats(Combattant item)
    {
        var lines = new List<InfoLine>();
        item.FillStats(lines);
        return lines;
    }

    private static List<InfoLine> Passives(Combattant item)
    {
        var lines = new List<InfoLine>();
        item.FillPassives(lines);
        return lines;
    }

    private static string ValueOf(List<InfoLine> lines, InfoIcon icon) => lines.First(line => line.Icon == icon).Value;

    [Test]
    public void UnitStatsShowRealValues()
    {
        Ninja ninja = Create<Ninja>();
        ninja.SetHpMax(180);
        ninja.SetAtkOnEnemy(60);
        ninja.SetAtkOnBuilding(40);
        ninja.SetSpeed(5f);
        ninja.SetRange(2.5f);

        List<InfoLine> stats = Stats(ninja);
        Assert.AreEqual("180", ValueOf(stats, InfoIcon.Health));
        Assert.AreEqual("60", ValueOf(stats, InfoIcon.AttackUnits));
        Assert.AreEqual("40", ValueOf(stats, InfoIcon.AttackBuildings));
        Assert.AreEqual("5", ValueOf(stats, InfoIcon.Speed));
        Assert.AreEqual("2,5", ValueOf(stats, InfoIcon.Range));
        Assert.IsTrue(stats.All(line => line.Text.Length == 0), "Une caractéristique n'a pas de texte.");
    }

    [Test]
    public void ZeroArmorAndSinglePlaceAreHidden()
    {
        Paladin paladin = Create<Paladin>();
        List<InfoLine> stats = Stats(paladin);
        Assert.IsFalse(stats.Any(line => line.Icon == InfoIcon.Armor));
        Assert.IsFalse(stats.Any(line => line.Icon == InfoIcon.Housing));

        paladin.SetArmor(4);
        paladin.SetHousingSpace(2);
        stats = Stats(paladin);
        Assert.AreEqual("4", ValueOf(stats, InfoIcon.Armor));
        Assert.AreEqual("2", ValueOf(stats, InfoIcon.Housing));
    }

    [Test]
    public void NinjaPassivesCarryTheirValues()
    {
        List<InfoLine> passives = Passives(Create<Ninja>());
        Assert.AreEqual("2 s", ValueOf(passives, InfoIcon.Hidden));
        Assert.AreEqual("15 s", ValueOf(passives, InfoIcon.Bomb));
        Assert.IsTrue(passives.Any(line => line.Icon == InfoIcon.Target));
    }

    [Test]
    public void SupportUnitsHaveNoTargetLine()
    {
        Assert.IsFalse(Passives(Create<Pretre>()).Any(line => line.Icon == InfoIcon.Target));
        Assert.IsFalse(Passives(Create<MedecinDePeste>()).Any(line => line.Icon == InfoIcon.Target));
    }

    [Test]
    public void EveryUnitHasAtLeastOnePassive()
    {
        Assert.IsNotEmpty(Passives(Create<Archer>()));
        Assert.IsNotEmpty(Passives(Create<Paladin>()));
        Assert.IsNotEmpty(Passives(Create<Clown>()));
        Assert.IsNotEmpty(Passives(Create<MedecinDePeste>()));
        Assert.IsNotEmpty(Passives(Create<Plombier>()));
        Assert.IsNotEmpty(Passives(Create<Ninja>()));
        Assert.IsNotEmpty(Passives(Create<Pretre>()));
    }

    [Test]
    public void BuildingsShowProductionAndDefenseStats()
    {
        BaseBuilding bank = Create<BaseBuilding>();
        bank.SetMoneyPerRound(120);
        Assert.AreEqual("+120", ValueOf(Stats(bank), InfoIcon.Money));
        Assert.IsTrue(Passives(bank).Any(line => line.Icon == InfoIcon.Timer));

        DefenseBuilding cannon = Create<DefenseBuilding>();
        List<InfoLine> stats = Stats(cannon);
        Assert.IsTrue(stats.Any(line => line.Icon == InfoIcon.AttackUnits));
        Assert.IsTrue(stats.Any(line => line.Icon == InfoIcon.Range));
    }

    [Test]
    public void TrapShowsDamageButNoHealth()
    {
        TrapBuilding bomb = Create<TrapBuilding>();
        List<InfoLine> stats = Stats(bomb);
        Assert.IsFalse(stats.Any(line => line.Icon == InfoIcon.Health));
        Assert.AreEqual("40", ValueOf(stats, InfoIcon.AttackUnits));
        Assert.IsTrue(Passives(bomb).Any(line => line.Icon == InfoIcon.Hidden));
    }

    [Test]
    public void NumbersUseFrenchFormat()
    {
        Assert.AreEqual("0,75 s", InfoLine.Seconds(0.75f));
        Assert.AreEqual("2,5", InfoLine.Number(2.5f));
        Assert.AreEqual("+15 %", InfoLine.Percent(0.15f, true));
        Assert.AreEqual("70 %", InfoLine.Percent(0.7f));
    }
}
