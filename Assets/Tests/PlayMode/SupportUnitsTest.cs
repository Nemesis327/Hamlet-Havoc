using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Prêtre et Médecin de peste : suivi de l'armée, Miracle, cadavres, bonus.</summary>
public class SupportUnitsTest
{
    private readonly List<GameObject> created = new List<GameObject>();

    [SetUp]
    public void SetUp() => CombatState.IsActive = true;

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            if (go != null) Object.DestroyImmediate(go);
        created.Clear();
    }

    private T Create<T>(int team, float x) where T : UnitObject
    {
        GameObject go = new GameObject(typeof(T).Name);
        go.transform.position = new Vector3(x, 0f, 0f);
        created.Add(go);
        T unit = go.AddComponent<T>();
        unit.SetTeamId(team);
        unit.SetHpMax(100);
        unit.SetHp(100);
        return unit;
    }

    [UnityTest]
    public IEnumerator PriestFollowsTheArmyWhenNobodyIsWounded()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        priest.SetSpeed(20f);
        priest.SetRange(2.5f);
        Create<TestUnit>(2, 10f);

        yield return new WaitForSeconds(0.7f);

        Assert.Greater(priest.transform.position.x, 5f);
    }

    [UnityTest]
    public IEnumerator DoctorFollowsTheArmyWhenEveryoneIsBuffed()
    {
        MedecinDePeste doctor = Create<MedecinDePeste>(2, 0f);
        doctor.SetSpeed(20f);
        doctor.SetRange(1.5f);
        TestUnit ally = Create<TestUnit>(2, 3f);
        ally.ApplyBuff(1.1f, 0.9f, 1.1f, 1.1f, 60f);

        yield return new WaitForSeconds(0.2f);
        ally.transform.position = new Vector3(12f, 0f, 0f);
        yield return new WaitForSeconds(0.8f);

        Assert.Greater(doctor.transform.position.x, 8f);
    }

    [UnityTest]
    public IEnumerator MiracleIsKeptForRealDamage()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        priest.SetRange(2.5f);
        priest.SetAtkSpeed(10f);
        priest.SetHealAmounts(1, 100);
        TestUnit ally = Create<TestUnit>(2, 1f);
        ally.TakeDamage(20);

        yield return new WaitForSeconds(4f);

        Assert.Less(ally.GetHp(), 90, "Une égratignure ne déclenche pas le Miracle.");
    }

    [UnityTest]
    public IEnumerator MiracleHealsWoundedAllies()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        priest.SetRange(2.5f);
        priest.SetAtkSpeed(10f);
        priest.SetHealAmounts(1, 100);
        TestUnit first = Create<TestUnit>(2, 1f);
        TestUnit second = Create<TestUnit>(2, 2f);
        first.TakeDamage(60);
        second.TakeDamage(60);

        yield return new WaitForSeconds(4f);

        Assert.AreEqual(100, first.GetHp());
        Assert.AreEqual(100, second.GetHp());
    }

    private static void SetField(object target, string name, object value)
    {
        for (System.Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            if (field == null) continue;
            field.SetValue(target, value);
            return;
        }
        Assert.Fail("Champ introuvable : " + name);
    }

    [UnityTest]
    public IEnumerator HealingMiracleDoesNotBlockResurrection()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        SetField(priest, "resurrectionChance", 1f);
        priest.SetRange(2.5f);
        priest.SetAtkSpeed(10f);
        priest.SetHealAmounts(1, 100);
        TestUnit first = Create<TestUnit>(2, 1f);
        TestUnit second = Create<TestUnit>(2, 2f);
        first.TakeDamage(60);
        second.TakeDamage(60);
        yield return new WaitForSeconds(2f); // le Miracle de soin part en recharge

        TestUnit fallen = Create<TestUnit>(2, 1.5f);
        fallen.TakeDamage(100);
        yield return new WaitForSeconds(4.5f);

        Assert.IsFalse(fallen.IsDead(), "La réanimation ne dépend pas de la recharge du Miracle.");
    }

    [UnityTest]
    public IEnumerator PriestRevivesAFallenAlly()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        SetField(priest, "resurrectionChance", 1f);
        priest.SetSpeed(5f);
        priest.SetRange(2.5f);
        TestUnit ally = Create<TestUnit>(2, 1f);
        ally.TakeDamage(100);
        Assert.IsTrue(ally.IsDead());

        yield return new WaitForSeconds(4.5f);

        Assert.IsFalse(ally.IsDead(), "L'allié tombé doit être réanimé.");
        Assert.Greater(ally.GetHp(), 0);
    }

    [UnityTest]
    public IEnumerator PriestRevivesInsteadOfHealingAnotherAlly()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        SetField(priest, "resurrectionChance", 1f);
        priest.SetRange(2.5f);
        priest.SetAtkSpeed(0.2f);
        TestUnit wounded = Create<TestUnit>(2, 1f);
        wounded.TakeDamage(10);
        TestUnit fallen = Create<TestUnit>(2, 2f);
        fallen.TakeDamage(100);

        yield return new WaitForSeconds(4.5f);

        Assert.IsFalse(fallen.IsDead());
    }

    [UnityTest]
    public IEnumerator PriestWalksToAFarCorpseAndKeepsItAlive()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        SetField(priest, "resurrectionChance", 1f);
        priest.SetSpeed(5f);
        priest.SetRange(2.5f);
        TestUnit fallen = Create<TestUnit>(2, 9f);
        SetField(fallen, "corpseDuration", 0.5f);
        fallen.TakeDamage(100);

        yield return new WaitForSeconds(6.5f);

        Assert.IsTrue(fallen != null, "Le corps doit être gardé pendant que le Prêtre approche.");
        Assert.IsFalse(fallen.IsDead());
    }

    [UnityTest]
    public IEnumerator CorpseStaysWhileItsLifetimeIsExtended()
    {
        TestUnit unit = Create<TestUnit>(2, 0f);
        SetField(unit, "corpseDuration", 0.3f);
        unit.TakeDamage(100);
        Assert.IsTrue(unit.IsDead());
        unit.ExtendCorpse(1.5f);

        yield return new WaitForSeconds(0.8f);
        Assert.IsTrue(unit != null, "Le cadavre doit rester pendant la prolongation.");

        yield return new WaitForSeconds(1.2f);
        Assert.IsTrue(unit == null, "Le cadavre disparaît ensuite.");
    }

    [UnityTest]
    public IEnumerator DoctorBuffsFightersButNotSupportUnits()
    {
        MedecinDePeste doctor = Create<MedecinDePeste>(2, 0f);
        doctor.SetRange(1.5f);
        doctor.SetSpeed(20f);
        doctor.SetAtkSpeed(0.2f);
        Pretre priest = Create<Pretre>(2, 1f);
        TestUnit fighter = Create<TestUnit>(2, 3f);

        yield return new WaitForSeconds(1f);

        Assert.IsTrue(fighter.IsBuffed());
        Assert.IsFalse(priest.IsBuffed());
    }
}
