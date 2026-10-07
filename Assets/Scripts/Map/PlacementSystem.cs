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

        inputs.getClick().performed += PlaceBuilding;
        inputs.getRightClick().performed += RemoveBuilding;

        gridManager = GetComponent<GridManager>();

        resourcesManager =
            GameObject.FindGameObjectWithTag("ResourcesManager").GetComponent<Money>();
    }

    public void SwitchBuilding(buildingObject building)
    {
        buildingPrefab = building;

        buildingSize = building.GetSize();
    }

    private void PlaceBuilding(InputAction.CallbackContext context)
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

    // A refaire avec les collisions d'Ilyes
    private void RemoveBuilding(InputAction.CallbackContext context)
    {
        Vector2 mouseWorldPos = inputs.getMousePos();
        Vector3Int cellPos = grid.WorldToCell(mouseWorldPos);

        if (!canPlaceBulding(cellPos.x, cellPos.y))
        {
            buildingObject[] buildings = GameObject.FindObjectsByType<buildingObject>();
            buildingObject destroyed = null;

            float closest = Mathf.Infinity;
            foreach(buildingObject building in buildings)
            {
                float distance = Vector2.Distance(building.transform.position,
                    (Vector3)cellPos);

                if(distance < closest)
                {
                    closest = distance;
                    destroyed = building;
                }
            }

            if (destroyed != null)
            {
                DestroyBuilding(destroyed.gameObject);
                resourcesManager.GainBuildingMoney(destroyed.GetPrice());
                Destroy(destroyed.gameObject);
            }
            else
                Debug.LogError("Building could not be destroyed");
        }
    }

    public void DestroyBuilding(GameObject building)
    {
        Vector3Int positionDestruction =
            grid.WorldToCell(building.transform.position);

        UnlockCases(positionDestruction, building.GetComponent<buildingObject>().GetSize());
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
    private void UnlockCases(Vector3Int positionStart, Vector2Int buildingSize)
    {
        for (int x = 0; x < buildingSize.x; x++)
        {
            for (int y = 0; y < buildingSize.y; y++)
            {
                gridManager.SetCellUnoccupied(positionStart.x + x, positionStart.y + y);
            }
        }
    }
    private void OnDestroy()
    {
        inputs.getClick().performed -= PlaceBuilding;
    }
}