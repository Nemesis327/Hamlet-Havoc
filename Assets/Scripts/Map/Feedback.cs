using System;

/// <summary>
/// Messages affichés au joueur quand une action est refusée (pas assez d'argent, mauvaise phase...).
/// Les systèmes de jeu appellent <see cref="Refuse"/>, l'interface écoute <see cref="Refused"/>.
/// </summary>
public static class Feedback
{
    /// <summary>Déclenché à chaque action refusée, avec l'explication à afficher.</summary>
    public static event Action<string> Refused;

    /// <summary>Dernier message affiché (vide au départ).</summary>
    public static string LastMessage { get; private set; } = string.Empty;

    public static void Refuse(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        LastMessage = message;
        Refused?.Invoke(message);
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Refused = null;
        LastMessage = string.Empty;
    }
}
