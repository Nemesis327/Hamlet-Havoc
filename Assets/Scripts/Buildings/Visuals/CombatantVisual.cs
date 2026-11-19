using UnityEngine;

/// <summary>
/// Base des visuels d'un combattant : écoute ses événements (dégâts, mort) et anime
/// son sprite. Purement visuel : ne change rien au gameplay.
/// Gère le flash et le tremblement quand il est touché, et une teinte d'état (poison, feu...).
/// </summary>
public abstract class CombatantVisual : MonoBehaviour
{
    [Header("Rendu")]
    [SerializeField] protected SpriteAnimator animator;

    [Header("Coup reçu")]
    [SerializeField] private Color hitFlashColor = new Color(1f, 0.6f, 0.6f);
    [SerializeField, Min(0f)] private float hitFlashDuration = 0.12f;
    [SerializeField, Min(0f)] private float hitShake = 0.06f;

    protected Combatant owner;
    private Vector3 basePosition;
    private float flashTimer;
    private Color statusTint = Color.white;

    public SpriteAnimator Animator => animator;

    protected virtual void Awake()
    {
        owner = GetComponent<Combatant>();
        if (animator == null) animator = GetComponentInChildren<SpriteAnimator>();
        if (animator != null) basePosition = animator.transform.localPosition;
    }

    protected virtual void OnEnable()
    {
        if (owner == null) return;
        owner.Damaged += HandleDamaged;
        owner.Died += HandleDied;
    }

    protected virtual void OnDisable()
    {
        if (owner == null) return;
        owner.Damaged -= HandleDamaged;
        owner.Died -= HandleDied;
    }

    /// <summary>Teinte persistante (ex. vert pour le poison). Blanc = aucune.</summary>
    public void SetStatusTint(Color tint)
    {
        statusTint = tint;
        ApplyColor();
    }

    private void HandleDamaged(Combatant combatant, int damage)
    {
        flashTimer = hitFlashDuration;
        OnDamaged(damage);
    }

    private void HandleDied(Combatant combatant) => OnDied();

    protected virtual void OnDamaged(int damage) { }
    protected virtual void OnDied() { }

    protected virtual void LateUpdate()
    {
        if (animator == null) return;
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            float strength = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, hitFlashDuration));
            animator.transform.localPosition = basePosition + (Vector3)(Random.insideUnitCircle * hitShake * strength);
        }
        else
        {
            animator.transform.localPosition = basePosition;
        }
        ApplyColor();
    }

    private void ApplyColor()
    {
        if (animator == null) return;
        Color color = flashTimer > 0f ? hitFlashColor * statusTint : statusTint;
        color.a = animator.Renderer.color.a;
        animator.Renderer.color = color;
    }
}
