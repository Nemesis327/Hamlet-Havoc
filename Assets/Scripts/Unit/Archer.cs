using UnityEngine;

/// <summary>
/// Unité à distance : tire une flèche qui part de l'archer et va jusqu'à sa cible.
/// Chaque flèche a une chance d'appliquer un effet (poison, brûlure, paralysie).
/// </summary>
public class Archer : UnitObject
{
    [SerializeField] private Arrow arrowPrefab;
    [SerializeField, Min(0.1f)] private float arrowSpeed = 10f;
    [Tooltip("Chance (en %) qu'une flèche applique un effet.")]
    [SerializeField, Range(0f, 100f)] private float effectChance = 30f;
    [Tooltip("Répartition des effets quand il y en a un (en %).")]
    [SerializeField] private float poisonChance = 33.3f;
    [SerializeField] private float burnChance = 33.4f;
    [SerializeField] private float paralysisChance = 33.3f;

    protected override void Attack(Combatant other)
    {
        Projectile projectile = Projectile.Spawn(arrowPrefab, AimPoint, other, GetDamageAgainst(other), arrowSpeed, 0f, TeamId);
        if (projectile is Arrow arrow)
            arrow.SetEffect(GetRandomEffect());
    }

    private ArrowEffectType GetRandomEffect()
    {
        if (Random.Range(0f, 100f) >= effectChance)
            return ArrowEffectType.None;

        float total = poisonChance + burnChance + paralysisChance;
        if (total <= 0f) return ArrowEffectType.None;

        float roll = Random.Range(0f, total);
        if (roll < poisonChance) return ArrowEffectType.Poison;
        if (roll < poisonChance + burnChance) return ArrowEffectType.Burn;
        return ArrowEffectType.Paralysis;
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription() + "\nEffet : " + effectChance.ToString("0") + "% (poison, feu, paralysie)";
    }
}
