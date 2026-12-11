using System.Collections.Generic;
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

    /// <summary>Un producteur détruit au combat fait un prochain versement réduit.</summary>
    public bool HasReducedPayment { get; private set; }

    protected override void OnRuined() => HasReducedPayment = true;

    /// <summary>Vrai une seule fois si le prochain versement doit être réduit.</summary>
    public bool ConsumeReducedPayment()
    {
        bool reduced = HasReducedPayment;
        HasReducedPayment = false;
        return reduced;
    }

    public override void Behaviour()
    {
        // Passif : aucun comportement en combat.
    }

    protected override void FillBuildingStats(List<InfoLine> stats)
    {
        if (moneyPerRound > 0) stats.Add(InfoLine.Stat(InfoIcon.Money, "+" + moneyPerRound));
        if (foodPerRound > 0) stats.Add(InfoLine.Stat(InfoIcon.Food, "+" + foodPerRound));
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        base.FillPassives(passives);
        if (moneyPerRound > 0 || foodPerRound > 0)
            passives.Add(InfoLine.Passive(InfoIcon.Timer, "Détruit : moitié du versement suivant", "50 %"));
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        if (moneyPerRound > 0) text += "\nArgent / manche : +" + moneyPerRound;
        if (foodPerRound > 0) text += "\nNourriture / manche : +" + foodPerRound;
        return text;
    }
}
