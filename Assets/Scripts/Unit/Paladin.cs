using UnityEngine;

public class Paladin : UnitObject
{
    private Transform target;
    private float attackTimer;

    private void Update()
    {
        Behaviour();
    }

    public override void Behaviour()
    {
        // Pas de cible → on cherche
        if (target == null)
        {
            FindTarget();
            return;
        }

        float distance = Vector2.Distance(
            transform.position,
            target.position
        );

        // Trop loin → déplacement
        if (distance > GetRange())
        {
            MoveToTarget();
        }
        // À portée → attaque
        else
        {
            AttackTarget();
        }
    }

    //Code temporaire --> A voir si Tarik s'occupe du Find en plus du Move

    [System.Obsolete]
    private void FindTarget()
    {
        Targetable[] targets = FindObjectsByType<Targetable>(
            FindObjectsSortMode.None
        );

        float closestDistance = Mathf.Infinity;
        Targetable closestTarget = null;

        foreach (Targetable potentialTarget in targets)
        {
            // Ne pas se cibler lui-même
            if (potentialTarget.gameObject == gameObject)
                continue;

            float distance = Vector2.Distance(
                transform.position,
                potentialTarget.transform.position
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestTarget = potentialTarget;
            }
        }

        if (closestTarget != null)
        {
            target = closestTarget.transform;

            Debug.Log(
                GetName() + " cible : " +
                closestTarget.gameObject.name
            );
        }
    }

    private void MoveToTarget()
    {
        float distance = Vector2.Distance(
            transform.position,
            target.position
        );

        // On est suffisamment proche
        if (distance <= GetRange())
        {
            return;
        }

        // Direction vers la cible
        Vector2 direction = (
            target.position - transform.position
        ).normalized;

        // Déplacement
        transform.position +=
            (Vector3)(direction * GetSpeed() * Time.deltaTime);
    }

    private void AttackTarget()
    {
        // Le timer empêche d'attaquer à chaque frame
        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        Targetable targetObject =
            target.GetComponent<Targetable>();

        if (targetObject == null)
        {
            target = null;
            return;
        }

        int damage;

        // Dégâts différents selon le type de cible
        if (targetObject.IsBuilding())
        {
            damage = GetAtkOnBuilding();
        }
        else
        {
            damage = GetAtkOnEnemy();
        }

        //J'ai pas encore le système de PV des bâtiments/ennemis
        //C'est juste textuelle
        Debug.Log(
            GetName() + " attaque " +
            target.gameObject.name +
            " pour " + damage + " dégâts."
        );

        // Temps avant la prochaine attaque
        attackTimer = GetAtkSpeed();
    }
}