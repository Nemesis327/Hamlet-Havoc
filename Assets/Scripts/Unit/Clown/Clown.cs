using UnityEngine;

public class Clown : UnitObject
{
    [SerializeField] private Bombe bombePrefab;
    [SerializeField] private float explosionRadius = 2f;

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

        Bombe bombe = Instantiate(
            bombePrefab,
            transform.position,
            Quaternion.identity
        );

        bombe.Setup(
            GetAtkOnEnemy(),
            target.transform,
            GetUnitIdPlayer()
        );

        attackTimer = GetAtkSpeed();
    }

    protected override void Die()
    {
        Explode();

        Destroy(gameObject);
    }

    private void Explode()
    {
        UnitObject[] units = FindObjectsByType<UnitObject>();

        foreach (UnitObject unit in units)
        {
            if (unit == this)
                continue;

            if (unit.GetUnitIdPlayer() == GetUnitIdPlayer())
                continue;

            float distance = Vector2.Distance(
                transform.position,
                unit.transform.position
            );

            if (distance <= explosionRadius)
            {
                unit.TakeDamage(GetAtkOnEnemy());
            }
        }

        BuildingObject[] buildings =
            FindObjectsByType<BuildingObject>();

        foreach (BuildingObject building in buildings)
        {
            float distance = Vector2.Distance(
                transform.position,
                building.transform.position
            );

            if (distance <= explosionRadius)
            {
                building.TakeDamage(GetAtkOnBuilding());
            }
        }

        Debug.Log(
            GetName() + " explose et inflige des dégâts autour de lui !"
        );
    }
}