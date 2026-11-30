using System.Collections.Generic;
using UnityEngine;

public class Clown : UnitObject
{
    [SerializeField] private Bombe bombePrefab;
    [SerializeField] private float explosionRadius = 2f;

    protected override void Attack(Combattant attackTarget)
    {
        Bombe bombe = Instantiate(
            bombePrefab,
            transform.position,
            Quaternion.identity
        );

        bombe.Setup(
            GetAtkOnEnemy(),
            attackTarget.transform,
            TeamId
        );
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
            hit.TakeDamage(hit.IsBuilding ? GetAtkOnBuilding() : GetAtkOnEnemy());

        Debug.Log(
            GetName() + " explose et inflige des dégâts autour de lui !"
        );
    }
}
