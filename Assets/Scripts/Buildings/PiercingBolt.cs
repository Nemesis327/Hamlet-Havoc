using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Carreau de la Baliste magique : file en ligne droite vers le point visé et continue jusqu'au bout de sa course.
/// Il blesse une fois chaque troupe ennemie qu'il traverse (rayon <see cref="hitRadius"/>), sans s'arrêter.
/// Il ne suit pas sa cible : une troupe qui s'écarte à temps l'évite.
/// </summary>
public class PiercingBolt : MonoBehaviour
{
    private readonly HashSet<Combattant> alreadyHit = new HashSet<Combattant>();
    private static readonly List<Combattant> candidates = new List<Combattant>();

    private Vector3 direction;
    private float speed;
    private float remaining;
    private float hitRadius;
    private int damage;
    private int teamId;

    /// <summary>Nombre de troupes déjà transpercées.</summary>
    public int HitCount => alreadyHit.Count;

    /// <summary>
    /// Lance un carreau de <paramref name="from"/> vers <paramref name="towards"/>, sur <paramref name="distance"/> cases.
    /// <paramref name="sprite"/> pointe vers la droite (un trait lumineux par défaut).
    /// </summary>
    public static PiercingBolt Spawn(Sprite sprite, Color tint, Vector3 from, Vector3 towards, float distance,
        int damage, float speed, float hitRadius, int teamId)
    {
        from.z = 0f;
        towards.z = 0f;
        Vector3 direction = towards - from;
        if (direction.sqrMagnitude < 0.0001f) direction = Vector3.right;
        direction.Normalize();

        GameObject go = new GameObject("Carreau");
        go.transform.position = from;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sortingOrder = 40;
        if (sprite != null)
        {
            spriteRenderer.sprite = sprite;
        }
        else
        {
            spriteRenderer.sprite = SpriteFactory.Square;
            spriteRenderer.color = tint;
            go.transform.localScale = new Vector3(0.7f, 0.12f, 1f);
        }

        PiercingBolt bolt = go.AddComponent<PiercingBolt>();
        bolt.direction = direction;
        bolt.speed = Mathf.Max(0.1f, speed);
        bolt.remaining = Mathf.Max(0.1f, distance);
        bolt.hitRadius = Mathf.Max(0.05f, hitRadius);
        bolt.damage = damage;
        bolt.teamId = teamId;
        bolt.HitAround(from);
        return bolt;
    }

    private void Update()
    {
        // Fin de l'attaque : les tirs en vol ne doivent pas abîmer le village restauré.
        if (!CombatState.IsActive)
        {
            Destroy(gameObject);
            return;
        }

        float step = Mathf.Min(speed * Time.deltaTime, remaining);
        // On avance par petits pas pour ne traverser personne sans le toucher, même à grande vitesse.
        int substeps = Mathf.Max(1, Mathf.CeilToInt(step / (hitRadius * 0.5f)));
        for (int i = 0; i < substeps; i++)
        {
            transform.position += direction * (step / substeps);
            HitAround(transform.position);
        }

        remaining -= step;
        if (remaining <= 0f) Destroy(gameObject);
    }

    private void HitAround(Vector2 position)
    {
        Combattant.FindEnemiesInRadius(teamId, position, hitRadius, candidates, c => !c.IsBuilding && c.IsTargetable);
        foreach (Combattant hit in candidates)
        {
            if (!alreadyHit.Add(hit)) continue;
            hit.TakeProjectileDamage(damage);
        }
    }
}
