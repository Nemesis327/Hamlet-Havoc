using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Piège (ex. bombe) : invisible pendant l'attaque et ignoré par l'IA adverse.
/// Quand une unité ennemie s'approche, il apparaît, clignote pendant <see cref="explosionDelay"/>
/// secondes puis explose (dégâts de zone). Après l'explosion il est inutilisable et caché ;
/// il est remis en place à la fin de la manche.
/// Il reste visible hors de l'attaque, pour que son propriétaire puisse le placer.
/// </summary>
public class TrapBuilding : BuildingObject
{
    [Header("Trap")]
    [SerializeField, Min(0)] private int explosionDamage = 40;
    [Tooltip("Distance à laquelle une unité ennemie déclenche le piège.")]
    [SerializeField, Min(0.1f)] private float triggerRadius = 1f;
    [Tooltip("Rayon des dégâts de l'explosion.")]
    [SerializeField, Min(0.1f)] private float explosionRadius = 1.5f;
    [Tooltip("Délai entre l'apparition du piège (déclenchement) et l'explosion.")]
    [SerializeField, Min(0f)] private float explosionDelay = 0.75f;
    [SerializeField] private Color warningColor = new Color(1f, 0.35f, 0.25f);

    private static readonly List<Combattant> hits = new List<Combattant>();
    private SpriteRenderer[] renderers = new SpriteRenderer[0];
    private Color[] baseColors = new Color[0];
    private float fuseTimer = -1f;

    private float disabledTimer;
    private float activeTimer = -1f;

    /// <summary>Déclenché quand le piège agit (explosion de la bombe, embrasement du brasero) : sert aux effets visuels.</summary>
    public event System.Action<TrapBuilding> Detonated;

    /// <summary>
    /// Durée pendant laquelle le piège reste actif après son déclenchement (0 : effet instantané, comme la bombe).
    /// Pendant ce temps il reste visible et <see cref="UpdateActive"/> est appelé à chaque image.
    /// </summary>
    protected virtual float ActiveDuration => 0f;
    /// <summary>Vrai pendant la durée d'action d'un piège qui agit dans le temps (brasero allumé).</summary>
    public bool IsActive => activeTimer > 0f && !IsSpent;

    public override bool CountsForScore => false;

    /// <summary>
    /// Équipe dont les pièges sont cachés même hors combat (0 = aucune) : le défenseur pendant
    /// la transition qui précède une attaque, pour que l'attaquant ne les aperçoive jamais.
    /// </summary>
    public static int HiddenTeam { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => HiddenTeam = 0;
    public override string CategoryLabel => "Piège";

    public int GetExplosionDamage() => explosionDamage;
    public void SetExplosionDamage(int value) { if (value >= 0) explosionDamage = value; }
    public float GetTriggerRadius() => triggerRadius;
    public float GetExplosionRadius() => explosionRadius;
    public float GetExplosionDelay() => explosionDelay;
    public void SetExplosionDelay(float value) { if (value >= 0f) explosionDelay = value; }

    /// <summary>Vrai une fois qu'une unité ennemie a déclenché le piège.</summary>
    public bool IsTriggered => fuseTimer >= 0f && !IsSpent && !IsActive;
    /// <summary>Vrai après l'explosion, jusqu'à la restauration en fin de manche.</summary>
    public bool IsSpent { get; private set; }
    /// <summary>Vrai si le piège est visible à l'écran.</summary>
    public bool IsVisible => renderers.Length > 0 && renderers[0].enabled;
    public bool IsDisabled => disabledTimer > 0f;

    public void DisableTrap(float duration)
    {
        disabledTimer = Mathf.Max(disabledTimer, duration);
        fuseTimer = -1f;
        activeTimer = -1f;
    }

    protected override void Awake()
    {
        base.Awake();
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) baseColors[i] = renderers[i].color;
    }

    private void Update()
    {
        if (disabledTimer > 0f)
        {
            disabledTimer -= Time.deltaTime;

            if (disabledTimer < 0f)
                disabledTimer = 0f;
        }

        if (CombatState.IsActive && !IsSpent && !IsDisabled && IsAlive)
            Behaviour();

        RefreshVisibility();
    }

    public override void Behaviour()
    {
        if (IsSpent) return;

        Vector2 center = AimPoint;
        if (IsActive)
        {
            activeTimer -= Time.deltaTime;
            UpdateActive(center);
            if (activeTimer <= 0f) Spend();
            return;
        }

        if (fuseTimer < 0f)
        {
            if (FindClosestEnemy(TeamId, center, triggerRadius, c => !c.IsBuilding) != null)
                fuseTimer = explosionDelay;
            return;
        }

        fuseTimer -= Time.deltaTime;
        if (fuseTimer > 0f) return;

        Detonate(center);
        Detonated?.Invoke(this);
        if (ActiveDuration > 0f)
        {
            fuseTimer = -1f;
            activeTimer = ActiveDuration;
            RefreshVisibility();
            return;
        }
        Spend();
    }

    /// <summary>Effet du piège à la fin de la mèche. Par défaut : explosion, dégâts de zone.</summary>
    protected virtual void Detonate(Vector2 center)
    {
        FindEnemiesInRadius(TeamId, center, explosionRadius, hits, c => !c.IsBuilding);
        foreach (Combattant hit in hits)
            hit.TakeDamage(explosionDamage);

        ImpactEffect.Play(center, explosionRadius, new Color(1f, 0.55f, 0.1f, 0.8f));
    }

    /// <summary>Appelé à chaque image pendant <see cref="ActiveDuration"/> (pièges qui agissent dans le temps).</summary>
    protected virtual void UpdateActive(Vector2 center) { }

    /// <summary>Le piège a servi : caché et inutilisable jusqu'à la fin de la manche.</summary>
    private void Spend()
    {
        // Un piège qui explose n'est pas "détruit par l'ennemi" : pas de score.
        IsSpent = true;
        activeTimer = -1f;
        RefreshVisibility();
    }

    public override void Restore()
    {
        IsSpent = false;
        fuseTimer = -1f;
        activeTimer = -1f;
        disabledTimer = 0f;

        base.Restore();
        RefreshVisibility();
    }

    /// <summary>Caché pendant l'attaque tant qu'il n'est pas déclenché ; clignote une fois déclenché.</summary>
    private void RefreshVisibility()
    {
        bool visible =
            !IsSpent &&
            (
                IsDisabled ||
                IsTriggered ||
                IsActive ||
                (!CombatState.IsActive &&
                 (HiddenTeam == 0 || TeamId != HiddenTeam))
            );

        float blink = IsTriggered
            ? Mathf.PingPong(Time.time * 8f, 1f)
            : 0f;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;

            renderers[i].enabled = visible;
            renderers[i].color = Color.Lerp(
                baseColors[i],
                warningColor,
                blink
            );
        }
    }

    // Un piège n'est pas ciblable : ses PV ne servent pas, on montre ses dégâts et sa zone.
    protected override bool ShowsHealth => false;

    protected override void FillBuildingStats(List<InfoLine> stats)
    {
        stats.Add(InfoLine.Stat(InfoIcon.AttackUnits, explosionDamage));
        stats.Add(InfoLine.Stat(InfoIcon.Range, explosionRadius));
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Hidden, "Invisible pendant l'attaque"));
        passives.Add(InfoLine.Passive(InfoIcon.Bomb, "Explose après son apparition", InfoLine.Seconds(explosionDelay)));
        passives.Add(InfoLine.Passive(InfoIcon.NoScore, "Usage unique, ne compte pas pour la victoire"));
    }

    public override string GetStatsDescription()
    {
        string text = "Dégâts : " + explosionDamage;
        text += "\nDéclenchement : " + triggerRadius.ToString("0.#");
        text += "\nZone : " + explosionRadius.ToString("0.#");
        text += "\nExplose " + explosionDelay.ToString("0.##") + " s après être apparue";
        text += "\nUsage unique, invisible pendant l'attaque";
        return text;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(AimPoint, triggerRadius);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(AimPoint, explosionRadius);
    }
}
