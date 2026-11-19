using UnityEngine;

/// <summary>
/// Visuel de la bombe : scintille au repos, mèche qui crépite et clignote une fois amorcée,
/// puis grosse explosion avec cratère au sol.
/// </summary>
[RequireComponent(typeof(TrapBuilding))]
public class TrapVisual : BuildingVisual
{
    [Header("Bombe")]
    [SerializeField] private FrameAnimation armed = new FrameAnimation();
    [SerializeField, Min(0f)] private float armedShake = 0.04f;
    [SerializeField] private FrameAnimation blast = new FrameAnimation();
    [SerializeField] private Sprite scorch;
    [SerializeField, Min(0f)] private float scorchDuration = 5f;
    [SerializeField] private Color[] sparkColors = { new Color(1f, 0.9f, 0.5f), new Color(1f, 0.6f, 0.2f), new Color(0.3f, 0.3f, 0.35f) };

    private TrapBuilding trap;
    private bool isArmed;
    private Vector3 restPosition;

    protected override void Awake()
    {
        base.Awake();
        trap = GetComponent<TrapBuilding>();
        if (animator != null) restPosition = animator.transform.localPosition;
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (trap == null) return;
        trap.Armed += HandleArmed;
        trap.Exploded += HandleExploded;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (trap == null) return;
        trap.Armed -= HandleArmed;
        trap.Exploded -= HandleExploded;
    }

    private void HandleArmed()
    {
        isArmed = true;
        if (animator != null) animator.SetBackground(armed);
    }

    private void HandleExploded(Vector3 center, float radius)
    {
        // La boule de feu couvre toute la zone de dégâts (sprite de 3 cases de large).
        VisualEffects.PlayOnce(blast, center, radius * 2f / 3f * 1.15f, 45, Color.white);
        VisualEffects.Decal(scorch, center + Vector3.down * 0.2f, scorchDuration, 1, radius / 1.2f);
        VisualEffects.Debris(center, new Vector2(0.3f, 0.3f), 18, sparkColors, 4.5f, 46);
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (isArmed && animator != null)
            animator.transform.localPosition = restPosition + (Vector3)(Random.insideUnitCircle * armedShake);
    }
}
