using UnityEngine;

public class Ninja : UnitObject
{
    [SerializeField] private Shuriken shurikenPrefab;
    [SerializeField, Min(0.1f)] private float shurikenSpeed = 10f;
    private float meleeRange = 1f;

    /// <summary>Les unités ennemies sont prioritaires sur les bâtiments.</summary>
    protected override Combattant FindTarget()
    {
        Combattant unit = FindClosestEnemy(c => !c.IsBuilding);
        return unit != null ? unit : FindClosestEnemy(c => c.IsBuilding);
    }

    protected override void Attack(Combattant attackTarget)
    {
        if (attackTarget is UnitObject unit &&
            unit.DistanceFrom(AimPoint) <= meleeRange)
        {
            AttackWithDagger(unit);
        }
        else
        {
            AttackWithShuriken(attackTarget);
        }
    }

    private void AttackWithDagger(UnitObject unit)
    {
        unit.TakeDamage(GetAtkOnEnemy());

        Debug.Log(
            GetName() + " attaque " +
            unit.GetName() +
            " avec sa dague pour " +
            GetAtkOnEnemy() +
            " dégâts."
        );
    }

    private void AttackWithShuriken(Combattant attackTarget)
    {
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
            GetName() + " lance un shuriken sur " +
            attackTarget.name +
            " pour " +
            damage +
            " dégâts."
        );
    }
}
