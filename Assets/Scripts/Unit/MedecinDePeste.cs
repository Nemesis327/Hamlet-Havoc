using UnityEngine;

public class MedecinDePeste : UnitObject
{
    [Header("Bonus")]
    [SerializeField] private float atkMultiplierTemp = 1.5f;
    [SerializeField] private float atkSpeedMultiplierTemp = 0.5f;
    [SerializeField] private float moveSpeedMultiplierTemp = 1.5f;
    [SerializeField] private float hpMultiplierTemp = 1.5f;
    [SerializeField] private float buffDuration = 30f;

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
