using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Un bâtiment d'un village sauvegardé.</summary>
[Serializable]
public class VillageBuildingData
{
    public string prefabName;
    public Vector2Int cell;
    /// <summary>Faux pour les anciens fichiers, qui ne contenaient que la position dans le monde.</summary>
    public bool hasCell;
    public Vector2 position;
}

/// <summary>Village sauvegardé (base de l'envoi à l'adversaire).</summary>
[Serializable]
public class VillageData
{
    public VillageBuildingData[] buildings = new VillageBuildingData[0];
}

/// <summary>
/// Conversion d'un village en JSON et inversement. Les bâtiments sont identifiés par le nom
/// de leur prefab (avec ou sans « (Clone) ») et repérés par leur case sur la grille.
/// </summary>
public static class VillageSerializer
{
    /// <summary>Nom du prefab d'un bâtiment posé (sans « (Clone) » ni « Variant »).</summary>
    public static string CleanName(string name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        return name.Replace("(Clone)", string.Empty).Trim();
    }

    /// <summary>Décrit les bâtiments donnés (les cases viennent de la grille si elle les connaît).</summary>
    public static VillageData Capture(IEnumerable<BuildingObject> buildings, GridManager gridManager)
    {
        List<VillageBuildingData> entries = new List<VillageBuildingData>();
        foreach (BuildingObject building in buildings)
        {
            if (building == null) continue;
            Vector3Int cell;
            if (gridManager == null || !gridManager.TryGetBuildingCell(building, out cell))
                cell = gridManager != null && gridManager.Grid != null
                    ? gridManager.Grid.WorldToCell(building.transform.position)
                    : Vector3Int.FloorToInt(building.transform.position);

            entries.Add(new VillageBuildingData
            {
                prefabName = CleanName(building.name),
                cell = new Vector2Int(cell.x, cell.y),
                hasCell = true,
                position = building.transform.position
            });
        }
        return new VillageData { buildings = entries.ToArray() };
    }

    public static string ToJson(VillageData data) => JsonUtility.ToJson(data ?? new VillageData(), true);

    public static VillageData FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new VillageData();
        VillageData data = JsonUtility.FromJson<VillageData>(json);
        if (data == null) return new VillageData();
        if (data.buildings == null) data.buildings = new VillageBuildingData[0];
        return data;
    }

    /// <summary>Prefab dont le nom correspond (null si aucun).</summary>
    public static BuildingObject FindPrefab(IEnumerable<BuildingObject> prefabs, string prefabName)
    {
        string wanted = CleanName(prefabName);
        foreach (BuildingObject prefab in prefabs)
            if (prefab != null && CleanName(prefab.name) == wanted) return prefab;
        return null;
    }

    /// <summary>
    /// Recrée les bâtiments du village avec <paramref name="place"/> (prefab, case) → bâtiment posé ou null.
    /// Les noms inconnus et les places prises sont ignorés (avec un avertissement). Renvoie le nombre de bâtiments posés.
    /// </summary>
    public static int Load(VillageData data, IEnumerable<BuildingObject> prefabs, Func<Vector2, Vector3Int> worldToCell,
        Func<BuildingObject, Vector3Int, BuildingObject> place)
    {
        if (data == null || data.buildings == null || place == null) return 0;
        List<BuildingObject> prefabList = new List<BuildingObject>(prefabs);
        int placed = 0;
        foreach (VillageBuildingData entry in data.buildings)
        {
            if (entry == null) continue;
            BuildingObject prefab = FindPrefab(prefabList, entry.prefabName);
            if (prefab == null)
            {
                Debug.LogWarning("Village : bâtiment « " + entry.prefabName + " » inconnu, ignoré.");
                continue;
            }

            Vector3Int cell = entry.hasCell || worldToCell == null
                ? new Vector3Int(entry.cell.x, entry.cell.y, 0)
                : worldToCell(entry.position);

            if (place(prefab, cell) != null) placed++;
            else Debug.LogWarning("Village : impossible de poser « " + entry.prefabName + " » en " + cell + ".");
        }
        return placed;
    }
}
