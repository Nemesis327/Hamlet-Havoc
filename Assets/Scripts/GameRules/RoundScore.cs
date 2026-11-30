/// <summary>
/// Score d'une manche : chaque bâtiment détruit rapporte des points à l'adversaire de son propriétaire.
/// Détruire le bâtiment central fait gagner la manche immédiatement.
/// </summary>
public class RoundScore
{
    private int scoreP1;
    private int scoreP2;

    /// <summary>Joueur qui a détruit le bâtiment central adverse en premier (0 = personne).</summary>
    public int CentralWinner { get; private set; }

    public int GetScore(int player) => player == 1 ? scoreP1 : player == 2 ? scoreP2 : 0;

    /// <summary>Vainqueur de la manche : 1, 2, ou <see cref="GameRules.Draw"/> en cas d'égalité.</summary>
    public int Winner
    {
        get
        {
            if (CentralWinner != 0) return CentralWinner;
            if (scoreP1 == scoreP2) return GameRules.Draw;
            return scoreP1 > scoreP2 ? 1 : 2;
        }
    }

    /// <summary>Compte la destruction d'un bâtiment des équipes 1 ou 2.</summary>
    public void Register(BuildingObject building)
    {
        if (building == null || (building.TeamId != 1 && building.TeamId != 2)) return;

        int attacker = building.TeamId == 1 ? 2 : 1;
        if (attacker == 1) scoreP1 += building.GetScoreValue();
        else scoreP2 += building.GetScoreValue();

        if (building.IsCentral() && CentralWinner == 0) CentralWinner = attacker;
    }

    public void Reset()
    {
        scoreP1 = 0;
        scoreP2 = 0;
        CentralWinner = 0;
    }
}
