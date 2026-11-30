using System.Diagnostics;
using UnityEngine;

public class Paladin : UnitObject
{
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
        target = FindClosestEnemyTarget();

        if (target != null)
        {
            Debug.Log(
                GetName() + " a trouvé une cible : " +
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
            unit.TakeDamage(GetAtkOnEnemy());
        }
        else
        {
            BuildingObject building = target.GetComponent<BuildingObject>();

            if (building != null)
            {
                building.TakeDamage(GetAtkOnBuilding());
            }
        }

        attackTimer = GetAtkSpeed();
    }
}