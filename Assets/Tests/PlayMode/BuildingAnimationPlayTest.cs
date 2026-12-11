using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Baliste (carreau qui transperce), Brasero de givre (ralentit) et animation des bâtiments en combat.</summary>
public class BuildingAnimationPlayTest
{
    private readonly List<Object> created = new List<Object>();

    [SetUp]
    public void SetUp() => CombatState.IsActive = true;

    [TearDown]
    public void TearDown()
    {
        UnitPlacementSystem.RemoveAllTroops();
        foreach (Object o in created)
            if (o != null) Object.DestroyImmediate(o);
        created.Clear();
        foreach (EffectParticle particle in Object.FindObjectsByType<EffectParticle>()) Object.DestroyImmediate(particle.gameObject);
        CombatState.IsActive = true;
    }

    private T Create<T>(int team, Vector2 position) where T : Combattant
    {
        GameObject go = new GameObject(typeof(T).Name);
        go.transform.position = position;
        created.Add(go);
        T combatant = go.AddComponent<T>();
        combatant.SetTeamId(team);
        if (combatant is BuildingObject building) { building.SetHpMax(400); building.SetHp(400); }
        if (combatant is UnitObject unit) { unit.SetHpMax(100000); unit.SetHp(100000); unit.SetSpeed(2f); }
        return combatant;
    }

    private Sprite MakeSprite(Color color)
    {
        Texture2D texture = new Texture2D(4, 4);
        Color[] pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
        texture.SetPixels(pixels);
        texture.Apply();
        created.Add(texture);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), Vector2.zero, 4f);
        created.Add(sprite);
        return sprite;
    }

    private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout)
    {
        float end = Time.time + timeout;
        while (!condition() && Time.time < end) yield return null;
    }

    [UnityTest]
    public IEnumerator BallistaBoltPiercesEveryTroopInLine()
    {
        BallistaBuilding ballista = Create<BallistaBuilding>(1, Vector2.zero);
        ballista.SetAttackRange(9f);
        ballista.SetAttackDamage(50);
        ballista.SetAttackCooldown(10f);
        ballista.SetProjectile(null, 40f);
        TestUnit first = Create<TestUnit>(2, new Vector2(3f, 0f));
        TestUnit second = Create<TestUnit>(2, new Vector2(5f, 0f));
        TestUnit third = Create<TestUnit>(2, new Vector2(7f, 0f));
        TestUnit aside = Create<TestUnit>(2, new Vector2(5f, 2.5f));
        int full = first.GetHp();

        yield return WaitUntil(() => third.GetHp() < full, 2f);

        Assert.AreEqual(full - 50, first.GetHp());
        Assert.AreEqual(full - 50, second.GetHp(), "Le carreau continue après la première troupe.");
        Assert.AreEqual(full - 50, third.GetHp());
        Assert.AreEqual(full, aside.GetHp(), "Hors de la ligne de tir : aucun dégât.");
    }

    [UnityTest]
    public IEnumerator FrostBrazierSlowsTroopsWhileItBurns()
    {
        FrostBrazierBuilding brazier = Create<FrostBrazierBuilding>(1, Vector2.zero);
        brazier.SetExplosionDelay(0.05f);
        brazier.SetBurnDuration(0.4f);
        brazier.SetFrostRadius(2.5f);
        brazier.SetSlow(0.5f, 1.5f);
        TestUnit unit = Create<TestUnit>(2, new Vector2(0.6f, 0f));

        yield return WaitUntil(() => brazier.IsActive, 1f);
        yield return null;
        Assert.IsTrue(brazier.IsActive, "Le brasero s'allume quand une troupe approche.");
        Assert.IsTrue(unit.IsSlowed);
        Assert.AreEqual(1f, unit.GetMoveSpeed(), 0.001f, "Vitesse divisée par deux.");

        yield return WaitUntil(() => brazier.IsSpent, 1f);
        Assert.IsTrue(brazier.IsSpent, "Usage unique.");
        yield return WaitUntil(() => !unit.IsSlowed, 2f);
        Assert.IsFalse(unit.IsSlowed);
        Assert.AreEqual(2f, unit.GetMoveSpeed(), 0.001f, "Vitesse rendue sans dérive.");
    }

    private BuildingVisual AddVisual(BuildingObject building, out Sprite[] idle, out Sprite rubble, out Sprite[] turret)
    {
        idle = new[] { MakeSprite(Color.green), MakeSprite(Color.yellow), MakeSprite(Color.red) };
        rubble = MakeSprite(Color.gray);
        turret = new Sprite[3 * 16];
        for (int i = 0; i < turret.Length; i++) turret[i] = MakeSprite(new Color(i / 48f, 0f, 1f));
        building.gameObject.AddComponent<SpriteRenderer>().sprite = idle[0];
        BuildingVisual visual = building.gameObject.AddComponent<BuildingVisual>();
        Vector2[] muzzles = new Vector2[16];
        for (int k = 0; k < 16; k++)
            muzzles[k] = new Vector2(Mathf.Cos(k * 22.5f * Mathf.Deg2Rad), Mathf.Sin(k * 22.5f * Mathf.Deg2Rad)) * 0.4f;
        visual.Configure(idle, 1, null, 0, rubble, turret, 16, 1, muzzles, new Sprite[0], Color.gray, true, Color.white);
        building.gameObject.SetActive(false);
        building.gameObject.SetActive(true);
        return visual;
    }

    [UnityTest]
    public IEnumerator BuildingShowsItsDamageThenItsRuinThenIsRestored()
    {
        DefenseBuilding cannon = Create<DefenseBuilding>(1, Vector2.zero);
        cannon.SetAttackRange(0.5f);
        BuildingVisual visual = AddVisual(cannon, out Sprite[] idle, out Sprite rubble, out _);
        SpriteRenderer body = cannon.GetComponent<SpriteRenderer>();
        yield return null;
        Assert.AreSame(idle[0], body.sprite);

        cannon.TakeDamage(110);                                       // 290 / 400 = 72 %
        yield return null;
        Assert.AreEqual(BuildingVisual.Damaged, visual.CurrentState);
        Assert.AreSame(idle[1], body.sprite);

        cannon.TakeDamage(200);                                       // 90 / 400 = 22 %
        yield return null;
        Assert.AreEqual(BuildingVisual.Critical, visual.CurrentState);
        Assert.AreSame(idle[2], body.sprite);

        cannon.TakeDamage(1000);
        yield return null;
        Assert.AreEqual(BuildingVisual.Destroyed, visual.CurrentState);
        Assert.AreSame(rubble, body.sprite, "Ruine affichée.");
        Assert.IsTrue(visual.IsCollapsing, "Effondrement joué à la destruction.");
        Assert.IsFalse(visual.Turret.enabled, "La tourelle disparaît avec le bâtiment.");
        Assert.AreEqual(1f, body.color.a, "La ruine n'est pas transparente.");

        yield return new WaitForSeconds(0.8f);
        Assert.IsFalse(visual.IsCollapsing);

        BuildingObject.RestoreAll();
        yield return null;
        Assert.AreEqual(BuildingVisual.Good, visual.CurrentState);
        Assert.AreSame(idle[0], body.sprite);
        Assert.IsTrue(visual.Turret.enabled);
    }

    [UnityTest]
    public IEnumerator TurretTurnsTowardsItsTarget()
    {
        DefenseBuilding cannon = Create<DefenseBuilding>(1, Vector2.zero);
        cannon.SetAttackRange(8f);
        cannon.SetAttackCooldown(10f);
        BuildingVisual visual = AddVisual(cannon, out _, out _, out Sprite[] turret);
        Create<TestUnit>(2, new Vector2(0f, 5f));                     // au-dessus
        yield return new WaitForSeconds(0.4f);
        Assert.AreEqual(4, visual.AimDirection, "Tournée vers le haut.");
        Assert.AreSame(turret[4], visual.Turret.sprite);
    }

    [UnityTest]
    public IEnumerator ShotsLeaveFromTheMuzzle()
    {
        DefenseBuilding cannon = Create<DefenseBuilding>(1, Vector2.zero);
        cannon.SetAttackRange(8f);
        cannon.SetAttackCooldown(10f);
        BuildingVisual visual = AddVisual(cannon, out _, out _, out _);
        Combattant fired = null;
        cannon.Fired += (_, target) => fired = target;
        TestUnit unit = Create<TestUnit>(2, new Vector2(-5f, 0f));    // à gauche
        yield return WaitUntil(() => fired != null, 1f);
        Assert.AreSame(unit, fired);
        Assert.AreEqual(8, visual.AimDirection, "Tournée vers la gauche au moment du tir.");
        Projectile shell = Object.FindAnyObjectByType<Projectile>();
        Assert.IsNotNull(shell);
        Assert.Less(shell.transform.position.x, -0.2f, "Le boulet part de la bouche, à gauche du pivot.");
        Object.DestroyImmediate(shell.gameObject);
    }
}
