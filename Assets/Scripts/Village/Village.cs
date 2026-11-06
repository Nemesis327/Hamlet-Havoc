using System.IO;
using UnityEngine;

public class Village : MonoBehaviour
{
    [SerializeField] private GameObject[] prefabs;
    [SerializeField] private GameObject[] buildings;
    private PlacementSystem placementSystem;
    [System.Serializable]
    public class buildingInfo
    {
        public string prefabName;
        public Vector2 position;
    }
    [System.Serializable]
    public class buildingsInfo
    {
        public buildingInfo[] buildings;
    }

    public GameObject[] GetBuildings() { return buildings; }

    private void Start()
    {
        placementSystem = GameObject.FindGameObjectWithTag("GameManager")
            .GetComponent<PlacementSystem>();
    }


    public void SaveVillage()
    {
        buildings =
            GameObject.FindGameObjectsWithTag("Building");
    }

    public void SendVillage()
    {
        //Sauvegarde du village
        SaveVillage();

        //Création du fichier JSON
        buildingsInfo buildingsToJson = new buildingsInfo();

        int i=0;
        buildingsToJson.buildings = new buildingInfo[buildings.Length];
        foreach (GameObject buildingObject in buildings)
        {
            buildingObject buildingScript =
                buildingObject.GetComponent<buildingObject>();

            buildingInfo buildingInfo = new buildingInfo();
            //Ajout des infos
            buildingInfo.prefabName = buildingObject.name;
            buildingInfo.position = buildingObject.transform.position;

            buildingsToJson.buildings[i] = buildingInfo;

            i++;
        }

        string json = JsonUtility.ToJson(buildingsToJson);

        File.WriteAllText("village.json", json);

        Debug.Log(json);

        //Envoyer (à voir avec réseau)
    }

    public void LoadVillage(string jsonFile)
    {
        //Suppression du village courant
        ClearVillage();

        //Recréation du village à partir du JSON
        string json = File.ReadAllText(jsonFile);
        buildingsInfo buildingsInJson = JsonUtility.FromJson<buildingsInfo>(json);
        foreach(buildingInfo buildingInfo in buildingsInJson.buildings)
        {
            //Placement des bâtiments
            GameObject building;
            //ATTENTION : - NE PAS OUBLIER DE RAJOUTER (Clone)
            //            - NE PAS OUBLIER DE VERIFIER QU'ON PREND
            //            LA BONNE PREFAB
            switch (buildingInfo.prefabName)
            {
                case "Canon(Clone)":
                    building = prefabs[0];
                    break;
                case "Elexir(Clone)":
                    building = prefabs[1];
                    break;
                case "Maison(Clone)":
                    building = prefabs[2];
                    break;
                default:
                    building = new GameObject();
                    Debug.LogError("building '" + buildingInfo.prefabName
                        + "' not found");
                    break;
            }
            
            building.transform.position = buildingInfo.position;
            
            //Lock des cases correspondantes
            placementSystem.LockCases(
                new Vector2Int(
                    (int)building.transform.position.x,
                    (int)building.transform.position.y
                ),
                new Vector2Int(
                    (int)building.GetComponent<buildingObject>().GetSize().x,
                    (int)building.GetComponent<buildingObject>().GetSize().y
                )
            );

            Instantiate(building);
        }
    }
    public void ClearVillage()
    {
        //Prise en compte des bâtiments du village courant
        SaveVillage();

        //Suppression des bâtiments
        foreach(GameObject building in buildings)
        {
            placementSystem.UnlockCases(
                new Vector2Int(
                    (int)building.transform.position.x,
                    (int)building.transform.position.y
                ),
                building.GetComponent<buildingObject>().GetSize()
            );
            Destroy(building);
        }

        //Remise à 0 de l'inventaire
        buildings = new GameObject[0];
    }
    [ContextMenu("erase json")]
    public void EraseJson()
    {
        File.Delete("village.json");
    }
}
