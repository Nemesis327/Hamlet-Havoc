using UnityEngine;

public abstract class buildingObject : MonoBehaviour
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

    protected virtual void Start()
    {
        currentHp = buildingHpMax;
    }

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

    protected virtual void OnDestroy()
    {
        if (GridManager.Instance != null)
            GridManager.Instance.UnregisterBuilding(this);
    }

    public abstract void Behaviour();
}
