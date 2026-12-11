using System.Collections.Generic;
using System.Collections;
using UnityEngine;

/// <summary>
/// Soutien : soigne les alliés blessés, déclenche un Miracle (soin de zone) quand le groupe souffre,
/// et réanime en priorité un allié tombé (même s'il est en train d'en soigner un autre).
/// </summary>
public class Pretre : UnitObject
{
    [Header("Soin normal")]
    [SerializeField] private int healAmount = 15;

    [Header("Miracle (soin de zone)")]
    [SerializeField] private float miracleCooldown = 30f;
    [SerializeField] private float miracleChannelDuration = 1f;
    [SerializeField] private float miracleRadius = 4f;
    [SerializeField] private int miracleHealAmount = 50;
    [Tooltip("Soins à distribuer (PV manquants cumulés des alliés à portée) pour qu'un Miracle vaille la peine.")]
    [SerializeField, Min(0)] private int miracleMinHealing = 100;

    [Header("Réanimation")]
    [SerializeField][Range(0f, 1f)] private float resurrectionChance = 1f;
    [Tooltip("Durée de la canalisation de la réanimation, en secondes.")]
    [SerializeField, Min(0f)] private float resurrectionChannelDuration = 3f;
    [Tooltip("Délai entre deux réanimations (indépendant du Miracle).")]
    [SerializeField, Min(0f)] private float resurrectionCooldown = 10f;
    [Tooltip("Distance maximale à laquelle le Prêtre va chercher un allié tombé.")]
    [SerializeField, Min(0f)] private float resurrectionSearchRadius = 15f;

    private float miracleTimer;
    private float resurrectionTimer;
    private bool isCasting;

    public override bool IsSupport => true;

    protected override void Update()
    {
        if (IsDead() || !CombatState.IsActive)
            return;

        base.Update();

        if (miracleTimer > 0f)
            miracleTimer -= Time.deltaTime;

        if (resurrectionTimer > 0f)
            resurrectionTimer -= Time.deltaTime;
    }

    public override void Behaviour()
    {
        if (isCasting)
            return;

        // 1. Un allié est à terre : il passe avant tout, y compris un soin en cours.
        if (resurrectionTimer <= 0f)
        {
            UnitObject fallen = FindFallenAlly();
            if (fallen != null)
            {
                ReachAndResurrect(fallen);
                return;
            }
        }

        // 2. Le Miracle est disponible : on le garde tant que le groupe n'en a pas besoin.
        if (miracleTimer <= 0f && IsMiracleUseful())
        {
            StartCoroutine(MiracleCoroutine());
            return;
        }

        // 3. Soin normal ; sans blessé, on reste avec l'armée.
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

    /// <summary>Sans allié blessé, le Prêtre reste avec l'armée au lieu de rester sur place.</summary>
    protected override void OnNoTarget() => FollowClosestAlly(Mathf.Max(1.5f, GetRange() * 0.8f));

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

    // RÉANIMATION

    /// <summary>Allié tombé le plus proche dont le corps est encore là.</summary>
    private UnitObject FindFallenAlly()
    {
        UnitObject closest = null;
        float closestDistance = resurrectionSearchRadius;

        for (int i = 0; i < All.Count; i++)
        {
            if (!(All[i] is UnitObject ally) || ally == this || ally.TeamId != TeamId || !ally.IsDead())
                continue;

            float distance = Vector2.Distance(transform.position, ally.transform.position);
            if (distance <= closestDistance)
            {
                closestDistance = distance;
                closest = ally;
            }
        }

        return closest;
    }

    private bool IsCloseEnoughToResurrect(UnitObject fallen) =>
        fallen.DistanceFrom(AimPoint) <= Mathf.Max(GetRange(), 0.5f) + 0.05f;

    private void ReachAndResurrect(UnitObject fallen)
    {
        // Le corps reste tant que le Prêtre est en route.
        fallen.ExtendCorpse(1f);

        if (IsCloseEnoughToResurrect(fallen))
            StartCoroutine(ResurrectionCoroutine(fallen));
        else
            MoveTowards(fallen);
    }

    private IEnumerator ResurrectionCoroutine(UnitObject fallen)
    {
        isCasting = true;

        Debug.Log(GetName() + " tente de ressusciter " + fallen.GetName() + " !");

        float elapsed = 0f;
        while (elapsed < resurrectionChannelDuration)
        {
            // Le corps doit survivre à la canalisation.
            if (fallen != null)
                fallen.ExtendCorpse(0.5f);

            elapsed += Time.deltaTime;
            yield return null;

            // Mort pendant la canalisation : elle est interrompue.
            if (IsDead())
            {
                isCasting = false;
                yield break;
            }
        }

        resurrectionTimer = resurrectionCooldown;
        isCasting = false;
        ClearTarget();

        if (fallen == null || !fallen.IsDead())
            yield break;

        if (Random.value <= resurrectionChance)
        {
            fallen.Revive(miracleHealAmount);
            Debug.Log(GetName() + " ressuscite " + fallen.GetName() + " !");
        }
        else
        {
            Debug.Log(GetName() + " échoue à ressusciter " + fallen.GetName() + ".");
        }
    }

    // MIRACLE

    private bool IsInMiracleRange(UnitObject ally) =>
        ally != this && ally.TeamId == TeamId
        && Vector2.Distance(transform.position, ally.transform.position) <= miracleRadius;

    /// <summary>Vrai si les alliés blessés à portée ont assez de PV manquants pour justifier le Miracle.</summary>
    private bool IsMiracleUseful()
    {
        int healing = 0;

        for (int i = 0; i < All.Count; i++)
        {
            if (!(All[i] is UnitObject ally) || ally.IsDead() || !IsInMiracleRange(ally) || !IsWounded(ally))
                continue;

            healing += Mathf.Min(ally.GetHpMax() - ally.GetHp(), miracleHealAmount);
        }

        return healing > 0 && healing >= miracleMinHealing;
    }

    private IEnumerator MiracleCoroutine()
    {
        isCasting = true;

        Debug.Log(GetName() + " commence à canaliser son Miracle !");

        yield return new WaitForSeconds(miracleChannelDuration);

        // Mort pendant la canalisation : le Miracle est interrompu.
        if (IsDead())
        {
            isCasting = false;
            yield break;
        }

        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] is UnitObject unit && !unit.IsDead() && IsInMiracleRange(unit))
                unit.Heal(miracleHealAmount);
        }

        Debug.Log(GetName() + " déclenche son Miracle !");

        miracleTimer = miracleCooldown;
        isCasting = false;
        ClearTarget();
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Heal, "Soigne un allié blessé", "+" + healAmount));
        passives.Add(InfoLine.Passive(InfoIcon.Heal, "Miracle : soin de zone", "+" + miracleHealAmount));
        passives.Add(InfoLine.Passive(InfoIcon.Resurrect, "Réanime un allié tombé", InfoLine.Seconds(resurrectionCooldown)));
        base.FillPassives(passives);
    }
}
