using System.Collections;
using UnityEngine;

public class Clown : UnitObject
{
    [Header("Attaque de base")]
    [SerializeField] private Bombe bombePrefab;
    [SerializeField] private float explosionRadius = 2f;

    [Header("Provocation")]
    [SerializeField] private float tauntRadius = 4f;
    [SerializeField] private float tauntDuration = 5f;
    [SerializeField] private float tauntCooldown = 10f;

    private float tauntTimer;

    private GameObject target;
    private float attackTimer;

    private void Update()
    {
        if (IsDead())
            return;

        Behaviour();

        tauntTimer -= Time.deltaTime;

        if (tauntTimer <= 0f)
        {
            TauntEnemies();
            tauntTimer = tauntCooldown;
        }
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

    private void TauntEnemies()
    {
        foreach (Combattant combattant in Combattant.All)
        {
            if (combattant == null)
                continue;

            if (combattant == this)
                continue;

            if (!combattant.IsAlive)
                continue;

            if (combattant.TeamId == TeamId)
                continue;

            UnitObject enemy = combattant as UnitObject;

            if (enemy == null)
                continue;

            float distance = Vector2.Distance(
                transform.position,
                enemy.transform.position
            );

            if (distance <= tauntRadius)
            {
                enemy.SetTauntedTarget(this);
            }
        }

        Debug.Log(
            GetName() + " provoque les ennemis proches !"
        );

        StartCoroutine(RemoveTauntAfterDuration());
    }

    private IEnumerator RemoveTauntAfterDuration()
    {
        yield return new WaitForSeconds(tauntDuration);

        foreach (Combattant combattant in Combattant.All)
        {
            if (combattant == null)
                continue;

            UnitObject enemy = combattant as UnitObject;

            if (enemy == null)
                continue;

            if (enemy.GetTauntedTarget() == this)
            {
                enemy.ClearTauntedTarget();
            }
        }
    }
}