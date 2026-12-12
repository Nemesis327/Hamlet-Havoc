using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ajoute HybridPathfinder sur le GameObject de GridManager à chaque chargement de scène,
/// pour activer le calcul de trajet sans modifier SampleScene.unity.
/// Chaque chargement compte : « Rejouer » et « Retour au menu » rechargent la scène, comme le
/// simulateur en ligne avant chaque manche ; sans cela, la nouvelle grille n'aurait pas de calcul
/// de trajet et les troupes traverseraient les remparts.
/// </summary>
public static class PathfindingBootstrap
{
    /// <summary>Abonnement au chargement des scènes (avant la première, y compris sans rechargement du domaine).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    /// <summary>Filet de sécurité pour la première scène (si l'abonnement a eu lieu trop tard).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InstallOnFirstScene() => Install();

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

    /// <summary>Ajoute le calcul de trajet sur la grille de la scène s'il n'y est pas encore.</summary>
    public static HybridPathfinder Install()
    {
        GridManager grid = GridManager.Instance;
        if (grid == null) return null;

        HybridPathfinder pathfinder = grid.GetComponent<HybridPathfinder>();
        if (pathfinder == null) pathfinder = grid.gameObject.AddComponent<HybridPathfinder>();
        return pathfinder;
    }
}
