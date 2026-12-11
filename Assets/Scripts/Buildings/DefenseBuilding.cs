using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bâtiment défensif : tire un projectile sur l'unité ennemie la plus proche à portée.
/// Le projectile part du centre du bâtiment, va jusqu'à sa cible et ne blesse qu'elle,
/// sauf pour une défense à dégâts de zone (<see cref="SplashRadius"/>, ex. <see cref="MortarBuilding"/>).
/// Une défense peut avoir un angle mort (<see cref="MinRange"/>) : elle ne vise pas les unités trop proches.
/// </summary>
public class DefenseBuilding : BuildingObject
{
    [Header("Defense")]
    [SerializeField, Min(0)] private int attackDamage = 15;
    [Tooltip("Portée en cases, mesurée jusqu'au bord de la cible.")]
    [SerializeField, Min(0.1f)] private float attackRange = 5f;
    [Tooltip("Secondes entre deux tirs.")]
    [SerializeField, Min(0.1f)] private float attackCooldown = 1.25f;
    [SerializeField] private Projectile projectilePrefab;
    [SerializeField, Min(0.1f)] private float projectileSpeed = 8f;

    private float cooldown;
    private Combattant currentTarget;

    /// <summary>Déclenché à chaque tir, avec la cible visée : sert à l'animation (recul, éclair, rechargement).</summary>
    public event System.Action<DefenseBuilding, Combattant> Fired;

    /// <summary>Point de départ des tirs vers une cible (bouche de la tourelle animée) ; null : centre du bâtiment.</summary>
    public System.Func<Combattant, Vector3> MuzzleResolver { get; set; }

    /// <summary>Distance minimale de tir (angle mort), mesurée comme la portée. 0 : aucun angle mort.</summary>
    protected virtual float MinRange => 0f;
    /// <summary>Rayon des dégâts de zone à l'impact. 0 : le tir ne blesse que sa cible.</summary>
    protected virtual float SplashRadius => 0f;

    public override bool IsDefensive => true;
    public override string CategoryLabel => "Défense";

    public int GetAttackDamage() => attackDamage;
    public float GetAttackRange() => attackRange;
    public float GetAttackCooldown() => attackCooldown;
    public float GetDps() => attackDamage / attackCooldown;
    public void SetAttackDamage(int value) { if (value >= 0) attackDamage = value; }
    public void SetAttackRange(float value) { if (value > 0f) attackRange = value; }
    public void SetAttackCooldown(float value) { if (value > 0f) attackCooldown = value; }
    public void SetProjectile(Projectile prefab, float speed)
    {
        projectilePrefab = prefab;
        if (speed > 0f) projectileSpeed = speed;
    }

    /// <summary>Unité visée en ce moment (null s'il n'y en a pas).</summary>
    public Combattant CurrentTarget => currentTarget;

    /// <summary>Vrai si l'unité est entre l'angle mort et la portée de tir.</summary>
    public bool IsInFiringZone(Combattant candidate)
    {
        if (candidate == null) return false;
        float distance = candidate.DistanceFrom(AimPoint);
        return distance <= attackRange && distance >= MinRange;
    }

    private void Update()
    {
        if (CombatState.IsActive && IsAlive) Behaviour();
    }

    public override void Behaviour()
    {
        cooldown -= Time.deltaTime;

        Vector2 origin = AimPoint;
        bool targetStillValid = currentTarget != null && currentTarget.IsAlive && IsInFiringZone(currentTarget);
        if (!targetStillValid)
        {
            float minRange = MinRange;
            currentTarget = FindClosestEnemy(TeamId, origin, attackRange,
                c => !c.IsBuilding && (minRange <= 0f || c.DistanceFrom(origin) >= minRange));
        }

        if (currentTarget == null || cooldown > 0f) return;

        Vector2 muzzle = MuzzleResolver != null ? (Vector2)MuzzleResolver(currentTarget) : origin;
        Shoot(muzzle, currentTarget);
        cooldown = attackCooldown;
        Fired?.Invoke(this, currentTarget);
    }

    /// <summary>Tire sur la cible. Par défaut : un projectile qui la suit (zone si <see cref="SplashRadius"/> &gt; 0).</summary>
    protected virtual void Shoot(Vector2 origin, Combattant target)
    {
        // Rayon de zone nul : le tir ne blesse que sa cible.
        Projectile projectile = Projectile.Spawn(projectilePrefab, origin, target, attackDamage, projectileSpeed, SplashRadius, TeamId);
        if (projectile != null) OnProjectileSpawned(projectile);
    }

    public float GetProjectileSpeed() => projectileSpeed;

    /// <summary>Appelé à chaque tir, pour régler l'apparence du projectile.</summary>
    protected virtual void OnProjectileSpawned(Projectile projectile) { }

    protected override void FillBuildingStats(List<InfoLine> stats)
    {
        stats.Add(InfoLine.Stat(InfoIcon.AttackUnits, attackDamage));
        stats.Add(InfoLine.Stat(InfoIcon.Range, attackRange));
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Timer, "Un tir toutes les", InfoLine.Seconds(attackCooldown)));
        FillAttackPassives(passives);
        base.FillPassives(passives);
    }

    /// <summary>Passifs propres au tir : zone ou cible unique, angle mort.</summary>
    protected virtual void FillAttackPassives(List<InfoLine> passives)
    {
        if (SplashRadius > 0f) passives.Add(InfoLine.Passive(InfoIcon.Bomb, "Dégâts de zone à l'impact", InfoLine.Number(SplashRadius)));
        else passives.Add(InfoLine.Passive(InfoIcon.Target, "Vise une seule troupe à la fois"));
        if (MinRange > 0f) passives.Add(InfoLine.Passive(InfoIcon.Hidden, "Angle mort : ne tire pas à moins de", InfoLine.Number(MinRange)));
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nDégâts : " + attackDamage + " (" + GetDps().ToString("0.#") + "/s)";
        text += "\nPortée : " + attackRange.ToString("0.#");
        if (MinRange > 0f) text += " (angle mort : " + MinRange.ToString("0.#") + ")";
        if (SplashRadius > 0f) text += "\nZone : " + SplashRadius.ToString("0.#");
        return text;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(AimPoint, attackRange);
        if (MinRange > 0f) Gizmos.DrawWireSphere(AimPoint, MinRange);
    }
}
