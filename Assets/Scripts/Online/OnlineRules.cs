using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Règles de la partie en ligne calculées sur des données (villages en JSON) et non sur la scène.
/// Elles reprennent celles du jeu local :
/// - coût d'un village : <see cref="PlacementSystem"/> (déplacement gratuit, revente à 100 % dans la phase, 50 % sinon) ;
/// - nourriture et argent : <see cref="PlayerEconomy"/> avec <see cref="EconomySettings"/>.
/// <paramref name="prefab"/> renvoie le prefab d'un nom de bâtiment (null si inconnu).
/// </summary>
public static class OnlineRules
{
    /// <summary>
    /// Coût du passage de <paramref name="before"/> à <paramref name="after"/>. Pour chaque type de bâtiment,
    /// ceux en plus sont payés plein tarif et ceux en moins remboursés à 50 % (bâtiments des manches précédentes) ;
    /// les autres ont pu être déplacés, gratuitement. Acheter puis revendre dans la phase ne coûte rien :
    /// c'est le meilleur cas des règles du jeu local. Le bâtiment principal (Maison) est gratuit.
    /// </summary>
    public static int VillageCost(VillageData before, VillageData after, Func<string, BuildingObject> prefab)
    {
        Dictionary<string, int> difference = new Dictionary<string, int>();
        Count(after, difference, 1);
        Count(before, difference, -1);

        int cost = 0;
        foreach (KeyValuePair<string, int> entry in difference)
        {
            BuildingObject building = prefab(entry.Key);
            if (building == null || building.IsCentral() || entry.Value == 0) continue;
            // En plus : prix payé. En moins (valeur négative) : revente à 50 %, qui fait baisser le coût.
            cost += entry.Value * (entry.Value > 0 ? building.GetPrice() : PlacementSystem.GetSellValue(building.GetPrice(), false));
        }
        return cost;
    }

    private static void Count(VillageData village, Dictionary<string, int> counts, int sign)
    {
        if (village == null || village.buildings == null) return;
        foreach (VillageBuildingData entry in village.buildings)
        {
            if (entry == null) continue;
            string name = VillageSerializer.CleanName(entry.prefabName);
            counts.TryGetValue(name, out int count);
            counts[name] = count + sign;
        }
    }

    /// <summary>Producteurs (prefabs) du village, un par bâtiment.</summary>
    public static List<BaseBuilding> Producers(VillageData village, Func<string, BuildingObject> prefab)
    {
        List<BaseBuilding> producers = new List<BaseBuilding>();
        if (village == null || village.buildings == null) return producers;
        foreach (VillageBuildingData entry in village.buildings)
            if (entry != null && prefab(entry.prefabName) is BaseBuilding producer) producers.Add(producer);
        return producers;
    }

    /// <summary>
    /// Production d'argent (<paramref name="money"/>) ou de nourriture des producteurs. Un producteur dont le type est
    /// dans <paramref name="reduced"/> fait un versement réduit, qui consomme une réduction de ce type.
    /// </summary>
    public static int Production(List<BaseBuilding> producers, bool money, Dictionary<string, int> reduced, EconomySettings settings)
    {
        int total = 0;
        foreach (BaseBuilding producer in producers)
        {
            int production = money ? producer.GetMoneyPerRound() : producer.GetFoodPerRound();
            if (production <= 0) continue;
            string type = VillageSerializer.CleanName(producer.name);
            if (reduced.TryGetValue(type, out int left) && left > 0)
            {
                reduced[type] = left - 1;
                production = settings.GetReducedProduction(production);
            }
            total += production;
        }
        return total;
    }

    /// <summary>
    /// Nourriture de la phase armée (<see cref="PlayerEconomy"/>) : ration + fermes + bonus du perdant ;
    /// une manche rejouée redonne la même nourriture, plus celle des fermes achetées depuis.
    /// Renvoie aussi la capacité des fermes et les réductions restantes.
    /// </summary>
    public static int Food(EtatRation ration, List<BaseBuilding> producers, EconomySettings settings,
        out int farmCapacity, out Reduit[] reducedLeft)
    {
        farmCapacity = 0;
        foreach (BaseBuilding producer in producers) farmCapacity += producer.GetFoodPerRound();

        Dictionary<string, int> reduced = ToDictionary(ration.reduits);
        int food;
        if (!ration.rejouee || ration.derniereNourriture <= 0)
            food = settings.GetPreparationFood(ration.manche, Production(producers, false, reduced, settings), ration.perdant);
        else
            food = ration.derniereNourriture + Mathf.Max(0, farmCapacity - ration.capaciteFermes);

        reducedLeft = ToArray(reduced);
        return food;
    }

    /// <summary>
    /// Fin de manche pour un joueur : ses producteurs détruits s'ajoutent aux réductions (au plus le nombre de
    /// bâtiments de ce type), puis, si la manche n'est pas rejouée, il reçoit l'argent de la manche suivante.
    /// </summary>
    public static int NextRoundMoney(VillageData village, Reduit[] previous, Dictionary<string, int> destroyed,
        bool replay, bool lost, Func<string, BuildingObject> prefab, EconomySettings settings, out Reduit[] reducedLeft)
    {
        List<BaseBuilding> producers = Producers(village, prefab);
        Dictionary<string, int> present = new Dictionary<string, int>();
        foreach (BaseBuilding producer in producers)
        {
            string type = VillageSerializer.CleanName(producer.name);
            present.TryGetValue(type, out int n);
            present[type] = n + 1;
        }

        Dictionary<string, int> reduced = ToDictionary(previous);
        foreach (KeyValuePair<string, int> entry in destroyed)
        {
            reduced.TryGetValue(entry.Key, out int n);
            reduced[entry.Key] = n + entry.Value;
        }
        foreach (string type in new List<string>(reduced.Keys))
        {
            present.TryGetValue(type, out int max);
            reduced[type] = Mathf.Clamp(reduced[type], 0, max);
        }

        int money = replay ? 0 : settings.GetRoundMoney(Production(producers, true, reduced, settings), lost);
        reducedLeft = ToArray(reduced);
        return money;
    }

    public static Dictionary<string, int> ToDictionary(Reduit[] list)
    {
        Dictionary<string, int> result = new Dictionary<string, int>();
        if (list == null) return result;
        foreach (Reduit entry in list)
        {
            if (entry == null || string.IsNullOrEmpty(entry.type) || entry.nombre <= 0) continue;
            result.TryGetValue(entry.type, out int n);
            result[entry.type] = n + entry.nombre;
        }
        return result;
    }

    public static Reduit[] ToArray(Dictionary<string, int> reduced)
    {
        List<Reduit> list = new List<Reduit>();
        foreach (KeyValuePair<string, int> entry in reduced)
            if (entry.Value > 0) list.Add(new Reduit { type = entry.Key, nombre = entry.Value });
        list.Sort((a, b) => string.CompareOrdinal(a.type, b.type));
        return list.ToArray();
    }
}
