using UnityEngine;

/// <summary>
/// Bâtiment défensif : tire un projectile sur l'unité ennemie la plus proche à portée.
/// Le projectile part du centre du bâtiment et va jusqu'à sa cible.
/// </summary>
public class DefenseBuilding : BuildingObject
{
    [Header("Defense")]
    [SerializeField, Min(0)] private int attackDamage = 15;
    [Tooltip("Portée en cases, mesurée jusqu'au bord de la cible.")]
    [SerializeField, Min(0.1f)] private float attackRange = 5f;
    [Tooltip("Secondes entre deux tirs.")]
    [SerializeField, Min(0.1f)] private float attackCooldown = 1.25f;
    [Tooltip("Rayon des dégâts de zone à l'impact (0 = cible unique).")]
    [SerializeField, Min(0f)] private float splashRadius;
    [SerializeField] private Projectile projectilePrefab;
    [SerializeField, Min(0.1f)] private float projectileSpeed = 8f;

    /// <summary>Déclenché à chaque tir, avec la cible visée (pour l'animation).</summary>
    public event System.Action<Combatant> Fired;

    private float cooldown;
    private Combatant currentTarget;

    public override bool IsDefensive => true;
    public override string CategoryLabel => "Défense";

    public int GetAttackDamage() => attackDamage;
    public float GetAttackRange() => attackRange;
    public float GetAttackCooldown() => attackCooldown;
    public float GetSplashRadius() => splashRadius;
    public float GetDps() => attackDamage / attackCooldown;
    public void SetAttackDamage(int value) { if (value >= 0) attackDamage = value; }
    public void SetAttackRange(float value) { if (value > 0f) attackRange = value; }
    public void SetAttackCooldown(float value) { if (value > 0f) attackCooldown = value; }

    private void Update() => Behaviour();

    public override void Behaviour()
    {
        cooldown -= Time.deltaTime;

        Vector2 origin = AimPoint;
        bool targetStillValid = currentTarget != null && currentTarget.IsAlive && currentTarget.DistanceFrom(origin) <= attackRange;
        if (!targetStillValid)
            currentTarget = FindClosestEnemy(TeamId, origin, attackRange, c => !c.IsBuilding);

        if (currentTarget == null || cooldown > 0f) return;

        Projectile.Spawn(projectilePrefab, origin, currentTarget, attackDamage, projectileSpeed, splashRadius, TeamId);
        cooldown = attackCooldown;
        Fired?.Invoke(currentTarget);
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nDégâts : " + attackDamage + " (" + GetDps().ToString("0.#") + "/s)";
        text += "\nPortée : " + attackRange.ToString("0.#");
        if (splashRadius > 0f) text += "\nZone : " + splashRadius.ToString("0.#");
        return text;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(AimPoint, attackRange);
    }
}
