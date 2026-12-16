/// <summary>
/// Score d'une manche 1v1 : chaque joueur attaque le village adverse une fois et gagne de 0 à 3 badges :
/// - un badge s'il détruit au moins 50 % des bâtiments ;
/// - un badge s'il détruit la Maison (bâtiment central) ;
/// - un badge s'il détruit tous les bâtiments (100 %).
/// Remparts et bombes ne comptent pas (<see cref="BuildingObject.CountsForScore"/>) ; la Maison compte.
/// Vainqueur : le plus de badges ; à égalité, le plus grand pourcentage de bâtiments détruits ;
/// puis le plus rapide à atteindre ce pourcentage. Sinon la manche est nulle (rejouée).
/// </summary>
public class RoundScore
{
    public const int MaxBadges = 3;
    /// <summary>Valeur de <see cref="GetDestructionTime"/> tant qu'aucun bâtiment n'est détruit.</summary>
    public const float NotDestroyed = -1f;

    /// <summary>Résultat de l'attaque d'un joueur.</summary>
    private struct Attack
    {
        public int Destroyed;
        public int Total;
        public bool Central;
        public float LastDestructionTime;

        public int CountedDestroyed => Destroyed < Total ? Destroyed : Total;
        public bool Half => Total > 0 && CountedDestroyed * 2 >= Total;
        public bool Everything => Total > 0 && Destroyed >= Total;
        public int Badges => (Half ? 1 : 0) + (Central ? 1 : 0) + (Everything ? 1 : 0);
    }

    private Attack attackP1;
    private Attack attackP2;

    private Attack Get(int player) => player == 1 ? attackP1 : player == 2 ? attackP2 : default;

    /// <summary>Nombre de bâtiments adverses détruits par ce joueur.</summary>
    public int GetScore(int player) => Get(player).Destroyed;

    /// <summary>Nombre de bâtiments du village qu'attaque ce joueur (ceux qui comptent).</summary>
    public int GetTotal(int player) => Get(player).Total;

    /// <summary>Pourcentage de bâtiments détruits par ce joueur (0 à 100, arrondi à l'inférieur).</summary>
    public int GetPercent(int player)
    {
        Attack attack = Get(player);
        return attack.Total > 0 ? attack.CountedDestroyed * 100 / attack.Total : 0;
    }

    /// <summary>Badges gagnés par ce joueur (0 à 3).</summary>
    public int GetBadges(int player) => Get(player).Badges;

    /// <summary>Vrai si ce joueur a détruit la Maison adverse.</summary>
    public bool DestroyedCentral(int player) => Get(player).Central;

    /// <summary>Vrai si ce joueur a détruit tous les bâtiments adverses.</summary>
    public bool DestroyedEverything(int player) => Get(player).Everything;

    /// <summary>
    /// Secondes qu'il a fallu à ce joueur pour atteindre son résultat : instant de sa dernière destruction
    /// comptée (<see cref="NotDestroyed"/> s'il n'a rien détruit).
    /// </summary>
    public float GetDestructionTime(int player)
    {
        Attack attack = Get(player);
        return attack.Destroyed > 0 ? attack.LastDestructionTime : NotDestroyed;
    }

    /// <summary>Indique combien de bâtiments comptent dans le village qu'attaque ce joueur.</summary>
    public void SetTotal(int player, int total)
    {
        if (total < 0) total = 0;
        if (player == 1) attackP1.Total = total;
        else if (player == 2) attackP2.Total = total;
    }

    /// <summary>
    /// Fixe d'un coup le résultat de l'attaque d'un joueur (partie en ligne : résultat calculé par le serveur).
    /// <paramref name="lastDestructionTime"/> : instant de la dernière destruction comptée, négatif si aucune.
    /// </summary>
    public void SetAttack(int player, int destroyed, int total, bool central, float lastDestructionTime)
    {
        Attack attack = new Attack
        {
            Destroyed = destroyed > 0 ? destroyed : 0,
            Total = total > 0 ? total : 0,
            Central = central,
            LastDestructionTime = lastDestructionTime > 0f ? lastDestructionTime : 0f
        };
        if (player == 1) attackP1 = attack;
        else if (player == 2) attackP2 = attack;
    }

    /// <summary>
    /// Compte la destruction d'un bâtiment d'un joueur, au profit de son adversaire,
    /// <paramref name="time"/> secondes après le début de l'attaque.
    /// </summary>
    public void Register(BuildingObject building, float time)
    {
        if (building == null || (building.TeamId != 1 && building.TeamId != 2)) return;

        int attacker = building.TeamId == 1 ? 2 : 1;
        Attack attack = Get(attacker);
        if (building.CountsForScore)
        {
            attack.Destroyed++;
            attack.LastDestructionTime = time < 0f ? 0f : time;
        }
        if (building.IsCentral()) attack.Central = true;

        if (attacker == 1) attackP1 = attack;
        else attackP2 = attack;
    }

    /// <summary>Vainqueur de la manche : 1, 2, ou <see cref="GameRules.Draw"/>.</summary>
    public int Winner
    {
        get
        {
            int badges1 = attackP1.Badges;
            int badges2 = attackP2.Badges;
            if (badges1 != badges2) return badges1 > badges2 ? 1 : 2;

            // Même nombre de badges : le pourcentage.
            int shares = CompareShares();
            if (shares != 0) return shares > 0 ? 1 : 2;

            // Même pourcentage : le plus rapide (sans objet si personne n'a rien détruit).
            if (attackP1.CountedDestroyed > 0 && attackP2.CountedDestroyed > 0
                && attackP1.LastDestructionTime != attackP2.LastDestructionTime)
                return attackP1.LastDestructionTime < attackP2.LastDestructionTime ? 1 : 2;

            return GameRules.Draw;
        }
    }

    /// <summary>Vrai si, à badges et pourcentage égaux, c'est la vitesse qui a désigné le vainqueur.</summary>
    public bool DecidedBySpeed => attackP1.Badges == attackP2.Badges && CompareShares() == 0
                                  && Winner != GameRules.Draw;

    /// <summary>Compare les parts détruites en fractions exactes : positif si le joueur 1 a la plus grande.</summary>
    private int CompareShares()
    {
        long share1 = (long)attackP1.CountedDestroyed * Positive(attackP2.Total);
        long share2 = (long)attackP2.CountedDestroyed * Positive(attackP1.Total);
        return share1.CompareTo(share2);
    }

    private static int Positive(int total) => total > 0 ? total : 1;

    public void Reset()
    {
        attackP1 = default;
        attackP2 = default;
    }

    /// <summary>Copie du score (pour garder celui de la manche terminée).</summary>
    public RoundScore Clone() => new RoundScore { attackP1 = attackP1, attackP2 = attackP2 };
}
