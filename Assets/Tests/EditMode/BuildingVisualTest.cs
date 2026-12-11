using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Animation des bâtiments : états de dégâts, directions de visée, fiches des nouvelles défenses.</summary>
public class BuildingVisualTest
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
        foreach (GameObject go in created)
            if (go != null) Object.DestroyImmediate(go);
        created.Clear();
    }

    [TestCase(100, 100, BuildingVisual.Good)]
    [TestCase(75, 100, BuildingVisual.Good)]
    [TestCase(74, 100, BuildingVisual.Damaged)]
    [TestCase(25, 100, BuildingVisual.Damaged)]
    [TestCase(24, 100, BuildingVisual.Critical)]
    [TestCase(1, 100, BuildingVisual.Critical)]
    [TestCase(0, 100, BuildingVisual.Critical)]
    [TestCase(5, 0, BuildingVisual.Good)]
    public void DamageStateFollowsTheHealthThresholds(int hp, int max, int expected)
    {
        Assert.AreEqual(expected, BuildingVisual.DamageState(hp, max));
    }

    [TestCase(0f, 0)]
    [TestCase(11f, 0)]
    [TestCase(12f, 1)]
    [TestCase(90f, 4)]
    [TestCase(180f, 8)]
    [TestCase(-90f, 12)]
    [TestCase(270f, 12)]
    [TestCase(350f, 0)]
    [TestCase(-22.5f, 15)]
    public void AimAngleGivesTheClosestOfSixteenDirections(float angle, int expected)
    {
        Assert.AreEqual(expected, BuildingVisual.DirectionIndex(angle, 16));
    }

    [Test]
    public void BallistaSheetMentionsThePiercingBolt()
    {
        var lines = new List<InfoLine>();
        Create<BallistaBuilding>().FillPassives(lines);
        Assert.IsTrue(lines.Any(l => l.Text.Contains("transperce")));
        Assert.IsFalse(lines.Any(l => l.Text.Contains("seule troupe")));
    }

    [Test]
    public void BrazierIsATrapThatShowsItsSlow()
    {
        FrostBrazierBuilding brazier = Create<FrostBrazierBuilding>();
        brazier.SetSlow(0.5f, 1.5f);
        var lines = new List<InfoLine>();
        brazier.FillPassives(lines);
        Assert.AreEqual(SelectionCategory.Trap, SelectionCategories.Of(brazier));
        Assert.AreEqual("-50 %", lines.First(l => l.Icon == InfoIcon.Speed).Value);
        Assert.IsFalse(brazier.CountsForScore);
    }

    [Test]
    public void BallistaIsADefense()
    {
        Assert.AreEqual(SelectionCategory.Defense, SelectionCategories.Of(Create<BallistaBuilding>()));
    }
}
