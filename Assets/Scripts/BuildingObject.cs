using UnityEngine;
    

public abstract class buildingObject : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string buildingName;
    [SerializeField] private Sprite buildingSprite;
    [SerializeField] private int price;

    [Header("Stats")]
    [SerializeField] private int buildingHpMax;
    [SerializeField] private int buildingAtkOnEnemy;
    [SerializeField] private float buildingAtkSpeed;
    [SerializeField] private float buildingRange;

    private GameObject target;
    private int currentHp;

    // GETTERS
    public string GetName()
    {
        return buildingName;
    }
    public Sprite GetSprite()
    {
        return buildingSprite;
    }
    public int GetHpMax()
    {
        return buildingHpMax;
    }
    public int GetHp()
    {
        return currentHp;
    }
    public int GetAtkOnEnemy()
    {
        return buildingAtkOnEnemy;
    }
    public float GetAtkSpeed()
    {
        return buildingAtkSpeed;
    }
    public float GetRange()
    {
        return buildingRange;
    }
    public int GetPrice()
    {
        return price;
    }
    public float GetDpsOnEnemy()
    {
        return buildingAtkOnEnemy / buildingAtkSpeed;
    }
   
    // INITIALISATION
    protected virtual void Start()
    {
        currentHp = buildingHpMax;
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