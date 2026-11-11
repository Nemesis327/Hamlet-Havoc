using UnityEditor.Profiling.Memory.Experimental;
using UnityEngine;

public abstract class UnitObject : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string unitName;
    [SerializeField] private Sprite unitSprite;
    [SerializeField] private int price;

    [Header("Stats")]
    [SerializeField] private int unitHpMax;
    [SerializeField] private int unitAtkOnEnemy;
    [SerializeField] private int unitAtkOnBuilding;
    [SerializeField] private float unitAtkSpeed;
    [SerializeField] private float unitSpeed;
    [SerializeField] private float unitRange;
    
    private GameObject target;
    private int currentHp;

    // GETTERS
    public string GetName()
    {
        return unitName;
    }
    public Sprite GetSprite()
    {
        return unitSprite;
    }
    public int GetHpMax()
    {
        return unitHpMax;
    }
    public int GetHp()
    {
        return currentHp;
    }
    public int GetAtkOnEnemy()
    {
        return unitAtkOnEnemy;
    }
    public int GetAtkOnBuilding()
    {
        return unitAtkOnBuilding;
    }
    public float GetAtkSpeed()
    {
        return unitAtkSpeed;
    }
    public float GetSpeed()
    {
        return unitSpeed;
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
        return unitAtkOnEnemy / unitAtkSpeed;
    }
    public float GetDpsOnBuilding()
    {
        return unitAtkOnBuilding / unitAtkSpeed;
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
        if(hp >= 0 && hp <= unitHpMax)
            this.currentHp = hp;
    }
    public void SetAtkOnEnemy(int atk)
    {
        this.unitAtkOnEnemy = (atk > 0)
            ? atk: this.unitAtkOnEnemy;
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
        this.unitSpeed = (speed > 0)
            ? speed : this.unitSpeed;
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

    // INITIALISATION
    protected virtual void Start()
    {
        currentHp = unitHpMax;
    }

    // COMBAT
    public void TakeDamage(int damage)
    {
        currentHp -= (damage > 0) ? damage : 0;

        if (currentHp <= 0)
        {
            currentHp = 0;
            Die();
        }
    }

    protected virtual void Die()
    {
        Destroy(gameObject);
    }

    // COMPORTEMENT
    public abstract void Behaviour();
}