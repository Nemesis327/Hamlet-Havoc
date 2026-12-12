using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Mortier mystique et Arène : fiches, catégorie de la barre et invocation (sans boucle de jeu).</summary>
public class NewDefensesTest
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

    private static List<InfoLine> Passives(Combattant item)
    {
        var lines = new List<InfoLine>();
        item.FillPassives(lines);
        return lines;
    }

    [Test]
    public void MortarSheetShowsSplashAndBlindSpot()
    {
        MortarBuilding mortar = Create<MortarBuilding>();
        mortar.SetSplashRadius(1.5f);
        mortar.SetMinRange(2.5f);

        List<InfoLine> passives = Passives(mortar);
        Assert.AreEqual("1,5", passives.First(l => l.Icon == InfoIcon.Bomb).Value.Replace('.', ','));
        Assert.AreEqual("2,5", passives.First(l => l.Icon == InfoIcon.Hidden).Value.Replace('.', ','));
        Assert.IsFalse(passives.Any(l => l.Icon == InfoIcon.Target), "Le mortier ne vise pas qu'une seule troupe.");
    }

    [Test]
    public void CannonSheetIsUnchanged()
    {
        List<InfoLine> passives = Passives(Create<DefenseBuilding>());
        Assert.IsTrue(passives.Any(l => l.Icon == InfoIcon.Target));
        Assert.IsFalse(passives.Any(l => l.Icon == InfoIcon.Bomb || l.Icon == InfoIcon.Hidden));
    }

    [Test]
    public void BothAreDefenses()
    {
        MortarBuilding mortar = Create<MortarBuilding>();
        ArenaBuilding arena = Create<ArenaBuilding>();
        Assert.AreEqual(SelectionCategory.Defense, SelectionCategories.Of(mortar));
        Assert.AreEqual(SelectionCategory.Defense, SelectionCategories.Of(arena));
        Assert.IsTrue(mortar.IsDefensive);
        Assert.IsTrue(arena.IsDefensive);
    }

    [Test]
    public void ArenaSummonsAGuardianOfItsTeamThatOnlyFightsTroops()
    {
        Paladin template = Create<Paladin>();
        template.SetTeamId(1);
        template.SetTargetType(TargetType.Both);
        ArenaBuilding arena = Create<ArenaBuilding>();
        arena.SetTeamId(2);
        arena.SetSummonPrefab(template);

        Combattant summon = arena.Summon();
        created.Add(summon.gameObject);

        Paladin paladin = summon as Paladin;
        Assert.IsNotNull(paladin);
        Assert.AreEqual(2, paladin.TeamId);
        Assert.IsTrue(paladin.IsSummoned);
        Assert.AreEqual(TargetType.Unit, paladin.GetTargetType());
        Assert.IsFalse(template.IsSummoned, "Le modèle n'est pas modifié.");
        Assert.Less(paladin.transform.position.y, arena.VisualBounds.min.y, "Il apparaît devant la porte.");
    }

    [Test]
    public void ArenaWithoutPrefabSummonsNothing()
    {
        Assert.IsNull(Create<ArenaBuilding>().Summon());
    }

    [Test]
    public void ArenaSheetShowsIntervalAndLimit()
    {
        ArenaBuilding arena = Create<ArenaBuilding>();
        arena.SetSummonInterval(30f);
        arena.SetMaxAlive(2);
        List<InfoLine> passives = Passives(arena);
        Assert.AreEqual("x2", passives.First(l => l.Icon == InfoIcon.Limit).Value);
        StringAssert.Contains("30", passives.First(l => l.Icon == InfoIcon.Resurrect).Value);
    }
}
