using UnityEngine;
using UnityEngine.InputSystem;

public class PlacementSystem : MonoBehaviour
{
    [Header("References")]
    private Inputs inputs;
    private GridManager gridManager;
    private Money resourcesManager;
    [SerializeField] private Grid grid;
    [SerializeField] private BuildingObject buildingPrefab;

    [Header("Building Parameters")]
    [SerializeField] private Vector2Int buildingSize = new Vector2Int(1, 1);

    private buildingObject buildingInHand;

    private Transform BuildingInHand;

    public GridManager GetGridManager() { return gridManager; }

    private void Start()
    {
        inputs =
            GameObject.FindGameObjectWithTag("InputManager").GetComponent<Inputs>();

        inputs.getRightClick().performed += RemoveBuilding;
        inputs.getClick().performed += HandleClick;

        gridManager = GetComponent<GridManager>();
        gridManager.RegisterExistingBuildings(grid);

        resourcesManager = GameObject.FindGameObjectWithTag("ResourcesManager").GetComponent<Money>();
    }

    private void Update()
    {
        if (buildingInHand != null)
            buildingInHand.transform.position = inputs.getMousePos();
    }

    public void SwitchBuilding(BuildingObject building)
    {
        buildingPrefab = building;
        if (buildingPrefab != null)
            buildingSize = buildingPrefab.GetSize();
    }

    private void PlaceBuilding(Vector3Int cellPos)
    {
        buildingSize = buildingPrefab.GetComponent<BuildingObject>().GetSize();
        if (canPlaceBulding(cellPos.x, cellPos.y)
            && resourcesManager.getBuildingMoney()
            >= buildingPrefab.GetComponent<BuildingObject>()
            .GetPrice())
        {
            Vector3 positionPlacement = grid.CellToWorld(cellPos);
            Instantiate(buildingPrefab, positionPlacement, Quaternion.identity);

            LockCases(cellPos.x, cellPos.y);

            resourcesManager.LoseBuildingMoney(buildingPrefab.GetComponent<BuildingObject>().GetPrice());
        }
    }
    private bool canHandleClick(int startX, int startY)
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
    private void HandleClick(InputAction.CallbackContext context)
    {
        Vector2 mouseWorldPos = inputs.getMousePos();
        Vector3Int cellPos = grid.WorldToCell(mouseWorldPos);

        if (buildingInHand != null)
        {
            if (gridManager.IsPlacementAreaFree(cellPos.x, cellPos.y, buildingSize, buildingInHand.GetExclusionRadius()))
            {
                buildingInHand.transform.position = grid.CellToWorld(cellPos);
                gridManager.RegisterBuilding(buildingInHand, cellPos);
                buildingInHand = null;
            }
        }
        // Si on a les mains vides, mais qu'on clique sur un bâtiment existant
        else if (Physics2D.OverlapPoint(mouseWorldPos) != null)
        {
            Collider2D HittingBuilding = Physics2D.OverlapPoint(mouseWorldPos);
            BuildingInHand = HittingBuilding.transform;

            // on met à jour la mémoire avec la taille du bâtiment qu'on vient d'attraper
            buildingSize = BuildingInHand.GetComponent<BuildingObject>().GetSize();

            return;
        }
        // Si on a les mains vides et qu'on clique sur l'herbe (on a acheté un batiment avant)
        else
        {
            PlaceBuilding(cellPos);
        }
    }

    private void RemoveBuilding(InputAction.CallbackContext context)
    {
        Vector2 mouseWorldPos = inputs.getMousePos();
        Vector3Int cellPos = grid.WorldToCell(mouseWorldPos);

        if (Physics2D.OverlapPoint(mouseWorldPos) != null)
        {
            Collider2D HittingBuilding = Physics2D.OverlapPoint(mouseWorldPos);
            BuildingObject buildingToRemove = HittingBuilding.GetComponent<BuildingObject>();

            // on met à jour la mémoire avec la taille du bâtiment qu'on vient d'attraper
            buildingSize = buildingToRemove.GetSize();

            // on calcule la case d'origine en utilisant la position du bâtiment
            Vector3Int buildingOriginCell = grid.WorldToCell(buildingToRemove.transform.position);

            // On nettoie la grille à partir de la bonne case de départ
            UnlockCases(buildingOriginCell.x, buildingOriginCell.y);

            // On retire le bâtiment du terrain et on regagne l'argent
            resourcesManager.GainBuildingMoney(buildingToRemove.GetPrice());
            Destroy(buildingToRemove.gameObject);
        }
    }

    public void DestroyBuilding(GameObject building)
    {
        Vector3Int positionDestruction =
            grid.WorldToCell(building.transform.position);

        UnlockCases(positionDestruction.x, positionDestruction.y);
    }

    private bool canPlaceBulding(int startX, int startY)
    {
        for (int x = 0; x < buildingSize.x; x++)
        {
            buildingObject selectedBuilding = hit.GetComponent<buildingObject>();
            if (selectedBuilding == null)
                selectedBuilding = hit.GetComponentInParent<buildingObject>();

            if (selectedBuilding != null)
            {
                buildingInHand = selectedBuilding;
                buildingSize = buildingInHand.GetSize();
                gridManager.UnregisterBuilding(buildingInHand);
            }

            return;
        }

    public void LockCases(Vector2Int pos, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
        {
            for (int y = 0; y < size.y; y++)
            {
                gridManager.SetCellOccupied(pos.x + x, pos.y + y);
            }
        }
    }

    private void UnlockCases(int startX, int startY)
    {
        for (int x = 0; x < buildingSize.x; x++)
        {
            buildingObject placedBuilding = Instantiate(buildingPrefab, grid.CellToWorld(cellPos), Quaternion.identity);
            gridManager.RegisterBuilding(placedBuilding, cellPos);
            resourcesManager.LoseBuildingMoney(price);
        }
    }
    public void UnlockCases(Vector2Int pos, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
        {
            for (int y = 0; y < size.y; y++)
            {
                gridManager.SetCellFree(pos.x + x, pos.y + y);
            }
        }
    }


    private void OnDestroy()
    {
        inputs.getClick().performed -= HandleClick;
        inputs.getRightClick().performed -= RemoveBuilding;
    }
}
