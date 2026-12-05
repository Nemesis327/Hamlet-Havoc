using UnityEngine;

/// <summary>
/// Arène : chaque arène du village débloque de nouvelles troupes au recrutement
/// (voir <c>UnitObject.RequiredArenas</c>). Elle ne produit rien et n'attaque pas.
/// Une arène détruite au combat compte toujours : tout est restauré avant la préparation suivante.
/// </summary>
public class ArenaBuilding : BaseBuilding
{
    public override string CategoryLabel => "Arène";

    /// <summary>
    /// Nombre d'arènes d'un joueur : celles de son village (même caché ou en ruine),
    /// sinon, sans village, celles de son équipe.
    /// </summary>
    public static int CountFor(Transform villageRoot, int team)
    {
        if (villageRoot != null) return villageRoot.GetComponentsInChildren<ArenaBuilding>(true).Length;

        int count = 0;
        for (int i = 0; i < All.Count; i++)
            if (All[i] is ArenaBuilding arena && arena.TeamId == team) count++;
        return count;
    }
}
