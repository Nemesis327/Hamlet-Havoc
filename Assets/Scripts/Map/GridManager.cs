using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class GridManager : MonoBehaviour
{
    public static GridManager Instance { get; private set; }

    [Header("Map Size")]
    public int width = 20;
    public int height = 20;

    [Header("Building Clearance")]
    [SerializeField] private Color restrictedGrassTint = new Color(0.28f, 0.48f, 0.24f, 1f);

    private Node[,] gridData;
    private Tilemap terrainTilemap;
    private readonly Dictionary<BuildingObject, Vector3Int> buildingOrigins = new Dictionary<BuildingObject, Vector3Int>();
    private readonly Dictionary<Vector3Int, Color> originalTileColors = new Dictionary<Vector3Int, Color>();
    private readonly Dictionary<Vector3Int, TileFlags> originalTileFlags = new Dictionary<Vector3Int, TileFlags>();
    private bool existingBuildingsRegistered;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        GenerateLogicalGrid();
    }

    private void GenerateLogicalGrid()
    {
        gridData = new Node[width, height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                gridData[x, y] = new Node(x, y);
            }
        }

        Debug.Log($"La grille logique de {width}x{height} a ete generee en memoire.");
    }

    public void RegisterExistingBuildings(Grid grid)
    {
        if (existingBuildingsRegistered || grid == null)
            return;

        terrainTilemap = grid.GetComponentInChildren<Tilemap>();
        existingBuildingsRegistered = true;
        BuildingObject[] buildings = FindObjectsByType<BuildingObject>();

        foreach (BuildingObject building in buildings)
        {
            if (building != null && !buildingOrigins.ContainsKey(building))
                RegisterBuilding(building, grid.WorldToCell(building.transform.position));
        }
    }

    public bool IsCellFree(int x, int y)
    {
        if (!IsInsideGrid(x, y))
            return false;

        return !gridData[x, y].isOccupied;
    }

    public bool IsPlacementAreaFree(int startX, int startY, Vector2Int size, int exclusionRadius)
    {
        if (size.x <= 0 || size.y <= 0)
            return false;

        exclusionRadius = Mathf.Max(0, exclusionRadius);

        // The building footprint must stay inside the map and avoid every existing footprint and clearance zone.
        for (int x = startX; x < startX + size.x; x++)
        {
            for (int y = startY; y < startY + size.y; y++)
            {
                if (!IsCellFree(x, y))
                    return false;
            }
        }

        // A new clearance zone may overlap another clearance zone, but it cannot cover a building.
        for (int x = startX - exclusionRadius; x < startX + size.x + exclusionRadius; x++)
        {
            for (int y = startY - exclusionRadius; y < startY + size.y + exclusionRadius; y++)
            {
                if (IsInsideBuildingFootprint(x, y, startX, startY, size))
                    continue;

                if (IsInsideGrid(x, y) && gridData[x, y].buildingOccupants > 0)
                    return false;
            }
        }

        return true;
    }

    public void RegisterBuilding(BuildingObject building, Vector3Int origin)
    {
        if (building == null)
            return;

        UnregisterBuilding(building);

        Vector2Int size = building.GetSize();
        int exclusionRadius = Mathf.Max(0, building.GetExclusionRadius());
        buildingOrigins.Add(building, origin);
        building.Destroyed += HandleBuildingDestroyed;

        AdjustBuildingFootprint(origin.x, origin.y, size, 1);
        AdjustExclusionZone(origin.x, origin.y, size, exclusionRadius, 1);
    }

    public bool UnregisterBuilding(BuildingObject building)
    {
        // ReferenceEquals : "== null" serait vrai pour un bâtiment déjà détruit par Unity
        if (ReferenceEquals(building, null) || !buildingOrigins.TryGetValue(building, out Vector3Int origin))
            return false;

        Vector2Int size = building.GetSize();
        int exclusionRadius = Mathf.Max(0, building.GetExclusionRadius());
        building.Destroyed -= HandleBuildingDestroyed;
        buildingOrigins.Remove(building);

        AdjustBuildingFootprint(origin.x, origin.y, size, -1);
        AdjustExclusionZone(origin.x, origin.y, size, exclusionRadius, -1);
        return true;
    }

    private void HandleBuildingDestroyed(BuildingObject building)
    {
        UnregisterBuilding(building);
    }

    private void AdjustBuildingFootprint(int startX, int startY, Vector2Int size, int amount)
    {
        for (int x = startX; x < startX + size.x; x++)
        {
            for (int y = startY; y < startY + size.y; y++)
            {
                if (!IsInsideGrid(x, y))
                    continue;

                gridData[x, y].buildingOccupants = Mathf.Max(0, gridData[x, y].buildingOccupants + amount);
            }
        }
    }

    private void AdjustExclusionZone(int startX, int startY, Vector2Int size, int radius, int amount)
    {
        if (radius <= 0)
            return;

        for (int x = startX - radius; x < startX + size.x + radius; x++)
        {
            for (int y = startY - radius; y < startY + size.y + radius; y++)
            {
                if (IsInsideBuildingFootprint(x, y, startX, startY, size) || !IsInsideGrid(x, y))
                    continue;

                Node node = gridData[x, y];
                node.restrictedOccupants = Mathf.Max(0, node.restrictedOccupants + amount);
                RefreshTerrainColor(x, y, node.restrictedOccupants > 0);
            }
        }
    }

    private void RefreshTerrainColor(int x, int y, bool isRestricted)
    {
        if (terrainTilemap == null)
            return;

        Vector3Int cell = new Vector3Int(x, y, 0);
        if (terrainTilemap.GetTile(cell) == null)
            return;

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

    private bool IsInsideGrid(int x, int y)
    {
        return x >= 0 && x < width && y >= 0 && y < height;
    }

    private static bool IsInsideBuildingFootprint(int x, int y, int startX, int startY, Vector2Int size)
    {
        return x >= startX && x < startX + size.x && y >= startY && y < startY + size.y;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Vector3 center = transform.position + new Vector3(width / 2f, height / 2f, -1f);
        Vector3 size = new Vector3(width, height, 1f);
        Gizmos.DrawWireCube(center, size);
    }
}
