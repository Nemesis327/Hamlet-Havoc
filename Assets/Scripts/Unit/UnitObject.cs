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
    public void SetTargetType(TargetType targetType)
    {
        this.targetType = targetType;
    }
    public void SetMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier = multiplier;
    }
    public void SetAtkSpeedMultiplier(float multiplier)
    {
        atkSpeedMultiplier = multiplier;
    }
    public void SetAtkMultiplier(float multiplier)
    {
        atkMultiplier = multiplier;
    }
    public void SetHpMultiplier(float multiplier)
    {
        float hpPercentage = (float)CurrentHealth / MaxHealth;

        hpMultiplier = multiplier;

        SetCurrentHealth(Mathf.RoundToInt(MaxHealth * hpPercentage));
    }
    public void SetBuffed(bool value)
    {
        isBuffed = value;
    }

    // DEPLACEMENT
    protected void MoveToTarget(Transform destination)
    {
        float distance = Vector2.Distance(
            transform.position,
            destination.position
        );

        if (distance <= GetRange())
        {
            return;
        }

        Vector2 direction = (
            destination.position - transform.position
        ).normalized;

        transform.position +=
            (Vector3)(direction * GetMoveSpeed() * Time.deltaTime);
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

    // CIBLAGE : passe par le registre Combattant.All, sans FindObjectsByType.

    /// <summary>Ennemi le plus proche correspondant au <see cref="TargetType"/> de l'unité.</summary>
    protected Combattant FindClosestEnemyTarget()
    {
        switch (targetType)
        {
            case TargetType.Unit:
                return FindClosestEnemy(c => !c.IsBuilding);
            case TargetType.Building:
                return FindClosestEnemy(c => c.IsBuilding);
            case TargetType.Defense:
                Combattant defense = FindClosestEnemy(c => c is BuildingObject building && building.IsDefensive);
                return defense != null ? defense : FindClosestEnemy(c => c.IsBuilding);
            default:
                return FindClosestEnemy(c => true);
        }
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
        if (!isDead)
            Behaviour();
    }

    /// <summary>Choisit une cible, s'en approche puis agit dessus.</summary>
    public virtual void Behaviour()
    {
        if (!IsValidTarget(target))
        {
            target = FindTarget();
            return;
        }

        float distance = Vector2.Distance(transform.position, target.transform.position);
        if (distance > GetRange())
        {
            MoveToTarget(target.transform);
            return;
        }

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f)
            return;

        // Réarmé avant l'attaque : celle-ci peut abandonner la cible.
        attackTimer = GetAtkSpeed();
        Attack(target);
    }
}
