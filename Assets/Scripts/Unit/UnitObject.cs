using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Base de toutes les unités : choix de la cible, déplacement, cadence d'attaque et mort.
/// Une unité n'implémente que <see cref="Attack"/> (et au besoin sa priorité de cible).
/// </summary>
public abstract class UnitObject : Combattant
{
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
    [SerializeField] private float unitAtkSpeed;
    [SerializeField] private float unitMoveSpeed;
    [SerializeField] private float unitRange;

    [Header("Mort")]
    [SerializeField] private float corpseDuration = 4f;
    private float moveSpeedMultiplier = 1f;
    private float atkSpeedMultiplier = 1f;
    private float atkMultiplier = 1f;
    private float hpMultiplier = 1f;
    private bool isBuffed = false;
    private bool isDead = false;
    private Coroutine deathCoroutine;
    private Combattant target;
    private float attackTimer;
    private float retargetTimer;

    /// <summary>Délai entre deux réévaluations de la cible tant qu'elle est hors de portée.</summary>
    private const float RetargetInterval = 0.5f;
    /// <summary>Marge sur la portée : une portée de 0 signifie « au contact ».</summary>
    private const float RangeTolerance = 0.05f;

    /// <summary>PV max, bonus compris.</summary>
    public override int MaxHealth => Mathf.RoundToInt(unitHpMax * hpMultiplier);
    /// <summary>Cible actuelle (null si aucune).</summary>
    public Combattant Target => target;

    // AFFICHAGE
    // Le terrain est à l'ordre 0 et les bâtiments à 5 : en dessous, un sprite peut être caché.

    /// <summary>Ordre d'affichage minimal des unités.</summary>
    public const int UnitSortingOrder = 10;
    /// <summary>Ordre d'affichage minimal des projectiles lancés par les unités.</summary>
    public const int ProjectileSortingOrder = 40;

    /// <summary>Monte tous les sprites de <paramref name="root"/> à au moins <paramref name="minimum"/>.</summary>
    public static void RaiseSortingOrder(GameObject root, int minimum)
    {
        foreach (SpriteRenderer spriteRenderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            spriteRenderer.sortingOrder = Mathf.Max(spriteRenderer.sortingOrder, minimum);
    }

    protected override void Awake()
    {
        base.Awake();
        RaiseSortingOrder(gameObject, UnitSortingOrder);
    }


    // GETTERS
    public string GetName()
    {
        return unitName;
    }
    public string GetDescription() {
        return description;
    }
    public Sprite GetSprite()
    {
        return unitSprite;
    }
    public int GetHpMax()
    {
        return MaxHealth;
    }
    public int GetHp()
    {
        return CurrentHealth;
    }
    public int GetAtkOnEnemy()
    {
        return Mathf.RoundToInt(unitAtkOnEnemy * atkMultiplier);
    }
    public int GetAtkOnBuilding()
    {
        return Mathf.RoundToInt(unitAtkOnBuilding * atkMultiplier);
    }
    public float GetAtkSpeed()
    {
        return unitAtkSpeed * atkSpeedMultiplier;
    }
    public float GetMoveSpeed()
    {
        return unitMoveSpeed * moveSpeedMultiplier;
    }
    public float GetRange()
    {
        return unitRange;
    }
    public int GetPrice()
    {
        return price;
    }
    public float GetDpsOnEnemy()
    {
        return GetAtkOnEnemy() / GetAtkSpeed();
    }
    public float GetDpsOnBuilding()
    {
        return GetAtkOnBuilding() / GetAtkSpeed();
    }
    public int GetHousingSpace()
    {
        return housingSpace;
    }
    public TargetType GetTargetType()
    {
        return targetType;
    }
    public bool IsBuffed()
    {
        return isBuffed;
    }
    public bool IsDead()
    {
        return isDead;
    }

    // SETTERS
    public void SetName(string name)
    {
        this.unitName = name;
    }
    public void SetSprite(Sprite sprite)
    {
        this.unitSprite = sprite;
    }
    public void SetHpMax(int hpMax)
    {
        this.unitHpMax = (hpMax > 0) ? hpMax : this.unitHpMax;
    }
    public void SetHp(int hp)
    {
        SetCurrentHealth(hp);
    }
    public void SetAtkOnEnemy(int atk)
    {
        this.unitAtkOnEnemy = (atk > 0)
            ? atk : this.unitAtkOnEnemy;
    }
    public void SetAtkOnBuilding(int atk)
    {
        this.unitAtkOnBuilding = (atk > 0)
            ? atk : this.unitAtkOnBuilding;
    }
    public void SetAtkSpeed(float speed)
    {
        this.unitAtkSpeed = (speed > 0)
            ? speed : this.unitAtkSpeed;
    }
    public void SetSpeed(float speed)
    {
        this.unitMoveSpeed = (speed > 0)
            ? speed : this.unitMoveSpeed;
    }
    public void SetRange(float range)
    {
        this.unitRange = (range > 0)
            ? range : this.unitRange;
    }
    public void SetPrice(int price)
    {
        this.price = (price >= 0)
            ? price : this.price;
    }
    public void SetHousingSpace(int value)
    {
        if (value > 0) housingSpace = value;
    }
    public void SetTargetType(TargetType targetType)
    {
        this.targetType = targetType;
    }
    public void SetAtkMultiplier(float multiplier)
    {
        atkMultiplier = multiplier;
    }
    public void SetHpMultiplier(float multiplier)
    {
        float hpPercentage = (float)CurrentHealth / MaxHealth;

        hpMultiplier = multiplier;

        // Un changement de PV max ne doit jamais tuer une unité vivante.
        int health = Mathf.RoundToInt(MaxHealth * hpPercentage);
        SetCurrentHealth(hpPercentage > 0f ? Mathf.Max(1, health) : 0);
    }
    public void SetBuffed(bool value)
    {
        isBuffed = value;
    }

    // DEPLACEMENT
    // Les distances se mesurent jusqu'au bord de la cible : le pivot d'un bâtiment
    // est son coin bas-gauche, pas son centre.

    /// <summary>Vrai si le bord de la cible est à portée.</summary>
    public bool IsInRange(Combattant other)
    {
        return other != null && other.DistanceFrom(AimPoint) <= GetRange() + RangeTolerance;
    }

    /// <summary>Avance vers le point le plus proche de la cible, sans dépasser la portée.</summary>
    protected void MoveTowards(Combattant destination)
    {
        // --- Calcul de trajet : tant qu'on n'est pas arrivé, on suit le chemin case par case. ---
        IPathfinder pathfinder = PathfinderLocator.Current;
        if (pathfinder != null
            && pathfinder.TryGetNextWaypoint(this, destination.transform, out Vector3 waypoint)
            && (Vector2)waypoint != (Vector2)destination.transform.position)
        {
            waypoint.z = transform.position.z;
            transform.position = Vector3.MoveTowards(
                transform.position,
                waypoint,
                GetMoveSpeed() * Time.deltaTime
            );
            return;
        }
        // --- Fin du calcul de trajet : approche finale (code d'Ilyes, inchangé). ---

        Vector2 from = AimPoint;
        Bounds bounds = destination.VisualBounds;
        Vector2 closest = bounds.ClosestPoint(new Vector3(from.x, from.y, bounds.center.z));
        Vector2 delta = closest - from;

        // On s'arrête un peu à l'intérieur de la portée.
        float remaining = Mathf.Max(0f, delta.magnitude - GetRange() * 0.9f);
        float step = Mathf.Min(GetMoveSpeed() * Time.deltaTime, remaining);

        transform.position += (Vector3)(delta.normalized * step);
    }

    public void AddMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier *= multiplier;
    }
    public void RemoveMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier /= multiplier;
    }

    public void AddAtkSpeedMultiplier(float multiplier)
    {
        atkSpeedMultiplier *= multiplier;
    }
    public void RemoveAtkSpeedMultiplier(float multiplier)
    {
        atkSpeedMultiplier /= multiplier;
    }

    // BONUS

    /// <summary>
    /// Bonus temporaire. Le retrait est porté par l'unité qui le reçoit : il a lieu même si
    /// celui qui l'a donné meurt. Les vitesses se cumulent avec les autres effets (paralysie).
    /// </summary>
    public void ApplyBuff(float atk, float atkDelay, float moveSpeed, float hp, float duration)
    {
        if (isBuffed || atkDelay <= 0f || moveSpeed <= 0f)
            return;

        isBuffed = true;
        SetAtkMultiplier(atk);
        AddAtkSpeedMultiplier(atkDelay);
        AddMoveSpeedMultiplier(moveSpeed);
        SetHpMultiplier(hp);

        StartCoroutine(RemoveBuffAfter(duration, atkDelay, moveSpeed));
    }

    private IEnumerator RemoveBuffAfter(float duration, float atkDelay, float moveSpeed)
    {
        yield return new WaitForSeconds(duration);

        SetAtkMultiplier(1f);
        RemoveAtkSpeedMultiplier(atkDelay);
        RemoveMoveSpeedMultiplier(moveSpeed);
        SetHpMultiplier(1f);
        isBuffed = false;
    }

    // CIBLAGE : passe par le registre Combattant.All, sans FindObjectsByType.

    /// <summary>Ennemi le plus proche correspondant au <see cref="TargetType"/> de l'unité.</summary>
    protected Combattant FindClosestEnemyTarget()
    {
        switch (targetType)
        {
            case TargetType.Unit:
                return FindClosestEnemy(c => !c.IsBuilding);
            case TargetType.Building:
            {
                // Le plus proche EN MARCHE ; sinon à vol d'oiseau.
                Combattant byPath = ClosestBuildingByPath(false);
                return byPath != null ? byPath : FindClosestEnemy(c => c.IsBuilding);
            }
            case TargetType.Defense:
            {
                Combattant defense = ClosestBuildingByPath(true);
                if (defense == null)
                    defense = FindClosestEnemy(c => c is BuildingObject building && building.IsDefensive);
                if (defense != null)
                    return defense;

                Combattant any = ClosestBuildingByPath(false);
                return any != null ? any : FindClosestEnemy(c => c.IsBuilding);
            }
            default:
                return FindClosestEnemy(c => true);
        }
    }

    /// <summary>Bâtiment ennemi le plus proche en distance de marche (null sans calcul de trajet).</summary>
    private Combattant ClosestBuildingByPath(bool defensesOnly)
    {
        IPathfinder pathfinder = PathfinderLocator.Current;
        return pathfinder != null ? pathfinder.FindClosestBuildingByPath(this, defensesOnly) : null;
    }

    protected Combattant FindClosestEnemy(Predicate<Combattant> filter)
    {
        return FindClosestEnemy(TeamId, transform.position, float.PositiveInfinity, filter);
    }

    /// <summary>Allié vivant (autre que soi) le plus proche qui passe le filtre.</summary>
    protected UnitObject FindClosestAlly(Predicate<UnitObject> filter)
    {
        UnitObject closest = null;
        float closestDistance = Mathf.Infinity;

        for (int i = 0; i < All.Count; i++)
        {
            if (!(All[i] is UnitObject ally) || ally == this || ally.TeamId != TeamId) continue;
            if (ally.IsDead() || !filter(ally)) continue;

            float distance = Vector2.Distance(transform.position, ally.transform.position);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = ally;
            }
        }

        return closest;
    }

    /// <summary>Choisit la prochaine cible. À redéfinir pour des priorités particulières.</summary>
    protected virtual Combattant FindTarget() => FindClosestEnemyTarget();

    /// <summary>Faux quand la cible actuelle doit être abandonnée.</summary>
    protected virtual bool IsValidTarget(Combattant candidate) => candidate != null && candidate.IsAlive;

    protected void ClearTarget() => target = null;

    /// <summary>Une action sur la cible, appelée à portée au rythme de la cadence d'attaque.</summary>
    protected abstract void Attack(Combattant attackTarget);

    /// <summary>Dégâts adaptés au type de cible.</summary>
    protected int GetDamageAgainst(Combattant other)
    {
        return other != null && other.IsBuilding ? GetAtkOnBuilding() : GetAtkOnEnemy();
    }

    // MORT
    protected override void Die()
    {
        if (isDead)
            return;

        isDead = true;

        deathCoroutine = StartCoroutine(DeathCoroutine());
    }
    private IEnumerator DeathCoroutine()
    {
        yield return new WaitForSeconds(corpseDuration);

        Destroy(gameObject);
    }
    public void Revive(int health)
    {
        if (!isDead)
            return;

        if (deathCoroutine != null)
        {
            StopCoroutine(deathCoroutine);
            deathCoroutine = null;
        }

        isDead = false;

        SetCurrentHealth(Mathf.Clamp(health, 1, MaxHealth));

        Debug.Log(
            GetName() + " est ressuscité avec " +
            CurrentHealth + " PV !"
        );
    }

    // COMPORTEMENT
    protected virtual void Update()
    {
        // Hors de la phase d'attaque, l'unité attend sans bouger.
        if (!isDead && CombatState.IsActive)
            Behaviour();
    }

    /// <summary>Choisit une cible, s'en approche puis agit dessus.</summary>
    public virtual void Behaviour()
    {
        retargetTimer -= Time.deltaTime;

        // En route, une cible plus proche peut apparaître ; à portée, on ne la lâche pas.
        if (!IsValidTarget(target) || (retargetTimer <= 0f && !IsInRange(target)))
        {
            target = FindTarget();
            retargetTimer = RetargetInterval;
        }

        if (target == null)
            return;

        if (!IsInRange(target))
        {
            MoveTowards(target);
            return;
        }

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f)
            return;

        // Réarmé avant l'attaque : celle-ci peut abandonner la cible.
        attackTimer = GetAtkSpeed();
        Attack(target);
    }

    // INTERFACE
    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nAttaque unités : " + GetAtkOnEnemy() + FormatDps(GetAtkOnEnemy());
        text += "\nAttaque bâtiments : " + GetAtkOnBuilding() + FormatDps(GetAtkOnBuilding());
        text += "\nVitesse : " + GetMoveSpeed().ToString("0.#") + "  Portée : " + GetRange().ToString("0.#");
        text += "\nCible : " + TargetLabel(targetType);
        text += "\nPlace : " + housingSpace;
        return text;
    }

    private string FormatDps(int damage)
    {
        return GetAtkSpeed() > 0f ? " (" + (damage / GetAtkSpeed()).ToString("0.#") + "/s)" : string.Empty;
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
