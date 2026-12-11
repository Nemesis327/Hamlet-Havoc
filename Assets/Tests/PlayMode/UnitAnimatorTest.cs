using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Animation affichée selon ce que fait l'unité.</summary>
public class UnitAnimatorTest
{
    private readonly List<GameObject> created = new List<GameObject>();
    private bool savedCombatState;

    [SetUp]
    public void SetUp()
    {
        savedCombatState = CombatState.IsActive;
        CombatState.IsActive = true;
    }

    [TearDown]
    public void TearDown()
    {
        CombatState.IsActive = savedCombatState;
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
        if (combatant is BuildingObject building) { building.SetHpMax(1000); building.SetHp(1000); }
        if (combatant is UnitObject unit) { unit.SetHpMax(100); unit.SetHp(100); }
        return combatant;
    }

    private Paladin CreatePaladin(out UnitAnimator animator)
    {
        Paladin paladin = Create<Paladin>(2, 0f);
        paladin.SetTargetType(TargetType.Building);
        paladin.SetRange(0.5f);
        paladin.SetSpeed(1f);
        paladin.SetAtkOnBuilding(1);
        paladin.SetAtkSpeed(5f);
        animator = paladin.gameObject.AddComponent<UnitAnimator>();
        return paladin;
    }

    [UnityTest]
    public IEnumerator IdleWithoutTarget()
    {
        CreatePaladin(out UnitAnimator animator);
        yield return null;
        yield return null;
        Assert.AreEqual(UnitAnimator.Idle, animator.Current);
    }

    [UnityTest]
    public IEnumerator WalksTowardsDistantTarget()
    {
        Create<BaseBuilding>(1, 20f);
        CreatePaladin(out UnitAnimator animator);
        yield return null;
        yield return null;
        yield return null;
        Assert.AreEqual(UnitAnimator.Walk, animator.Current);
    }

    [UnityTest]
    public IEnumerator AttacksTargetInRangeThenRests()
    {
        Create<BaseBuilding>(1, 0.5f);
        CreatePaladin(out UnitAnimator animator);
        yield return null;
        yield return null;
        Assert.AreEqual(UnitAnimator.Attack, animator.Current);

        yield return new WaitForSeconds(1f);
        Assert.AreEqual(UnitAnimator.Idle, animator.Current);
    }

    [UnityTest]
    public IEnumerator DiesThenRevives()
    {
        Paladin paladin = CreatePaladin(out UnitAnimator animator);
        yield return null;

        paladin.TakeDamage(10000);
        yield return null;
        Assert.AreEqual(UnitAnimator.Death, animator.Current);

        paladin.Revive(50);
        yield return null;
        Assert.AreEqual(UnitAnimator.Revive, animator.Current);

        yield return new WaitForSeconds(1.2f);
        Assert.AreEqual(UnitAnimator.Idle, animator.Current);
    }
}
