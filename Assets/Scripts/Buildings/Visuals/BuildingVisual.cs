using System;
using UnityEngine;

/// <summary>
/// Visuel d'un bâtiment : animation qui change selon les dégâts (plus il est abîmé,
/// plus il se dégrade), fuite de liquide optionnelle, puis destruction (éclats, poussière, ruines).
/// </summary>
public class BuildingVisual : CombatantVisual
{
    [Serializable]
    public class DamageStage
    {
        [Tooltip("Stade affiché quand les PV restants sont à ce ratio ou moins (1 = intact).")]
        [Range(0f, 1f)] public float healthThreshold = 1f;
        public FrameAnimation animation = new FrameAnimation();
    }

    [Header("Dégradation")]
    [Tooltip("Du plus intact au plus abîmé.")]
    [SerializeField] private DamageStage[] stages = new DamageStage[0];

    [Header("Fuite (ex. élixir)")]
    [SerializeField] private bool leaks;
    [SerializeField, Range(0f, 1f)] private float leakBelowHealth = 0.75f;
    [SerializeField] private Color leakColor = new Color(0.85f, 0.35f, 0.95f);
    [Tooltip("Point de départ des gouttes, relatif au bâtiment.")]
    [SerializeField] private Vector2 leakOrigin = new Vector2(1.5f, 1.2f);
    [SerializeField, Min(0f)] private float maxDropsPerSecond = 10f;

    [Header("Destruction")]
    [SerializeField] private Color[] debrisColors = new Color[0];
    [SerializeField, Min(0)] private int debrisCount = 20;
    [SerializeField, Min(0f)] private float debrisForce = 3f;
    [SerializeField] private FrameAnimation dustPuff = new FrameAnimation();
    [SerializeField] private Color dustColor = new Color(0.8f, 0.74f, 0.65f, 0.9f);
    [SerializeField, Min(0)] private int dustCount = 6;
    [SerializeField] private FrameAnimation explosion = new FrameAnimation();
    [SerializeField, Min(0f)] private float explosionScale;
    [SerializeField] private Sprite remains;
    [SerializeField, Min(0f)] private float remainsDuration = 4f;

    private int currentStage = -1;
    private float leakTimer;

    protected override void Awake()
    {
        base.Awake();
        RefreshStage(false);
    }

    /// <summary>Indice du stade à afficher pour un ratio de PV donné.</summary>
    public static int SelectStage(float healthRatio, float[] thresholds)
    {
        int stage = 0;
        for (int i = 0; i < thresholds.Length; i++)
            if (healthRatio <= thresholds[i] + 0.0001f) stage = i;
        return stage;
    }

    private void RefreshStage(bool withEffects)
    {
        if (stages.Length == 0 || animator == null || owner == null) return;
        float[] thresholds = new float[stages.Length];
        for (int i = 0; i < stages.Length; i++) thresholds[i] = stages[i].healthThreshold;
        int stage = SelectStage(owner.HealthRatio, thresholds);
        if (stage == currentStage) return;

        bool worse = stage > currentStage && currentStage >= 0;
        currentStage = stage;
        animator.SetBackground(stages[stage].animation);
        if (withEffects && worse)
        {
            // Un morceau qui se détache à chaque palier franchi.
            Bounds bounds = owner.VisualBounds;
            VisualEffects.Debris(bounds.center, bounds.size * 0.8f, Mathf.Max(3, debrisCount / 4), debrisColors, debrisForce * 0.6f, 20);
            VisualEffects.Puffs(dustPuff, bounds.center, bounds.size * 0.6f, 2, dustColor, 1f, 21);
        }
    }

    protected override void OnDamaged(int damage) => RefreshStage(true);

    protected virtual void Update()
    {
        if (!leaks || owner == null || !owner.IsAlive) return;
        float ratio = owner.HealthRatio;
        if (ratio > leakBelowHealth) return;

        // Plus le bâtiment est abîmé, plus ça fuit.
        float intensity = 1f - ratio / Mathf.Max(0.01f, leakBelowHealth);
        leakTimer -= Time.deltaTime;
        if (leakTimer > 0f) return;
        leakTimer = 1f / Mathf.Max(0.5f, maxDropsPerSecond * Mathf.Lerp(0.25f, 1f, intensity));

        Vector3 origin = transform.position + (Vector3)leakOrigin + new Vector3(UnityEngine.Random.Range(-0.1f, 0.1f), 0f, 0f);
        Vector2 velocity = new Vector2(UnityEngine.Random.Range(0.1f, 0.6f), UnityEngine.Random.Range(-0.2f, 0.4f));
        Particle.Spawn(origin, velocity, leakColor, UnityEngine.Random.Range(0.07f, 0.12f), 1.2f, 6f, 8, origin.y - transform.position.y - 0.05f);
    }

    protected override void OnDied()
    {
        Bounds bounds = owner.VisualBounds;
        VisualEffects.Debris(bounds.center, bounds.size, debrisCount, debrisColors, debrisForce, 20);
        VisualEffects.Puffs(dustPuff, bounds.center, bounds.size, dustCount, dustColor, 1.4f, 21);
        if (explosion.IsValid)
            VisualEffects.PlayOnce(explosion, bounds.center, explosionScale > 0f ? explosionScale : Mathf.Max(bounds.size.x, bounds.size.y), 22, Color.white);
        if (remains != null && animator != null)
            VisualEffects.Decal(remains, animator.transform.position, remainsDuration, 1);
    }
}
