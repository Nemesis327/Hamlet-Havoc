using UnityEngine;

public class Bombe : MonoBehaviour
{
    private int damage;
    private Transform target;
    private int teamId;

    [SerializeField] private float explosionRadius = 2f;

    private void Awake() => UnitObject.RaiseSortingOrder(gameObject, UnitObject.ProjectileSortingOrder);

    public void Setup(int damage, Transform target, int teamId)
    {
        this.damage = damage;
        this.target = target;
        this.teamId = teamId;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.transform != target)
            return;

        Explode();
    }

    private void Explode()
    {
        System.Collections.Generic.List<Combattant> hits = new System.Collections.Generic.List<Combattant>();
        Combattant.FindEnemiesInRadius(teamId, transform.position, explosionRadius, hits, c => c.IsTargetable);

        foreach (Combattant hit in hits)
            hit.TakeDamage(damage);

        Destroy(gameObject);
    }

    private void Update()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        Vector2 direction = (
            target.position - transform.position
        ).normalized;

        transform.position +=
            (Vector3)(direction * 10f * Time.deltaTime);

        transform.Rotate(
            0f,
            0f,
            720f * Time.deltaTime
        );
    }
}