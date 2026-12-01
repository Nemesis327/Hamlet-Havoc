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

    /// <summary>Bâtiment 4x4 dont le pivot est le coin bas-gauche, comme la Maison.</summary>
    private BaseBuilding CreateLargeBuilding(float x, float y)
    {
        BaseBuilding house = Create<BaseBuilding>(1, x);
        house.transform.position = new Vector3(x, y, 0f);
        BoxCollider2D box = house.gameObject.AddComponent<BoxCollider2D>();
        box.size = new Vector2(4f, 4f);
        box.offset = new Vector2(2f, 2f);
        Physics2D.SyncTransforms();
        return house;
    }

    [UnityTest]
    public IEnumerator UnitStopsAtTheNearestEdgeOfALargeBuilding()
    {
        BaseBuilding house = CreateLargeBuilding(5f, -2f); // occupe [5;9] x [-2;2]
        Paladin paladin = CreatePaladin(TargetType.Building);
        paladin.SetRange(1f);
        paladin.SetSpeed(20f);
        paladin.SetAtkOnBuilding(25);
        paladin.SetAtkSpeed(10f);

        yield return new WaitForSeconds(1f);

        Assert.AreEqual(75, house.GetHp());
        // Devant le milieu du bord gauche, pas au pivot (5 ; -2).
        Assert.AreEqual(0f, paladin.transform.position.y, 0.05f);
        Assert.That(paladin.transform.position.x, Is.InRange(3.9f, 4.2f));
    }

    [UnityTest]
    public IEnumerator ArrowUsesBuildingDamageAgainstBuildings()
    {
        BaseBuilding house = Create<BaseBuilding>(1, 3f);
        Archer archer = Create<Archer>(2, 0f);
        archer.SetTargetType(TargetType.Building);
        archer.SetRange(5f);
        archer.SetAtkOnEnemy(18);
        archer.SetAtkOnBuilding(12);
        archer.SetAtkSpeed(10f);

        yield return new WaitForSeconds(1f);

        Assert.AreEqual(88, house.GetHp());
    }

    [UnityTest]
    public IEnumerator DefenseShotHurtsOnlyOneUnit()
    {
        CombatState.IsActive = true;
        DefenseBuilding defense = Create<DefenseBuilding>(1, 0f);
        defense.SetAttackDamage(15);
        // Deux ennemis collés : un tir de zone toucherait les deux.
        TestUnit first = Create<TestUnit>(2, 3f);
        TestUnit second = Create<TestUnit>(2, 3.1f);

        // Assez long pour l'arrivée du premier tir, trop court pour le second.
        yield return new WaitForSeconds(0.8f);

        Assert.AreEqual(185, first.GetHp() + second.GetHp(), "Une seule unité touchée.");
    }

    [UnityTest]
    public IEnumerator BombUsesDamageSuitedToEachTarget()
    {
        BaseBuilding house = Create<BaseBuilding>(1, 3f);
        TestUnit enemy = Create<TestUnit>(1, 3.5f);
        GameObject template = new GameObject("Bomb Template");
        created.Add(template);
        template.transform.position = new Vector3(100f, 100f, 0f);
        Bombe prefab = template.AddComponent<Bombe>();

        Bombe bombe = (Bombe)Projectile.Spawn(prefab, Vector3.zero, house, 20, 20f, prefab.ExplosionRadius, 2);
        bombe.SetDamageOnBuilding(5);
        prefab.gameObject.SetActive(false);

        yield return new WaitForSeconds(0.5f);

        Assert.AreEqual(95, house.GetHp());
        Assert.AreEqual(80, enemy.GetHp());
    }

    [UnityTest]
    public IEnumerator PriestWithZeroRangeHealsByTouching()
    {
        Pretre priest = Create<Pretre>(2, 0f);
        priest.SetSpeed(20f);
        priest.SetAtkSpeed(0.2f);
        TestUnit ally = Create<TestUnit>(2, 6f);
        ally.TakeDamage(50);

        // Le Miracle (3 s de canalisation) soigne d'abord et passe en recharge.
        yield return new WaitForSeconds(4f);
        Assert.AreEqual(100, ally.GetHp());

        ally.transform.position = new Vector3(10f, 0f, 0f);
        ally.TakeDamage(60);
        yield return new WaitForSeconds(1f);

        Assert.Greater(ally.GetHp(), 40);
    }

    [UnityTest]
    public IEnumerator BuffAndSlowDoNotCorruptStats()
    {
        TestUnit unit = Create<TestUnit>(2, 0f);
        unit.SetSpeed(2f);
        unit.SetAtkSpeed(1f);

        unit.ApplyBuff(1.5f, 0.5f, 1.5f, 1.5f, 0.3f);
        unit.AddMoveSpeedMultiplier(0.5f); // paralysie reçue pendant le bonus
        Assert.AreEqual(1.5f, unit.GetMoveSpeed(), 0.001f);
        Assert.AreEqual(150, unit.GetHpMax());

        yield return new WaitForSeconds(0.6f);
        Assert.IsFalse(unit.IsBuffed());
        Assert.AreEqual(1f, unit.GetMoveSpeed(), 0.001f);

        unit.RemoveMoveSpeedMultiplier(0.5f);
        Assert.AreEqual(2f, unit.GetMoveSpeed(), 0.001f);
        Assert.AreEqual(1f, unit.GetAtkSpeed(), 0.001f);
        Assert.AreEqual(100, unit.GetHpMax());
        Assert.AreEqual(100, unit.GetHp());
    }
}
