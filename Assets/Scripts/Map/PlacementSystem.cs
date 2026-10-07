using UnityEngine;
using UnityEngine.InputSystem;

public class PlacementSystem : MonoBehaviour
{
    [Header("Références")]
    private Inputs inputs;
    private GridManager gridManager;
    private Money resourcesManager;
    [SerializeField] private Grid grid;
    [SerializeField] private buildingObject buildingPrefab;

    [Header("Paramètres du Bâtiment")]
    
    [SerializeField] private Vector2Int buildingSize = new Vector2Int(1, 1);

    private void Start()
    {
        inputs =
            GameObject.FindGameObjectWithTag("InputManager").GetComponent<Inputs>();

        inputs.getClick().performed += PlaceBulding;

        gridManager = GetComponent<GridManager>();

        resourcesManager =
            GameObject.FindGameObjectWithTag("ResourcesManager").GetComponent<Money>();
    }

    public void SwitchBuilding(buildingObject building)
    {
        buildingPrefab = building;

        buildingSize = building.GetSize();
    }

    private void PlaceBulding(InputAction.CallbackContext context)
    {
        Vector2 mouseWorldPos = inputs.getMousePos();
        Vector3Int cellPos = grid.WorldToCell(mouseWorldPos);

        if (canPlaceBulding(cellPos.x, cellPos.y)
            && resourcesManager.getBuildingMoney()
            >= buildingPrefab.GetComponent<buildingObject>()
            .GetPrice())
        {

            Vector3 positionPlacement = grid.CellToWorld(cellPos);
            Instantiate(buildingPrefab, positionPlacement, Quaternion.identity);

            LockCases(cellPos.x, cellPos.y);

            resourcesManager.LoseBuildingMoney(buildingPrefab.GetPrice());
        }

    }
    private bool canPlaceBulding(int startX, int startY)
    {
        for (int x = 0; x < buildingSize.x; x++)
        {
            for (int y = 0; y < buildingSize.y; y++)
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
        for (int x = 0; x < buildingSize.x; x++)
        {
            for (int y = 0; y < buildingSize.y; y++)
            {
                gridManager.SetCellOccupied(startX + x, startY + y);
            }
        }
    }
    private void OnDestroy()
    {
        inputs.getClick().performed -= PlaceBulding;
    }
}