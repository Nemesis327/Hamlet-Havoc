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
    [SerializeField][Range(0f, 1f)] private float resurrectionChance = 0.5f;

    private float miracleTimer;
    private bool isCastingMiracle;

    protected override void Update()
    {
        if (IsDead() || !CombatState.IsActive)
            return;

        base.Update();

        if (miracleTimer > 0f)
        {
            miracleTimer -= Time.deltaTime;
        }
    }

    public override void Behaviour()
    {
        if (isCastingMiracle)
            return;

        // Le Miracle est disponible : on le garde tant que personne n'en a besoin
        if (miracleTimer <= 0f && IsMiracleUseful())
        {
            CastMiracle();

            return;
        }

        base.Behaviour();
    }

    public int GetHealAmount() => healAmount;

    public void SetHealAmounts(int heal, int miracleHeal)
    {
        if (heal > 0) healAmount = heal;
        if (miracleHeal > 0) miracleHealAmount = miracleHeal;
    }

    /// <summary>Allié blessé le plus proche.</summary>
    protected override Combattant FindTarget() => FindClosestAlly(IsWounded);

    protected override bool IsValidTarget(Combattant candidate) =>
        candidate is UnitObject ally && ally != null && ally != this
        && ally.TeamId == TeamId && !ally.IsDead() && IsWounded(ally);

    private static bool IsWounded(UnitObject ally) => ally.GetHp() < ally.GetHpMax();

    protected override void Attack(Combattant attackTarget)
    {
        UnitObject ally = (UnitObject)attackTarget;

        ally.Heal(healAmount);

        Debug.Log(
            GetName() + " soigne " +
            ally.GetName() +
            " de " + healAmount + " PV."
        );
    }

    /// <summary>Vrai si un allié à portée du Miracle est blessé ou mort.</summary>
    private bool IsMiracleUseful()
    {
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] is UnitObject ally && IsInMiracleRange(ally) && (ally.IsDead() || IsWounded(ally)))
                return true;
        }

        return false;
    }

    private bool IsInMiracleRange(UnitObject ally) =>
        ally != this && ally.TeamId == TeamId
        && Vector2.Distance(transform.position, ally.transform.position) <= miracleRadius;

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

        // Mort pendant la canalisation : le Miracle est interrompu.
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
        // Les alliés morts restent dans le registre tant que leur corps est là.
        for (int i = 0; i < All.Count; i++)
        {
            if (!(All[i] is UnitObject unit) || !IsInMiracleRange(unit))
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
