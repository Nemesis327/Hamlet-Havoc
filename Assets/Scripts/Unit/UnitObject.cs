using UnityEngine;

/// <summary>
/// Base de toutes les unités : caractéristiques, recherche de cible, déplacement et cadence d'attaque.
/// Les classes filles définissent seulement la façon d'attaquer (<see cref="Attack"/>).
/// </summary>
public abstract class UnitObject : Combatant
{
    private const float RetargetInterval = 0.5f;

    [Header("Identity")]
    [SerializeField] private string unitName;
    [SerializeField, TextArea(2, 4)] private string description;
    [SerializeField] private Sprite unitSprite;
    [SerializeField] private int price;
    [SerializeField] private TargetType targetType;
    [Tooltip("Place occupée dans l'armée pendant la phase de préparation.")]
    [SerializeField, Min(1)] private int housingSpace = 1;

    [Header("Stats")]
    [SerializeField] private int unitHpMax;
    [SerializeField] private int unitAtkOnEnemy;
    [SerializeField] private int unitAtkOnBuilding;
    [Tooltip("Secondes entre deux attaques (plus petit = plus rapide).")]
    [SerializeField] private float unitAtkSpeed;
    [Tooltip("Cases par seconde.")]
    [SerializeField] private float unitMoveSpeed;
    [Tooltip("Portée en cases, mesurée jusqu'au bord de la cible.")]
    [SerializeField] private float unitRange;

    private float moveSpeedMultiplier = 1f;
    private float atkSpeedMultiplier = 1f;
    private Combatant target;
    private float attackTimer;
    private float retargetTimer;
    private SpriteRenderer visual;
    private bool moving;

    /// <summary>Déclenché à chaque attaque (pour l'animation).</summary>
    public event System.Action<Combatant> AttackStarted;

    /// <summary>Vrai si l'unité s'est déplacée à cette frame.</summary>
    public bool IsMoving => moving;
    /// <summary>Durée laissée à l'animation de mort avant de détruire l'objet.</summary>
    public float DeathDelay { get; set; }

    public override int MaxHealth => unitHpMax;
    protected Combatant CurrentTarget => target;

    // GETTERS
    public string GetName() { return unitName; }
    public string GetDescription() { return description; }
    public Sprite GetSprite() { return unitSprite; }
    public int GetHpMax() { return unitHpMax; }
    public int GetHp() { return CurrentHealth; }
    public int GetAtkOnEnemy() { return unitAtkOnEnemy; }
    public int GetAtkOnBuilding() { return unitAtkOnBuilding; }
    public float GetAtkSpeed() { return unitAtkSpeed * atkSpeedMultiplier; }
    public float GetMoveSpeed() { return unitMoveSpeed * moveSpeedMultiplier; }
    public float GetRange() { return unitRange; }
    public int GetPrice() { return price; }
    public int GetHousingSpace() { return housingSpace; }
    public float GetDpsOnEnemy() { return unitAtkSpeed > 0f ? unitAtkOnEnemy / unitAtkSpeed : 0f; }
    public float GetDpsOnBuilding() { return unitAtkSpeed > 0f ? unitAtkOnBuilding / unitAtkSpeed : 0f; }
    public TargetType GetTargetType() { return targetType; }
    public int GetUnitIdPlayer() { return TeamId; }

    // SETTERS
    public void SetName(string name) { unitName = name; }
    public void SetDescription(string text) { description = text; }
    public void SetSprite(Sprite sprite) { unitSprite = sprite; }
    public void SetHpMax(int hpMax) { unitHpMax = (hpMax > 0) ? hpMax : unitHpMax; }
    public void SetHp(int hp) { SetCurrentHealth(hp); }
    public void SetAtkOnEnemy(int atk) { unitAtkOnEnemy = (atk > 0) ? atk : unitAtkOnEnemy; }
    public void SetAtkOnBuilding(int atk) { unitAtkOnBuilding = (atk > 0) ? atk : unitAtkOnBuilding; }
    public void SetAtkSpeed(float speed) { unitAtkSpeed = (speed > 0) ? speed : unitAtkSpeed; }
    public void SetSpeed(float speed) { unitMoveSpeed = (speed > 0) ? speed : unitMoveSpeed; }
    public void SetRange(float range) { unitRange = (range > 0) ? range : unitRange; }
    public void SetPrice(int value) { price = (value >= 0) ? value : price; }
    public void SetHousingSpace(int value) { if (value > 0) housingSpace = value; }
    public void SetTargetType(TargetType value) { targetType = value; }
    public void SetUnitIdPlayer(int id) { SetTeamId(id); }

    public void AddMoveSpeedMultiplier(float multiplier) { if (multiplier > 0f) moveSpeedMultiplier *= multiplier; }
    public void RemoveMoveSpeedMultiplier(float multiplier) { if (multiplier > 0f) moveSpeedMultiplier /= multiplier; }
    public void AddAtkSpeedMultiplier(float multiplier) { if (multiplier > 0f) atkSpeedMultiplier *= multiplier; }
    public void RemoveAtkSpeedMultiplier(float multiplier) { if (multiplier > 0f) atkSpeedMultiplier /= multiplier; }

    protected override void Awake()
    {
        base.Awake();
        visual = FindVisual();
    }

    private SpriteRenderer FindVisual()
    {
        SpriteRenderer found = null;
        foreach (SpriteRenderer spriteRenderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (spriteRenderer.sprite == null) continue;
            // Les unités passent devant les bâtiments.
            spriteRenderer.sortingOrder = Mathf.Max(spriteRenderer.sortingOrder, 10);
            if (found == null) found = spriteRenderer;
        }
        return found;
    }

    protected virtual void Update() => Behaviour();

    public virtual void Behaviour()
    {
        moving = false;
        if (!IsAlive) return;
        attackTimer -= Time.deltaTime;
        retargetTimer -= Time.deltaTime;

        bool targetLost = target == null || !target.IsAlive;
        if (targetLost || retargetTimer <= 0f)
        {
            // On ne lâche pas une cible qu'on est en train de frapper.
            if (targetLost || !IsInRange(target)) target = FindTarget();
            retargetTimer = RetargetInterval;
        }

        if (target == null) return;

        if (IsInRange(target))
        {
            if (attackTimer <= 0f)
            {
                FaceTowards(target.AimPoint);
                AttackStarted?.Invoke(target);
                Attack(target);
                attackTimer = Mathf.Max(0.05f, GetAtkSpeed());
            }
        }
        else
        {
            MoveTowards(target);
        }
    }

    protected bool IsInRange(Combatant other)
    {
        return other != null && other.DistanceFrom(AimPoint) <= unitRange;
    }

    /// <summary>Choisit la cible selon <see cref="targetType"/>.</summary>
    protected virtual Combatant FindTarget()
    {
        Vector2 from = AimPoint;
        switch (targetType)
        {
            case TargetType.Unit:
                return FindClosestEnemy(TeamId, from, float.PositiveInfinity, c => !c.IsBuilding);
            case TargetType.Building:
                return FindClosestEnemy(TeamId, from, float.PositiveInfinity, c => c.IsBuilding);
            case TargetType.Defense:
                Combatant defense = FindClosestEnemy(TeamId, from, float.PositiveInfinity, c => c is BuildingObject b && b.IsDefensive);
                return defense != null ? defense : FindClosestEnemy(TeamId, from, float.PositiveInfinity, c => c.IsBuilding);
            default:
                return FindClosestEnemy(TeamId, from, float.PositiveInfinity);
        }
    }

    protected void MoveTowards(Combatant other)
    {
        float speed = GetMoveSpeed();
        if (other == null || speed <= 0f) return;

        Vector3 destination = other.VisualBounds.ClosestPoint(AimPoint);
        Vector2 delta = destination - AimPoint;
        if (delta.sqrMagnitude < 0.0001f) return;

        float step = Mathf.Min(speed * Time.deltaTime, Mathf.Max(0f, delta.magnitude - unitRange * 0.9f));
        transform.position += (Vector3)(delta.normalized * step);
        moving = step > 0f;
        FaceTowards(destination);
    }

    // Ancienne API conservée pour les scripts existants.
    protected void MoveToTarget(Transform targetTransform)
    {
        if (targetTransform == null) return;
        Combatant other = targetTransform.GetComponent<Combatant>();
        if (other != null) MoveTowards(other);
    }

    protected void FaceTowards(Vector3 point)
    {
        if (visual == null) return;
        float dx = point.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.01f) visual.flipX = dx < 0f;
    }

    /// <summary>
    /// Mort : l'unité ne se bat plus et n'est plus ciblée, mais reste visible le temps
    /// de son animation de mort (<see cref="DeathDelay"/>).
    /// </summary>
    protected override void Die()
    {
        foreach (Collider2D unitCollider in GetComponentsInChildren<Collider2D>()) unitCollider.enabled = false;
        if (Application.isPlaying && DeathDelay > 0f) Destroy(gameObject, DeathDelay);
        else base.Die();
    }

    /// <summary>Dégâts adaptés au type de cible.</summary>
    protected int GetDamageAgainst(Combatant other)
    {
        return other != null && other.IsBuilding ? unitAtkOnBuilding : unitAtkOnEnemy;
    }

    /// <summary>Réalise une attaque sur une cible à portée.</summary>
    protected abstract void Attack(Combatant other);

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nAttaque unités : " + unitAtkOnEnemy + " (" + GetDpsOnEnemy().ToString("0.#") + "/s)";
        text += "\nAttaque bâtiments : " + unitAtkOnBuilding + " (" + GetDpsOnBuilding().ToString("0.#") + "/s)";
        text += "\nVitesse : " + unitMoveSpeed.ToString("0.#") + "  Portée : " + unitRange.ToString("0.#");
        text += "\nCible : " + TargetLabel(targetType);
        text += "\nPlace : " + housingSpace;
        return text;
    }

    private static string TargetLabel(TargetType type)
    {
        switch (type)
        {
            case TargetType.Unit: return "unités";
            case TargetType.Building: return "bâtiments";
            case TargetType.Defense: return "défenses";
            default: return "tout";
        }
    }
}
