using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bâtiment défensif : tire un projectile sur l'unité ennemie la plus proche à portée.
/// Le projectile part du centre du bâtiment, va jusqu'à sa cible et ne blesse qu'elle.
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

    public override bool IsDefensive => true;
    public override string CategoryLabel => "Défense";

    public int GetAttackDamage() => attackDamage;
    public float GetAttackRange() => attackRange;
    public float GetAttackCooldown() => attackCooldown;
    public float GetDps() => attackDamage / attackCooldown;
    public void SetAttackDamage(int value) { if (value >= 0) attackDamage = value; }
    public void SetAttackRange(float value) { if (value > 0f) attackRange = value; }
    public void SetAttackCooldown(float value) { if (value > 0f) attackCooldown = value; }

    private void Update()
    {
        if (CombatState.IsActive && IsAlive) Behaviour();
    }

    public override void Behaviour()
    {
        cooldown -= Time.deltaTime;

        Vector2 origin = AimPoint;
        bool targetStillValid = currentTarget != null && currentTarget.IsAlive && currentTarget.DistanceFrom(origin) <= attackRange;
        if (!targetStillValid)
            currentTarget = FindClosestEnemy(TeamId, origin, attackRange, c => !c.IsBuilding);

        if (currentTarget == null || cooldown > 0f) return;

        // Rayon de zone nul : le tir ne blesse que sa cible.
        Projectile.Spawn(projectilePrefab, origin, currentTarget, attackDamage, projectileSpeed, 0f, TeamId);
        cooldown = attackCooldown;
    }

    protected override void FillBuildingStats(List<InfoLine> stats)
    {
        stats.Add(InfoLine.Stat(InfoIcon.AttackUnits, attackDamage));
        stats.Add(InfoLine.Stat(InfoIcon.Range, attackRange));
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Timer, "Un tir toutes les", InfoLine.Seconds(attackCooldown)));
        passives.Add(InfoLine.Passive(InfoIcon.Target, "Vise une seule troupe à la fois"));
        base.FillPassives(passives);
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nDégâts : " + attackDamage + " (" + GetDps().ToString("0.#") + "/s)";
        text += "\nPortée : " + attackRange.ToString("0.#");
        return text;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(AimPoint, attackRange);
    }
}
