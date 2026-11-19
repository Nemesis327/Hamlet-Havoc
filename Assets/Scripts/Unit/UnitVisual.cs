using UnityEngine;

/// <summary>
/// Visuel d'une unité : repos, marche, attaque, coup reçu et mort (chute puis disparition).
/// </summary>
[RequireComponent(typeof(UnitObject))]
public class UnitVisual : CombatantVisual
{
    [Header("Animations")]
    [SerializeField] private FrameAnimation idle = new FrameAnimation();
    [SerializeField] private FrameAnimation walk = new FrameAnimation();
    [SerializeField] private FrameAnimation attack = new FrameAnimation();
    [SerializeField] private FrameAnimation hit = new FrameAnimation();
    [SerializeField] private FrameAnimation death = new FrameAnimation();
    [SerializeField, Min(0f)] private float corpseFadeDuration = 0.8f;

    private UnitObject unit;
    private bool dead;
    private bool attacking;

    protected override void Awake()
    {
        base.Awake();
        unit = GetComponent<UnitObject>();
        // Laisse le temps à l'animation de mort de se jouer avant la destruction.
        unit.DeathDelay = death.Duration + corpseFadeDuration;
        if (animator != null) animator.SetBackground(idle);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (unit != null) unit.AttackStarted += HandleAttack;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (unit != null) unit.AttackStarted -= HandleAttack;
    }

    private void HandleAttack(Combatant target)
    {
        if (dead || animator == null) return;
        attacking = true;
        animator.PlayOnce(attack, () => attacking = false);
    }

    protected override void OnDamaged(int damage)
    {
        // Le coup reçu n'interrompt pas une attaque en cours (le flash suffit).
        if (dead || attacking || animator == null || unit.CurrentHealth <= 0) return;
        animator.PlayOnce(hit);
    }

    protected override void OnDied()
    {
        dead = true;
        if (animator == null) return;
        animator.SetBackground(null);
        animator.PlayOnce(death, () =>
        {
            animator.SetBackground(new FrameAnimation { frames = new[] { death.frames[death.frames.Length - 1] } });
            animator.gameObject.AddComponent<FadeOut>().Begin(corpseFadeDuration, corpseFadeDuration);
        });
    }

    private void Update()
    {
        if (dead || animator == null || animator.IsPlayingOneShot) return;
        animator.SetBackground(unit.IsMoving ? walk : idle);
    }
}
