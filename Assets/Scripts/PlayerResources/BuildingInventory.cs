using UnityEngine;

public class BuildingInventory : MonoBehaviour
{
    [SerializeField] private GameObject[] buildings;
    [SerializeField] private int[] amount;

    public void ChangeBuildingAmountFromInventory(GameObject building, int amount)
    {
        bool changed = false;
        int i = 0;

        do
        {
            if (building == buildings[i])
            {
                this.amount[i] += amount;

                changed = true;
            }
        } while (!changed);
    }

    public int GetBuildingAmount(GameObject building)
    {
        int amount = -1;

        bool isChecked = false;
        int i = 0;

        do
        {
            if (building == buildings[i])
            {
                amount = this.amount[i];

                isChecked = true;
            }

            i++;
        } while (!isChecked && i<buildings.Length);

        return amount;
    }
    public bool BuildingInInventory(GameObject building)
    {
        bool res = false;
        int i = 0;

        do
        {
            if (building == buildings[i])
                res = amount[i] > 0;

            i++;
        } while (!res && i<buildings.Length);

        return res;
    }
}
