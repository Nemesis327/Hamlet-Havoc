/// <summary>Flèche d'archer : projectile qui peut appliquer un effet à l'impact.</summary>
public class Arrow : Projectile
{
    private ArrowEffectType effectType;

    public void SetEffect(ArrowEffectType effect) => effectType = effect;

    protected override void OnHit(Combatant hit)
    {
        if (effectType == ArrowEffectType.None || hit == null || !hit.IsAlive) return;

        // Les bâtiments ne peuvent qu'être brûlés.
        if (hit.IsBuilding && effectType != ArrowEffectType.Burn) return;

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
}
