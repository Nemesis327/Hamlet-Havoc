public class Arrow : Projectile
{
    private ArrowEffectType effectType;

    public void SetEffect(ArrowEffectType effect)
    {
        effectType = effect;
    }

    protected override void OnHit(Combattant hit)
        //Rotation de la flèche
        Spinning();
    }

    private void Spinning()
    {
        if (effectType == ArrowEffectType.None)
            return;

        if (hit == null || !hit.IsAlive)
            return;

        // Les bâtiments ne peuvent recevoir que Burn.
        if (hit.IsBuilding && effectType != ArrowEffectType.Burn)
            return;

        ArrowEffectHandler handler =
            hit.GetComponent<ArrowEffectHandler>();

        if (handler == null)
            handler = hit.gameObject.AddComponent<ArrowEffectHandler>();

        handler.ApplyEffect(effectType);
    }
}