using System;
using UnityEngine;

/// <summary>
/// Règles chiffrées de l'économie (modèle « ration par manche ») :
/// - argent : dotation de départ, puis dotation fixe + production des banques au début de chaque manche suivante,
///   l'argent non dépensé est gardé ;
/// - nourriture : ration à chaque phase de préparation (croissante, plafonnée) + production des fermes,
///   la nourriture non dépensée est perdue au début de l'attaque ;
/// - le perdant de la manche précédente reçoit un bonus d'argent et de nourriture (rien en cas d'égalité).
/// </summary>
[Serializable]
public class EconomySettings
{
    [Header("Argent")]
    [Min(0)] public int startingMoney = 1000;
    [Tooltip("Argent versé au début de chaque manche à partir de la 2e.")]
    [Min(0)] public int moneyPerRound = 400;
    [Min(0)] public int loserBonusMoney = 150;

    [Header("Nourriture")]
    [Tooltip("Ration de la 1re manche.")]
    [Min(0)] public int baseFoodRation = 400;
    [Tooltip("Ration en plus à chaque manche suivante.")]
    [Min(0)] public int foodRationStep = 50;
    [Min(0)] public int maxFoodRation = 550;
    [Min(0)] public int loserBonusFood = 50;

    [Header("Producteurs")]
    [Tooltip("Part versée par un producteur détruit à la manche précédente, en % (un seul versement réduit).")]
    [Range(0, 100)] public int destroyedProducerPercent = 50;

    /// <summary>Versement d'un producteur détruit à la manche précédente.</summary>
    public int GetReducedProduction(int production) => Mathf.Max(0, production) * destroyedProducerPercent / 100;

    /// <summary>Ration de nourriture de la manche <paramref name="round"/> (1 = première manche).</summary>
    public int GetFoodRation(int round)
    {
        int ration = baseFoodRation + foodRationStep * Mathf.Max(0, round - 1);
        return Mathf.Min(Mathf.Max(baseFoodRation, maxFoodRation), ration);
    }

    /// <summary>Argent reçu au début d'une nouvelle manche (2e manche et suivantes).</summary>
    public int GetRoundMoney(int buildingIncome, bool lostLastRound)
    {
        return moneyPerRound + Mathf.Max(0, buildingIncome) + (lostLastRound ? loserBonusMoney : 0);
    }

    /// <summary>Nourriture disponible pour la phase de préparation de la manche <paramref name="round"/>.</summary>
    public int GetPreparationFood(int round, int farmFood, bool lostLastRound)
    {
        return GetFoodRation(round) + Mathf.Max(0, farmFood) + (lostLastRound ? loserBonusFood : 0);
    }
}
