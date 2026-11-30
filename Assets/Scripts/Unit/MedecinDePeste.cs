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