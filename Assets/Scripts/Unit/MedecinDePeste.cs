using System.Collections.Generic;
using UnityEngine;

public class MedecinDePeste : UnitObject
{
    [Header("Buff")]
    [SerializeField] private float atkMultiplierTemp = 1.5f;
    [SerializeField] private float atkSpeedMultiplierTemp = 0.8f;
    [SerializeField] private float moveSpeedMultiplierTemp = 1.2f;
    [SerializeField] private float hpMultiplierTemp = 1.5f;
    [SerializeField] private float buffDuration = 30f;

    /// <summary>
    /// Modifie le bonus donné par le médecin.
    /// atkDelay : 0.8 = attaque 20% plus rapidement.
    /// </summary>
    public void SetBuff(float atk, float atkDelay, float moveSpeed, float hp, float duration)
    {
        if (atk <= 0f || atkDelay <= 0f || moveSpeed <= 0f || hp <= 0f || duration <= 0f) return;
        atkMultiplierTemp = atk;
        atkSpeedMultiplierTemp = atkDelay;
        moveSpeedMultiplierTemp = moveSpeed;
        hpMultiplierTemp = hp;
        buffDuration = duration;
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Buff, "Renforce un allié", InfoLine.Seconds(buffDuration)));
        passives.Add(InfoLine.Passive(InfoIcon.AttackUnits, "Dégâts de l'allié renforcé",
            InfoLine.Percent(atkMultiplierTemp / atkSpeedMultiplierTemp - 1f, true)));
        passives.Add(InfoLine.Passive(InfoIcon.Health, "PV de l'allié renforcé", InfoLine.Percent(hpMultiplierTemp - 1f, true)));
        base.FillPassives(passives);
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription()
               + "\nBonus aux alliés ("
               + buffDuration.ToString("0")
               + " s) : dégâts x"
               + (atkMultiplierTemp / atkSpeedMultiplierTemp).ToString("0.#")
               + ", PV x"
               + hpMultiplierTemp.ToString("0.##");
    }

    /// <summary>
    /// Le médecin cherche l'allié le plus proche qui n'a pas encore de buff.
    /// </summary>
    protected override Combattant FindTarget()
    {
        return FindClosestAlly(
            ally => !ally.IsBuffed() && !ally.IsSupport
        );
    }

    public override bool IsSupport => true;

    /// <summary>Quand tous les alliés sont renforcés, le Médecin reste avec l'armée.</summary>
    protected override void OnNoTarget() => FollowClosestAlly(Mathf.Max(1.5f, GetRange() * 0.8f));

    /// <summary>
    /// Une cible valide pour le médecin doit être un allié non buffé.
    /// </summary>
    protected override bool IsValidTarget(Combattant candidate)
    {
        return candidate is UnitObject ally &&
               ally != this &&
               ally.IsAlive &&
               !ally.IsBuffed() &&
               !ally.IsSupport &&
               ally.TeamId == TeamId;
    }

    protected override void Attack(Combattant attackTarget)
    {
        if (!(attackTarget is UnitObject ally))
            return;

        if (ally.IsDead() || ally.IsBuffed() || ally.IsSupport)
        {
            ClearTarget();
            return;
        }

        GiveBonus(ally);

        // Le médecin cherchera un nouvel allié.
        ClearTarget();
    }

    private void GiveBonus(UnitObject ally)
    {
        ally.ApplyBuff(
            atkMultiplierTemp,
            atkSpeedMultiplierTemp,
            moveSpeedMultiplierTemp,
            hpMultiplierTemp,
            buffDuration
        );

        Debug.Log(
            GetName() +
            " donne tous ses bonus à " +
            ally.GetName()
        );
    }
}
