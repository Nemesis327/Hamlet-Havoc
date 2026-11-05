using UnityEngine;


public abstract class buildingObject : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string buildingName;
    [SerializeField] private Sprite buildingSprite;
    [SerializeField] private int price;
    [SerializeField] private Vector2Int size;

    [Header("Stats")]
    [SerializeField] private int buildingHpMax;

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
    public int GetPrice()
    {
        return price;
    }
    public Vector2Int GetSize()
    {
        return size;
    }

    // SETTERS
    public void SetName(string name) { this.name = name; this.buildingName = name; }
    public void SetSprite(Sprite sprite) { this.buildingSprite = sprite; }
    public void SetHpMax(int hpMax) { this.buildingHpMax = hpMax; }
    public void SetPrice(int price) { this.price = price; }
    public void SetSize(Vector2Int size) { this.size = size; }
   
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

    [ContextMenu("JustDie LOL")]
    protected virtual void Die()
    {
        PlacementSystem placementSystem =
            GameObject.FindGameObjectWithTag("GameManager")
            .GetComponent<PlacementSystem>();
        placementSystem.DestroyBuilding(gameObject);

        Destroy(gameObject);
    }

    // COMPORTEMENT
    public abstract void Behaviour();
}