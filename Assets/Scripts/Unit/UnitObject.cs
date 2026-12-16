using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base de toutes les unités : choix de la cible, déplacement, cadence d'attaque et mort.
/// Une unité n'implémente que Attack() et, si nécessaire, sa priorité de cible.
/// </summary>
public abstract class UnitObject : Combattant, ISummonable, ISlowable
{
    [Header("Identity")]
    [SerializeField] private int price;
    [SerializeField] private TargetType targetType;
    [Tooltip("Place occupée dans l'armée pendant la phase de préparation.")]
    [SerializeField, Min(1)] private int housingSpace = 1;
    [Tooltip("Nom du bâtiment de troupe à posséder pour recruter cette unité (vide = disponible d'office).")]
    [SerializeField] private string requiredBuilding;

    /// <summary>Nom du bâtiment de troupe qui débloque cette unité (vide : disponible d'office).</summary>
    public string RequiredBuilding => requiredBuilding ?? string.Empty;
    public void SetRequiredBuilding(string buildingName) => requiredBuilding = buildingName ?? string.Empty;
    /// <summary>Vrai si l'unité demande un bâtiment de troupe.</summary>
    public bool NeedsBuilding => !string.IsNullOrEmpty(requiredBuilding);
    /// <summary>Vrai si un joueur qui possède ces bâtiments de troupe peut recruter cette unité.</summary>
    public bool IsUnlockedBy(ICollection<string> ownedBuildings) =>
        !NeedsBuilding || (ownedBuildings != null && ownedBuildings.Contains(requiredBuilding));

    [Header("Stats")]
    [SerializeField] private int unitHpMax;
    [SerializeField] private int unitAtkOnEnemy;
    [SerializeField] private int unitAtkOnBuilding;
    [SerializeField] private float unitAtkSpeed;
    [SerializeField] private float unitMoveSpeed;
    [SerializeField] private float unitRange;

    // Compatibilité avec l'ancien système.
    // Le nouveau système de combat utilise TeamId.
    [SerializeField] private int unitIdPlayer;

    [Header("Mort")]
    [SerializeField] private float corpseDuration = 4f;

    private float moveSpeedMultiplier = 1f;
    private float atkSpeedMultiplier = 1f;
    private float atkMultiplier = 1f;
    private float hpMultiplier = 1f;

    private bool isBuffed = false;
    private bool isDead = false;

    private Coroutine deathCoroutine;
    private float corpseExpireTime;

    private Combattant target;
    private float attackTimer;
    private float retargetTimer;

    // Taunt du Clown conservé.
    private UnitObject tauntedTarget;

    /// <summary>Délai entre deux réévaluations de cible.</summary>
    private const float RetargetInterval = 0.5f;

    /// <summary>Petite marge pour éviter les problèmes de précision sur la portée.</summary>
    private const float RangeTolerance = 0.05f;

    /// <summary>PV maximum, bonus compris.</summary>
    public override int MaxHealth => Mathf.RoundToInt(unitHpMax * hpMultiplier);

    /// <summary>Cible actuelle.</summary>
    public Combattant Target => target;

    // AFFICHAGE

    /// <summary>Déclenché à chaque action de l'unité sur sa cible (pour l'animation).</summary>
    public event Action Attacked;

    /// <summary>Déclenché quand l'unité est ressuscitée.</summary>
    public event Action Revived;

    public const int UnitSortingOrder = 10;
    public const int ProjectileSortingOrder = 40;

    public static void RaiseSortingOrder(GameObject root, int minimum)
    {
        foreach (SpriteRenderer spriteRenderer in
                 root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            spriteRenderer.sortingOrder =
                Mathf.Max(spriteRenderer.sortingOrder, minimum);
        }
    }

    protected override void Awake()
    {
        base.Awake();
        RaiseSortingOrder(gameObject, UnitSortingOrder);
    }

    // GETTERS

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
        return GetAtkSpeed() > 0f
            ? GetAtkOnEnemy() / GetAtkSpeed()
            : 0f;
    }

    public float GetDpsOnBuilding()
    {
        return GetAtkSpeed() > 0f
            ? GetAtkOnBuilding() / GetAtkSpeed()
            : 0f;
    }

    public int GetHousingSpace()
    {
        return housingSpace;
    }

    public TargetType GetTargetType()
    {
        return targetType;
    }

    public int GetUnitIdPlayer()
    {
        return unitIdPlayer;
    }

    public bool IsBuffed()
    {
        return isBuffed;
    }

    public bool IsDead()
    {
        return isDead;
    }

    // INVOCATION (Arène)

    /// <summary>Vrai pour une unité invoquée par un bâtiment (Paladin de l'Arène), et non posée par un joueur.</summary>
    public bool IsSummoned { get; private set; }

    /// <summary>Unité invoquée en défense : elle ne s'en prend qu'aux troupes ennemies.</summary>
    public void OnSummoned(BuildingObject summoner)
    {
        IsSummoned = true;
        targetType = TargetType.Unit;
    }

    // GIVRE (Brasero de givre)

    private float slowTimer;
    private float slowMoveFactor = 1f;
    private float slowAttackDelayFactor = 1f;

    /// <summary>Vrai tant que l'unité est ralentie par le givre.</summary>
    public bool IsSlowed => slowTimer > 0f;

    /// <summary>Ralentit l'unité ; un nouvel appel prolonge le ralentissement sans le cumuler.</summary>
    public void ApplySlow(float moveFactor, float attackDelayFactor, float duration)
    {
        if (moveFactor <= 0f || attackDelayFactor <= 0f || duration <= 0f) return;
        if (!IsSlowed)
        {
            slowMoveFactor = moveFactor;
            slowAttackDelayFactor = attackDelayFactor;
            AddMoveSpeedMultiplier(slowMoveFactor);
            AddAtkSpeedMultiplier(slowAttackDelayFactor);
        }
        slowTimer = Mathf.Max(slowTimer, duration);
    }

    private void UpdateSlow()
    {
        if (slowTimer <= 0f) return;
        slowTimer -= Time.deltaTime;
        if (slowTimer > 0f) return;
        slowTimer = 0f;
        RemoveMoveSpeedMultiplier(slowMoveFactor);
        RemoveAtkSpeedMultiplier(slowAttackDelayFactor);
    }

    // TAUNT

    public UnitObject GetTauntedTarget()
    {
        return tauntedTarget;
    }

    public void SetTauntedTarget(UnitObject target)
    {
        tauntedTarget = target;
    }

    public void ClearTauntedTarget()
    {
        tauntedTarget = null;
    }

    // SETTERS

    public void SetHpMax(int hpMax)
    {
        if (hpMax > 0)
            unitHpMax = hpMax;
    }

    public void SetHp(int hp)
    {
        SetCurrentHealth(hp);
    }

    public void SetAtkOnEnemy(int atk)
    {
        if (atk > 0)
            unitAtkOnEnemy = atk;
    }

    public void SetAtkOnBuilding(int atk)
    {
        if (atk > 0)
            unitAtkOnBuilding = atk;
    }

    public void SetAtkSpeed(float speed)
    {
        if (speed > 0f)
            unitAtkSpeed = speed;
    }

    public void SetSpeed(float speed)
    {
        if (speed > 0f)
            unitMoveSpeed = speed;
    }

    public void SetRange(float range)
    {
        if (range > 0f)
            unitRange = range;
    }

    public void SetPrice(int price)
    {
        if (price >= 0)
            this.price = price;
    }

    public void SetHousingSpace(int value)
    {
        if (value > 0)
            housingSpace = value;
    }

    public void SetTargetType(TargetType targetType)
    {
        this.targetType = targetType;
    }

    // Ces deux setters sont conservés pour compatibilité avec les anciennes classes.

    public void SetMoveSpeedMultiplier(float multiplier)
    {
        if (multiplier > 0f)
            moveSpeedMultiplier = multiplier;
    }

    public void SetAtkSpeedMultiplier(float multiplier)
    {
        if (multiplier > 0f)
            atkSpeedMultiplier = multiplier;
    }

    public void SetAtkMultiplier(float multiplier)
    {
        if (multiplier > 0f)
            atkMultiplier = multiplier;
    }

    public void SetHpMultiplier(float multiplier)
    {
        if (multiplier <= 0f)
            return;

        float hpPercentage = MaxHealth > 0
            ? (float)CurrentHealth / MaxHealth
            : 0f;

        hpMultiplier = multiplier;

        int health = Mathf.RoundToInt(MaxHealth * hpPercentage);

        SetCurrentHealth(
            hpPercentage > 0f
                ? Mathf.Max(1, health)
                : 0
        );
    }

    public void SetBuffed(bool value)
    {
        isBuffed = value;
    }

    // DEPLACEMENT

    /// <summary>
    /// Vérifie si le bord de la cible est à portée.
    /// </summary>
    public bool IsInRange(Combattant other)
    {
        return other != null &&
               other.DistanceFrom(AimPoint) <= GetRange() + RangeTolerance;
    }

    /// <summary>
    /// Déplace l'unité vers le point le plus proche de la cible.
    /// </summary>
    protected void MoveTowards(Combattant destination)
    {
        if (destination == null)
            return;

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

        Vector2 closest = bounds.ClosestPoint(
            new Vector3(from.x, from.y, bounds.center.z)
        );

        Vector2 delta = closest - from;

        float remaining =
            Mathf.Max(0f, delta.magnitude - GetRange() * 0.9f);

        float step =
            Mathf.Min(GetMoveSpeed() * Time.deltaTime, remaining);

        if (delta.sqrMagnitude > 0.000001f)
        {
            transform.position +=
                (Vector3)(delta.normalized * step);
        }
    }

    // BUFF / DEBUFF

    public void AddMoveSpeedMultiplier(float multiplier)
    {
        if (multiplier > 0f)
            moveSpeedMultiplier *= multiplier;
    }

    public void RemoveMoveSpeedMultiplier(float multiplier)
    {
        if (multiplier > 0f)
            moveSpeedMultiplier /= multiplier;
    }

    public void AddAtkSpeedMultiplier(float multiplier)
    {
        if (multiplier > 0f)
            atkSpeedMultiplier *= multiplier;
    }

    public void RemoveAtkSpeedMultiplier(float multiplier)
    {
        if (multiplier > 0f)
            atkSpeedMultiplier /= multiplier;
    }

    /// <summary>
    /// Applique un bonus temporaire à l'unité.
    /// </summary>
    public void ApplyBuff(
        float atk,
        float atkDelay,
        float moveSpeed,
        float hp,
        float duration)
    {
        if (isBuffed ||
            atkDelay <= 0f ||
            moveSpeed <= 0f ||
            hp <= 0f ||
            duration <= 0f)
        {
            return;
        }

        isBuffed = true;

        SetAtkMultiplier(atk);
        AddAtkSpeedMultiplier(atkDelay);
        AddMoveSpeedMultiplier(moveSpeed);
        SetHpMultiplier(hp);

        StartCoroutine(
            RemoveBuffAfter(duration, atkDelay, moveSpeed)
        );
    }

    private IEnumerator RemoveBuffAfter(
        float duration,
        float atkDelay,
        float moveSpeed)
    {
        yield return new WaitForSeconds(duration);

        SetAtkMultiplier(1f);
        RemoveAtkSpeedMultiplier(atkDelay);
        RemoveMoveSpeedMultiplier(moveSpeed);
        SetHpMultiplier(1f);

        isBuffed = false;
    }

    // CIBLAGE

    /// <summary>
    /// Cherche le meilleur ennemi selon le TargetType de l'unité.
    /// </summary>
    protected Combattant FindClosestEnemyTarget()
    {
        switch (targetType)
        {
            case TargetType.Unit:
                return FindClosestEnemy(c =>
                    !c.IsBuilding);

            case TargetType.Building:
                return FindBuildingTarget(false);

            case TargetType.Defense:
            {
                Combattant defense = FindBuildingTarget(true);
                return defense != null ? defense : FindBuildingTarget(false);
            }

            default:
            {
                // L'unité ennemie la plus proche à vol d'oiseau, ou le bâtiment donné par le trajet s'il est plus près.
                Combattant unit = FindClosestEnemy(c => !c.IsBuilding);
                Combattant building = FindBuildingTarget(false);
                if (unit == null) return building;
                if (building == null) return unit;
                return unit.DistanceFrom(AimPoint) <= building.DistanceFrom(AimPoint) ? unit : building;
            }
        }
    }

    /// <summary>
    /// Bâtiment à attaquer (jamais un piège ; un rempart seulement pour ouvrir un passage).
    /// Avec le calcul de trajet : le bâtiment le plus proche en marche en contournant les remparts ;
    /// s'il est encerclé, le rempart à percer sur le chemin le plus court. Une unité à distance vise
    /// directement un bâtiment qu'elle peut toucher par-dessus les remparts.
    /// Sans calcul de trajet (ou hors de la grille) : le plus proche à vol d'oiseau, remparts exclus,
    /// puisque rien ne bloque alors la marche.
    /// </summary>
    protected Combattant FindBuildingTarget(bool defensesOnly)
    {
        IPathfinder pathfinder = PathfinderLocator.Current;
        if (pathfinder != null)
        {
            BuildingObject goal = pathfinder.FindBuildingRoute(this, defensesOnly, out WallBuilding wall);
            if (goal != null)
                return wall != null ? wall : (Combattant)goal;
        }

        return FindClosestEnemy(c => IsBuildingGoal(c, defensesOnly));
    }

    /// <summary>Bâtiment qu'une unité vise pour lui-même : ni piège, ni rempart.</summary>
    public static bool IsBuildingGoal(Combattant candidate, bool defensesOnly)
    {
        return candidate is BuildingObject building &&
               !(building is TrapBuilding) &&
               !(building is WallBuilding) &&
               (!defensesOnly || building.IsDefensive);
    }

    /// <summary>
    /// Utilise le registre Combattant au lieu de FindObjectsByType.
    /// </summary>
    protected Combattant FindClosestEnemy(
        Predicate<Combattant> filter)
    {
        return Combattant.FindClosestEnemy(
            TeamId,
            transform.position,
            float.PositiveInfinity,
            filter
        );
    }

    /// <summary>
    /// Cherche l'allié vivant le plus proche.
    /// </summary>
    protected UnitObject FindClosestAlly(
        Predicate<UnitObject> filter)
    {
        UnitObject closest = null;
        float closestDistance = Mathf.Infinity;

        for (int i = 0; i < All.Count; i++)
        {
            if (!(All[i] is UnitObject ally))
                continue;

            if (ally == this)
                continue;

            if (ally.TeamId != TeamId)
                continue;

            if (ally.IsDead())
                continue;

            if (filter != null && !filter(ally))
                continue;

            float distance =
                Vector2.Distance(
                    transform.position,
                    ally.transform.position
                );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = ally;
            }
        }

        return closest;
    }

    /// <summary>
    /// Choisit la prochaine cible.
    /// </summary>
    protected virtual Combattant FindTarget()
    {
        if (tauntedTarget != null &&
            !tauntedTarget.IsDead() &&
            tauntedTarget.TeamId != TeamId &&
            tauntedTarget.IsTargetable)
        {
            return tauntedTarget;
        }

        return FindClosestEnemyTarget();
    }

    /// <summary>
    /// Vérifie que la cible actuelle est encore valide.
    /// </summary>
    protected virtual bool IsValidTarget(
        Combattant candidate)
    {
        return candidate != null &&
               candidate != this &&
               candidate.IsAlive &&
               candidate.IsTargetable &&
               candidate.TeamId != TeamId;
    }

    protected void ClearTarget()
    {
        target = null;
    }

    /// <summary>Unité de soutien (soigne ou renforce) : elle n'a pas besoin d'être soutenue elle-même.</summary>
    public virtual bool IsSupport => false;

    /// <summary>Appelé à chaque image où l'unité n'a aucune cible.</summary>
    protected virtual void OnNoTarget() { }

    /// <summary>
    /// Suit l'allié le plus proche (de préférence une unité de combat) jusqu'à <paramref name="distance"/>.
    /// Sert aux unités de soutien sans cible, pour qu'elles restent avec l'armée.
    /// </summary>
    protected void FollowClosestAlly(float distance)
    {
        UnitObject ally = FindClosestAlly(candidate => !candidate.IsSupport);
        if (ally == null)
            ally = FindClosestAlly(null);
        if (ally == null || Vector2.Distance(AimPoint, ally.AimPoint) <= distance)
            return;

        MoveTowards(ally);
    }

    // COMBAT

    /// <summary>
    /// Action effectuée lorsque l'unité est à portée.
    /// </summary>
    protected abstract void Attack(
        Combattant attackTarget);

    /// <summary>
    /// Renvoie les dégâts adaptés au type de cible.
    /// </summary>
    protected int GetDamageAgainst(
        Combattant other)
    {
        return other != null && other.IsBuilding
            ? GetAtkOnBuilding()
            : GetAtkOnEnemy();
    }

    // MORT

    protected override void Die()
    {
        if (isDead)
            return;

        isDead = true;
        corpseExpireTime = Time.time + corpseDuration;

        deathCoroutine =
            StartCoroutine(DeathCoroutine());
    }

    private IEnumerator DeathCoroutine()
    {
        while (Time.time < corpseExpireTime)
            yield return null;

        Destroy(gameObject);
    }

    /// <summary>Garde le cadavre au moins <paramref name="seconds"/> secondes de plus (résurrection en cours).</summary>
    public void ExtendCorpse(float seconds)
    {
        if (isDead)
            corpseExpireTime = Mathf.Max(corpseExpireTime, Time.time + seconds);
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

        SetCurrentHealth(
            Mathf.Clamp(
                health,
                1,
                MaxHealth
            )
        );

        Debug.Log(
            GetName() +
            " est ressuscité avec " +
            CurrentHealth +
            " PV !"
        );

        Revived?.Invoke();
    }

    // COMPORTEMENT

    protected virtual void Update()
    {
        UpdateSlow();
        // Hors de la phase d'attaque, l'unité attend sans bouger.
        if (!isDead && CombatState.IsActive)
            Behaviour();
    }

    /// <summary>
    /// Choisit une cible, s'en approche puis l'attaque.
    /// </summary>
    public virtual void Behaviour()
    {
        retargetTimer -= Time.deltaTime;

        // Le taunt est prioritaire sur la cible normale.
        if (tauntedTarget != null)
        {
            if (tauntedTarget.IsDead() ||
                tauntedTarget.TeamId == TeamId ||
                !tauntedTarget.IsTargetable)
            {
                tauntedTarget = null;
            }
            else
            {
                target = tauntedTarget;
            }
        }

        // Sans cible, on ne cherche qu'à intervalle régulier (pas à chaque image).
        bool waitingForTarget = target == null && retargetTimer > 0f;

        if ((!IsValidTarget(target) && !waitingForTarget) ||
            (retargetTimer <= 0f &&
             !IsInRange(target)))
        {
            target = FindTarget();
            retargetTimer = RetargetInterval;
        }

        if (target == null)
        {
            OnNoTarget();
            return;
        }

        if (!IsInRange(target))
        {
            MoveTowards(target);
            return;
        }

        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        // On réarme avant l'attaque.
        attackTimer = GetAtkSpeed();

        Attack(target);
        // Une attaque qui commence par une charge (Ogre) n'est annoncée qu'au moment du coup.
        if (!IsCharging)
            RaiseAttacked();
    }

    /// <summary>Annonce un coup porté (animation d'attaque).</summary>
    protected void RaiseAttacked() => Attacked?.Invoke();

    /// <summary>Vrai pendant qu'une unité charge un coup sur place (Ogre devant un rempart).</summary>
    public virtual bool IsCharging => false;

    /// <summary>Multiplicateur du délai entre deux attaques (givre &gt; 1, bonus du Médecin &lt; 1).</summary>
    protected float AttackDelayMultiplier => atkSpeedMultiplier;

    // INTERFACE

    public override void FillStats(List<InfoLine> stats)
    {
        base.FillStats(stats);
        if (GetAtkOnEnemy() > 0) stats.Add(InfoLine.Stat(InfoIcon.AttackUnits, GetAtkOnEnemy()));
        if (GetAtkOnBuilding() > 0) stats.Add(InfoLine.Stat(InfoIcon.AttackBuildings, GetAtkOnBuilding()));
        stats.Add(InfoLine.Stat(InfoIcon.Speed, GetMoveSpeed()));
        stats.Add(InfoLine.Stat(InfoIcon.Range, GetRange()));
        if (housingSpace > 1) stats.Add(InfoLine.Stat(InfoIcon.Housing, housingSpace));
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        base.FillPassives(passives);
        string target = TargetPassive();
        if (!string.IsNullOrEmpty(target)) passives.Add(InfoLine.Passive(InfoIcon.Target, target));
    }

    /// <summary>Phrase courte sur la cible préférée (vide pour les soutiens, qui suivent leurs alliés).</summary>
    protected virtual string TargetPassive()
    {
        if (IsSupport) return string.Empty;
        switch (targetType)
        {
            case TargetType.Unit: return "N'attaque que les troupes";
            case TargetType.Building: return "N'attaque que les bâtiments";
            case TargetType.Defense: return "Vise les défenses en priorité";
            default: return "Attaque l'ennemi le plus proche";
        }
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();

        text +=
            "\nAttaque unités : " +
            GetAtkOnEnemy() +
            FormatDps(GetAtkOnEnemy());

        text +=
            "\nAttaque bâtiments : " +
            GetAtkOnBuilding() +
            FormatDps(GetAtkOnBuilding());

        text +=
            "\nVitesse : " +
            GetMoveSpeed().ToString("0.#") +
            "  Portée : " +
            GetRange().ToString("0.#");

        text +=
            "\nCible : " +
            TargetLabel(targetType);

        text +=
            "\nPlace : " +
            housingSpace;

        return text;
    }

    private string FormatDps(int damage)
    {
        return GetAtkSpeed() > 0f
            ? " (" +
              (damage / GetAtkSpeed()).ToString("0.#") +
              "/s)"
            : string.Empty;
    }

    private static string TargetLabel(
        TargetType type)
    {
        switch (type)
        {
            case TargetType.Unit:
                return "unités";

            case TargetType.Building:
                return "bâtiments";

            case TargetType.Defense:
                return "défenses";

            default:
                return "tout";
        }
    }
}