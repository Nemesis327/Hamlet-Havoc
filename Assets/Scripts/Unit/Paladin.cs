using UnityEngine;

public class Paladin : UnitObject
{
    protected override void Attack(Combattant attackTarget)
    {
        if (attackTarget == null || !attackTarget.IsAlive)
            return;

        attackTarget.TakeDamage(
            GetDamageAgainst(attackTarget)
        );
    }
}