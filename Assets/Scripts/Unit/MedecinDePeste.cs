using UnityEngine;

public class MedecinDePeste : UnitObject
{
    [Header("Bonus")]
    [SerializeField] private float atkMultiplierTemp = 1.5f;
    [SerializeField] private float atkSpeedMultiplierTemp = 0.5f;
    [SerializeField] private float moveSpeedMultiplierTemp = 1.5f;
    [SerializeField] private float hpMultiplierTemp = 1.5f;
    [SerializeField] private float buffDuration = 30f;

    /// <summary>Règle le bonus donné (le délai d'attaque est multiplié : 0,8 = attaque plus souvent).</summary>
    public void SetBuff(float atk, float atkDelay, float moveSpeed, float hp, float duration)
    {
        if (atk <= 0f || atkDelay <= 0f || moveSpeed <= 0f || hp <= 0f || duration <= 0f) return;
        atkMultiplierTemp = atk;
        atkSpeedMultiplierTemp = atkDelay;
        moveSpeedMultiplierTemp = moveSpeed;
        hpMultiplierTemp = hp;
        buffDuration = duration;
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription() + "\nBonus aux alliés (" + buffDuration.ToString("0") + " s) : dégâts x"
               + (atkMultiplierTemp / atkSpeedMultiplierTemp).ToString("0.#") + ", PV x" + hpMultiplierTemp.ToString("0.##");
    }

    /// <summary>Allié le plus proche qui n'a pas encore de bonus.</summary>
    protected override Combattant FindTarget() => FindClosestAlly(ally => !ally.IsBuffed());

    protected override bool IsValidTarget(Combattant candidate) =>
        base.IsValidTarget(candidate) && candidate is UnitObject ally && !ally.IsBuffed();

    protected override void Attack(Combattant attackTarget)
    {
        GiveBonus((UnitObject)attackTarget);

        // Le médecin cherche une nouvelle cible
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
            GetName() + " donne tous ses bonus à " + ally.GetName()
        );
    }
}
