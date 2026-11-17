using UnityEngine;
using UnityEngine.InputSystem;

public class PlacementSystem : MonoBehaviour
{
    [Header("References")]
    private Inputs inputs;
    private GridManager gridManager;
    private Money resourcesManager;
    [SerializeField] private Grid grid;
    [SerializeField] private buildingObject buildingPrefab;

    [Header("Building Parameters")]
    [SerializeField] private Vector2Int buildingSize = new Vector2Int(1, 1);

    private buildingObject buildingInHand;

    private void Start()
    {
        inputs = GameObject.FindGameObjectWithTag("InputManager").GetComponent<Inputs>();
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

    public void SwitchBuilding(buildingObject building)
    {
        buildingPrefab = building;
        if (buildingPrefab != null)
            buildingSize = buildingPrefab.GetSize();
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

            return;
        }

        Collider2D hit = Physics2D.OverlapPoint(mouseWorldPos);
        if (hit != null)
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

        if (buildingPrefab == null || resourcesManager == null)
            return;

        buildingSize = buildingPrefab.GetSize();
        int price = buildingPrefab.GetPrice();

        if (gridManager.IsPlacementAreaFree(cellPos.x, cellPos.y, buildingSize, buildingPrefab.GetExclusionRadius())
            && resourcesManager.getBuildingMoney() >= price)
        {
            buildingObject placedBuilding = Instantiate(buildingPrefab, grid.CellToWorld(cellPos), Quaternion.identity);
            gridManager.RegisterBuilding(placedBuilding, cellPos);
            resourcesManager.LoseBuildingMoney(price);
        }
    }

    private void OnDestroy()
    {
        if (inputs != null && inputs.getClick() != null)
            inputs.getClick().performed -= HandleClick;
    }
}
