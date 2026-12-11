using System.Collections.Generic;
using UnityEngine;

public class Ninja : UnitObject
{
    [Header("Projectile")]
    [SerializeField] private Shuriken shurikenPrefab;
    [SerializeField, Min(0.1f)] private float shurikenSpeed = 10f;

    [Header("Camouflage")]
    [SerializeField, Min(0f)] private float camouflageDelay = 2f;

    [Header("Désamorçage")]
    [SerializeField, Min(0.1f)] private float trapDetectionRadius = 2f;
    [SerializeField, Min(0.1f)] private float trapDisableDuration = 15f;

    private readonly HashSet<TrapBuilding> detectedTraps = new HashSet<TrapBuilding>();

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

        DetectTraps();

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

        // Contourne les remparts, tire par-dessus s'il est à portée, en perce un si la cible est encerclée.
        return FindBuildingTarget(false);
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

    private void DetectTraps()
    {
        foreach (Combattant combattant in Combattant.All)
        {
            if (!(combattant is TrapBuilding trap))
                continue;

            if (!trap.IsAlive)
                continue;

            if (trap.TeamId == TeamId)
                continue;

            float distance = trap.DistanceFrom(AimPoint);

            if (distance > trapDetectionRadius)
            {
                // Le Ninja est sorti de la zone :
                // le prochain passage pourra à nouveau détecter le piège.
                detectedTraps.Remove(trap);
                continue;
            }

            if (detectedTraps.Contains(trap))
                continue;

            detectedTraps.Add(trap);
            trap.DisableTrap(trapDisableDuration);
        }
    }

    public override void TakeDamage(int damage)
    {
        ExitCamouflage();

        timeSinceLastAttack = 0f;

        base.TakeDamage(damage);
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Hidden, "Invisible sans attaquer", InfoLine.Seconds(camouflageDelay)));
        passives.Add(InfoLine.Passive(InfoIcon.Bomb, "Désamorce les pièges proches", InfoLine.Seconds(trapDisableDuration)));
        base.FillPassives(passives);
    }

    protected override string TargetPassive() => "Vise les troupes en priorité";
}
