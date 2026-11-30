using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Placement des bâtiments sur la grille :
/// - clic gauche avec un bâtiment sélectionné : le construire (si terrain libre et assez d'or),
///   clic maintenu pour les remparts ;
/// - clic gauche sans sélection sur un bâtiment : le prendre pour le déplacer, re-clic pour le poser ;
/// - clic droit / Échap : annuler le déplacement ou la sélection, sinon revendre le bâtiment visé.
/// </summary>
public class PlacementSystem : MonoBehaviour
{
    public enum PlacementResult { Valid, NoSelection, OutsideTerrain, Occupied, NotEnoughMoney }

    [Header("References")]
    [SerializeField] private Grid grid;
    [Tooltip("Bâtiment sélectionné au lancement (optionnel).")]
    [SerializeField] private BuildingObject buildingPrefab;

    [Header("Rules")]
    [Tooltip("Équipe des bâtiments posés par ce joueur.")]
    [SerializeField, Min(0)] private int playerTeam = 1;

    private Inputs inputs;
    private GridManager gridManager;
    private Money resourcesManager;

    private BuildingObject buildingInHand;
    private Vector3Int buildingInHandOriginalCell;
    private bool isDragging;
    private Vector3Int lastDragCell;

    /// <summary>Déclenché après la construction d'un bâtiment.</summary>
    public event Action<BuildingObject> BuildingPlaced;

    public GridManager GetGridManager() => gridManager;
    public Grid Grid => grid;
    public BuildingObject SelectedBuilding => PlacementCoordinator.SelectedBuilding;
    public BuildingObject BuildingInHand => buildingInHand;
    public int PlayerTeam => playerTeam;

    private void Start()
    {
        gridManager = GridManager.Instance != null ? GridManager.Instance : GetComponent<GridManager>();
        if (grid == null) grid = gridManager != null && gridManager.Grid != null ? gridManager.Grid : FindAnyObjectByType<Grid>();

        GameObject inputManager = GameObject.FindGameObjectWithTag("InputManager");
        if (inputManager != null) inputs = inputManager.GetComponent<Inputs>();

        GameObject resourceObject = GameObject.FindGameObjectWithTag("ResourcesManager");
        resourcesManager = resourceObject != null ? resourceObject.GetComponent<Money>() : FindAnyObjectByType<Money>();

        if (gridManager == null || grid == null || inputs == null || resourcesManager == null)
        {
            Debug.LogError("PlacementSystem : GridManager, Grid, Inputs ou Money introuvable.", this);
            enabled = false;
            return;
        }

        inputs.getClick().performed += HandleClick;
        inputs.getRightClick().performed += HandleRightClick;
        gridManager.RegisterExistingBuildings(grid);

        if (buildingPrefab != null) SwitchBuilding(buildingPrefab);
    }

    private void OnDestroy()
    {
        if (inputs == null) return;
        if (inputs.getClick() != null) inputs.getClick().performed -= HandleClick;
        if (inputs.getRightClick() != null) inputs.getRightClick().performed -= HandleRightClick;
    }

    private void Update()
    {
        if (buildingInHand != null)
        {
            Vector3Int cell = GetPlacementOrigin(inputs.getMousePos(), buildingInHand.GetSize());
            buildingInHand.transform.position = grid.CellToWorld(cell);
        }

        HandleDragPlacement();

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            CancelCurrentAction();
    }

    /// <summary>
    /// Pour les bâtiments qui le permettent (remparts) : clic maintenu = pose continue.
    /// Les cases entre deux frames sont remplies pour éviter les trous si la souris va vite.
    /// </summary>
    private void HandleDragPlacement()
    {
        BuildingObject prefab = PlacementCoordinator.SelectedBuilding;
        bool dragging = buildingInHand == null
                        && PlacementCoordinator.CurrentMode == PlacementCoordinator.Mode.Building
                        && prefab != null && prefab.SupportsDragPlacement
                        && Mouse.current != null && Mouse.current.leftButton.isPressed;

        if (!dragging)
        {
            isDragging = false;
            return;
        }

        if (!isDragging)
        {
            // Le premier clic est géré par HandleClick (pas à travers l'interface).
            if (!Mouse.current.leftButton.wasPressedThisFrame || PlacementCoordinator.IsPointerOverUI()) return;
            isDragging = true;
            lastDragCell = GetPlacementOrigin(inputs.getMousePos(), prefab.GetSize());
            return;
        }

        Vector3Int cell = GetPlacementOrigin(inputs.getMousePos(), prefab.GetSize());
        if (cell == lastDragCell) return;

        // Avance case par case de la dernière case posée jusqu'à la case sous la souris.
        Vector3Int current = lastDragCell;
        while (current != cell)
        {
            int dx = cell.x - current.x;
            int dy = cell.y - current.y;
            if (Mathf.Abs(dx) >= Mathf.Abs(dy)) current.x += (int)Mathf.Sign(dx);
            else current.y += (int)Mathf.Sign(dy);
            PlaceBuilding(current);
        }
        lastDragCell = cell;
    }

    // ------------------------------------------------------------------
    // Sélection (appelée par les boutons)
    // ------------------------------------------------------------------

    /// <summary>Sélectionne le bâtiment à construire (null pour désélectionner).</summary>
    public void SwitchBuilding(BuildingObject building)
    {
        CancelMove();
        PlacementCoordinator.SelectBuilding(building);
    }

    public void ClearSelection() => PlacementCoordinator.Clear();

    // ------------------------------------------------------------------
    // Règles de placement
    // ------------------------------------------------------------------

    /// <summary>Case d'origine (coin bas-gauche) pour que l'emprise soit centrée sur la souris.</summary>
    public Vector3Int GetPlacementOrigin(Vector2 mouseWorldPosition, Vector2Int size)
    {
        Vector3Int cell = grid.WorldToCell(mouseWorldPosition);
        return new Vector3Int(cell.x - (Mathf.Max(1, size.x) - 1) / 2, cell.y - (Mathf.Max(1, size.y) - 1) / 2, 0);
    }

    /// <summary>Dit si <paramref name="building"/> peut être posé à <paramref name="cell"/> et pourquoi.</summary>
    public PlacementResult CheckPlacement(BuildingObject building, Vector3Int cell, bool payForIt)
    {
        if (building == null || gridManager == null) return PlacementResult.NoSelection;
        Vector2Int size = building.GetSize();
        if (!gridManager.IsAreaOnTerrain(cell.x, cell.y, size)) return PlacementResult.OutsideTerrain;
        if (!gridManager.IsPlacementAreaFree(cell.x, cell.y, size, building.GetExclusionRadius())) return PlacementResult.Occupied;
        if (payForIt && resourcesManager.getBuildingMoney() < building.GetPrice()) return PlacementResult.NotEnoughMoney;
        return PlacementResult.Valid;
    }

    // ------------------------------------------------------------------
    // Entrées
    // ------------------------------------------------------------------

    private void HandleClick(InputAction.CallbackContext context)
    {
        if (PlacementCoordinator.IsPointerOverUI()) return;

        Vector2 mouseWorldPosition = inputs.getMousePos();

        // Si on a déjà un bâtiment en main
        if (buildingInHand != null)
        {
            DropBuildingInHand(mouseWorldPosition);
            return;
        }

        switch (PlacementCoordinator.CurrentMode)
        {
            case PlacementCoordinator.Mode.Building:
                PlaceBuilding(GetPlacementOrigin(mouseWorldPosition, PlacementCoordinator.SelectedBuilding.GetSize()));
                break;
            case PlacementCoordinator.Mode.None:
                PickUpBuilding(mouseWorldPosition);
                break;
        }
    }

    private void HandleRightClick(InputAction.CallbackContext context)
    {
        if (PlacementCoordinator.IsPointerOverUI()) return;
        if (CancelCurrentAction()) return;
        SellBuilding(inputs.getMousePos());
    }

    /// <summary>Annule le déplacement en cours ou la sélection. Renvoie vrai si quelque chose a été annulé.</summary>
    private bool CancelCurrentAction()
    {
        if (buildingInHand != null)
        {
            CancelMove();
            return true;
        }
        if (PlacementCoordinator.CurrentMode != PlacementCoordinator.Mode.None)
        {
            PlacementCoordinator.Clear();
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Actions
    // ------------------------------------------------------------------

    private void PlaceBuilding(Vector3Int cell)
    {
        BuildingObject prefab = PlacementCoordinator.SelectedBuilding;
        if (CheckPlacement(prefab, cell, true) != PlacementResult.Valid) return;

        BuildingObject placed = Instantiate(prefab, grid.CellToWorld(cell), Quaternion.identity);
        placed.name = prefab.name;
        placed.SetTeamId(playerTeam);
        gridManager.RegisterBuilding(placed, cell);
        resourcesManager.LoseBuildingMoney(prefab.GetPrice());
        BuildingPlaced?.Invoke(placed);
    }

    private BuildingObject GetOwnBuildingAt(Vector2 worldPosition)
    {
        foreach (Collider2D hit in Physics2D.OverlapPointAll(worldPosition))
        {
            BuildingObject building = hit.GetComponentInParent<BuildingObject>();
            if (building != null && building.TeamId == playerTeam) return building;
        }
        return null;
    }

    private void PickUpBuilding(Vector2 mouseWorldPosition)
    {
        BuildingObject building = GetOwnBuildingAt(mouseWorldPosition);
        if (building == null) return;

        if (!gridManager.TryGetBuildingCell(building, out buildingInHandOriginalCell))
            buildingInHandOriginalCell = grid.WorldToCell(building.transform.position);

        gridManager.UnregisterBuilding(building);
        buildingInHand = building;
    }

    private void DropBuildingInHand(Vector2 mouseWorldPosition)
    {
        Vector3Int cell = GetPlacementOrigin(mouseWorldPosition, buildingInHand.GetSize());
        if (CheckPlacement(buildingInHand, cell, false) != PlacementResult.Valid) return;

        buildingInHand.transform.position = grid.CellToWorld(cell);
        gridManager.RegisterBuilding(buildingInHand, cell);
        buildingInHand = null;
    }

    private void CancelMove()
    {
        if (buildingInHand == null) return;
        buildingInHand.transform.position = grid.CellToWorld(buildingInHandOriginalCell);
        gridManager.RegisterBuilding(buildingInHand, buildingInHandOriginalCell);
        buildingInHand = null;
    }

    private void SellBuilding(Vector2 mouseWorldPosition)
    {
        BuildingObject building = GetOwnBuildingAt(mouseWorldPosition);
        if (building == null) return;

        gridManager.UnregisterBuilding(building);
        resourcesManager.GainBuildingMoney(building.GetPrice());
        Destroy(building.gameObject);
    }

    // ------------------------------------------------------------------
    // Compatibilité (Village, BuildingDestroyer)
    // ------------------------------------------------------------------

    public void RegisterBuilding(BuildingObject building)
    {
        if (building != null && gridManager != null)
            gridManager.RegisterBuilding(building, grid.WorldToCell(building.transform.position));
    }

    public void DestroyBuilding(GameObject building)
    {
        if (building == null || gridManager == null) return;
        BuildingObject buildingComponent = building.GetComponent<BuildingObject>();
        if (buildingComponent != null) gridManager.UnregisterBuilding(buildingComponent);
    }

    public void LockCases(Vector2Int position, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
        for (int y = 0; y < size.y; y++)
            gridManager.SetCellOccupied(position.x + x, position.y + y);
    }

    public void UnlockCases(Vector2Int position, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
        for (int y = 0; y < size.y; y++)
            gridManager.SetCellFree(position.x + x, position.y + y);
    }
}
