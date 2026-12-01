using UnityEngine;

public class Archer : UnitObject
{
    [SerializeField] private Arrow arrowPrefab;
    [SerializeField] private float effectChance = 30f;
    [SerializeField] private float poisonChance = 33.3f;
    [SerializeField] private float burnChance = 33.4f;
    [SerializeField] private float paralysisChance = 33.3f;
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
        target = FindClosestEnemyTarget();

        if (target != null)
        {
            Debug.Log(
                GetName() + " a trouvé une cible : " +
                target.name
            );
        }
    }

    private ArrowEffectType GetRandomEffect()
    {
        float random = Random.Range(0f, 100f);

        if (random >= effectChance)
        {
            return ArrowEffectType.None;
        }

        float effectRandom = Random.Range(0f, 100f);
        float total = 0f;

        total += poisonChance;

        if (effectRandom < total)
        {
            return ArrowEffectType.Poison;
        }

        total += burnChance;

        if (effectRandom < total)
        {
            return ArrowEffectType.Burn;
        }

        total += paralysisChance;

        if (effectRandom < total)
        {
            return ArrowEffectType.Paralysis;
        }

        return ArrowEffectType.None;
    }

    private void AttackTarget()
    {
        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        Arrow arrow = Instantiate(
            arrowPrefab,
            transform.position,
            Quaternion.identity
        );

        arrow.Setup(
            GetAtkOnEnemy(),
            GetRandomEffect(),
            target.transform
        );

        attackTimer = GetAtkSpeed();
    }
}