using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Village d'un joueur : racine qui contient tous ses bâtiments.
/// Les deux villages partagent le même terrain ; un seul est affiché à la fois
/// (le sien pendant la construction et la préparation, celui du défenseur pendant l'attaque).
/// Cacher un village le retire de la grille et du combat ; l'afficher le remet à sa place.
/// </summary>
public class PlayerVillage : MonoBehaviour
{
    [SerializeField, Min(1)] private int playerId = 1;

    private readonly Dictionary<BuildingObject, Vector3Int> savedCells = new Dictionary<BuildingObject, Vector3Int>();

    public int PlayerId => playerId;
    public bool IsShown => gameObject.activeSelf;

    /// <summary>Crée la racine du village d'un joueur.</summary>
    public static PlayerVillage Create(int playerId, Transform parent = null)
    {
        GameObject go = new GameObject("Village Joueur " + playerId);
        if (parent != null) go.transform.SetParent(parent, false);
        PlayerVillage village = go.AddComponent<PlayerVillage>();
        village.playerId = Mathf.Max(1, playerId);
        return village;
    }

    /// <summary>Tous les bâtiments du village, même s'il est caché.</summary>
    public List<BuildingObject> GetBuildings()
    {
        List<BuildingObject> buildings = new List<BuildingObject>();
        GetComponentsInChildren(true, buildings);
        return buildings;
    }

    /// <summary>Bâtiment principal (Maison) du village, ou null.</summary>
    public BuildingObject FindCentral()
    {
        foreach (BuildingObject building in GetComponentsInChildren<BuildingObject>(true))
            if (building.IsCentral()) return building;
        return null;
    }

    /// <summary>Affiche le village et réserve ses cases sur la grille.</summary>
    public void Show(GridManager gridManager)
    {
        if (IsShown) return;
        gameObject.SetActive(true);
        if (gridManager == null) return;

        foreach (BuildingObject building in GetComponentsInChildren<BuildingObject>(true))
        {
            Vector3Int cell = savedCells.TryGetValue(building, out Vector3Int saved)
                ? saved
                : (gridManager.Grid != null ? gridManager.Grid.WorldToCell(building.transform.position) : Vector3Int.zero);
            gridManager.RegisterBuilding(building, cell);
        }
        savedCells.Clear();
    }

    /// <summary>Cache le village : ses cases sont libérées et ses bâtiments quittent le combat.</summary>
    public void Hide(GridManager gridManager)
    {
        if (!IsShown) return;
        savedCells.Clear();
        if (gridManager != null)
        {
            foreach (BuildingObject building in GetComponentsInChildren<BuildingObject>(true))
            {
                if (gridManager.TryGetBuildingCell(building, out Vector3Int cell)) savedCells[building] = cell;
                gridManager.UnregisterBuilding(building);
            }
        }
        gameObject.SetActive(false);
    }

    /// <summary>Remet tous les bâtiments du village à neuf (fin de manche).</summary>
    public void RestoreAll() => BuildingObject.RestoreAllUnder(transform);
}
