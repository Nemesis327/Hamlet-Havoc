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

    private BuildingObject buildingInHand;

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

    private void HandleClick(InputAction.CallbackContext context)
    {
        Vector2 mouseWorldPos = inputs.getMousePos();
        Vector3Int cellPos = grid.WorldToCell(mouseWorldPos);

        // Si on a déjà un bâtiment en main
        if (buildingInHand != null)
        {
            if (gridManager.IsPlacementAreaFree(cellPos.x, cellPos.y, buildingSize, buildingInHand.GetExclusionRadius()))
            {
                buildingInHand.transform.position = grid.CellToWorld(cellPos);
                gridManager.RegisterBuilding(buildingInHand, cellPos);
                buildingInHand = null;
            }

            return;
        }

        // Si on a les mains vides, mais qu'on clique sur un bâtiment existant
        Collider2D hit = Physics2D.OverlapPoint(mouseWorldPos);
        if (hit != null)
        {
            BuildingObject selectedBuilding = hit.GetComponentInParent<BuildingObject>();
            if (selectedBuilding != null)
            {
                buildingInHand = selectedBuilding;
                buildingSize = buildingInHand.GetSize();
                gridManager.UnregisterBuilding(buildingInHand);
            }

            return;
        }

        // Si on a les mains vides et qu'on clique sur l'herbe (on a acheté un batiment avant)
        PlaceBuilding(cellPos);
    }

    private void PlaceBuilding(Vector3Int cellPos)
    {
        if (buildingPrefab == null)
            return;

        buildingSize = buildingPrefab.GetSize();
        int price = buildingPrefab.GetPrice();

        if (gridManager.IsPlacementAreaFree(cellPos.x, cellPos.y, buildingSize, buildingPrefab.GetExclusionRadius())
            && resourcesManager.getBuildingMoney() >= price)
        {
            BuildingObject placedBuilding = Instantiate(buildingPrefab, grid.CellToWorld(cellPos), Quaternion.identity);
            gridManager.RegisterBuilding(placedBuilding, cellPos);
            resourcesManager.LoseBuildingMoney(price);
        }
    }

    private void RemoveBuilding(InputAction.CallbackContext context)
    {
        Collider2D hit = Physics2D.OverlapPoint(inputs.getMousePos());
        BuildingObject buildingToRemove = hit != null ? hit.GetComponentInParent<BuildingObject>() : null;
        if (buildingToRemove == null)
            return;

        // On libère la grille, on regagne l'argent et on retire le bâtiment du terrain
        gridManager.UnregisterBuilding(buildingToRemove);
        resourcesManager.GainBuildingMoney(buildingToRemove.GetPrice());
        Destroy(buildingToRemove.gameObject);
    }

    public void RegisterBuilding(BuildingObject building)
    {
        gridManager.RegisterBuilding(building, grid.WorldToCell(building.transform.position));
    }

    public void DestroyBuilding(GameObject building)
    {
        gridManager.UnregisterBuilding(building.GetComponent<BuildingObject>());
    }

    private void OnDestroy()
    {
        if (inputs == null)
            return;

        inputs.getClick().performed -= HandleClick;
        inputs.getRightClick().performed -= RemoveBuilding;
    }
}
