using UnityEngine;

/// <summary>
/// Armée d'un joueur : les troupes achetées avec la nourriture pendant la préparation,
/// qu'il place ensuite pendant l'attaque. Les troupes sont comparées par type d'unité.
/// Les troupes non placées sont perdues à la fin de la manche.
/// </summary>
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

    /// <summary>Nombre de troupes du même type que <paramref name="unit"/>.</summary>
    public int CountOf(UnitObject unit)
    {
        if (unit == null) return 0;
        int count = 0;
        for (int i = 0; i < units.Length; i++)
            if (units[i] != null && units[i].GetType() == unit.GetType()) count++;
        return count;
    }

    /// <summary>
    /// Vrai si les arènes du joueur permettent de recruter cette unité
    /// (sans <see cref="PlayerEconomy"/> sur l'armée, rien n'est verrouillé).
    /// </summary>
    public bool IsUnlocked(UnitObject unit) =>
        unit != null && (!TryGetComponent(out PlayerEconomy economy) || economy.IsUnlocked(unit));

    /// <summary>Achète une troupe avec la nourriture. Faux si elle est verrouillée ou si la nourriture ne suffit pas.</summary>
    public bool TryRecruit(UnitObject unit, Money money)
    {
        if (unit == null || money == null || !IsUnlocked(unit) || money.GetFood() < unit.GetPrice()) return false;
        money.LoseFood(unit.GetPrice());
        AddUnitInInventory(unit);
        return true;
    }

    /// <summary>Annule l'achat d'une troupe : elle est remboursée entièrement. Faux s'il n'y en a pas.</summary>
    public bool TryDismiss(UnitObject unit, Money money)
    {
        if (unit == null || money == null || !isUnitInInventory(unit)) return false;
        RemoveUnitFromInventory(unit);
        money.GainFood(unit.GetPrice());
        return true;
    }
}
