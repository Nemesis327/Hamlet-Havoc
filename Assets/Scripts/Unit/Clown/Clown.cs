using System.Collections.Generic;
using UnityEngine;

public class Clown : UnitObject
{
    [SerializeField] private Bombe bombePrefab;
    [SerializeField] private float explosionRadius = 2f;
    [SerializeField, Min(0.1f)] private float bombSpeed = 10f;

    protected override void Attack(Combattant attackTarget)
    {
        if (bombePrefab == null)
            return;

        Projectile projectile = Projectile.Spawn(
            bombePrefab,
            AimPoint,
            attackTarget,
            GetAtkOnEnemy(),
            bombSpeed,
            bombePrefab.ExplosionRadius,
            TeamId
        );

        if (projectile is Bombe bombe)
            bombe.SetDamageOnBuilding(GetAtkOnBuilding());
    }

    protected override void Die()
    {
        Explode();

        Destroy(gameObject);
    }

    private void Explode()
    {
        // Liste locale : une explosion peut en déclencher une autre.
        List<Combattant> hits = new List<Combattant>();
        FindEnemiesInRadius(TeamId, transform.position, explosionRadius, hits, c => c.IsTargetable);

        foreach (Combattant hit in hits)
            hit.TakeDamage(GetDamageAgainst(hit));

        Debug.Log(
            GetName() + " explose et inflige des dégâts autour de lui !"
        );
    }
}
