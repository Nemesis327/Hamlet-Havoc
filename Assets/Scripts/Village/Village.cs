using UnityEngine;

public class Village : MonoBehaviour
{
    [SerializeField] private GameObject[] buildings;
    private PlacementSystem placementSystem;
    [System.Serializable]
    public class buildingInfo
    {
        public string type;
        public Vector2 position;
        public string name;
        public Sprite sprite;
        public int price;
        public Vector2 size;
        public int hpMax;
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
            buildingInfo.type = buildingScript.GetType().ToString();
            buildingInfo.position = buildingObject.transform.position;
            buildingInfo.name = buildingScript.GetName();
            buildingInfo.sprite = buildingScript.GetSprite();
            buildingInfo.price = buildingScript.GetPrice();
            buildingInfo.size = buildingScript.GetSize();
            buildingInfo.hpMax = buildingScript.GetHpMax();

            buildingsToJson.buildings[i] = buildingInfo;

            i++;
        }

        string json = JsonUtility.ToJson(buildingsToJson);
        Debug.Log(json);

        //Envoyer (à voir avec réseau)
    }

    public void LoadVillage(string json)
    {
        //Suppression du village courant
        ClearVillage();

        //Recréation du village à partir du JSON
        buildingsInfo buildingsInJson = JsonUtility.FromJson<buildingsInfo>(json);
        foreach(buildingInfo buildingInfo in buildingsInJson.buildings)
        {
            //Placement des bâtiments
            GameObject building = new GameObject();
            buildingObject buildingScript;
            building.AddComponent<SpriteRenderer>();
            buildingScript = building.AddComponent<buildingObject>();

            switch (buildingInfo.type)
            {
                case "BaseBuilding":
                    buildingScript = building.AddComponent<BaseBuilding>();
                    break;
                default:
                    Debug.LogError("No type set");
                    break;
            }

            building.transform.position = buildingInfo.position;
            buildingScript.SetName(buildingInfo.name);
            buildingScript.SetSprite(buildingInfo.sprite);
                building.GetComponent<SpriteRenderer>().sprite =
                buildingScript.GetSprite();
            buildingScript.SetPrice(buildingInfo.price);
            buildingScript.SetSize(new Vector2Int((int)buildingInfo.size.x, (int)buildingInfo.size.y));
            buildingScript.SetHpMax(buildingInfo.hpMax);
            building.tag = "Building";

            //Lock des cases correspondantes
            placementSystem.LockCases(
                new Vector2Int(
                    (int)buildingInfo.position.x,
                    (int)buildingInfo.position.y
                ),
                new Vector2Int(
                    (int)buildingInfo.size.x,
                    (int)buildingInfo.size.y
                )
            );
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
}
