/// <summary>
/// Score d'une manche 1v1 : chaque joueur attaque le village adverse une fois.
/// - Pour chaque attaquant : nombre de bâtiments adverses détruits (remparts et bombes exclus)
///   et instant de la destruction de la Maison adverse (secondes depuis le début de son attaque).
/// - Une seule Maison détruite : son attaquant gagne. Les deux : la destruction la plus rapide gagne.
/// - Sinon, le plus grand nombre de bâtiments détruits. Égalité : manche nulle (rejouée).
/// </summary>
public class RoundScore
{
    /// <summary>Valeur de <see cref="GetCentralTime"/> quand la Maison n'a pas été détruite.</summary>
    public const float NotDestroyed = -1f;

    private int destroyedByP1;
    private int destroyedByP2;
    private float centralTimeP1 = NotDestroyed;
    private float centralTimeP2 = NotDestroyed;

    /// <summary>Nombre de bâtiments adverses détruits par ce joueur.</summary>
    public int GetScore(int player) => player == 1 ? destroyedByP1 : player == 2 ? destroyedByP2 : 0;

    /// <summary>Secondes qu'a mises ce joueur pour détruire la Maison adverse (<see cref="NotDestroyed"/> sinon).</summary>
    public float GetCentralTime(int player) => player == 1 ? centralTimeP1 : player == 2 ? centralTimeP2 : NotDestroyed;

    /// <summary>Vrai si ce joueur a détruit la Maison adverse.</summary>
    public bool DestroyedCentral(int player) => GetCentralTime(player) >= 0f;

    /// <summary>Vainqueur de la manche : 1, 2, ou <see cref="GameRules.Draw"/>.</summary>
    public int Winner => DecideWinner(destroyedByP1, centralTimeP1, destroyedByP2, centralTimeP2);

    /// <summary>
    /// Compte la destruction d'un bâtiment d'un joueur, au profit de son adversaire,
    /// <paramref name="time"/> secondes après le début de l'attaque.
    /// </summary>
    public void Register(BuildingObject building, float time)
    {
        if (building == null || (building.TeamId != 1 && building.TeamId != 2)) return;

        int attacker = building.TeamId == 1 ? 2 : 1;
        if (building.CountsForScore)
        {
            if (attacker == 1) destroyedByP1++;
            else destroyedByP2++;
        }

        if (building.IsCentral() && !DestroyedCentral(attacker))
        {
            float clamped = time < 0f ? 0f : time;
            if (attacker == 1) centralTimeP1 = clamped;
            else centralTimeP2 = clamped;
        }
    }

    public void Reset()
    {
        destroyedByP1 = 0;
        destroyedByP2 = 0;
        centralTimeP1 = NotDestroyed;
        centralTimeP2 = NotDestroyed;
    }

    /// <summary>Copie du score (pour garder celui de la manche terminée).</summary>
    public RoundScore Clone()
    {
        return new RoundScore
        {
            destroyedByP1 = destroyedByP1,
            destroyedByP2 = destroyedByP2,
            centralTimeP1 = centralTimeP1,
            centralTimeP2 = centralTimeP2
        };
    }

    /// <summary>Règle de victoire d'une manche (temps négatif = Maison intacte).</summary>
    public static int DecideWinner(int destroyedByP1, float centralTimeP1, int destroyedByP2, float centralTimeP2)
    {
        bool p1Central = centralTimeP1 >= 0f;
        bool p2Central = centralTimeP2 >= 0f;

        if (p1Central && !p2Central) return 1;
        if (p2Central && !p1Central) return 2;
        if (p1Central && p2Central)
        {
            if (centralTimeP1 < centralTimeP2) return 1;
            if (centralTimeP2 < centralTimeP1) return 2;
            return GameRules.Draw;
        }

        if (destroyedByP1 == destroyedByP2) return GameRules.Draw;
        return destroyedByP1 > destroyedByP2 ? 1 : 2;
    }
}
