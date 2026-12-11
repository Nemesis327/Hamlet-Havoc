using System.Collections.Generic;
using UnityEngine;

public class Paladin : UnitObject
{
    [Header("Posture défensive")]
    [SerializeField, Min(0f)] private float defensiveDelay = 1f;
    [SerializeField, Range(0f, 1f)] private float defensiveDamageReduction = 0.7f;

    [Header("Posture offensive")]
    [SerializeField, Min(0f)] private float offensiveRadius = 3f;
    [SerializeField] private int offensiveAttackBonus = 5;
    [SerializeField] private int offensiveArmorBonus = 2;

    [Header("Passif - Projectiles")]
    [SerializeField, Range(0f, 1f)] private float projectileDamageReduction = 0.3f;

    private bool isDefensiveStance;
    private float timeSinceLastAttack;

    protected override void Update()
    {
        if (IsDead())
            return;

        base.Update();

        timeSinceLastAttack += Time.deltaTime;

        if (!isDefensiveStance && timeSinceLastAttack >= defensiveDelay)
        {
            isDefensiveStance = true;

            Debug.Log(GetName() + " lève son bouclier !");
        }
    }

    protected override void Attack(Combattant attackTarget)
    {
        if (attackTarget == null || !attackTarget.IsAlive)
            return;

        // Attaquer désactive la posture défensive.
        isDefensiveStance = false;
        timeSinceLastAttack = 0f;

        int damage = GetDamageAgainst(attackTarget);

        // Bonus offensif selon le nombre de Paladins proches.
        damage += GetOffensiveAttackBonus();

        attackTarget.TakeDamage(damage);
    }

    public override void TakeProjectileDamage(int damage)
    {
        damage = Mathf.RoundToInt(
            damage * (1f - projectileDamageReduction)
        );

        TakeDamage(damage);
    }

    public override void TakeDamage(int damage)
    {
        if (damage <= 0)
            return;

        if (isDefensiveStance)
        {
            damage = Mathf.RoundToInt(
                damage * (1f - defensiveDamageReduction)
            );
        }

        // Bonus d'armure provenant des Paladins proches.
        damage -= GetOffensiveArmorBonus();
        damage = Mathf.Max(1, damage);

        base.TakeDamage(damage);
    }

    private int GetNearbyPaladinCount()
    {
        int count = 0;

        foreach (Combattant combattant in Combattant.All)
        {
            if (combattant == null ||
                combattant == this ||
                !combattant.IsAlive)
                continue;

            Paladin paladin = combattant as Paladin;

            if (paladin == null)
                continue;

            if (paladin.TeamId != TeamId)
                continue;

            if (paladin.DistanceFrom(AimPoint) <= offensiveRadius)
                count++;
        }

        return count;
    }

    private int GetOffensiveAttackBonus()
    {
        return GetNearbyPaladinCount() * offensiveAttackBonus;
    }

    private int GetOffensiveArmorBonus()
    {
        return GetNearbyPaladinCount() * offensiveArmorBonus;
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Shield, "Bouclier levé hors combat", "-" + InfoLine.Percent(defensiveDamageReduction)));
        passives.Add(InfoLine.Passive(InfoIcon.Armor, "Résiste aux projectiles", "-" + InfoLine.Percent(projectileDamageReduction)));
        passives.Add(InfoLine.Passive(InfoIcon.Buff, "Par Paladin proche : dégâts", "+" + offensiveAttackBonus));
        base.FillPassives(passives);
    }
}
