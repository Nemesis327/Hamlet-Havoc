using UnityEngine;

public class Bombe : MonoBehaviour
{
    private int damage;
    private Transform target;
    private int playerId;

    [SerializeField] private float explosionRadius = 2f;

    public void Setup(int damage, Transform target, int playerId)
    {
        this.damage = damage;
        this.target = target;
        this.playerId = playerId;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.transform != target)
            return;

        Explode();
    }

    private void Explode()
    {
        UnitObject[] units = FindObjectsByType<UnitObject>();

        foreach (UnitObject unit in units)
        {
            if (unit.GetUnitIdPlayer() == playerId)
                continue;

            float distance = Vector2.Distance(
                transform.position,
                unit.transform.position
            );

            if (distance <= explosionRadius)
            {
                unit.TakeDamage(damage);
            }
        }

        BuildingObject[] buildings =
            FindObjectsByType<BuildingObject>();

        foreach (BuildingObject building in buildings)
        {
            float distance = Vector2.Distance(
                transform.position,
                building.transform.position
            );

            if (distance <= explosionRadius)
            {
                building.TakeDamage(damage);
            }
        }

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