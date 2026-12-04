using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Sauvegarde et chargement du village du joueur actif en JSON (base de l'envoi à l'adversaire).
/// La conversion est faite par <see cref="VillageSerializer"/> ; ce composant fait le lien avec la scène.
/// Les prefabs reconnus sont ceux de <see cref="prefabs"/>, plus ceux de la barre de sélection et la Maison.
/// </summary>
public class Village : MonoBehaviour
{
    [SerializeField] private GameObject[] prefabs = new GameObject[0];
    [SerializeField] private string fileName = "village.json";

    private PlacementSystem placementSystem;

    /// <summary>Bâtiments du village du joueur actif.</summary>
    public List<BuildingObject> GetBuildings()
    {
        List<BuildingObject> result = new List<BuildingObject>();
        if (!FindPlacement()) return result;

        Transform root = placementSystem.ActiveVillageRoot;
        if (root != null)
        {
            root.GetComponentsInChildren(true, result);
            return result;
        }

        for (int i = 0; i < Combattant.All.Count; i++)
            if (Combattant.All[i] is BuildingObject building && building.TeamId == placementSystem.PlayerTeam)
                result.Add(building);
        return result;
    }

    private bool FindPlacement()
    {
        if (placementSystem != null) return true;
        GameObject manager = GameObject.FindGameObjectWithTag("GameManager");
        if (manager != null) placementSystem = manager.GetComponent<PlacementSystem>();
        if (placementSystem == null) placementSystem = FindAnyObjectByType<PlacementSystem>();
        if (placementSystem == null) Debug.LogError("Village : PlacementSystem introuvable.", this);
        return placementSystem != null;
    }

    /// <summary>Prefabs reconnus au chargement.</summary>
    private List<BuildingObject> KnownPrefabs()
    {
        List<BuildingObject> known = new List<BuildingObject>();
        foreach (GameObject prefab in prefabs)
        {
            BuildingObject building = prefab != null ? prefab.GetComponent<BuildingObject>() : null;
            if (building != null) known.Add(building);
        }

        SelectionBar bar = FindAnyObjectByType<SelectionBar>();
        if (bar != null) known.AddRange(bar.BuildingPrefabs);
        if (placementSystem != null && placementSystem.CentralBuildingPrefab != null) known.Add(placementSystem.CentralBuildingPrefab);
        return known;
    }

    /// <summary>Village du joueur actif en JSON.</summary>
    public string SaveVillage()
    {
        if (!FindPlacement()) return string.Empty;
        return VillageSerializer.ToJson(VillageSerializer.Capture(GetBuildings(), placementSystem.GetGridManager()));
    }

    /// <summary>Écrit le village du joueur actif dans le fichier JSON.</summary>
    public void SendVillage()
    {
        string json = SaveVillage();
        if (string.IsNullOrEmpty(json)) return;
        File.WriteAllText(fileName, json);
        Debug.Log("Village enregistré dans " + fileName);
        //Envoyer (à voir avec réseau)
    }

    /// <summary>Remplace le village du joueur actif par celui du fichier JSON.</summary>
    public void LoadVillage(string jsonFile)
    {
        if (!FindPlacement()) return;
        string path = string.IsNullOrEmpty(jsonFile) ? fileName : jsonFile;
        if (!File.Exists(path))
        {
            Debug.LogError("Village : fichier introuvable : " + path, this);
            return;
        }

        LoadVillageFromJson(File.ReadAllText(path));
    }

    /// <summary>Remplace le village du joueur actif par celui décrit en JSON. Renvoie le nombre de bâtiments posés.</summary>
    public int LoadVillageFromJson(string json)
    {
        if (!FindPlacement()) return 0;
        VillageData data = VillageSerializer.FromJson(json);
        ClearVillage();

        Grid grid = placementSystem.Grid;
        return VillageSerializer.Load(data, KnownPrefabs(),
            position => grid != null ? grid.WorldToCell(position) : Vector3Int.FloorToInt(position),
            placementSystem.PlaceForFree);
    }

    /// <summary>Supprime tous les bâtiments du village du joueur actif.</summary>
    public void ClearVillage()
    {
        if (!FindPlacement()) return;
        foreach (BuildingObject building in GetBuildings())
        {
            placementSystem.DestroyBuilding(building.gameObject);
            building.gameObject.SetActive(false); // sort tout de suite du registre des combattants
            Destroy(building.gameObject);
        }
    }

    [ContextMenu("erase json")]
    public void EraseJson()
    {
        File.Delete(fileName);
    }
}
