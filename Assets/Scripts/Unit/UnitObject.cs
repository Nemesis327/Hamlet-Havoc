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
    [SerializeField] private float unitMoveSpeed;
    [SerializeField] private float unitRange;

    private int unitIdPlayer;   //A relier a l'id du joueur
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
    public float GetMoveSpeed()
    {
        return unitMoveSpeed;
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

    // INITIALISATION
    protected virtual void Start()
    {
        currentHp = unitHpMax;
    }

    // COMBAT
    public void TakeDamage(int damage)
    {
        currentHp -= damage;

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