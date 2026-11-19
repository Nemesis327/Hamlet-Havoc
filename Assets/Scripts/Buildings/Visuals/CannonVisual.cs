using UnityEngine;

/// <summary>Visuel du canon : se tourne vers sa cible, recule et crache de la fumée à chaque tir.</summary>
[RequireComponent(typeof(DefenseBuilding))]
public class CannonVisual : BuildingVisual
{
    [Header("Tir")]
    [SerializeField] private FrameAnimation fire = new FrameAnimation();
    [Tooltip("Bout du canon, relatif au sprite quand il regarde à droite.")]
    [SerializeField] private Vector2 muzzleOffset = new Vector2(0.75f, 0.45f);
    [SerializeField] private FrameAnimation smokePuff = new FrameAnimation();

    private DefenseBuilding defense;

    protected override void Awake()
    {
        base.Awake();
        defense = GetComponent<DefenseBuilding>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (defense != null) defense.Fired += HandleFired;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (defense != null) defense.Fired -= HandleFired;
    }

    private void HandleFired(Combatant target)
    {
        if (animator == null) return;
        bool faceLeft = target != null && target.AimPoint.x < animator.transform.position.x;
        animator.Renderer.flipX = faceLeft;
        animator.PlayOnce(fire);

        Vector3 muzzle = animator.transform.position + new Vector3(faceLeft ? -muzzleOffset.x : muzzleOffset.x, muzzleOffset.y, 0f);
        VisualEffects.Puffs(smokePuff, muzzle, new Vector2(0.2f, 0.1f), 2, new Color(0.9f, 0.9f, 0.9f, 0.85f), 0.9f, 41);
    }
}
