using UnityEngine;

/// <summary>Onglets de la barre de sélection, dans leur ordre d'affichage.</summary>
public enum SelectionCategory { Defense, Trap, Utility, Unit }

/// <summary>Range les prefabs dans les onglets et dit quels onglets sont proposés selon la phase.</summary>
public static class SelectionCategories
{
    /// <summary>Pièges, bâtiments de production et unités ont leur onglet ; le reste (canon, rempart) est une défense.</summary>
    public static SelectionCategory Of(Component item)
    {
        if (item is UnitObject) return SelectionCategory.Unit;
        if (item is TrapBuilding) return SelectionCategory.Trap;
        if (item is BaseBuilding) return SelectionCategory.Utility;
        return SelectionCategory.Defense;
    }

    /// <summary>Pendant l'attaque, seules les unités sont proposées.</summary>
    public static bool IsShownInPhase(SelectionCategory category, int phase)
    {
        return phase != GameRules.AttackPhase || category == SelectionCategory.Unit;
    }

    public static string Label(SelectionCategory category)
    {
        switch (category)
        {
            case SelectionCategory.Defense: return "Défenses";
            case SelectionCategory.Trap: return "Pièges";
            case SelectionCategory.Utility: return "Utilitaires";
            default: return "Unités";
        }
    }
}
