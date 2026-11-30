using UnityEngine;

public class UnitInventory : MonoBehaviour
{
    [SerializeField] private UnitObject[] units =
        new UnitObject[0];

    public UnitObject[] getUnits() { return units; }

    public void EmptyUnits()
    {
        units = new UnitObject[0];
    }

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
    public void RemoveUnitFromInventory(UnitObject unit)
    {
        if(isUnitInInventory(unit))
        {
            UnitObject[] temp = units;
            units = new UnitObject[temp.Length - 1];

            bool removed = false;
            int j = 0;
            for (int i = 0; i < temp.Length; i++)
            {
                // Même critère que isUnitInInventory (le type), sinon le tableau
                // raccourci déborde quand on retire une autre instance du même type.
                if (temp[i].GetType() != unit.GetType() || removed)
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

    public bool isUnitInInventory(UnitObject unit)
    {
        bool res = false;
        if (units.Length > 0)
        {
            int i = 0;
            do
            {
                if (unit.GetType() == units[i].GetType())
                    res = true;
                i++;
            } while (!res && i < units.Length);
        }

        return res;
    }
}
