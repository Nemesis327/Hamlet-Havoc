using System.Collections.Generic;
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
        if (Random.Range(0f, 100f) > effectChance)
            return ArrowEffectType.None;

        float roll = Random.Range(0f, 100f);

        if (roll < poisonChance)
            return ArrowEffectType.Poison;

        roll -= poisonChance;

        if (roll < burnChance)
            return ArrowEffectType.Burn;

        roll -= burnChance;

        if (roll < paralysisChance)
            return ArrowEffectType.Paralysis;

        return ArrowEffectType.None;
    }

    protected override void Attack(Combattant attackTarget)
    {
        if (attackTarget == null || !attackTarget.IsAlive)
            return;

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

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Effect, "Flèche à effet : poison, feu, paralysie", InfoLine.Number(effectChance) + " %"));
        base.FillPassives(passives);
    }

    public override string GetStatsDescription()
    {
        return base.GetStatsDescription()
               + "\nEffet : "
               + effectChance.ToString("0")
               + "% (poison, feu, paralysie)";
    }
}