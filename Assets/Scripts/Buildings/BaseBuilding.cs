using UnityEngine;

/// <summary>
/// Bâtiment passif (maison, extracteur, bâtiment central...). Il n'attaque pas
/// mais peut rapporter des ressources à chaque manche.
/// </summary>
public class BaseBuilding : BuildingObject
{
    [Header("Production")]
    [Tooltip("Or (bâtiments) rapporté au début de chaque manche.")]
    [SerializeField, Min(0)] private int buildingIncomePerRound;
    [Tooltip("Élixir (unités) rapporté au début de chaque manche.")]
    [SerializeField, Min(0)] private int unitIncomePerRound;

    public override string CategoryLabel => IsCentral() ? "Central" : "Passif";

    public int GetBuildingIncomePerRound() => buildingIncomePerRound;
    public int GetUnitIncomePerRound() => unitIncomePerRound;
    public void SetBuildingIncomePerRound(int value) { if (value >= 0) buildingIncomePerRound = value; }
    public void SetUnitIncomePerRound(int value) { if (value >= 0) unitIncomePerRound = value; }

    public override void Behaviour()
    {
        // Passif : aucun comportement en combat.
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        if (buildingIncomePerRound > 0) text += "\nOr / manche : +" + buildingIncomePerRound;
        if (unitIncomePerRound > 0) text += "\nÉlixir / manche : +" + unitIncomePerRound;
        return text;
    }
}
