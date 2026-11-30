using UnityEngine;

public class Shuriken : MonoBehaviour
{
    private Transform target;
    private int damage;

    private void Awake() => UnitObject.RaiseSortingOrder(gameObject, UnitObject.ProjectileSortingOrder);

    public void Setup(Transform target, int damage)
    {
        this.target = target;
        this.damage = damage;
    }

    private void Update()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        Vector2 direction = (
            target.transform.position - transform.position
        ).normalized;

        transform.position +=
            (Vector3)(direction * 10f * Time.deltaTime);

        transform.Rotate(
            0f,
            0f,
            720 * Time.deltaTime
        );
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.transform != target)
            return;

        UnitObject unit = other.GetComponent<UnitObject>();

        if (unit != null)
        {
            unit.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        BuildingObject building =
            other.GetComponent<BuildingObject>();

        if (building != null)
        {
            building.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}