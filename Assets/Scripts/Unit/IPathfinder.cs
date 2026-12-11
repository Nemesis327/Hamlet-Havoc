using UnityEngine;

/// <summary>
/// Ce que les unités demandent au calcul de trajet.
/// Ce fichier est dans l'assembly Unit pour que UnitObject puisse l'utiliser
/// sans dépendre de l'assembly Pathfinding (qui, elle, dépend de Unit et Map).
/// </summary>
public interface IPathfinder
{
    /// <summary>
    /// Prochain point où l'unité doit marcher pour atteindre la cible.
    /// Renvoie false si aucun chemin n'est connu : l'unité garde alors l'ancien
    /// comportement (ligne droite).
    /// </summary>
    bool TryGetNextWaypoint(UnitObject unit, Transform target, out Vector3 waypoint);

    /// <summary>
    /// Bâtiment ennemi le plus proche EN DISTANCE DE MARCHE (contourne les remparts, jamais un rempart),
    /// ou null s'il n'y en a aucun d'accessible sans détruire de rempart.
    /// </summary>
    BuildingObject FindClosestBuildingByPath(UnitObject unit, bool defensesOnly);

    /// <summary>
    /// Bâtiment ennemi à viser (jamais un rempart ni un piège) et rempart à percer pour l'atteindre.
    /// Une cible atteignable sans rempart passe avant toutes les autres (contournement) : wallToBreach vaut
    /// alors null. Sinon wallToBreach est le premier rempart du chemin qui en traverse le moins, puis le plus
    /// court. Une unité à distance atteint sa cible dès qu'elle peut s'approcher à portée (tir par-dessus).
    /// Renvoie null si l'unité est hors de la grille ou qu'aucun bâtiment n'est visé.
    /// </summary>
    BuildingObject FindBuildingRoute(UnitObject unit, bool defensesOnly, out WallBuilding wallToBreach);
}

/// <summary>Point d'accès au calcul de trajet actif dans la scène (null s'il n'y en a pas).</summary>
public static class PathfinderLocator
{
    public static IPathfinder Current { get; set; }
}
