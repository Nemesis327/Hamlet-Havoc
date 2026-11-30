using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Placement des bâtiments du joueur actif sur la grille :
/// - clic gauche avec un bâtiment sélectionné : le construire (si terrain libre, assez d'argent et limite non atteinte),
///   clic maintenu pour les remparts ;
/// - clic gauche sans sélection sur un bâtiment : le prendre pour le déplacer, re-clic pour le poser ;
/// - clic droit : annuler le déplacement ou la sélection, sinon revendre le bâtiment visé
///   (sauf le bâtiment principal, posé automatiquement) : remboursé en entier s'il a été
///   posé pendant cette phase, à moitié sinon.
/// Tout cela n'est possible que pendant la phase de construction. Une action refusée est expliquée
/// par <see cref="Feedback"/>.
/// Le joueur actif (argent, équipe, village) est choisi par <see cref="SetActivePlayer"/>.
/// </summary>
public class PlacementSystem : MonoBehaviour
{
    public enum PlacementResult { Valid, NoSelection, OutsideTerrain, Occupied, NotEnoughMoney, LimitReached }

    [Header("References")]
    [SerializeField] private Grid grid;
    [Tooltip("Bâtiment sélectionné au lancement (optionnel).")]
    [SerializeField] private BuildingObject buildingPrefab;
    [Tooltip("Bâtiment principal (Maison) posé gratuitement au centre du terrain.")]
    [SerializeField] private BuildingObject centralBuildingPrefab;

    [Header("Rules")]
    [Tooltip("Équipe des bâtiments posés (remplacée par le joueur actif en 1v1).")]
    [SerializeField, Min(0)] private int playerTeam = 1;

    private Inputs inputs;
    private GridManager gridManager;
    private Money resourcesManager;
    private GameRules gameRules;
    private Transform villageRoot;
    private bool initialized;
    /// <summary>Bâtiments posés pendant la phase en cours : revendus au prix fort (annulation).</summary>
    private readonly HashSet<BuildingObject> placedThisPhase = new HashSet<BuildingObject>();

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
    /// <summary>Argent du joueur actif.</summary>
    public Money ActiveMoney => resourcesManager;
    public BuildingObject CentralBuildingPrefab => centralBuildingPrefab;
    /// <summary>Racine du village du joueur actif (null sans village).</summary>
    public Transform ActiveVillageRoot => villageRoot;

    /// <summary>Vrai pendant la phase de construction (ou sans règles de partie dans la scène).</summary>
    public bool CanBuildNow => gameRules == null
        || (gameRules.isPlaying() && !gameRules.IsAwaitingPlayer && gameRules.getPhase() == GameRules.ConstructionPhase);

    /// <summary>Remboursement d'une revente : prix entier pour une annulation, moitié sinon.</summary>
    public static int GetSellValue(int price, bool placedThisPhase) => placedThisPhase ? price : price / 2;

    public int GetSellValue(BuildingObject building) =>
        building == null ? 0 : GetSellValue(building.GetPrice(), placedThisPhase.Contains(building));

    /// <summary>Explication affichée quand un placement est refusé.</summary>
    public static string Explain(PlacementResult result, BuildingObject building)
    {
        switch (result)
        {
            case PlacementResult.NoSelection: return "Choisissez d'abord un bâtiment dans la barre du bas.";
            case PlacementResult.OutsideTerrain: return "Impossible de construire hors du terrain.";
            case PlacementResult.Occupied: return "Emplacement occupé ou trop près d'un autre bâtiment.";
            case PlacementResult.NotEnoughMoney:
                return "Pas assez d'argent : " + (building != null ? building.GetPrice() + " requis." : "");
            case PlacementResult.LimitReached:
                return "Limite atteinte : " + (building != null ? building.GetMaxCount() + " maximum." : "");
            default: return string.Empty;
        }
    }

    private void Start() => Initialize();

    /// <summary>Trouve les références de la scène (appelé au besoin avant la première utilisation).</summary>
    public bool Initialize()
    {
        if (initialized) return true;

        GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
        gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();

        gridManager = GridManager.Instance != null ? GridManager.Instance : GetComponent<GridManager>();
        if (grid == null) grid = gridManager != null && gridManager.Grid != null ? gridManager.Grid : FindAnyObjectByType<Grid>();

        GameObject inputManager = GameObject.FindGameObjectWithTag("InputManager");
        if (inputManager != null) inputs = inputManager.GetComponent<Inputs>();

        if (resourcesManager == null)
        {
            GameObject resourceObject = GameObject.FindGameObjectWithTag("ResourcesManager");
            resourcesManager = resourceObject != null ? resourceObject.GetComponent<Money>() : FindAnyObjectByType<Money>();
        }

        if (gridManager == null || grid == null || inputs == null || resourcesManager == null)
        {
            Debug.LogError("PlacementSystem : GridManager, Grid, Inputs ou Money introuvable.", this);
            enabled = false;
            return false;
        }

        initialized = true;
        if (gameRules != null) gameRules.PhaseChanged += HandlePhaseChanged;
        inputs.getClick().performed += HandleClick;
        inputs.getRightClick().performed += HandleRightClick;
        gridManager.RegisterExistingBuildings(grid);

        if (buildingPrefab != null) SwitchBuilding(buildingPrefab);
        return true;
    }

    /// <summary>Le joueur actif : son argent, l'équipe de ses bâtiments et la racine de son village.</summary>
    public void SetActivePlayer(Money money, int team, Transform village)
    {
        CancelMove();
        if (money != null) resourcesManager = money;
        playerTeam = Mathf.Max(0, team);
        villageRoot = village;
        placedThisPhase.Clear();
    }

    /// <summary>
    /// Pose le bâtiment principal du joueur actif au plus près du centre du terrain s'il n'en a pas encore.
    /// Son village doit être affiché.
    /// </summary>
    public BuildingObject EnsureCentralBuilding()
    {
        if (centralBuildingPrefab == null || !Initialize()) return null;

        if (villageRoot != null)
        {
            foreach (BuildingObject existing in villageRoot.GetComponentsInChildren<BuildingObject>(true))
                if (existing.IsCentral()) return existing;
        }
        else
        {
            for (int i = 0; i < Combattant.All.Count; i++)
                if (Combattant.All[i] is BuildingObject existing && existing.TeamId == playerTeam && existing.IsCentral())
                    return existing;
        }

        Vector2Int size = centralBuildingPrefab.GetSize();
        Vector2Int center = gridManager.Origin + new Vector2Int((gridManager.width - size.x) / 2, (gridManager.height - size.y) / 2);
        int maxRadius = Mathf.Max(gridManager.width, gridManager.height);
        for (int radius = 0; radius <= maxRadius; radius++)
        for (int dx = -radius; dx <= radius; dx++)
        for (int dy = -radius; dy <= radius; dy++)
        {
            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != radius) continue;
            Vector3Int cell = new Vector3Int(center.x + dx, center.y + dy, 0);
            if (CheckPlacement(centralBuildingPrefab, cell, false) != PlacementResult.Valid) continue;
            return Spawn(centralBuildingPrefab, cell);
        }

        Debug.LogError("PlacementSystem : aucune place libre pour le bâtiment principal.", this);
        return null;
    }

    /// <summary>Changement de tour : on lâche ce qu'on tenait et les poses ne sont plus des annulations.</summary>
    private void HandlePhaseChanged(int phase)
    {
        CancelMove();
        if (PlacementCoordinator.CurrentMode == PlacementCoordinator.Mode.Building) PlacementCoordinator.Clear();
        placedThisPhase.Clear();
    }

    private void OnDestroy()
    {
        if (gameRules != null) gameRules.PhaseChanged -= HandlePhaseChanged;
        if (inputs == null) return;
        if (inputs.getClick() != null) inputs.getClick().performed -= HandleClick;
        if (inputs.getRightClick() != null) inputs.getRightClick().performed -= HandleRightClick;
    }

    private void Update()
    {
        if (!initialized) return;

        if (buildingInHand != null)
        {
            Vector3Int cell = GetPlacementOrigin(inputs.getMousePos(), buildingInHand.GetSize());
            buildingInHand.transform.position = grid.CellToWorld(cell);
        }

        HandleDragPlacement();
    }

    /// <summary>
    /// Pour les bâtiments qui le permettent (remparts) : clic maintenu = pose continue.
    /// Les cases entre deux frames sont remplies pour éviter les trous si la souris va vite.
    /// </summary>
    private void HandleDragPlacement()
    {
        BuildingObject prefab = PlacementCoordinator.SelectedBuilding;
        bool dragging = CanBuildNow && !PlacementCoordinator.InputLocked && buildingInHand == null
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
            PlaceBuilding(current, false);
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
        if (payForIt && building.GetMaxCount() > 0 && BuildingObject.CountInTeam(building, playerTeam) >= building.GetMaxCount())
            return PlacementResult.LimitReached;
        if (payForIt && resourcesManager.getBuildingMoney() < building.GetPrice()) return PlacementResult.NotEnoughMoney;
        return PlacementResult.Valid;
    }

    // ------------------------------------------------------------------
    // Entrées
    // ------------------------------------------------------------------

    private void HandleClick(InputAction.CallbackContext context)
    {
        if (PlacementCoordinator.InputLocked || PlacementCoordinator.IsPointerOverUI()) return;
        if (!CanBuildNow)
        {
            if (PlacementCoordinator.CurrentMode == PlacementCoordinator.Mode.Building)
                Feedback.Refuse("Les bâtiments se construisent pendant la phase de construction.");
            return;
        }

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
                PlaceBuilding(GetPlacementOrigin(mouseWorldPosition, PlacementCoordinator.SelectedBuilding.GetSize()), true);
                break;
            case PlacementCoordinator.Mode.None:
                PickUpBuilding(mouseWorldPosition);
                break;
        }
    }

    private void HandleRightClick(InputAction.CallbackContext context)
    {
        if (PlacementCoordinator.InputLocked || PlacementCoordinator.IsPointerOverUI()) return;
        if (CancelCurrentAction()) return;
        if (CanBuildNow) SellBuilding(inputs.getMousePos());
    }

    /// <summary>Annule le déplacement en cours ou la sélection. Renvoie vrai si quelque chose a été annulé.</summary>
    public bool CancelCurrentAction()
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

    private void PlaceBuilding(Vector3Int cell, bool explainRefusal)
    {
        BuildingObject prefab = PlacementCoordinator.SelectedBuilding;
        PlacementResult result = CheckPlacement(prefab, cell, true);
        if (result != PlacementResult.Valid)
        {
            // Pendant la pose en glissant, les cases occupées sont simplement sautées.
            if (explainRefusal || result == PlacementResult.NotEnoughMoney || result == PlacementResult.LimitReached)
                Feedback.Refuse(Explain(result, prefab));
            return;
        }

        resourcesManager.LoseBuildingMoney(prefab.GetPrice());
        placedThisPhase.Add(Spawn(prefab, cell));
    }

    private BuildingObject Spawn(BuildingObject prefab, Vector3Int cell)
    {
        BuildingObject placed = villageRoot != null
            ? Instantiate(prefab, grid.CellToWorld(cell), Quaternion.identity, villageRoot)
            : Instantiate(prefab, grid.CellToWorld(cell), Quaternion.identity);
        placed.name = prefab.name;
        placed.SetTeamId(playerTeam);
        gridManager.RegisterBuilding(placed, cell);
        BuildingPlaced?.Invoke(placed);
        return placed;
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
        PlacementResult result = CheckPlacement(buildingInHand, cell, false);
        if (result != PlacementResult.Valid)
        {
            Feedback.Refuse(Explain(result, buildingInHand));
            return;
        }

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
        if (building.IsCentral())
        {
            Feedback.Refuse("La Maison ne peut pas être revendue (vous pouvez la déplacer).");
            return;
        }

        gridManager.UnregisterBuilding(building);
        resourcesManager.GainBuildingMoney(GetSellValue(building));
        placedThisPhase.Remove(building);
        Destroy(building.gameObject);
    }

    // ------------------------------------------------------------------
    // Chargement d'un village (VillageSerializer)
    // ------------------------------------------------------------------

    /// <summary>Pose un bâtiment pour le joueur actif sans le payer (chargement d'un village). Null si la place est prise.</summary>
    public BuildingObject PlaceForFree(BuildingObject prefab, Vector3Int cell)
    {
        if (prefab == null || !Initialize()) return null;
        return CheckPlacement(prefab, cell, false) == PlacementResult.Valid ? Spawn(prefab, cell) : null;
    }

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
