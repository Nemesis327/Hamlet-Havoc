using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Pas de troupe à 3 cases ou moins d'un bâtiment ; les bombes cachées ne comptent pas.</summary>
public class DeployZoneTest
{
    private readonly List<GameObject> created = new List<GameObject>();
    private GridManager gridManager;

    [SetUp]
    public void SetUp()
    {
        GameObject root = Create("Grid");
        Grid grid = root.AddComponent<Grid>();
        gridManager = root.AddComponent<GridManager>();
        gridManager.Initialize(20, 20, Vector2Int.zero, grid);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = created.Count - 1; i >= 0; i--)
            if (created[i] != null) Object.DestroyImmediate(created[i]);
        created.Clear();
    }

    private GameObject Create(string name)
    {
        GameObject go = new GameObject(name);
        created.Add(go);
        return go;
    }

    private T Register<T>(int x, int y, int size) where T : BuildingObject
    {
        T building = Create(typeof(T).Name).AddComponent<T>();
        building.SetSize(new Vector2Int(size, size));
        gridManager.RegisterBuilding(building, new Vector3Int(x, y, 0));
        return building;
    }

    [Test]
    public void ThreeCellsAroundABuildingAreForbidden()
    {
        Register<BaseBuilding>(8, 8, 2); // occupe les cases 8 et 9

        Assert.IsTrue(gridManager.IsNearBuilding(8, 8, 3), "Sur le bâtiment.");
        Assert.IsTrue(gridManager.IsNearBuilding(5, 8, 3), "3 cases à gauche.");
        Assert.IsFalse(gridManager.IsNearBuilding(4, 8, 3), "4 cases à gauche.");
        Assert.IsTrue(gridManager.IsNearBuilding(12, 12, 3), "3 cases en diagonale.");
        Assert.IsFalse(gridManager.IsNearBuilding(13, 12, 3), "4 cases à droite.");
    }

    [Test]
    public void HiddenTrapsDoNotRevealThemselves()
    {
        Register<TrapBuilding>(10, 10, 1);
        Assert.IsFalse(gridManager.IsNearBuilding(10, 10, 3));
        Assert.IsFalse(gridManager.IsNearBuilding(11, 10, 3));
    }

    [Test]
    public void TheZoneFollowsTheBuildings()
    {
        int version = gridManager.OccupancyVersion;
        BaseBuilding building = Register<BaseBuilding>(2, 2, 1);
        Assert.Greater(gridManager.OccupancyVersion, version, "La zone doit être redessinée.");

        gridManager.UnregisterBuilding(building);
        Assert.IsFalse(gridManager.IsNearBuilding(2, 2, 3), "Bâtiment revendu : la zone disparaît.");
    }
}
