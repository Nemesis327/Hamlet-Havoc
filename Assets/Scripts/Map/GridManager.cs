using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Grille logique du terrain : quelles cases sont occupées par un bâtiment ou par sa zone
/// d'exclusion, et quelles cases font partie du terrain (case dans la grille ET tuile peinte).
/// </summary>
public class GridManager : MonoBehaviour
{
    public static GridManager Instance { get; private set; }

    [Header("Map Size")]
    public int width = 40;
    public int height = 40;
    [Tooltip("Case en bas à gauche de la grille logique.")]
    [SerializeField] private Vector2Int origin = Vector2Int.zero;

    [Header("Terrain")]
    [SerializeField] private Grid grid;
    [Tooltip("Tilemap du sol. Si elle contient des tuiles, seules les cases peintes sont constructibles.")]
    [SerializeField] private Tilemap terrainTilemap;

    [Header("Building Clearance")]
    [SerializeField] private Color restrictedGrassTint = new Color(0.28f, 0.48f, 0.24f, 1f);

    private Node[,] gridData;
    private readonly Dictionary<BuildingObject, Vector3Int> buildingOrigins = new Dictionary<BuildingObject, Vector3Int>();
    private readonly Dictionary<Vector3Int, Color> originalTileColors = new Dictionary<Vector3Int, Color>();
    private readonly Dictionary<Vector3Int, TileFlags> originalTileFlags = new Dictionary<Vector3Int, TileFlags>();
    private bool existingBuildingsRegistered;

    public Grid Grid => grid;
    public Tilemap TerrainTilemap => terrainTilemap;
    public Vector2Int Origin => origin;
    /// <summary>Augmente à chaque changement d'occupation : permet de ne redessiner que si besoin.</summary>
    public int OccupancyVersion { get; private set; }

    /// <summary>Déclenché quand un bâtiment est posé ou retiré (utilisé par le calcul de trajet).</summary>
    public event System.Action GridChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        if (grid == null) grid = FindAnyObjectByType<Grid>();
        if (terrainTilemap == null && grid != null) terrainTilemap = grid.GetComponentInChildren<Tilemap>();
        Initialize(width, height, origin);
    }

    /// <summary>(Re)crée la grille logique. Appelé par Awake, utilisable par les tests.</summary>
    public void Initialize(int newWidth, int newHeight, Vector2Int newOrigin, Grid newGrid = null, Tilemap newTilemap = null)
    {
        width = Mathf.Max(1, newWidth);
        height = Mathf.Max(1, newHeight);
        origin = newOrigin;
        if (newGrid != null) grid = newGrid;
        if (newTilemap != null) terrainTilemap = newTilemap;

        gridData = new Node[width, height];
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            gridData[x, y] = new Node(origin.x + x, origin.y + y);

        buildingOrigins.Clear();
        existingBuildingsRegistered = false;
        GridChanged?.Invoke();
        OccupancyVersion++;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void RegisterExistingBuildings(Grid sceneGrid)
    {
        if (existingBuildingsRegistered) return;
        if (sceneGrid != null) grid = sceneGrid;
        if (grid == null) return;
        if (terrainTilemap == null) terrainTilemap = grid.GetComponentInChildren<Tilemap>();
        existingBuildingsRegistered = true;

        foreach (BuildingObject building in FindObjectsByType<BuildingObject>())
        {
            if (building != null && !buildingOrigins.ContainsKey(building))
                RegisterBuilding(building, grid.WorldToCell(building.transform.position));
        }
    }

    // ------------------------------------------------------------------
    // Terrain
    // ------------------------------------------------------------------

    private bool TryGetNode(int x, int y, out Node node)
    {
        int ix = x - origin.x;
        int iy = y - origin.y;
        if (gridData != null && ix >= 0 && ix < width && iy >= 0 && iy < height)
        {
            node = gridData[ix, iy];
            return true;
        }
        node = null;
        return false;
    }

    private bool IsInsideGrid(int x, int y) => TryGetNode(x, y, out _);

    /// <summary>Vrai si la case est dans la grille et (s'il y a un sol peint) porte une tuile.</summary>
    public bool IsCellOnTerrain(int x, int y)
    {
        if (!IsInsideGrid(x, y)) return false;
        if (terrainTilemap == null || terrainTilemap.GetUsedTilesCount() == 0) return true;
        return terrainTilemap.HasTile(new Vector3Int(x, y, 0));
    }

    /// <summary>Vrai si toutes les cases de l'emprise sont sur le terrain.</summary>
    public bool IsAreaOnTerrain(int startX, int startY, Vector2Int size)
    {
        if (size.x <= 0 || size.y <= 0) return false;
        for (int x = startX; x < startX + size.x; x++)
        for (int y = startY; y < startY + size.y; y++)
            if (!IsCellOnTerrain(x, y)) return false;
        return true;
    }

    /// <summary>Vrai si le point du monde est sur une case du terrain.</summary>
    public bool IsWorldPointOnTerrain(Vector2 worldPoint)
    {
        if (grid == null) return false;
        Vector3Int cell = grid.WorldToCell(worldPoint);
        return IsCellOnTerrain(cell.x, cell.y);
    }

    /// <summary>Vrai si un bâtiment occupe physiquement la case (hors zone d'exclusion).</summary>
    public bool HasBuildingOnCell(int x, int y)
    {
        return TryGetNode(x, y, out Node node) && node.buildingOccupants > 0;
    }

    // ------------------------------------------------------------------
    // Occupation
    // ------------------------------------------------------------------

    public bool IsCellFree(int x, int y)
    {
        return IsCellOnTerrain(x, y) && TryGetNode(x, y, out Node node) && !node.isOccupied;
    }

    public bool IsPlacementAreaFree(int startX, int startY, Vector2Int size, int exclusionRadius)
    {
        if (size.x <= 0 || size.y <= 0) return false;
        exclusionRadius = Mathf.Max(0, exclusionRadius);

        // L'emprise doit être sur le terrain et hors de toute emprise / zone d'exclusion.
        for (int x = startX; x < startX + size.x; x++)
        for (int y = startY; y < startY + size.y; y++)
            if (!IsCellFree(x, y)) return false;

        // La zone d'exclusion du nouveau bâtiment ne doit recouvrir aucun bâtiment.
        for (int x = startX - exclusionRadius; x < startX + size.x + exclusionRadius; x++)
        for (int y = startY - exclusionRadius; y < startY + size.y + exclusionRadius; y++)
        {
            if (IsInsideFootprint(x, y, startX, startY, size)) continue;
            if (HasBuildingOnCell(x, y)) return false;
        }

        return true;
    }

    public void RegisterBuilding(BuildingObject building, Vector3Int cell)
    {
        if (building == null) return;

        UnregisterBuilding(building);
        buildingOrigins.Add(building, cell);
        building.Destroyed -= HandleBuildingDestroyed;
        building.Destroyed += HandleBuildingDestroyed;

        Vector2Int size = building.GetSize();
        AdjustFootprint(cell.x, cell.y, size, 1);
        AdjustExclusionZone(cell.x, cell.y, size, Mathf.Max(0, building.GetExclusionRadius()), 1);
        GridChanged?.Invoke();
        OccupancyVersion++;
    }

    public bool UnregisterBuilding(BuildingObject building)
    {
        if (ReferenceEquals(building, null) || !buildingOrigins.TryGetValue(building, out Vector3Int cell))
            return false;

        building.Destroyed -= HandleBuildingDestroyed;
        buildingOrigins.Remove(building);

        Vector2Int size = building.GetSize();
        AdjustFootprint(cell.x, cell.y, size, -1);
        AdjustExclusionZone(cell.x, cell.y, size, Mathf.Max(0, building.GetExclusionRadius()), -1);
        GridChanged?.Invoke();
        OccupancyVersion++;
        return true;
    }

    /// <summary>
    /// Vrai si la case est sur un bâtiment ou à <= <paramref name="distance"/> cases de lui (diagonales comprises).
    /// Les pièges sont ignorés : sinon la zone interdite révélerait les bombes cachées.
    /// </summary>
    public bool IsNearBuilding(int x, int y, int distance)
    {
        distance = Mathf.Max(0, distance);
        foreach (KeyValuePair<BuildingObject, Vector3Int> entry in buildingOrigins)
        {
            if (entry.Key == null || entry.Key is TrapBuilding) continue;
            Vector2Int size = entry.Key.GetSize();
            if (x >= entry.Value.x - distance && x < entry.Value.x + size.x + distance
                && y >= entry.Value.y - distance && y < entry.Value.y + size.y + distance)
                return true;
        }
        return false;
    }

    public bool TryGetBuildingCell(BuildingObject building, out Vector3Int cell)
    {
        return buildingOrigins.TryGetValue(building, out cell);
    }

    private void HandleBuildingDestroyed(BuildingObject building) => UnregisterBuilding(building);

    // Compatibilité avec le code existant (Village).
    public void SetCellOccupied(int x, int y)
    {
        if (TryGetNode(x, y, out Node node)) node.buildingOccupants++;
        GridChanged?.Invoke();
    }

    public void SetCellFree(int x, int y)
    {
        if (TryGetNode(x, y, out Node node)) node.buildingOccupants = Mathf.Max(0, node.buildingOccupants - 1);
        GridChanged?.Invoke();
    }

    private void AdjustFootprint(int startX, int startY, Vector2Int size, int amount)
    {
        for (int x = startX; x < startX + size.x; x++)
        for (int y = startY; y < startY + size.y; y++)
            if (TryGetNode(x, y, out Node node))
                node.buildingOccupants = Mathf.Max(0, node.buildingOccupants + amount);
    }

    private void AdjustExclusionZone(int startX, int startY, Vector2Int size, int radius, int amount)
    {
        if (radius <= 0) return;
        for (int x = startX - radius; x < startX + size.x + radius; x++)
        for (int y = startY - radius; y < startY + size.y + radius; y++)
        {
            if (IsInsideFootprint(x, y, startX, startY, size) || !TryGetNode(x, y, out Node node)) continue;
            node.restrictedOccupants = Mathf.Max(0, node.restrictedOccupants + amount);
            RefreshTerrainColor(x, y, node.restrictedOccupants > 0);
        }
    }

    private void RefreshTerrainColor(int x, int y, bool isRestricted)
    {
        if (terrainTilemap == null) return;

        Vector3Int cell = new Vector3Int(x, y, 0);
        if (!terrainTilemap.HasTile(cell)) return;

        if (isRestricted)
        {
            if (!originalTileColors.ContainsKey(cell))
            {
                originalTileColors.Add(cell, terrainTilemap.GetColor(cell));
                originalTileFlags.Add(cell, terrainTilemap.GetTileFlags(cell));
                terrainTilemap.SetTileFlags(cell, TileFlags.None);
            }
            terrainTilemap.SetColor(cell, restrictedGrassTint);
        }
        else if (originalTileColors.TryGetValue(cell, out Color originalColor))
        {
            terrainTilemap.SetColor(cell, originalColor);
            originalTileColors.Remove(cell);
            if (originalTileFlags.TryGetValue(cell, out TileFlags originalFlags))
            {
                terrainTilemap.SetTileFlags(cell, originalFlags);
                originalTileFlags.Remove(cell);
            }
        }
    }

    private static bool IsInsideFootprint(int x, int y, int startX, int startY, Vector2Int size)
    {
        return x >= startX && x < startX + size.x && y >= startY && y < startY + size.y;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Vector3 center = new Vector3(origin.x + width / 2f, origin.y + height / 2f, 0f);
        Gizmos.DrawWireCube(center, new Vector3(width, height, 0f));
    }
}
