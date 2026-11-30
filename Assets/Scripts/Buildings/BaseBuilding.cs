using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Bâtiment passif (maison principale, banque, ferme...). Il n'attaque pas
/// mais peut produire des ressources à chaque manche :
/// - l'argent est versé au début de chaque manche suivante (banque) ;
/// - la nourriture s'ajoute à la ration de la phase de préparation (ferme).
/// </summary>
public class BaseBuilding : BuildingObject
{
    [Header("Production")]
    [Tooltip("Argent versé au début de chaque manche suivante.")]
    [FormerlySerializedAs("buildingIncomePerRound")]
    [SerializeField, Min(0)] private int moneyPerRound;
    [Tooltip("Nourriture ajoutée à la ration de chaque phase de préparation.")]
    [FormerlySerializedAs("unitIncomePerRound")]
    [SerializeField, Min(0)] private int foodPerRound;

    public override string CategoryLabel => IsCentral() ? "Principal" : "Production";

    public int GetMoneyPerRound() => moneyPerRound;
    public int GetFoodPerRound() => foodPerRound;
    public void SetMoneyPerRound(int value) { if (value >= 0) moneyPerRound = value; }
    public void SetFoodPerRound(int value) { if (value >= 0) foodPerRound = value; }

    public override void Behaviour()
    {
        // Passif : aucun comportement en combat.
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        if (moneyPerRound > 0) text += "\nArgent / manche : +" + moneyPerRound;
        if (foodPerRound > 0) text += "\nNourriture / manche : +" + foodPerRound;
        return text;
    }
}
