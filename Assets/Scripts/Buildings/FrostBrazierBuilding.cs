using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Brasero de givre (piège) : invisible pendant l'attaque. Quand une troupe ennemie s'approche, il apparaît,
/// s'embrase de flammes de glace (petits dégâts) puis reste allumé <see cref="burnDuration"/> secondes :
/// les troupes dans sa zone sont ralenties (déplacement et cadence d'attaque). Usage unique par manche.
/// Valeurs d'équilibrage dans <c>BalanceTool</c>.
/// </summary>
public class FrostBrazierBuilding : TrapBuilding
{
    [Header("Givre")]
    [Tooltip("Rayon de la zone de givre.")]
    [SerializeField, Min(0.1f)] private float frostRadius = 2.5f;
    [Tooltip("Secondes pendant lesquelles le brasero reste allumé.")]
    [SerializeField, Min(0.1f)] private float burnDuration = 6f;
    [Tooltip("Vitesse de déplacement des troupes gelées (1 = normale).")]
    [SerializeField, Range(0.1f, 1f)] private float moveFactor = 0.5f;
    [Tooltip("Délai entre deux attaques des troupes gelées (1 = normal, 1,5 = 50 % plus lent).")]
    [SerializeField, Min(1f)] private float attackDelayFactor = 1.5f;
    [Tooltip("Le ralentissement dure encore ce temps après avoir quitté la zone.")]
    [SerializeField, Min(0f)] private float lingerDuration = 1f;

    private static readonly List<Combattant> frozen = new List<Combattant>();
    private static readonly Color FrostColor = new Color(0.55f, 0.85f, 1f, 0.75f);

    protected override float ActiveDuration => burnDuration;

    public float GetFrostRadius() => frostRadius;
    public float GetBurnDuration() => burnDuration;
    public float GetMoveFactor() => moveFactor;
    public float GetAttackDelayFactor() => attackDelayFactor;
    public void SetFrostRadius(float value) { if (value > 0f) frostRadius = value; }
    public void SetBurnDuration(float value) { if (value > 0f) burnDuration = value; }
    public void SetSlow(float move, float attackDelay)
    {
        if (move > 0f && move <= 1f) moveFactor = move;
        if (attackDelay >= 1f) attackDelayFactor = attackDelay;
    }

    protected override void Detonate(Vector2 center)
    {
        FindEnemiesInRadius(TeamId, center, frostRadius, frozen, c => !c.IsBuilding);
        foreach (Combattant hit in frozen)
        {
            hit.TakeDamage(GetExplosionDamage());
            Freeze(hit);
        }
        ImpactEffect.Play(center, frostRadius, FrostColor);
    }

    protected override void UpdateActive(Vector2 center)
    {
        FindEnemiesInRadius(TeamId, center, frostRadius, frozen, c => !c.IsBuilding);
        foreach (Combattant hit in frozen) Freeze(hit);
    }

    private void Freeze(Combattant hit)
    {
        if (hit is ISlowable slowable) slowable.ApplySlow(moveFactor, attackDelayFactor, lingerDuration);
    }

    protected override void FillBuildingStats(List<InfoLine> stats)
    {
        stats.Add(InfoLine.Stat(InfoIcon.AttackUnits, GetExplosionDamage()));
        stats.Add(InfoLine.Stat(InfoIcon.Range, frostRadius));
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Hidden, "Invisible pendant l'attaque"));
        passives.Add(InfoLine.Passive(InfoIcon.Speed, "Ralentit les troupes dans sa zone", "-" + InfoLine.Percent(1f - moveFactor)));
        passives.Add(InfoLine.Passive(InfoIcon.Timer, "Reste allumé", InfoLine.Seconds(burnDuration)));
        passives.Add(InfoLine.Passive(InfoIcon.NoScore, "Usage unique, ne compte pas pour la victoire"));
    }

    public override string GetStatsDescription()
    {
        string text = "Dégâts : " + GetExplosionDamage();
        text += "\nZone de givre : " + frostRadius.ToString("0.#");
        text += "\nRalentit de " + Mathf.RoundToInt((1f - moveFactor) * 100f) + " % pendant " + burnDuration.ToString("0.#") + " s";
        text += "\nUsage unique, invisible pendant l'attaque";
        return text;
    }
}
