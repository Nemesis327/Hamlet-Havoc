using System.Collections;
using UnityEngine;

public class Pretre : UnitObject
{
    [Header("Soin normal")]
    [SerializeField] private int healAmount = 15;

    [Header("Miracle")]
    [SerializeField] private float miracleCooldown = 30f;
    [SerializeField] private float miracleChannelDuration = 3f;
    [SerializeField] private float miracleRadius = 4f;
    [SerializeField] private int miracleHealAmount = 50;
    [SerializeField, Range(0f, 1f)] private float resurrectionChance = 0.5f;

    private float miracleTimer;
    private bool isCastingMiracle;

    protected override void Update()
    {
        if (IsDead())
            return;

        base.Update();

        if (miracleTimer > 0f)
            miracleTimer -= Time.deltaTime;

        if (!isCastingMiracle && miracleTimer <= 0f)
            CastMiracle();
    }

    protected override Combattant FindTarget()
    {
        return FindClosestAlly(ally =>
            ally != this &&
            ally.IsAlive &&
            ally.CurrentHealth < ally.MaxHealth);
    }

    protected override bool IsValidTarget(Combattant candidate)
    {
        return candidate is UnitObject ally &&
               ally != this &&
               ally.IsAlive &&
               ally.TeamId == TeamId &&
               ally.CurrentHealth < ally.MaxHealth;
    }

    protected override void Attack(Combattant attackTarget)
    {
        if (!(attackTarget is UnitObject ally))
            return;

        if (!IsValidTarget(ally))
        {
            ClearTarget();
            return;
        }

        ally.Heal(healAmount);

        Debug.Log(
            GetName() + " soigne " +
            ally.GetName() + " de " +
            healAmount + " PV."
        );

        ClearTarget();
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
        yield return new WaitForSeconds(miracleChannelDuration);

        if (IsDead())
        {
            isCastingMiracle = false;
            yield break;
        }

        ApplyMiracle();

        miracleTimer = miracleCooldown;
        isCastingMiracle = false;
        ClearTarget();
    }

    private void ApplyMiracle()
    {
        foreach (Combattant combattant in Combattant.All)
        {
            if (combattant == null || combattant == this)
                continue;

            UnitObject unit = combattant as UnitObject;

            if (unit == null)
                continue;

            if (unit.TeamId != TeamId)
                continue;

            if (unit.DistanceFrom(AimPoint) > miracleRadius)
                continue;

            // Une unité morte peut être ressuscitée.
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

            // Une unité vivante est soignée.
            unit.Heal(miracleHealAmount);
        }

        Debug.Log(
            GetName() + " déclenche son Miracle !"
        );
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription()
               + "\nSoin : +" + healAmount + " PV"
               + "\nMiracle : +" + miracleHealAmount + " PV"
               + ", rayon " + miracleRadius.ToString("0.#")
               + ", recharge " + miracleCooldown.ToString("0.#") + " s"
               + ", résurrection " + (resurrectionChance * 100f).ToString("0") + "%";
    }
}