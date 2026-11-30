public class Paladin : UnitObject
{
    protected override void Attack(Combattant attackTarget)
    {
        attackTarget.TakeDamage(attackTarget.IsBuilding ? GetAtkOnBuilding() : GetAtkOnEnemy());
    }
}
