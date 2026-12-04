using UnityEngine;

/// <summary>
/// Ajoute HybridPathfinder sur le GameObject de GridManager au chargement de la scène,
/// pour activer le calcul de trajet sans modifier SampleScene.unity.
/// </summary>
public static class PathfindingBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        GridManager grid = GridManager.Instance;
        if (grid == null) return;

        if (grid.GetComponent<HybridPathfinder>() == null)
            grid.gameObject.AddComponent<HybridPathfinder>();
    }
}