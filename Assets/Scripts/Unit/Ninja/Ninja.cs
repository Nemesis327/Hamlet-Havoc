using UnityEngine;

public class Ninja : UnitObject
{
    [SerializeField] private Shuriken shurikenPrefab;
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
            Vector2.Distance(transform.position, unit.transform.position) <= meleeRange)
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

        Shuriken shuriken = Instantiate(
            shurikenPrefab,
            transform.position,
            Quaternion.identity
        );

        shuriken.Setup(
            attackTarget.transform,
            damage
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
