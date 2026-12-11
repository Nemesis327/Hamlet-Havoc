using UnityEngine;

/// <summary>
/// Choisit l'animation d'une unité d'après ce qu'elle fait : mort, réanimation, attaque, marche ou repos.
/// Le contrôleur d'animation n'a que des états (sans transitions) portant ces noms.
/// Purement visuel : ne change rien au combat.
/// </summary>
[RequireComponent(typeof(UnitObject))]
public class UnitAnimator : MonoBehaviour
{
    public const string Idle = "Idle";
    public const string Walk = "Marche";
    public const string Attack = "Attaque";
    public const string Death = "Mort";
    public const string Revive = "Reanimation";

    [SerializeField] private Animator animator;
    [Tooltip("Sprite retourné quand l'unité regarde vers la gauche (les images regardent à droite).")]
    [SerializeField] private SpriteRenderer body;
    [Tooltip("Durée du clip d'attaque, en secondes.")]
    [SerializeField, Min(0.01f)] private float attackDuration = 0.6f;
    [Tooltip("Durée du clip de réanimation, en secondes.")]
    [SerializeField, Min(0.01f)] private float reviveDuration = 0.95f;

    /// <summary>La marche reste affichée ce temps après le dernier déplacement (évite le clignotement).</summary>
    private const float WalkGrace = 0.1f;

    private UnitObject unit;
    private Vector3 lastPosition;
    private float walkTimer;
    private float attackTimer;
    private float reviveTimer;

    /// <summary>Animation en cours.</summary>
    public string Current { get; private set; }

    private void Awake() => unit = GetComponent<UnitObject>();

    private void OnEnable()
    {
        unit.Attacked += HandleAttacked;
        unit.Revived += HandleRevived;
        lastPosition = transform.position;
        Current = null;
    }

    private void OnDisable()
    {
        unit.Attacked -= HandleAttacked;
        unit.Revived -= HandleRevived;
    }

    private void HandleAttacked()
    {
        // Pendant la réanimation, elle reste affichée en entier.
        if (reviveTimer > 0f) return;

        // Une unité qui frappe plus vite que le clip le joue en accéléré.
        float delay = unit.GetAtkSpeed();
        float speed = delay > 0f ? Mathf.Max(1f, attackDuration / delay) : 1f;
        attackTimer = attackDuration / speed;
        Play(Attack, speed);
    }

    private void HandleRevived()
    {
        attackTimer = 0f;
        walkTimer = 0f;
        reviveTimer = reviveDuration;
        Play(Revive, 1f);
    }

    private void LateUpdate()
    {
        Vector3 movement = transform.position - lastPosition;
        lastPosition = transform.position;

        walkTimer = movement.sqrMagnitude > 0.0000001f ? WalkGrace : walkTimer - Time.deltaTime;
        attackTimer -= Time.deltaTime;
        reviveTimer -= Time.deltaTime;

        if (unit.IsDead())
        {
            attackTimer = 0f;
            reviveTimer = 0f;
            Show(Death);
            return;
        }

        Face(movement.x);

        if (reviveTimer > 0f) Show(Revive);
        else if (attackTimer > 0f) Show(Attack);
        else Show(walkTimer > 0f ? Walk : Idle);
    }

    /// <summary>Regarde sa cible ; sans cible, le sens de la marche.</summary>
    private void Face(float movementX)
    {
        if (body == null) return;

        Combattant target = unit.Target;
        float direction = target != null ? target.AimPoint.x - unit.AimPoint.x : movementX;

        if (Mathf.Abs(direction) > 0.001f)
            body.flipX = direction < 0f;
    }

    /// <summary>Change d'animation sans relancer celle qui est déjà jouée.</summary>
    private void Show(string state)
    {
        if (Current != state) Play(state, 1f);
    }

    private void Play(string state, float speed)
    {
        Current = state;
        if (animator == null || animator.runtimeAnimatorController == null || !animator.isActiveAndEnabled) return;
        animator.speed = speed;
        animator.Play(state, 0, 0f);
    }
}
