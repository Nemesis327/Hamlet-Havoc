using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Piège (ex. bombe) : invisible pour l'IA adverse, il explose quand une unité ennemie
/// s'approche, inflige des dégâts de zone puis disparaît.
/// </summary>
public class TrapBuilding : BuildingObject
{
    [Header("Trap")]
    [SerializeField, Min(0)] private int explosionDamage = 40;
    [Tooltip("Distance à laquelle une unité ennemie déclenche le piège.")]
    [SerializeField, Min(0.1f)] private float triggerRadius = 1f;
    [Tooltip("Rayon des dégâts de l'explosion.")]
    [SerializeField, Min(0.1f)] private float explosionRadius = 1.5f;
    [Tooltip("Délai entre le déclenchement et l'explosion.")]
    [SerializeField, Min(0f)] private float fuseDelay = 0.4f;

    private static readonly List<Combattant> hits = new List<Combattant>();
    private float fuseTimer = -1f;

    public override bool IsTargetable => false;
    public override string CategoryLabel => "Piège";

    public int GetExplosionDamage() => explosionDamage;
    public float GetTriggerRadius() => triggerRadius;
    public float GetExplosionRadius() => explosionRadius;

    private void Update() => Behaviour();

    public override void Behaviour()
    {
        Vector2 center = AimPoint;
        if (fuseTimer < 0f)
        {
            if (FindClosestEnemy(TeamId, center, triggerRadius, c => !c.IsBuilding) != null)
                fuseTimer = fuseDelay;
            return;
        }

        fuseTimer -= Time.deltaTime;
        if (fuseTimer > 0f) return;

        FindEnemiesInRadius(TeamId, center, explosionRadius, hits, c => !c.IsBuilding);
        foreach (Combattant hit in hits)
            hit.TakeDamage(explosionDamage);

        ImpactEffect.Play(center, explosionRadius, new Color(1f, 0.55f, 0.1f, 0.8f));
        // Un piège qui explose n'est pas "détruit par l'ennemi" : pas de score.
        Destroy(gameObject);
    }

    public override string GetStatsDescription()
    {
        string text = "Dégâts : " + explosionDamage;
        text += "\nDéclenchement : " + triggerRadius.ToString("0.#");
        text += "\nZone : " + explosionRadius.ToString("0.#");
        text += "\nUsage unique, invisible";
        return text;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(AimPoint, triggerRadius);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(AimPoint, explosionRadius);
    }
}
