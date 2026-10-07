using UnityEngine;

public class UnitInventory : MonoBehaviour
{
    [SerializeField] private UnitObject[] units;

    public void AddUnitInInventory(UnitObject unit)
    {
        UnitObject[] temp = units;
        units = new UnitObject[temp.Length+1];

        for(int i=0; i<temp.Length; i++)
        {
            units[i] = temp[i];
        }
        units[temp.Length] = unit;
    }
    public void RemoveUnitFromInventory(GameObject unit)
    {
        if(isUnitInInventory(unit))
        {
            UnitObject[] temp = units;
            units = new UnitObject[temp.Length - 1];

            bool removed = false;
            int j = 0;
            for (int i = 0; i < temp.Length; i++)
            {
                if (temp[i] != unit || removed)
                {
                    units[j] = temp[i];
                    j++;
                }
                else
                    removed = true;
            }
        }
    }
    public int getNumberOfUnitsInInventory()
    {
        return units.Length;
    }

    public bool isUnitInInventory(GameObject unit)
    {
        bool res = false;
        int i = 0;
        do
        {
            if (unit == units[i])
                res = true;
            i++;
        } while (!res && i < units.Length);
        return res;
    }
}
