using UnityEngine;

public class BuildingInventory : MonoBehaviour
{
    [SerializeField] private GameObject[] buildings;

    public void AddBuildingInInventory(GameObject building)
    {
        GameObject[] temp = buildings;
        buildings = new GameObject[temp.Length+1];

        for(int i=0; i<temp.Length; i++)
        {
            buildings[i] = temp[i];
        }
        buildings[temp.Length] = building;
    }
    public void RemoveBuildingFromInventory(GameObject building)
    {
        if(BuildingInInventory(building))
        {
            GameObject[] temp = buildings;
            buildings = new GameObject[temp.Length - 1];

            bool removed = false;
            int j = 0;
            for (int i = 0; i < temp.Length; i++)
            {
                if (temp[i] != building || removed)
                {
                    buildings[j] = temp[i];
                    j++;
                }
                else
                    removed = true;
            }
        }
    }
    public int getNumberOfBuildingsInInventory()
    {
        return buildings.Length;
    }

    public bool BuildingInInventory(GameObject building)
    {
        bool res = false;
        int i = 0;
        do
        {
            if (building == buildings[i])
                res = true;
            i++;
        } while (!res && i < buildings.Length);
        return res;
    }
}
