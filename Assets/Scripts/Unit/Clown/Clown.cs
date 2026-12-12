using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Clown : UnitObject
{
    [Header("Attaque")]
    [SerializeField] private Bombe bombePrefab;
    [SerializeField, Min(0.1f)] private float bombSpeed = 10f;

    [Header("Provocation")]
    [SerializeField] private float tauntRadius = 4f;
    [SerializeField] private float tauntDuration = 5f;
    [SerializeField] private float tauntCooldown = 10f;

    private float tauntTimer;

    protected override void Attack(Combattant attackTarget)
    {
        if (bombePrefab == null || attackTarget == null)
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

    protected override void Update()
    {
        base.Update();

        if (IsDead())
            return;

        tauntTimer -= Time.deltaTime;

        if (tauntTimer <= 0f)
        {
            TauntEnemies();
            tauntTimer = tauntCooldown;
        }
    }

    private void TauntEnemies()
    {
        foreach (Combattant combattant in Combattant.All)
        {
            if (combattant == null ||
                combattant == this ||
                !combattant.IsAlive ||
                combattant.TeamId == TeamId)
            {
                continue;
            }

            UnitObject enemy = combattant as UnitObject;

            if (enemy == null)
                continue;

            if (enemy.DistanceFrom(AimPoint) <= tauntRadius)
                enemy.SetTauntedTarget(this);
        }

        Debug.Log(
            GetName() +
            " provoque les ennemis proches !"
        );

        StartCoroutine(RemoveTauntAfterDuration());
    }

    private IEnumerator RemoveTauntAfterDuration()
    {
        yield return new WaitForSeconds(tauntDuration);

        foreach (Combattant combattant in Combattant.All)
        {
            if (combattant == null)
                continue;

            UnitObject enemy = combattant as UnitObject;

            if (enemy == null)
                continue;

            if (enemy.GetTauntedTarget() == this)
                enemy.ClearTauntedTarget();
        }
    }

    protected override void Die()
    {
        // Retire les taunts qui pointent vers le Clown.
        foreach (Combattant combattant in Combattant.All)
        {
            if (combattant == null)
                continue;

            UnitObject enemy = combattant as UnitObject;

            if (enemy != null &&
                enemy.GetTauntedTarget() == this)
            {
                enemy.ClearTauntedTarget();
            }
        }

        // Explosion à la mort.
        List<Combattant> hits = new List<Combattant>();

        Combattant.FindEnemiesInRadius(
            TeamId,
            AimPoint,
            bombePrefab != null ? bombePrefab.ExplosionRadius : 2f,
            hits,
            c => c.IsTargetable && !(c is TrapBuilding)
        );

        foreach (Combattant hit in hits)
            hit.TakeDamage(GetDamageAgainst(hit));

        Debug.Log(GetName() + " explose en mourant !");

        base.Die();
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        if (bombePrefab != null)
            passives.Add(InfoLine.Passive(InfoIcon.Bomb, "Bombes qui explosent en zone", InfoLine.Number(bombePrefab.ExplosionRadius) + " cases"));
        passives.Add(InfoLine.Passive(InfoIcon.Taunt, "Attire les ennemis proches", InfoLine.Seconds(tauntDuration)));
        base.FillPassives(passives);
    }
}
