/// <summary>Flèche d'archer : projectile qui peut appliquer un effet à l'impact.</summary>
public class Arrow : Projectile
{
    private ArrowEffectType effectType;

    public void SetEffect(ArrowEffectType effect) => effectType = effect;

    protected override void OnHit(Combattant hit)
    {
        if (effectType == ArrowEffectType.None || hit == null || !hit.IsAlive) return;

        // Les bâtiments ne peuvent qu'être brûlés.
        if (hit.IsBuilding && effectType != ArrowEffectType.Burn) return;

        ArrowEffectHandler handler = hit.GetComponent<ArrowEffectHandler>();
        if (handler == null) handler = hit.gameObject.AddComponent<ArrowEffectHandler>();
        handler.ApplyEffect(effectType);
    }
}
