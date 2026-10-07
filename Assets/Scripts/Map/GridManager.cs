using UnityEngine;

public class GridManager : MonoBehaviour
{
    public static GridManager Instance { get; private set; }

    [Header("Map Size")]
    public int width = 20;
    public int height = 20;

    private Node[,] gridData;

    private void Awake()
    {
        if (Instance != null && Instance != this) Destroy(gameObject);
        else Instance = this;

        GenerateLogicalGrid();
    }

    private void GenerateLogicalGrid()
    {
        gridData = new Node[width, height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                gridData[x, y] = new Node(x, y);
            }
        }
        Debug.Log($"La grille logique de {width}x{height} a été générée en mémoire !");
    }

    public bool IsCellFree(int x, int y)
    {
    
        if (x < 0 || x >= width || y < 0 || y >= height) return false;

   
        return !gridData[x, y].isOccupied;
    }

    public void SetCellOccupied(int x, int y)
    {
        if (x >= 0 && x < width && y >= 0 && y < height)
        {
            gridData[x, y].isOccupied = true;
        }
    }

    public void SetCellUnoccupied(int x, int y)
    {
        if (x >= 0 && x < width && y >= 0 && y < height)
        {
            gridData[x, y].isOccupied = false;
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;

        Vector3 center = transform.position + new Vector3(width / 2f, height / 2f, -1f);
        Vector3 size = new Vector3(width, height, 1f);

        Gizmos.DrawWireCube(center, size);
    }
}