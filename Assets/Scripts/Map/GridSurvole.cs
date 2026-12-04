using UnityEngine;

/// <summary>
/// Aperçu sous la souris : emprise du bâtiment (ou case de l'unité) en vert si le placement
/// est possible, en rouge sinon, avec un fantôme semi-transparent de l'élément sélectionné.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class GridSurvole : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private Grid grid;
    [SerializeField] private PlacementSystem placementSystem;
    [SerializeField] private UnitPlacementSystem unitPlacementSystem;

    [Header("Couleurs")]
    [SerializeField] private Color available = new Color(0.3f, 1f, 0.3f, 0.35f);
    [SerializeField] private Color unavailable = new Color(1f, 0.25f, 0.25f, 0.4f);
    [SerializeField] private Color neutral = new Color(1f, 1f, 1f, 0.15f);
    [SerializeField, Range(0f, 1f)] private float ghostAlpha = 0.55f;

    private Inputs inputs;
    private GridManager gridManager;
    private SpriteRenderer footprintRenderer;
    private SpriteRenderer ghostRenderer;
    private Component ghostSource;
    private Vector3 ghostOffset;

    private void Start()
    {
        GameObject inputManager = GameObject.FindGameObjectWithTag("InputManager");
        if (inputManager != null) inputs = inputManager.GetComponent<Inputs>();
        gridManager = GridManager.Instance != null ? GridManager.Instance : FindAnyObjectByType<GridManager>();
        if (grid == null) grid = gridManager != null && gridManager.Grid != null ? gridManager.Grid : FindAnyObjectByType<Grid>();
        if (placementSystem == null) placementSystem = FindAnyObjectByType<PlacementSystem>();
        if (unitPlacementSystem == null) unitPlacementSystem = FindAnyObjectByType<UnitPlacementSystem>();

        footprintRenderer = GetComponent<SpriteRenderer>();
        footprintRenderer.sprite = SpriteFactory.Square;
        footprintRenderer.sortingOrder = 4;

        // Objet séparé pour ne pas hériter de l'échelle de l'emprise.
        ghostRenderer = new GameObject("Placement Ghost").AddComponent<SpriteRenderer>();
        ghostRenderer.sortingOrder = 30;
        ghostRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (ghostRenderer != null) Destroy(ghostRenderer.gameObject);
    }

    private void Update()
    {
        if (inputs == null || grid == null || gridManager == null) return;

        Vector2 mouse = inputs.getMousePos();
        bool overUI = PlacementCoordinator.IsPointerOverUI();
        footprintRenderer.enabled = !overUI;

        if (placementSystem != null && placementSystem.BuildingInHand != null)
        {
            // Déplacement : le bâtiment lui-même sert de fantôme.
            BuildingObject building = placementSystem.BuildingInHand;
            Vector3Int cell = placementSystem.GetPlacementOrigin(mouse, building.GetSize());
            bool valid = placementSystem.CheckPlacement(building, cell, false) == PlacementSystem.PlacementResult.Valid;
            ShowFootprint(cell, building.GetSize(), valid ? available : unavailable);
            HideGhost();
            return;
        }

        switch (PlacementCoordinator.CurrentMode)
        {
            case PlacementCoordinator.Mode.Building when placementSystem != null:
            {
                BuildingObject prefab = PlacementCoordinator.SelectedBuilding;
                Vector3Int cell = placementSystem.GetPlacementOrigin(mouse, prefab.GetSize());
                bool valid = placementSystem.CheckPlacement(prefab, cell, true) == PlacementSystem.PlacementResult.Valid;
                ShowFootprint(cell, prefab.GetSize(), valid ? available : unavailable);
                ShowGhost(prefab, grid.CellToWorld(cell), overUI);
                break;
            }
            case PlacementCoordinator.Mode.Unit when unitPlacementSystem != null:
            {
                UnitObject prefab = PlacementCoordinator.SelectedUnit;
                bool valid = unitPlacementSystem.CheckDeploy(prefab, mouse) == UnitPlacementSystem.DeployResult.Valid;
                ShowFootprint(grid.WorldToCell(mouse), Vector2Int.one, valid ? available : unavailable);
                ShowGhost(prefab, new Vector3(mouse.x, mouse.y, 0f), overUI);
                break;
            }
            default:
            {
                Vector3Int cell = grid.WorldToCell(mouse);
                ShowFootprint(cell, Vector2Int.one, gridManager.IsCellOnTerrain(cell.x, cell.y) ? neutral : Color.clear);
                HideGhost();
                break;
            }
        }
    }

    private void ShowFootprint(Vector3Int cell, Vector2Int size, Color color)
    {
        Vector3 footprint = new Vector3(size.x * grid.cellSize.x, size.y * grid.cellSize.y, 1f);
        transform.position = grid.CellToWorld(cell) + new Vector3(footprint.x, footprint.y, 0f) / 2f;
        transform.localScale = footprint;
        footprintRenderer.color = color;
    }

    private void ShowGhost(Component prefab, Vector3 rootPosition, bool hidden)
    {
        if (ghostSource != prefab)
        {
            ghostSource = prefab;
            SpriteRenderer source = null;
            foreach (SpriteRenderer spriteRenderer in prefab.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (spriteRenderer.sprite != null) { source = spriteRenderer; break; }
            }

            ghostRenderer.sprite = source != null ? source.sprite : null;
            if (source != null)
            {
                // Reproduit la position / l'échelle du sprite dans le prefab.
                ghostRenderer.transform.localScale = source.transform.lossyScale;
                ghostOffset = source.transform.position - prefab.transform.position;
            }
        }

        ghostRenderer.enabled = !hidden && ghostRenderer.sprite != null;
        ghostRenderer.transform.position = rootPosition + ghostOffset;
        ghostRenderer.color = new Color(1f, 1f, 1f, ghostAlpha);
    }

    private void HideGhost()
    {
        if (ghostRenderer != null) ghostRenderer.enabled = false;
        ghostSource = null;
    }
}
