using UnityEngine;

public class Ninja : UnitObject
{
    [SerializeField] private Shuriken shurikenPrefab;
    [SerializeField, Min(0.1f)] private float shurikenSpeed = 10f;

    private float meleeRange = 1f;

    protected override Combattant FindTarget()
    {
        // Le taunt est prioritaire.
        UnitObject taunted = GetTauntedTarget();

        if (taunted != null &&
            !taunted.IsDead() &&
            taunted.TeamId != TeamId &&
            taunted.IsTargetable)
        {
            return taunted;
        }

        // Le Ninja privilégie d'abord les unités ennemies.
        Combattant unit =
            FindClosestEnemy(c => !c.IsBuilding);

        if (unit != null)
            return unit;

        // Puis les bâtiments.
        return FindClosestEnemy(c => c.IsBuilding);
    }

    protected override void Attack(
        Combattant attackTarget)
    {
        if (attackTarget == null ||
            !attackTarget.IsAlive)
        {
            return;
        }

        // Attaque au corps à corps contre une unité.
        if (attackTarget is UnitObject unit &&
            unit.DistanceFrom(AimPoint) <= meleeRange)
        {
            AttackWithDagger(unit);
        }
        else
        {
            // Sinon : shuriken.
            AttackWithShuriken(attackTarget);
        }
    }

    private void AttackWithDagger(
        UnitObject target)
    {
        if (target == null || !target.IsAlive)
            return;

        target.TakeDamage(
            GetAtkOnEnemy()
        );

        Debug.Log(
            GetName() +
            " attaque " +
            target.GetName() +
            " avec sa dague."
        );
    }

    private void AttackWithShuriken(
        Combattant attackTarget)
    {
        if (attackTarget == null ||
            !attackTarget.IsAlive)
        {
            return;
        }

        int damage =
            attackTarget.IsBuilding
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
}
