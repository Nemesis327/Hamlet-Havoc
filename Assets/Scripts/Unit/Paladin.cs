using UnityEngine;

/// <summary>Unité de corps à corps : frappe directement sa cible.</summary>
public class Paladin : UnitObject
{
    protected override void Attack(Combatant other)
    {
        other.TakeDamage(GetDamageAgainst(other));
    }
}
