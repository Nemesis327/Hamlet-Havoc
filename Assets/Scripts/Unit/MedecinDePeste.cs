using System.Collections;
using UnityEngine;

public class MedecinDePeste : UnitObject
{
    [Header("Bonus")]
    [SerializeField] private float atkMultiplierTemp = 1.5f;
    [SerializeField] private float atkSpeedMultiplierTemp = 0.5f;
    [SerializeField] private float moveSpeedMultiplierTemp = 1.5f;
    [SerializeField] private float hpMultiplierTemp = 1.5f;
    [SerializeField] private float buffDuration = 30f;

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
        UnitObject[] units = FindObjectsByType<UnitObject>();

        float closestDistance = Mathf.Infinity;
        GameObject closestAlly = null;

        foreach (UnitObject unit in units)
        {
            if (unit == this)
                continue;

            if (unit.IsDead())
                continue;

            if (unit.GetUnitIdPlayer() != GetUnitIdPlayer())
                continue;

            if (unit.IsBuffed())
                continue;

            float distance = Vector2.Distance(
                transform.position,
                unit.transform.position
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestAlly = unit.gameObject;
            }
        }

        if (closestAlly != null)
        {
            target = closestAlly;

            Debug.Log(
                GetName() + " cible l'allié : " +
                target.name
            );
        }
    }

    private void AttackTarget()
    {
        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        UnitObject ally = target.GetComponent<UnitObject>();

        if (ally != null && !ally.IsBuffed())
        {
            GiveBonus(ally);
        }

        attackTimer = GetAtkSpeed();

        // Le médecin cherche une nouvelle cible
        target = null;
    }

    private void GiveBonus(UnitObject ally)
    {
        ally.SetBuffed(true);

        ally.SetAtkMultiplier(atkMultiplierTemp);
        ally.SetAtkSpeedMultiplier(atkSpeedMultiplierTemp);
        ally.SetMoveSpeedMultiplier(moveSpeedMultiplierTemp);
        ally.SetHpMultiplier(hpMultiplierTemp);

        Debug.Log(
            GetName() + " donne tous ses bonus à " + ally.GetName()
        );

        Debug.Log("Stats du paladin : PV = " + ally.GetHp() + ", Vitesse = " + ally.GetMoveSpeed() + ", atk = " + ally.GetAtkOnEnemy());

        StartCoroutine(RemoveBonusAfterDuration(ally));
    }

    private IEnumerator RemoveBonusAfterDuration(UnitObject ally)
    {
        yield return new WaitForSeconds(buffDuration);

        if (ally == null)
            yield break;

        ally.SetAtkMultiplier(1f);
        ally.SetAtkSpeedMultiplier(1f);
        ally.SetMoveSpeedMultiplier(1f);
        ally.SetHpMultiplier(1f);

        ally.SetBuffed(false);

        Debug.Log(
            "Les bonus de " + ally.GetName() + " ont pris fin."
        );
    }
}