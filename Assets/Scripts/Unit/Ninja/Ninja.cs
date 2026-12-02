using UnityEngine;

public class Ninja : UnitObject
{
    [Header("Projectile")]
    [SerializeField] private Shuriken shurikenPrefab;
    [SerializeField, Min(0.1f)] private float shurikenSpeed = 10f;

    [Header("Camouflage")]
    [SerializeField, Min(0f)] private float camouflageDelay = 2f;

    private const float MeleeRange = 1f;

    private float timeSinceLastAttack;
    private bool isCamouflaged;

    private SpriteRenderer[] spriteRenderers;

    public override bool IsTargetable => !isCamouflaged;

    protected override void Awake()
    {
        base.Awake();

        spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
    }

    protected override void Update()
    {
        if (IsDead())
            return;

        base.Update();

        timeSinceLastAttack += Time.deltaTime;

        if (!isCamouflaged && timeSinceLastAttack >= camouflageDelay)
        {
            EnterCamouflage();
        }
    }

    protected override Combattant FindTarget()
    {
        UnitObject taunted = GetTauntedTarget();

        if (taunted != null &&
            !taunted.IsDead() &&
            taunted.TeamId != TeamId &&
            taunted.IsTargetable)
        {
            return taunted;
        }

        Combattant unit = FindClosestEnemy(c => !c.IsBuilding);

        if (unit != null)
            return unit;

        return FindClosestEnemy(c => c.IsBuilding && !(c is TrapBuilding));
    }

    protected override void Attack(Combattant attackTarget)
    {
        if (attackTarget == null || !attackTarget.IsAlive)
            return;

        ExitCamouflage();

        timeSinceLastAttack = 0f;

        if (attackTarget is UnitObject unit &&
            unit.DistanceFrom(AimPoint) <= MeleeRange)
        {
            AttackWithDagger(unit);
        }
        else
        {
            AttackWithShuriken(attackTarget);
        }
    }

    private void AttackWithDagger(UnitObject target)
    {
        if (target == null || !target.IsAlive)
            return;

        target.TakeDamage(GetAtkOnEnemy());

        Debug.Log(
            GetName() +
            " attaque " +
            target.GetName() +
            " avec son poignard."
        );
    }

    private void AttackWithShuriken(Combattant attackTarget)
    {
        if (attackTarget == null || !attackTarget.IsAlive)
            return;

        int damage = attackTarget.IsBuilding
            ? GetAtkOnBuilding()
            : GetAtkOnEnemy() / 2;

        Projectile.Spawn(
            shurikenPrefab,
            AimPoint,
            attackTarget,
            damage,
            shurikenSpeed,
            0f,
            TeamId
        );

        Debug.Log(
            GetName() +
            " lance un shuriken sur " +
            attackTarget.name +
            "."
        );
    }

    private void EnterCamouflage()
    {
        isCamouflaged = true;

        foreach (SpriteRenderer spriteRenderer in spriteRenderers)
        {
            if (spriteRenderer != null)
                spriteRenderer.enabled = false;
        }

        Debug.Log(GetName() + " devient invisible.");
    }

    private void ExitCamouflage()
    {
        if (!isCamouflaged)
            return;

        isCamouflaged = false;

        foreach (SpriteRenderer spriteRenderer in spriteRenderers)
        {
            if (spriteRenderer != null)
                spriteRenderer.enabled = true;
        }

        Debug.Log(GetName() + " sort du camouflage.");
    }

    /*private void DetectTraps()
    {
        foreach (Combattant combattant in Combattant.All)
        {
            if (!(combattant is TrapBuilding trap))
                continue;

            if (!trap.IsAlive)
                continue;

            if (trap.TeamId == TeamId)
                continue;

            if (trap.DistanceFrom(AimPoint) > trapDetectionRadius)
                continue;

            trap.DisableTrap();
        }
    }*/

    public override void TakeDamage(int damage)
    {
        ExitCamouflage();

        timeSinceLastAttack = 0f;

        base.TakeDamage(damage);
    }
}