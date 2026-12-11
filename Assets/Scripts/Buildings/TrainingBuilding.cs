using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bâtiment de troupe (Chapiteau, Laboratoire, Atelier, Dojo, Chapelle) : le posséder permet de recruter
/// la troupe qu'il forme (voir <c>UnitObject.RequiredBuilding</c>, qui contient le nom de ce bâtiment).
/// Il ne produit rien et n'attaque pas. Détruit au combat, il compte toujours : tout est restauré avant la
/// préparation suivante. Le revendre reverrouille sa troupe.
/// </summary>
public class TrainingBuilding : BaseBuilding
{
    [Tooltip("Nom de la troupe formée, pour les textes (la règle de déblocage se fait sur le nom du bâtiment).")]
    [SerializeField] private string trainedUnit;

    public override string CategoryLabel => "Bâtiment de troupe";

    /// <summary>Nom de la troupe que ce bâtiment débloque.</summary>
    public string TrainedUnit => trainedUnit;
    public void SetTrainedUnit(string unitName) => trainedUnit = unitName;

    /// <summary>
    /// Noms des bâtiments de troupe d'un joueur : ceux de son village (même caché ou en ruine),
    /// sinon, sans village, ceux de son équipe.
    /// </summary>
    public static HashSet<string> OwnedNames(Transform villageRoot, int team)
    {
        var names = new HashSet<string>();
        if (villageRoot != null)
        {
            foreach (TrainingBuilding building in villageRoot.GetComponentsInChildren<TrainingBuilding>(true))
                names.Add(building.GetName());
            return names;
        }

        for (int i = 0; i < All.Count; i++)
            if (All[i] is TrainingBuilding building && building.TeamId == team) names.Add(building.GetName());
        return names;
    }
}
