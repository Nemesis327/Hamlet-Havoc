using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Choix des cibles selon l'équipe et le type de cible.</summary>
public class UnitTargetingTest
{
    private readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            if (go != null) Object.DestroyImmediate(go);
        created.Clear();
    }

    private T Create<T>(int team, float x) where T : Combattant
    {
        GameObject go = new GameObject(typeof(T).Name);
        go.transform.position = new Vector3(x, 0f, 0f);
        created.Add(go);
        T combatant = go.AddComponent<T>();
        combatant.SetTeamId(team);
        if (combatant is BuildingObject building) { building.SetHpMax(100); building.SetHp(100); }
        if (combatant is UnitObject unit) { unit.SetHpMax(100); unit.SetHp(100); }
        return combatant;
    }

    private Paladin CreatePaladin(TargetType targetType)
    {
        Paladin paladin = Create<Paladin>(2, 0f);
        paladin.SetTargetType(targetType);
        paladin.SetRange(0.5f);
        return paladin;
    }

    [UnityTest]
    public IEnumerator DefenseTypePrefersDefensiveBuildings()
    {
        Create<BaseBuilding>(1, 3f);
        DefenseBuilding defense = Create<DefenseBuilding>(1, 20f);
        Paladin paladin = CreatePaladin(TargetType.Defense);
        yield return null;
        Assert.AreSame(defense, paladin.Target);
    }

    [UnityTest]
    public IEnumerator DefenseTypeFallsBackToOtherBuildings()
    {
        BaseBuilding house = Create<BaseBuilding>(1, 20f);
        Paladin paladin = CreatePaladin(TargetType.Defense);
        yield return null;
        Assert.AreSame(house, paladin.Target);
    }

    [UnityTest]
    public IEnumerator AlliesAreNeverTargeted()
    {
        Create<BaseBuilding>(2, 2f);
        Create<TestUnit>(2, 3f);
        TestUnit enemy = Create<TestUnit>(1, 30f);
        Paladin paladin = CreatePaladin(TargetType.Both);
        yield return null;
        Assert.AreSame(enemy, paladin.Target);
    }

    [UnityTest]
    public IEnumerator PaladinDamagesBuildingInRange()
    {
        BaseBuilding house = Create<BaseBuilding>(1, 0.2f);
        Paladin paladin = CreatePaladin(TargetType.Building);
        paladin.SetAtkOnBuilding(25);
        paladin.SetAtkSpeed(10f);
        yield return null;
        yield return null;
        yield return null;
        Assert.AreEqual(75, house.GetHp());
    }
}
