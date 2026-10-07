using UnityEngine;
    

public abstract class buildingObject : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string buldingName;
    [SerializeField] private Sprite buldingSprite;
    [SerializeField] private int price;

    [Header("Stats")]
    [SerializeField] private int buldingHpMax;
    [SerializeField] private int buldingAtkOnEnemy;
    [SerializeField] private float buldingAtkSpeed;
    [SerializeField] private float buldingRange;

    private GameObject target;
    private int currentHp;

    // GETTERS
    public string GetName()
    {
        return buldingName;
    }
    public Sprite GetSprite()
    {
        return buldingSprite;
    }
    public int GetHpMax()
    {
        return buldingHpMax;
    }
    public int GetHp()
    {
        return currentHp;
    }
    public int GetAtkOnEnemy()
    {
        return buldingAtkOnEnemy;
    }

    public float GetAtkSpeed()
    {
        return buldingAtkSpeed;
    }
    public float GetRange()
    {
        return buldingRange;
    }
    public int GetPrice()
    {
        return price;
    }
    public float GetDpsOnEnemy()
    {
        return buldingAtkOnEnemy / buldingAtkSpeed;
    }
   
    // INITIALISATION
    protected virtual void Start()
    {
        currentHp = buldingHpMax;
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