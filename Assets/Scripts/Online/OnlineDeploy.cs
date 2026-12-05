using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pose automatique des troupes restantes quand le temps des poses est écoulé : au hasard sur les cases autorisées.
/// Le tirage ne dépend que de la graine et du village : le client et le simulateur obtiennent les mêmes cases.
/// </summary>
public static class OnlineDeploy
{
    /// <summary>
    /// <paramref name="count"/> positions (centres de cases) où une troupe peut être posée, tirées avec
    /// <paramref name="seed"/>. Plusieurs troupes peuvent partager une case s'il y en a plus que de cases libres.
    /// </summary>
    public static List<Vector3> RandomPositions(UnitPlacementSystem deploy, GridManager grid, int count, int seed)
    {
        List<Vector3Int> cells = new List<Vector3Int>();
        for (int y = 0; y < grid.height; y++)
        for (int x = 0; x < grid.width; x++)
        {
            Vector3Int cell = new Vector3Int(grid.Origin.x + x, grid.Origin.y + y, 0);
            if (deploy.CheckDeployCell(cell) == UnitPlacementSystem.DeployResult.Valid) cells.Add(cell);
        }

        List<Vector3> positions = new List<Vector3>();
        if (cells.Count == 0 || count <= 0) return positions;

        // System.Random et pas UnityEngine.Random : le tirage ne doit pas dépendre du combat (effets des flèches…).
        System.Random random = new System.Random(seed);
        for (int i = cells.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (cells[i], cells[j]) = (cells[j], cells[i]);
        }
        for (int i = 0; i < count; i++)
            positions.Add(grid.Grid.GetCellCenterWorld(cells[i % cells.Count]));
        return positions;
    }

    /// <summary>Graine du tirage pour l'attaque d'un joueur (1 ou 2) : chaque attaque a son propre tirage.</summary>
    public static int SeedFor(int seed, int player) => unchecked(seed * 31 + player);
}
