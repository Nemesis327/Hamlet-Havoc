using UnityEngine;

public class BuildingDestroyer : MonoBehaviour
{
    private GameObject[] buildingList;
    [SerializeField] private PlacementSystem placement;
    private void Start()
    {
        FindBuildings();
    }
    private void Update()
    {
        if (buildingList.Length >
            GameObject.FindGameObjectsWithTag("Building")
            .Length)
        {
            //Trouver le building manquant et le détruire
            buildingObject missingBuilding = null;

            bool found = false;
            int i = 0;
            while(!found)
            {
                if (buildingList[i] !=
                    GameObject.FindGameObjectsWithTag("Building")[i])
                {
                    missingBuilding = buildingList[i]
                        .GetComponent<buildingObject>();
                    found = true;
                }

                i++;
            }

            DestroyBuilding(missingBuilding);
        }
    }
    public void DestroyBuilding(buildingObject building)
    {
        placement.UnlockCases(new Vector2Int(
                (int)building.transform.position.x,
                (int)building.transform.position.y
            ),
            building.GetSize());
    }
    private void FindBuildings()
    {
        buildingList =
            GameObject.FindGameObjectsWithTag("Building");
    }
}
