using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Sauvegarde et chargement d'un village en JSON (Village.cs était cassé : noms « (Clone) », 3 prefabs codés en dur).</summary>
public class VillageSerializerTest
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

    private BuildingObject Prefab(string name, int size)
    {
        BaseBuilding prefab = Create(name).AddComponent<BaseBuilding>();
        prefab.SetSize(new Vector2Int(size, size));
        return prefab;
    }

    [Test]
    public void CloneSuffixIsIgnored()
    {
        Assert.AreEqual("Canon", VillageSerializer.CleanName("Canon(Clone)"));
        Assert.AreEqual("Ferme", VillageSerializer.CleanName(" Ferme "));
    }

    [Test]
    public void SavedVillageIsRebuiltAtTheSameCells()
    {
        BuildingObject canon = Prefab("Canon", 2);
        BuildingObject banque = Prefab("Banque", 3);

        BuildingObject placedCanon = Object.Instantiate(canon);
        placedCanon.name = "Canon";
        created.Add(placedCanon.gameObject);
        gridManager.RegisterBuilding(placedCanon, new Vector3Int(2, 3, 0));
        BuildingObject placedBanque = Object.Instantiate(banque);
        created.Add(placedBanque.gameObject);
        gridManager.RegisterBuilding(placedBanque, new Vector3Int(10, 11, 0));

        string json = VillageSerializer.ToJson(VillageSerializer.Capture(new[] { placedCanon, placedBanque }, gridManager));
        VillageData data = VillageSerializer.FromJson(json);
        Assert.AreEqual(2, data.buildings.Length);
        Assert.AreEqual("Banque", data.buildings[1].prefabName, "Le « (Clone) » est retiré à la sauvegarde.");

        List<(string, Vector3Int)> rebuilt = new List<(string, Vector3Int)>();
        int count = VillageSerializer.Load(data, new[] { canon, banque }, null, (prefab, cell) =>
        {
            rebuilt.Add((prefab.name, cell));
            return prefab;
        });

        Assert.AreEqual(2, count);
        Assert.AreEqual(("Canon", new Vector3Int(2, 3, 0)), rebuilt[0]);
        Assert.AreEqual(("Banque", new Vector3Int(10, 11, 0)), rebuilt[1]);
    }

    [Test]
    public void OldFilesWithWorldPositionsAndUnknownBuildingsStillLoad()
    {
        BuildingObject canon = Prefab("Canon", 2);
        const string oldJson = "{\"buildings\":[{\"prefabName\":\"Canon(Clone)\",\"position\":{\"x\":4.0,\"y\":5.0}}," +
                               "{\"prefabName\":\"Tour(Clone)\",\"position\":{\"x\":1.0,\"y\":1.0}}]}";

        List<Vector3Int> cells = new List<Vector3Int>();
        UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Tour"));
        int count = VillageSerializer.Load(VillageSerializer.FromJson(oldJson), new[] { canon },
            position => new Vector3Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y), 0),
            (prefab, cell) => { cells.Add(cell); return prefab; });

        Assert.AreEqual(1, count, "Le bâtiment inconnu est ignoré.");
        Assert.AreEqual(new Vector3Int(4, 5, 0), cells[0]);
    }

    [Test]
    public void EmptyJsonGivesAnEmptyVillage()
    {
        Assert.AreEqual(0, VillageSerializer.FromJson("").buildings.Length);
        Assert.AreEqual(0, VillageSerializer.Load(null, new BuildingObject[0], null, (p, c) => p));
    }
}
