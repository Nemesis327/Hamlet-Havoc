using UnityEngine;

public class Paladin : UnitObject
{
    private BuildingObject target;
    private float attackTimer;

    private void Update()
    {
        Behaviour();
    }

    public override void Behaviour()
    {
        // Pas de cible : on en cherche une
        if (target == null)
        {
            FindTarget();
            return;
        }

        // Distance entre le Paladin et le bâtiment
        float distance = Vector2.Distance(
            transform.position,
            target.transform.position
        );

        // On est à portée
        if (distance <= GetRange())
        {
            AttackTarget();
        } else
        {
            MoveToTarget();
        }
    }

    [System.Obsolete]
    private void FindTarget()
    {
        BuildingObject[] buildings =
            FindObjectsByType<BuildingObject>(
                FindObjectsSortMode.None
            );

        float closestDistance = Mathf.Infinity;
        BuildingObject closestBuilding = null;

        foreach (BuildingObject building in buildings)
        {
            float distance = Vector2.Distance(
                transform.position,
                building.transform.position
            );

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestBuilding = building;
            }
        }

        if (closestBuilding != null)
        {
            target = closestBuilding;

            Debug.Log(
                GetName() + " cible : " +
                target.GetName()
            );
        }
    }

    private void MoveToTarget()
    {
        float distance = Vector2.Distance(
            transform.position,
            target.transform.position
        );

        // On est suffisamment proche
        if (distance <= GetRange())
        {
            return;
        }

        // Direction vers la cible
        Vector2 direction = (
            target.transform.position - transform.position
        ).normalized;

        // Déplacement
        transform.position +=
            (Vector3)(direction * GetMoveSpeed() * Time.deltaTime);
    }

    private void AttackTarget()
    {
        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        //faire que selon le type de target, la bonne methode de degat soit appliqué

        target.TakeDamage(GetAtkOnBuilding());  //Phase de test sur building

        Debug.Log(
            GetName() + " attaque " +
            target.GetName() +
            " pour " +
            GetAtkOnBuilding() +
            " dégâts."
        );

        attackTimer = GetAtkSpeed();
    }
}