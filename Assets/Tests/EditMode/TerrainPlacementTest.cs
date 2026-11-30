using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>Règles de placement : rien hors du terrain, pas de chevauchement, zone d'exclusion.</summary>
public class TerrainPlacementTest
{
    private GameObject root;
    private GridManager gridManager;
    private Tile tile;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("Test Grid");
        Grid grid = root.AddComponent<Grid>();
        GameObject tilemapObject = new GameObject("Tilemap");
        tilemapObject.transform.SetParent(root.transform);
        Tilemap tilemap = tilemapObject.AddComponent<Tilemap>();

        // Terrain peint de 10x10, mais la grille logique fait 12x12 :
        // les cases 10 et 11 sont dans la grille mais hors du terrain.
        tile = ScriptableObject.CreateInstance<Tile>();
        for (int x = 0; x < 10; x++)
        for (int y = 0; y < 10; y++)
            tilemap.SetTile(new Vector3Int(x, y, 0), tile);

        gridManager = root.AddComponent<GridManager>();
        gridManager.Initialize(12, 12, Vector2Int.zero, grid, tilemap);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(tile);
    }

    [Test]
    public void CellsOutsideTheGridAreNotOnTerrain()
    {
        Assert.IsFalse(gridManager.IsCellOnTerrain(-1, 0));
        Assert.IsFalse(gridManager.IsCellOnTerrain(0, 12));
    }

    [Test]
    public void CellsWithoutTileAreNotOnTerrain()
    {
        Assert.IsTrue(gridManager.IsCellOnTerrain(9, 9));
        Assert.IsFalse(gridManager.IsCellOnTerrain(10, 5));
    }

    [Test]
    public void BuildingCannotOverflowTheTerrain()
    {
        Vector2Int size = new Vector2Int(2, 2);
        Assert.IsTrue(gridManager.IsPlacementAreaFree(8, 8, size, 0));
        Assert.IsFalse(gridManager.IsPlacementAreaFree(9, 8, size, 0));
        Assert.IsFalse(gridManager.IsPlacementAreaFree(-1, 0, size, 0));
    }

    private BaseBuilding CreateBuilding(Vector2Int size)
    {
        GameObject buildingObject = new GameObject("Building");
        buildingObject.transform.SetParent(root.transform);
        BaseBuilding building = buildingObject.AddComponent<BaseBuilding>();
        building.SetSize(size);
        return building;
    }

    [Test]
    public void BuildingsCanTouchButNotOverlap()
    {
        BaseBuilding building = CreateBuilding(new Vector2Int(2, 2));
        Assert.AreEqual(0, building.GetExclusionRadius(), "pas de zone d'exclusion par défaut");

        gridManager.RegisterBuilding(building, new Vector3Int(4, 4, 0));

        Assert.IsTrue(gridManager.HasBuildingOnCell(5, 5));
        Assert.IsFalse(gridManager.IsPlacementAreaFree(5, 5, Vector2Int.one, 0), "chevauchement");
        Assert.IsTrue(gridManager.IsPlacementAreaFree(6, 4, Vector2Int.one, 0), "collé à droite");
        Assert.IsTrue(gridManager.IsPlacementAreaFree(4, 6, Vector2Int.one, 0), "collé au-dessus");

        gridManager.UnregisterBuilding(building);
        Assert.IsTrue(gridManager.IsPlacementAreaFree(5, 5, Vector2Int.one, 0), "cases libérées");
    }

    [Test]
    public void OptionalExclusionZoneStillWorks()
    {
        BaseBuilding building = CreateBuilding(new Vector2Int(2, 2));
        building.SetExclusionRadius(1);
        gridManager.RegisterBuilding(building, new Vector3Int(4, 4, 0));

        Assert.IsFalse(gridManager.IsPlacementAreaFree(6, 4, Vector2Int.one, 0), "zone d'exclusion");
        Assert.IsTrue(gridManager.IsPlacementAreaFree(7, 4, Vector2Int.one, 0));
    }
}
