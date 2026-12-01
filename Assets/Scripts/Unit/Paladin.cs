public class Paladin : UnitObject
{
    protected override void Attack(Combattant attackTarget)
    {
        attackTarget.TakeDamage(GetDamageAgainst(attackTarget));
    }
}
