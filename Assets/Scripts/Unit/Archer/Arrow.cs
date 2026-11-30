using UnityEngine;

public class Arrow : MonoBehaviour
{
    private int damage;
    private ArrowEffectType effectType;
    private Transform target;

    private void Awake() => UnitObject.RaiseSortingOrder(gameObject, UnitObject.ProjectileSortingOrder);

    public void Setup(int damage, ArrowEffectType effectType, Transform target)
    {
        this.damage = damage;
        this.effectType = effectType;
        this.target = target;

        //Rotation de la flèche
        Spinning();
    }

    private void Spinning()
    {
        Vector2 dir = target.position - transform.position;

        Quaternion rot = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1);
        rot.x = 0;
        rot.y = 0;

        transform.rotation = rot;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.transform != target)
            return;

        UnitObject unit = other.GetComponent<UnitObject>();

        if (unit != null)
        {
            unit.TakeDamage(damage);
            ApplyEffect(other.gameObject);

            Destroy(gameObject);
            return;
        }

        BuildingObject building = other.GetComponent<BuildingObject>();

        if (building != null)
        {
            building.TakeDamage(damage);
            ApplyEffect(other.gameObject);

            Destroy(gameObject);
        }
    }

    private void ApplyEffect(GameObject target)
    {
        ArrowEffectHandler handler =
            target.GetComponent<ArrowEffectHandler>();

        if (handler == null)
        {
            handler = target.AddComponent<ArrowEffectHandler>();
        }

        if (target.GetComponent<BuildingObject>() != null &&
            effectType != ArrowEffectType.Burn)
        {
            return;
        }

        handler.ApplyEffect(effectType);
    }

    private void Update()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = Vector2.MoveTowards(
            transform.position,
            target.position,
            10f * Time.deltaTime
        );
    }
}