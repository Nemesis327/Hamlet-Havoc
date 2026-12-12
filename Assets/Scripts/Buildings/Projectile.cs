using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Projectile générique (boulet, flèche...). Il part du point de tir, suit le centre de sa cible
/// et applique les dégâts à l'arrivée (pas besoin de collider ni de Rigidbody).
/// Si la cible meurt en vol, il termine sa course jusqu'à la dernière position connue.
/// </summary>
public class Projectile : MonoBehaviour
{
    private const float HitDistance = 0.08f;
    private const float MaxLifetime = 8f;

    [Tooltip("Rotation du sprite pour qu'il pointe vers la droite (0 si le sprite regarde déjà à droite).")]
    [SerializeField] private float spriteAngleOffset;
    [SerializeField] private bool rotateTowardsTarget = true;
    [Tooltip("Hauteur de la courbe (0 = tir tendu). Donne un effet de tir en cloche.")]
    [SerializeField, Min(0f)] private float arcHeight;
    [Tooltip("Couleur de l'onde des dégâts de zone.")]
    [SerializeField] private Color impactColor = new Color(1f, 0.8f, 0.3f, 0.6f);

    private static readonly List<Combattant> splashHits = new List<Combattant>();

    private Combattant target;
    private Vector3 lastTargetPosition;
    private Vector3 startPosition;
    private Vector3 groundPosition;
    private int damage;
    private float speed;
    private float splashRadius;
    private int teamId;
    private float lifetime;
    private float traveled;

    protected Combattant Target => target;
    public float ArcHeight => arcHeight;
    public float SplashRadius => splashRadius;

    /// <summary>Hauteur de la courbe du tir (0 = tir tendu).</summary>
    public void SetArcHeight(float height) => arcHeight = Mathf.Max(0f, height);
    public void SetImpactColor(Color color) => impactColor = color;
    protected int TeamId => teamId;

    /// <summary>
    /// Crée un projectile à <paramref name="from"/> qui ira jusqu'à <paramref name="target"/>.
    /// Si <paramref name="prefab"/> est vide, un boulet par défaut est généré.
    /// </summary>
    public static Projectile Spawn(Projectile prefab, Vector3 from, Combattant target, int damage, float speed, float splashRadius, int teamId)
    {
        if (target == null) return null;
        from.z = 0f;

        Projectile projectile = prefab != null
            ? Instantiate(prefab, from, Quaternion.identity)
            : CreateDefault(from);

        projectile.Launch(target, damage, speed, splashRadius, teamId);
        return projectile;
    }

    private static Projectile CreateDefault(Vector3 position)
    {
        GameObject go = new GameObject("Projectile");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 0.3f;
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = SpriteFactory.Circle;
        renderer.color = new Color(0.15f, 0.15f, 0.18f);
        renderer.sortingOrder = 40;
        Projectile projectile = go.AddComponent<Projectile>();
        projectile.rotateTowardsTarget = false;
        return projectile;
    }

    public void Launch(Combattant newTarget, int newDamage, float newSpeed, float newSplashRadius, int newTeamId)
    {
        target = newTarget;
        damage = newDamage;
        speed = Mathf.Max(0.1f, newSpeed);
        splashRadius = Mathf.Max(0f, newSplashRadius);
        teamId = newTeamId;
        startPosition = transform.position;
        groundPosition = startPosition;
        lastTargetPosition = target != null ? target.AimPoint : startPosition;
        lastTargetPosition.z = 0f;

        foreach (SpriteRenderer spriteRenderer in GetComponentsInChildren<SpriteRenderer>())
            spriteRenderer.sortingOrder = Mathf.Max(spriteRenderer.sortingOrder, 40);

        FaceDirection(lastTargetPosition - startPosition);
    }

    private void Update()
    {
        // Fin de l'attaque : les tirs en vol ne doivent pas abîmer le village restauré.
        if (!CombatState.IsActive)
        {
            Destroy(gameObject);
            return;
        }

        lifetime += Time.deltaTime;
        if (lifetime > MaxLifetime)
        {
            Destroy(gameObject);
            return;
        }

        if (target != null && target.IsAlive)
        {
            lastTargetPosition = target.AimPoint;
            lastTargetPosition.z = 0f;
        }

        // On avance "au sol" puis on ajoute la hauteur de l'arc pour l'affichage.
        Vector3 previous = transform.position;
        float step = speed * Time.deltaTime;
        groundPosition = Vector3.MoveTowards(groundPosition, lastTargetPosition, step);
        traveled += step;

        float total = traveled + Vector3.Distance(groundPosition, lastTargetPosition);
        float progress = total > 0f ? traveled / total : 1f;
        float height = arcHeight * 4f * progress * (1f - progress);
        transform.position = groundPosition + Vector3.up * height;

        FaceDirection(transform.position - previous);

        if (Vector3.Distance(groundPosition, lastTargetPosition) <= HitDistance)
            Impact();
    }

    private void FaceDirection(Vector3 direction)
    {
        if (!rotateTowardsTarget || direction.sqrMagnitude < 0.000001f) return;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + spriteAngleOffset;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Impact()
    {
        if (splashRadius > 0f)
        {
            Combattant.FindEnemiesInRadius(
                teamId,
                lastTargetPosition,
                splashRadius,
                splashHits,
                c => c.IsTargetable && !(c is TrapBuilding)
            );

            foreach (Combattant hit in splashHits)
            {
                hit.TakeProjectileDamage(GetDamageAgainst(hit));
                OnHit(hit);
            }

            ImpactEffect.Play(lastTargetPosition, splashRadius, impactColor);
        }
        else if (target != null && target.IsAlive)
        {
            Combattant hit = target;

            hit.TakeProjectileDamage(GetDamageAgainst(hit));
            OnHit(hit);
        }

        Destroy(gameObject);
    }

    /// <summary>Dégâts infligés à ce combattant. À redéfinir s'ils dépendent de la cible.</summary>
    protected virtual int GetDamageAgainst(Combattant hit) => damage;

    /// <summary>Appelé pour chaque combattant touché (après les dégâts). Sert aux effets spéciaux.</summary>
    protected virtual void OnHit(Combattant hit) { }
}
