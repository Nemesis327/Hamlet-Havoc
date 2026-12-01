using UnityEngine;
using static UnityEngine.GraphicsBuffer;

public class Ninja : UnitObject
{
    [SerializeField] private Shuriken shurikenPrefab;
    private float meleeRange = 1f;
    private GameObject target;
    private float attackTimer;

    private void Update()
    {
        if (IsDead())
            return;

        Behaviour();
    }

    public override void Behaviour()
    {
        if (target == null)
        {
            FindTarget();
            return;
        }

        UnitObject tauntedTarget = GetTauntedTarget();

        if (tauntedTarget != null &&
            !tauntedTarget.IsDead() &&
            tauntedTarget.TeamId != TeamId &&
            target != tauntedTarget.gameObject)
        {
            target = tauntedTarget.gameObject;
        }

        UnitObject targetUnit = target.GetComponent<UnitObject>();

        if (targetUnit != null && targetUnit.IsDead())
        {
            target = null;
            return;
        }

        float distance = Vector2.Distance(
            transform.position,
            target.transform.position
        );

        if (distance <= GetRange())
        {
            AttackTarget();
        }
        else
        {
            MoveToTarget(target.transform);
        }
    }

    private void FindTarget()
    {
        // Cherche d'abord une unité ennemie
        UnitObject[] units = FindObjectsByType<UnitObject>();

        float closestDistance = Mathf.Infinity;
        GameObject closestUnit = null;

        foreach (UnitObject unit in units)
        {
            if (unit == this)
                continue;

            if (unit.IsDead())
                continue;

            if (unit.GetUnitIdPlayer() == GetUnitIdPlayer())
                continue;

            float distance = Vector2.Distance(
                transform.position,
                unit.transform.position
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestUnit = unit.gameObject;
            }
        }

        // Si une unité ennemie a été trouvée, elle est prioritaire
        if (closestUnit != null)
        {
            target = closestUnit;

            Debug.Log(
                GetName() + " cible l'unité ennemie : " +
                target.name
            );

            return;
        }

        // Sinon, cherche un bâtiment ennemi
        BuildingObject[] buildings =
            FindObjectsByType<BuildingObject>();

        closestDistance = Mathf.Infinity;
        GameObject closestBuilding = null;

        foreach (BuildingObject building in buildings)
        {
            float distance = Vector2.Distance(
                transform.position,
                building.transform.position
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestBuilding = building.gameObject;
            }
        }

        if (closestBuilding != null)
        {
            target = closestBuilding;

            Debug.Log(
                GetName() + " cible le bâtiment : " +
                target.name
            );
        }
    }

    private void AttackTarget()
    {
        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        UnitObject unit = target.GetComponent<UnitObject>();

        if (unit != null)
        {
            float distance = Vector2.Distance(
                transform.position,
                target.transform.position
            );

            if (distance <= meleeRange)
            {
                AttackWithDagger(unit);
            }
            else
            {
                AttackWithShuriken(target.gameObject);
            }
        }
        else
        {
            BuildingObject building =
                target.GetComponent<BuildingObject>();

            if (building != null)
            {
                AttackWithShuriken(target.gameObject);
            }
        }

        attackTimer = GetAtkSpeed();
    }

    private void AttackWithDagger(UnitObject target)
    {
        target.TakeDamage(GetAtkOnEnemy());

        Debug.Log(
            GetName() + " attaque " +
            target.GetName() +
            " avec sa dague pour " +
            GetAtkOnEnemy() +
            " dégâts."
        );
    }

    private void AttackWithShuriken(GameObject target)
    {
        int damage;

        if (target.GetComponent<UnitObject>() != null)
        {
            damage = GetAtkOnEnemy() / 2;
        }
        else
        {
            damage = GetAtkOnBuilding();
        }

        Shuriken shuriken = Instantiate(
            shurikenPrefab,
            transform.position,
            Quaternion.identity
        );

        shuriken.Setup(
            target.transform,
            damage
        );

        Debug.Log(
            GetName() + " lance un shuriken sur " +
            target.name +
            " pour " +
            damage +
            " dégâts."
        );
    }
}