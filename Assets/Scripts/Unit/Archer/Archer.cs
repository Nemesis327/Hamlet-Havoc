using UnityEngine;

public class Archer : UnitObject
{
    [SerializeField] private Arrow arrowPrefab;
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
        Arrow arrow = Instantiate(
            arrowPrefab,
            transform.position,
            Quaternion.identity
        );

        arrow.Setup(
            GetAtkOnEnemy(),
            GetRandomEffect(),
            attackTarget.transform
        );
    }
}