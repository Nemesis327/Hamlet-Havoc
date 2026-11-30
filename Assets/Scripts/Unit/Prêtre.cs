using System.Collections;
using UnityEngine;
using static UnityEngine.UI.CanvasScaler;

public class Pretre : UnitObject
{
    [Header("Soin normal")]
    [SerializeField] private int healAmount = 15;

    [Header("Miracle")]
    [SerializeField] private float miracleCooldown = 30f;
    [SerializeField] private float miracleChannelDuration = 3f;
    [SerializeField] private float miracleRadius = 4f;
    [SerializeField] private int miracleHealAmount = 50;
    [SerializeField][Range(0f, 1f)] private float resurrectionChance = 0.5f;

    private GameObject target;
    private float attackTimer;
    private float miracleTimer;
    private bool isCastingMiracle;

    private void Update()
    {
        if (IsDead())
            return;

        Behaviour();

        if (miracleTimer > 0f)
        {
            miracleTimer -= Time.deltaTime;
        }
    }

    public override void Behaviour()
    {
        if (isCastingMiracle)
            return;

        // Le Miracle est disponible
        if (miracleTimer <= 0f)
        {
            CastMiracle();

            return;
        }

        // Recherche d'une cible si nécessaire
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

        UnitObject ally = target.GetComponent<UnitObject>();

        if (ally == null || !IsValidTarget(ally))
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
            HealTarget(ally);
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
            if (!IsValidTarget(unit))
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
                GetName() + " cible l'allié blessé : " +
                target.name
            );
        }
    }

    private bool IsValidTarget(UnitObject ally)
    {
        if (ally == null)
            return false;

        if (ally == this)
            return false;

        if (ally.IsDead())
            return false;

        if (ally.GetUnitIdPlayer() != GetUnitIdPlayer())
            return false;

        if (ally.GetHp() >= ally.GetHpMax())
            return false;

        return true;
    }

    private void HealTarget(UnitObject ally)
    {
        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        ally.Heal(healAmount);

        Debug.Log(
            GetName() + " soigne " +
            ally.GetName() +
            " de " + healAmount + " PV."
        );

        attackTimer = GetAtkSpeed();

        // La cible peut maintenant être complètement soignée.
        if (ally.GetHp() >= ally.GetHpMax())
        {
            target = null;
        }
    }

    private void CastMiracle()
    {
        isCastingMiracle = true;

        Debug.Log(
            GetName() + " commence à canaliser son Miracle !"
        );

        StartCoroutine(MiracleCoroutine());
    }

    private IEnumerator MiracleCoroutine()
    {
        yield return new WaitForSeconds(
            miracleChannelDuration
        );

        ApplyMiracle();

        miracleTimer = miracleCooldown;
        isCastingMiracle = false;
        target = null;
    }

    private void ApplyMiracle()
    {
        UnitObject[] units = FindObjectsByType<UnitObject>();

        foreach (UnitObject unit in units)
        {
            if (unit == this)
                continue;

            if (unit.GetUnitIdPlayer() != GetUnitIdPlayer())
                continue;

            float distance = Vector2.Distance(
                transform.position,
                unit.transform.position
            );

            if (distance > miracleRadius)
                continue;

            // Unité morte : tentative de résurrection
            if (unit.IsDead())
            {
                if (Random.value <= resurrectionChance)
                {
                    unit.Revive(miracleHealAmount);

                    Debug.Log(
                        GetName() + " ressuscite " +
                        unit.GetName() + " !"
                    );
                }
                else
                {
                    Debug.Log(
                        GetName() + " échoue à ressusciter " +
                        unit.GetName() + "."
                    );
                }

                continue;
            }

            // Unité vivante : soin
            unit.Heal(miracleHealAmount);
        }

        Debug.Log(
            GetName() +
            " déclenche son Miracle !"
        );
    }
}