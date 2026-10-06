using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public class SystemePlacement : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private Inputs inputs;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private Grid grid;
    [SerializeField] private GameObject buldingPrefab;

    [Header("Paramètres du Bâtiment")]
    
    [SerializeField] private Vector2Int buldingSize = new Vector2Int(1, 1);

    private void Start()
    {
        if (inputs != null)
        {
            inputs.getClick().performed += PlaceBulding;
        }
    }

    private void PlaceBulding(InputAction.CallbackContext context)
    {
        Vector2 mouseWorldPos = inputs.getMousePos();
        Vector3Int cellPos = grid.WorldToCell(mouseWorldPos);

        if (canPlaceBulding(cellPos.x, cellPos.y))
        {

            Vector3 positionPlacement = grid.CellToWorld(cellPos);
            Instantiate(buldingPrefab, positionPlacement, Quaternion.identity);

            LockCases(cellPos.x, cellPos.y);
        }

    }
    private bool canPlaceBulding(int startX, int startY)
    {
        for (int x = 0; x < buldingSize.x; x++)
        {
            for (int y = 0; y < buldingSize.y; y++)
            {
                if (!gridManager.IsCellFree(startX + x, startY + y))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private void LockCases(int startX, int startY)
    {
        for (int x = 0; x < buldingSize.x; x++)
        {
            for (int y = 0; y < buldingSize.y; y++)
            {
                gridManager.SetCellOccupied(startX + x, startY + y);
            }
        }
    }
    private void OnDestroy()
    {
        if (inputs != null)
        {
            inputs.getClick().performed -= PlaceBulding;
        }
    }
}