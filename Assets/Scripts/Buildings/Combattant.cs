using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base commune aux bâtiments et aux unités : équipe, points de vie, armure,
/// dégâts, mort et barre de vie. Tient aussi un registre des combattants actifs
/// pour éviter les FindObjectsByType à chaque frame.
/// </summary>
public abstract class Combattant : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string combattantName;
    [SerializeField, TextArea(2, 4)] private string description;
    [SerializeField] private Sprite combattantSprite;

    private static readonly List<Combattant> activeCombatants = new List<Combattant>();

    /// <summary>Tous les combattants actifs de la scène (ne pas modifier).</summary>
    public static IReadOnlyList<Combattant> All => activeCombatants;

    /// <summary>Déclenché quand n'importe quel combattant meurt.</summary>
    public static event Action<Combattant> AnyDied;

    /// <summary>Déclenché quand ce combattant meurt (PV à 0).</summary>
    public event Action<Combattant> Died;

    /// <summary>Déclenché à chaque coup reçu, avec les dégâts réellement infligés (avant l'éventuelle mort). Sert aux effets visuels.</summary>
    public event Action<int> Damaged;

    [Header("Combat")]
    [Tooltip("Équipe du combattant. Deux combattants de la même équipe ne s'attaquent pas.")]
    [SerializeField, Min(0)] private int teamId = 1;
    [Tooltip("Réduction fixe appliquée à chaque coup reçu (un coup inflige toujours au moins 1 dégât).")]
    [SerializeField, Min(0)] private int armor;
    [SerializeField] private bool showHealthBar = true;

    protected int currentHp;
    private bool hpInitialized;
    private HealthBar healthBar;
    private Collider2D cachedCollider;
    private SpriteRenderer cachedRenderer;

    public abstract int MaxHealth { get; }
    public virtual bool IsBuilding => false;
    /// <summary>Faux pour les combattants que l'IA ne doit pas viser (ex. pièges cachés).</summary>
    public virtual bool IsTargetable => true;

    public int TeamId => teamId;
    public int Armor => armor;
    public int CurrentHealth { get { EnsureHealth(); return currentHp; } }
    public bool IsAlive => CurrentHealth > 0;

    public string GetName()
    {
        return combattantName;
    }

    public string GetDescription()
    {
        return description;
    }

    public Sprite GetSprite()
    {
        return combattantSprite;
    }
    public int GetHpMax()
    {
        return MaxHealth;
    }

    public int GetHp()
    {
        return CurrentHealth;
    }

    public void SetName(string name)
    {
        combattantName = name;
    }

    public void SetDescription(string text)
    {
        description = text;
    }

    public void SetSprite(Sprite sprite)
    {
        combattantSprite = sprite;
    }

    /// <summary>Point visé par les projectiles et d'où ils partent : le centre visuel de l'entité.</summary>
    public Vector3 AimPoint
    {
        get
        {
            if (cachedCollider == null) cachedCollider = GetComponentInChildren<Collider2D>();
            if (cachedCollider != null && cachedCollider.enabled) return cachedCollider.bounds.center;
            if (cachedRenderer == null) cachedRenderer = GetComponentInChildren<SpriteRenderer>();
            if (cachedRenderer != null && cachedRenderer.sprite != null) return cachedRenderer.bounds.center;
            return transform.position;
        }
    }

    /// <summary>Boîte englobante visuelle (collider, sinon sprite).</summary>
    public Bounds VisualBounds
    {
        get
        {
            if (cachedCollider == null) cachedCollider = GetComponentInChildren<Collider2D>();
            if (cachedCollider != null && cachedCollider.enabled) return cachedCollider.bounds;
            if (cachedRenderer == null) cachedRenderer = GetComponentInChildren<SpriteRenderer>();
            if (cachedRenderer != null && cachedRenderer.sprite != null) return cachedRenderer.bounds;
            return new Bounds(transform.position, Vector3.one * 0.5f);
        }
    }

    public void SetTeamId(int team) => teamId = Mathf.Max(0, team);
    public void SetArmor(int value) { if (value >= 0) armor = value; }
    public bool IsEnemyOf(Combattant other) => other != null && other.teamId != teamId;

    /// <summary>Distance entre un point et le bord de l'entité (0 si le point est dedans).</summary>
    public float DistanceFrom(Vector2 point)
    {
        Bounds bounds = VisualBounds;
        Vector3 closest = bounds.ClosestPoint(new Vector3(point.x, point.y, bounds.center.z));
        return Vector2.Distance(point, closest);
    }

    protected virtual void Awake() => EnsureHealth();

    protected virtual void OnEnable()
    {
        if (!activeCombatants.Contains(this)) activeCombatants.Add(this);
    }

    protected virtual void OnDisable() => activeCombatants.Remove(this);

    protected virtual void Start()
    {
        EnsureHealth();
        if (showHealthBar && Application.isPlaying && healthBar == null)
        {
            healthBar = gameObject.AddComponent<HealthBar>();
            healthBar.Refresh(currentHp, MaxHealth);
        }
    }

    private void EnsureHealth()
    {
        if (hpInitialized) return;
        hpInitialized = true;
        currentHp = MaxHealth;
    }

    /// <summary>Fixe les PV courants (ignoré si hors de [0 ; PV max]).</summary>
    protected void SetCurrentHealth(int hp)
    {
        EnsureHealth();
        if (hp >= 0 && hp <= MaxHealth)
        {
            currentHp = hp;
            if (healthBar != null) healthBar.Refresh(currentHp, MaxHealth);
        }
    }

    /// <summary>Inflige des dégâts réduits par l'armure (minimum 1). Ignoré si dégâts &lt;= 0 ou déjà mort.</summary>
    public virtual void TakeDamage(int damage)
    {
        EnsureHealth();
        if (damage <= 0 || currentHp <= 0) return;

        int finalDamage = Mathf.Max(1, damage - armor);
        currentHp = Mathf.Max(0, currentHp - finalDamage);
        if (healthBar != null) healthBar.Refresh(currentHp, MaxHealth);
        Damaged?.Invoke(finalDamage);

        if (currentHp == 0)
        {
            Died?.Invoke(this);
            AnyDied?.Invoke(this);
            Die();
        }
    }

    public virtual void TakeProjectileDamage(int damage)
    {
        TakeDamage(damage);
    }

    /// <summary>Rend des PV sans dépasser le maximum.</summary>
    public void Heal(int amount)
    {
        EnsureHealth();
        if (amount <= 0 || currentHp <= 0) return;
        currentHp = Mathf.Min(MaxHealth, currentHp + amount);
        if (healthBar != null) healthBar.Refresh(currentHp, MaxHealth);
    }

    /// <summary>Rend tous les PV, même à un combattant tombé à 0 (restauration d'un bâtiment).</summary>
    protected void RestoreFullHealth()
    {
        hpInitialized = true;
        currentHp = MaxHealth;

        if (healthBar != null)
            healthBar.Refresh(currentHp, MaxHealth);
    }

    protected virtual void Die()
    {
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }

    /// <summary>
    /// Cherche le combattant ennemi le plus proche de <paramref name="from"/>, dans la portée donnée
    /// (mesurée jusqu'au bord de la cible), parmi ceux qui passent le filtre.
    /// </summary>
    public static Combattant FindClosestEnemy(int team, Vector2 from, float maxRange, Predicate<Combattant> filter = null)
    {
        Combattant closest = null;
        float closestDistance = maxRange;
        for (int i = 0; i < activeCombatants.Count; i++)
        {
            Combattant candidate = activeCombatants[i];
            if (candidate == null || candidate.teamId == team || !candidate.IsTargetable || !candidate.IsAlive) continue;
            if (filter != null && !filter(candidate)) continue;
            float distance = candidate.DistanceFrom(from);
            if (distance <= closestDistance)
            {
                closest = candidate;
                closestDistance = distance;
            }
        }
        return closest;
    }

    /// <summary>Remplit <paramref name="results"/> avec les ennemis dont le bord est à moins de <paramref name="radius"/>.</summary>
    public static void FindEnemiesInRadius(int team, Vector2 center, float radius, List<Combattant> results, Predicate<Combattant> filter = null)
    {
        results.Clear();
        for (int i = 0; i < activeCombatants.Count; i++)
        {
            Combattant candidate = activeCombatants[i];
            if (candidate == null || candidate.teamId == team || !candidate.IsAlive) continue;
            if (filter != null && !filter(candidate)) continue;
            if (candidate.DistanceFrom(center) <= radius) results.Add(candidate);
        }
    }

    /// <summary>Lignes de caractéristiques affichées dans l'interface.</summary>
    /// <summary>Caractéristiques de la fiche de survol (pictogramme + valeur) : PV, armure si elle existe.</summary>
    public virtual void FillStats(List<InfoLine> stats)
    {
        stats.Add(InfoLine.Stat(InfoIcon.Health, MaxHealth));
        if (armor > 0) stats.Add(InfoLine.Stat(InfoIcon.Armor, armor));
    }

    /// <summary>Passifs de la fiche de survol (pictogramme + texte court + valeur). Aucun par défaut.</summary>
    public virtual void FillPassives(List<InfoLine> passives)
    {
    }

    public virtual string GetStatsDescription()
    {
        string text = "PV : " + MaxHealth;
        if (armor > 0) text += "\nArmure : " + armor;
        return text;
    }
}
