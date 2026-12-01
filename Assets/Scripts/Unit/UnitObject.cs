using System.Collections;
using UnityEngine;

public abstract class UnitObject : Combattant
{
    [Header("Identity")]
    [SerializeField] private string unitName;
    [SerializeField, TextArea(2, 4)] private string description;
    [SerializeField] private Sprite unitSprite;
    [SerializeField] private int price;
    [SerializeField] private TargetType targetType;

    [Header("Stats")]
    [SerializeField] private int unitHpMax;
    [SerializeField] private int unitAtkOnEnemy;
    [SerializeField] private int unitAtkOnBuilding;
    [SerializeField] private float unitAtkSpeed;
    [SerializeField] private float unitMoveSpeed;
    [SerializeField] private float unitRange;
    [SerializeField] private int unitIdPlayer; // À relier à l'id d'un truc du joueur (donc plus serializefield)

    [Header("Mort")]
    [SerializeField] private float corpseDuration = 4f;
    private float moveSpeedMultiplier = 1f;
    private float atkSpeedMultiplier = 1f;
    private float atkMultiplier = 1f;
    private float hpMultiplier = 1f;
    private bool isBuffed = false;
    private bool isDead = false;
    private Coroutine deathCoroutine;
    public override int MaxHealth => unitHpMax;


    // GETTERS
    public string GetName()
    {
        return unitName;
    }
    public string GetDescription() { 
        return description; 
    }
    public Sprite GetSprite()
    {
        return unitSprite;
    }
    public int GetHpMax()
    {
        return Mathf.RoundToInt(unitHpMax * hpMultiplier);
    }
    public int GetHp()
    {
        return currentHp;
    }
    public int GetAtkOnEnemy()
    {
        return Mathf.RoundToInt(unitAtkOnEnemy * atkMultiplier);
    }
    public int GetAtkOnBuilding()
    {
        return Mathf.RoundToInt(unitAtkOnBuilding * atkMultiplier);
    }
    public float GetAtkSpeed()
    {
        return unitAtkSpeed * atkSpeedMultiplier;
    }
    public float GetMoveSpeed()
    {
        return unitMoveSpeed * moveSpeedMultiplier;
    }
    public float GetRange()
    {
        return unitRange;
    }
    public int GetPrice()
    {
        return price;
    }
    public float GetDpsOnEnemy()
    {
        return GetAtkOnEnemy() / GetAtkSpeed();
    }
    public float GetDpsOnBuilding()
    {
        return GetAtkOnBuilding() / GetAtkSpeed();
    }
    public TargetType GetTargetType()
    {
        return targetType;
    }
    public int GetUnitIdPlayer()
    {
        return unitIdPlayer;
    }
    public bool IsBuffed()
    {
        return isBuffed;
    }
    public bool IsDead()
    {
        return isDead;
    }

    // SETTERS
    public void SetName(string name)
    {
        this.unitName = name;
    }
    public void SetSprite(Sprite sprite)
    {
        this.unitSprite = sprite;
    }
    public void SetHpMax(int hpMax)
    {
        this.unitHpMax = (hpMax > 0) ? hpMax : this.unitHpMax;
    }
    public void SetHp(int hp)
    {
        if (hp >= 0 && hp <= unitHpMax)
            this.currentHp = hp;
    }
    public void SetAtkOnEnemy(int atk)
    {
        this.unitAtkOnEnemy = (atk > 0)
            ? atk : this.unitAtkOnEnemy;
    }
    public void SetAtkOnBuilding(int atk)
    {
        this.unitAtkOnBuilding = (atk > 0)
            ? atk : this.unitAtkOnBuilding;
    }
    public void SetAtkSpeed(float speed)
    {
        this.unitAtkSpeed = (speed > 0)
            ? speed : this.unitAtkSpeed;
    }
    public void SetSpeed(float speed)
    {
        this.unitMoveSpeed = (speed > 0)
            ? speed : this.unitMoveSpeed;
    }
    public void SetRange(float range)
    {
        this.unitRange = (range > 0)
            ? range : this.unitRange;
    }
    public void SetPrice(int price)
    {
        this.price = (price >= 0)
            ? price : this.price;
    }
    public void SetTargetType(TargetType targetType)
    {
        this.targetType = targetType;
    }
    public void SetMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier = multiplier;
    }
    public void SetAtkSpeedMultiplier(float multiplier)
    {
        atkSpeedMultiplier = multiplier;
    }
    public void SetAtkMultiplier(float multiplier)
    {
        atkMultiplier = multiplier;
    }
    public void SetHpMultiplier(float multiplier)
    {
        float hpPercentage = (float)currentHp / GetHpMax();

        hpMultiplier = multiplier;

        currentHp = Mathf.RoundToInt(
            GetHpMax() * hpPercentage
        );
    }
    public void SetBuffed(bool value)
    {
        isBuffed = value;
    }

    // DEPLACEMENT
    protected void MoveToTarget(Transform target)
    {
        float distance = Vector2.Distance(
            transform.position,
            target.position
        );

        if (distance <= GetRange())
        {
            return;
        }

        // Par défaut : ligne droite vers la cible (ancien comportement).
        Vector3 destination = target.position;

        // Si un calcul de trajet est dans la scène, on va vers son prochain point de passage.
        IPathfinder pathfinder = PathfinderLocator.Current;
        if (pathfinder != null && pathfinder.TryGetNextWaypoint(this, target, out Vector3 waypoint))
        {
            destination = waypoint;
        }

        destination.z = transform.position.z;
        transform.position = Vector3.MoveTowards(
            transform.position,
            destination,
            GetMoveSpeed() * Time.deltaTime
        );
    }

    public void AddMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier *= multiplier;
    }
    public void RemoveMoveSpeedMultiplier(float multiplier)
    {
        moveSpeedMultiplier /= multiplier;
    }

    public void AddAtkSpeedMultiplier(float multiplier)
    {
        atkSpeedMultiplier *= multiplier;
    }
    public void RemoveAtkSpeedMultiplier(float multiplier)
    {
        atkSpeedMultiplier /= multiplier;
    }

    // COMBAT
    protected GameObject FindClosestEnemyTarget()
    {
        GameObject closestTarget = null;
        float closestDistance = Mathf.Infinity;

        // Cherche les unités ennemies
        if (targetType == TargetType.Unit || targetType == TargetType.Both)
        {
            UnitObject[] units = FindObjectsByType<UnitObject>();

            foreach (UnitObject unit in units)
            {
                // Ne se cible pas lui-même
                if (unit == this)
                    continue;

                // Ne cible pas les morts
                if (unit.IsDead())
                    continue;

                // Même joueur = allié
                if (unit.GetUnitIdPlayer() == GetUnitIdPlayer())
                    continue;

                float distance = Vector2.Distance(
                    transform.position,
                    unit.transform.position
                );

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestTarget = unit.gameObject;
                }
            }
        }

        // Cherche les bâtiments ennemis
        if (targetType == TargetType.Building || targetType == TargetType.Both)
        {
            // Avec le calcul de trajet : le plus proche EN MARCHE (contourne les murs).
            IPathfinder pathfinder = PathfinderLocator.Current;
            BuildingObject byPath = pathfinder != null
                ? pathfinder.FindClosestBuildingByPath(this, false)
                : null;

            if (byPath != null)
            {
                float distance = Vector2.Distance(
                    transform.position,
                    byPath.transform.position
                );

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestTarget = byPath.gameObject;
                }
            }
            else
            {
                // Sans calcul de trajet : ancien comportement (vol d'oiseau).
                BuildingObject[] buildings = FindObjectsByType<BuildingObject>();

                foreach (BuildingObject building in buildings)
                {
                    float distance = Vector2.Distance(
                        transform.position,
                        building.transform.position
                    );

                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        closestTarget = building.gameObject;
                    }
                }
            }
        }

        return closestTarget;
    }
    protected override void Die()
    {
        if (isDead)
            return;

        isDead = true;

        deathCoroutine = StartCoroutine(DeathCoroutine());
    }
    private IEnumerator DeathCoroutine()
    {
        yield return new WaitForSeconds(corpseDuration);

        Destroy(gameObject);
    }
    public void Revive(int health)
    {
        if (!isDead)
            return;

        if (deathCoroutine != null)
        {
            StopCoroutine(deathCoroutine);
            deathCoroutine = null;
        }

        isDead = false;

        currentHp = Mathf.Min(health, GetHpMax());

        Debug.Log(
            GetName() + " est ressuscité avec " +
            currentHp + " PV !"
        );
    }

    // COMPORTEMENT
    public abstract void Behaviour();
}