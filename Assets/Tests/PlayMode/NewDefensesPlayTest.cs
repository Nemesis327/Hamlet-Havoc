using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Mortier mystique (zone, angle mort) et Arène (Paladin toutes les N secondes, limite) en combat.</summary>
public class NewDefensesPlayTest
{
    private readonly List<GameObject> created = new List<GameObject>();

    [SetUp]
    public void SetUp() => CombatState.IsActive = true;

    [TearDown]
    public void TearDown()
    {
        UnitPlacementSystem.RemoveAllTroops();
        foreach (GameObject go in created)
            if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        CombatState.IsActive = true;
    }

    private T Create<T>(int team, float x, bool active = true) where T : Combattant
    {
        GameObject go = new GameObject(typeof(T).Name);
        go.SetActive(active);
        go.transform.position = new Vector3(x, 0f, 0f);
        created.Add(go);
        T combatant = go.AddComponent<T>();
        combatant.SetTeamId(team);
        if (combatant is BuildingObject building) { building.SetHpMax(500); building.SetHp(500); }
        if (combatant is UnitObject unit) { unit.SetHpMax(100000); unit.SetHp(100000); }
        return combatant;
    }

    private MortarBuilding CreateMortar()
    {
        MortarBuilding mortar = Create<MortarBuilding>(1, 0f);
        mortar.SetAttackRange(7f);
        mortar.SetMinRange(2.5f);
        mortar.SetSplashRadius(1.5f);
        mortar.SetAttackDamage(30);
        mortar.SetAttackCooldown(10f);
        mortar.SetProjectile(null, 60f);
        return mortar;
    }

    private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
    {
        float end = Time.time + timeout;
        while (!condition() && Time.time < end) yield return null;
    }

    [UnityTest]
    public IEnumerator MortarNeverAimsInsideItsBlindSpot()
    {
        MortarBuilding mortar = CreateMortar();
        TestUnit close = Create<TestUnit>(2, 1.5f);
        yield return null;
        yield return null;
        Assert.IsNull(mortar.CurrentTarget, "Une troupe collée au mortier est dans l'angle mort.");

        TestUnit far = Create<TestUnit>(2, 5f);
        yield return null;
        yield return null;
        Assert.AreSame(far, mortar.CurrentTarget);
        Assert.IsTrue(mortar.IsInFiringZone(far));
        Assert.IsFalse(mortar.IsInFiringZone(close));
    }

    [UnityTest]
    public IEnumerator MortarShellHurtsEveryTroopAroundTheImpact()
    {
        CreateMortar();
        TestUnit target = Create<TestUnit>(2, 5f);
        TestUnit neighbour = Create<TestUnit>(2, 5.8f);
        TestUnit away = Create<TestUnit>(2, 9.5f);
        int full = target.GetHp();

        yield return WaitUntil(() => target.GetHp() < full, 3f);

        Assert.AreEqual(full - 30, target.GetHp());
        Assert.AreEqual(full - 30, neighbour.GetHp(), "La voisine est dans la zone d'impact.");
        Assert.AreEqual(full, away.GetHp(), "Hors de la zone : aucun dégât.");
    }

    [UnityTest]
    public IEnumerator ArenaSummonsPaladinsWhenATroopIsCloseUpToItsLimit()
    {
        Paladin template = Create<Paladin>(1, 50f, active: false);
        template.SetHpMax(100);
        template.SetHp(100);
        ArenaBuilding arena = Create<ArenaBuilding>(1, 0f);
        arena.SetSummonPrefab(template);
        arena.SetWakeRadius(6f);
        arena.SetSummonInterval(0.2f);
        arena.SetMaxAlive(2);

        TestUnit enemy = Create<TestUnit>(2, 30f);
        yield return new WaitForSeconds(0.3f);
        Assert.AreEqual(0, arena.AliveSummons, "Aucune troupe proche : l'Arène dort.");

        enemy.transform.position = new Vector3(3f, 0f, 0f);
        yield return null;
        yield return null;
        Assert.AreEqual(1, arena.AliveSummons, "Première invocation dès qu'une troupe approche.");
        Assert.Greater(arena.Cooldown, 0f);

        yield return new WaitForSeconds(0.6f);
        Assert.AreEqual(2, arena.AliveSummons, "Limite atteinte.");

        List<Paladin> guardians = new List<Paladin>();
        foreach (Combattant combatant in Combattant.All)
            if (combatant is Paladin paladin && paladin.IsSummoned) guardians.Add(paladin);
        Assert.AreEqual(2, guardians.Count, "Jamais plus que la limite.");
        foreach (Paladin guardian in guardians)
        {
            Assert.AreEqual(1, guardian.TeamId);
            Assert.AreEqual(TargetType.Unit, guardian.GetTargetType());
        }

        guardians[0].TakeDamage(1000000);
        yield return new WaitForSeconds(0.4f);
        Assert.AreEqual(2, arena.AliveSummons, "Un gardien mort est remplacé.");
    }

    [UnityTest]
    public IEnumerator RuinedArenaStopsSummoning()
    {
        Paladin template = Create<Paladin>(1, 50f, active: false);
        ArenaBuilding arena = Create<ArenaBuilding>(1, 0f);
        arena.SetSummonPrefab(template);
        arena.TakeDamage(1000000);
        Create<TestUnit>(2, 3f);
        yield return new WaitForSeconds(0.2f);
        Assert.AreEqual(0, arena.AliveSummons);
    }

    [UnityTest]
    public IEnumerator ArenaWaitsForTheAttack()
    {
        CombatState.IsActive = false;
        Paladin template = Create<Paladin>(1, 50f, active: false);
        ArenaBuilding arena = Create<ArenaBuilding>(1, 0f);
        arena.SetSummonPrefab(template);
        Create<TestUnit>(2, 3f);
        yield return new WaitForSeconds(0.2f);
        Assert.AreEqual(0, arena.AliveSummons, "Rien hors de la phase d'attaque.");
    }
}
