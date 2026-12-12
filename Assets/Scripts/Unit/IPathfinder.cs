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
    /// Bâtiment ennemi le plus proche EN DISTANCE DE MARCHE (contourne les murs),
    /// ou null s'il n'y en a aucun d'accessible.
    /// </summary>
    BuildingObject FindClosestBuildingByPath(UnitObject unit, bool defensesOnly);

    /// <summary>
    /// Quand aucun bâtiment n'est accessible (village fermé par des remparts) :
    /// le rempart à casser, c'est-à-dire le premier sur le chemin qui en traverse le moins.
    /// Null s'il y a un chemin libre ou aucun rempart à casser.
    /// </summary>
    BuildingObject FindWallToBreak(UnitObject unit);
}

/// <summary>Point d'accès au calcul de trajet actif dans la scène (null s'il n'y en a pas).</summary>
public static class PathfinderLocator
{
    public static IPathfinder Current { get; set; }
}
