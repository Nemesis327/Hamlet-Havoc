using UnityEngine;

/// <summary>
/// Interrupteur global du combat : défenses, pièges et unités n'agissent que s'il est actif.
/// <see cref="GameRules"/> l'active seulement pendant la phase d'attaque.
/// Actif par défaut, pour les scènes et les tests sans règles de partie.
/// </summary>
public static class CombatState
{
    public static bool IsActive { get; set; } = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsActive = true;
}
