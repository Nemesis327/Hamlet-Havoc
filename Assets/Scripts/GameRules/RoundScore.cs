/// <summary>
/// Score d'une manche 1v1 : chaque joueur attaque le village adverse une fois et gagne de 0 à 3 badges :
/// - un badge s'il détruit au moins 50 % des bâtiments ;
/// - un badge s'il détruit la Maison (bâtiment central) ;
/// - un badge s'il détruit tous les bâtiments (100 %).
/// Remparts et bombes ne comptent pas (<see cref="BuildingObject.CountsForScore"/>) ; la Maison compte.
/// Vainqueur : le plus de badges ; à égalité, le plus grand pourcentage de bâtiments détruits ;
/// si les deux ont tout détruit (3 badges), le plus rapide. Sinon la manche est nulle (rejouée).
/// </summary>
public class RoundScore
{
    public const int MaxBadges = 3;
    /// <summary>Valeur de <see cref="GetFullDestructionTime"/> tant que tout n'est pas détruit.</summary>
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

    /// <summary>Secondes qu'il a fallu à ce joueur pour tout détruire (<see cref="NotDestroyed"/> sinon).</summary>
    public float GetFullDestructionTime(int player)
    {
        Attack attack = Get(player);
        return attack.Everything ? attack.LastDestructionTime : NotDestroyed;
    }

    /// <summary>Indique combien de bâtiments comptent dans le village qu'attaque ce joueur.</summary>
    public void SetTotal(int player, int total)
    {
        if (total < 0) total = 0;
        if (player == 1) attackP1.Total = total;
        else if (player == 2) attackP2.Total = total;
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

            // Même nombre de badges : le pourcentage, comparé en fractions exactes.
            long share1 = (long)attackP1.CountedDestroyed * Positive(attackP2.Total);
            long share2 = (long)attackP2.CountedDestroyed * Positive(attackP1.Total);
            if (share1 != share2) return share1 > share2 ? 1 : 2;

            // Les deux ont tout détruit : le plus rapide.
            if (attackP1.Everything && attackP2.Everything
                && attackP1.LastDestructionTime != attackP2.LastDestructionTime)
                return attackP1.LastDestructionTime < attackP2.LastDestructionTime ? 1 : 2;

            return GameRules.Draw;
        }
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
