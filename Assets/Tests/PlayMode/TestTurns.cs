/// <summary>Raccourcis pour faire avancer une partie 1v1 dans les tests.</summary>
public static class TestTurns
{
    /// <summary>Confirme l'écran de transition s'il est affiché.</summary>
    public static void Ready(GameRules rules)
    {
        if (rules.IsAwaitingPlayer) rules.ConfirmPlayerReady();
    }

    /// <summary>Saute les constructions et préparations jusqu'à la prochaine attaque, et la commence.</summary>
    public static void SkipToAttack(GameRules rules, GameTimers timers)
    {
        int guard = 0;
        while (rules.getPhase() != GameRules.AttackPhase && guard++ < 10)
        {
            Ready(rules);
            timers.SkipPhase();
        }
        Ready(rules);
    }

    /// <summary>Avance tour par tour (sans chrono) jusqu'au tour demandé.</summary>
    public static void AdvanceTo(GameRules rules, int phase, int player)
    {
        int guard = 0;
        while (!(rules.getPhase() == phase && rules.ActivePlayer == player) && guard++ < 10)
            rules.NextTurn();
    }
}
