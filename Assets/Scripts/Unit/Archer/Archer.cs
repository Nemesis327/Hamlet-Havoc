using UnityEngine;

public class Archer : UnitObject
{
    [SerializeField] private Arrow arrowPrefab;
    [SerializeField, Min(0.1f)] private float arrowSpeed = 10f;
    [SerializeField] private float effectChance = 30f;
    [SerializeField] private float poisonChance = 33.3f;
    [SerializeField] private float burnChance = 33.4f;
    [SerializeField] private float paralysisChance = 33.3f;

    private ArrowEffectType GetRandomEffect()
    {
        float random = Random.Range(0f, 100f);

        if (random >= effectChance)
        {
            return ArrowEffectType.None;
        }

        float effectRandom = Random.Range(0f, 100f);
        float total = 0f;

        total += poisonChance;

        if (effectRandom < total)
        {
            return ArrowEffectType.Poison;
        }

        total += burnChance;

        if (effectRandom < total)
        {
            return ArrowEffectType.Burn;
        }

        total += paralysisChance;

        if (effectRandom < total)
        {
            return ArrowEffectType.Paralysis;
        }

        return ArrowEffectType.None;
    }

    protected override void Attack(Combattant attackTarget)
    {
        Projectile projectile = Projectile.Spawn(
            arrowPrefab,
            AimPoint,
            attackTarget,
            GetDamageAgainst(attackTarget),
            arrowSpeed,
            0f,
            TeamId
        );

        if (projectile is Arrow arrow)
            arrow.SetEffect(GetRandomEffect());
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription() + "\nEffet : " + effectChance.ToString("0") + "% (poison, feu, paralysie)";
    }
}