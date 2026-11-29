using UnityEngine;

public abstract class BuildingObject : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string buildingName;
    [SerializeField] private Sprite buildingSprite;
    [SerializeField] private int price;
    [SerializeField] private Vector2Int size;
    [SerializeField, Min(0)] private int exclusionRadius = 1;

    [Header("Stats")]
    [SerializeField] private int buildingHpMax;

    private int currentHp;

    public event System.Action<BuildingObject> Destroyed;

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

    public int GetExclusionRadius()
    {
        return exclusionRadius;
    }

    // SETTERS
    public void SetName(string name) { this.buildingName = name; }
    public void SetSprite(Sprite sprite) { this.buildingSprite = sprite; }
    public void SetHpMax(int hpMax) {
        this.buildingHpMax = (hpMax > 0) ? hpMax :
            buildingHpMax;
    }
    public void SetHp(int hp)
    {
        if (hp >= 0 && hp <= buildingHpMax)
            this.currentHp = hp;
    }
    public void SetPrice(int price) {
        this.price = (price >= 0) ? price : this.price;
    }
    public void SetSize(Vector2Int size) {
        if(size.x >= 0 && size.y >= 0)
            this.size = size;
    }
   
    // INITIALISATION
    protected virtual void Start()
    {
        currentHp = buildingHpMax;
    }

    public void TakeDamage(int damage)
    {
        currentHp -= (damage > 0) ? damage : 0;

        if (currentHp <= 0)
        {
            currentHp = 0;
            Die();
        }
    }

    [ContextMenu("JustDie LOL")]
    protected virtual void Die()
    {
        //Unlock des cases par GridManager, via l'event Destroyed

        Destroy(gameObject);
    }

    protected virtual void OnDestroy()
    {
        Destroyed?.Invoke(this);
    }

    public abstract void Behaviour();
}
