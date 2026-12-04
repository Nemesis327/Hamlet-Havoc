using NUnit.Framework;
using UnityEngine;

/// <summary>Tours d'une manche 1v1, alternance du premier joueur, manche rejouée, abandon.</summary>
public class GameRulesTest
{
    private GameObject go;
    private GameRules rules;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("Rules");
        rules = go.AddComponent<GameRules>();
        rules.setMaxRounds(5);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(go);

    private void AssertTurn(int phase, int player, bool awaiting, string message)
    {
        Assert.AreEqual(phase, rules.getPhase(), message + " (phase)");
        Assert.AreEqual(player, rules.ActivePlayer, message + " (joueur)");
        Assert.AreEqual(awaiting, rules.IsAwaitingPlayer, message + " (transition)");
    }

    [Test]
    public void NothingHappensBeforeTheGameStarts()
    {
        Assert.IsFalse(rules.isPlaying());
        Assert.AreEqual(0, rules.getPhase());
        Assert.AreEqual(0, rules.ActivePlayer);
        rules.NextTurn();
        Assert.AreEqual(0, rules.getPhase(), "Pas de tour avant le début de la partie.");
    }

    [Test]
    public void ARoundIsSixTurnsWithATransitionWhenThePlayerChanges()
    {
        rules.StartGame();
        Assert.AreEqual(1, rules.getRound());
        AssertTurn(GameRules.ConstructionPhase, 1, true, "Tour 0");

        rules.ConfirmPlayerReady();
        AssertTurn(GameRules.ConstructionPhase, 1, false, "Tour 0 confirmé");

        rules.NextTurn();
        AssertTurn(GameRules.PreparationPhase, 1, false, "Tour 1 : même joueur, pas de transition");

        rules.NextTurn();
        AssertTurn(GameRules.ConstructionPhase, 2, true, "Tour 2");
        rules.ConfirmPlayerReady();
        rules.NextTurn();
        AssertTurn(GameRules.PreparationPhase, 2, false, "Tour 3");

        rules.NextTurn();
        AssertTurn(GameRules.AttackPhase, 1, true, "Tour 4 : le joueur 1 attaque");
        Assert.AreEqual(2, rules.Defender);
        rules.ConfirmPlayerReady();

        rules.NextTurn();
        AssertTurn(GameRules.AttackPhase, 2, true, "Tour 5 : le joueur 2 attaque");
        Assert.AreEqual(1, rules.Defender);
        Assert.IsTrue(rules.IsLastTurnOfRound);

        rules.NextTurn();
        Assert.AreEqual(5, rules.TurnIndex, "La manche se termine par NextRound, pas par NextTurn.");
    }

    [Test]
    public void TheFirstAttackerChangesEveryRoundIncludingReplays()
    {
        rules.StartGame();
        Assert.AreEqual(1, rules.StartingPlayer);

        rules.NextRound(1);
        Assert.AreEqual(2, rules.getRound());
        Assert.AreEqual(2, rules.StartingPlayer);
        Assert.AreEqual(2, rules.ActivePlayer);
        Assert.IsTrue(rules.IsAwaitingPlayer, "Transition au début de chaque manche.");
        Assert.IsFalse(rules.IsReplay);

        rules.NextRound(GameRules.Draw);
        Assert.AreEqual(1, rules.StartingPlayer);
        Assert.IsTrue(rules.IsReplay, "Une égalité fait rejouer la manche.");

        rules.NextRound(2);
        Assert.AreEqual(2, rules.StartingPlayer);
        Assert.IsFalse(rules.IsReplay);
    }

    [Test]
    public void TestRounds()
    {
        Assert.AreEqual(rules.getRound(), 0);

        rules.setMaxRounds(3);
        rules.NextRound(1);
        Assert.AreEqual(rules.getRound(), 1);

        rules.NextRound(2);
        Assert.AreEqual(rules.getRound(), 2);

        rules.NextRound(1);
        Assert.AreEqual(rules.getRound(), 2);
        Assert.AreEqual(1, rules.GameWinner);
    }

    [Test]
    public void ForfeitGivesTheGameToTheOpponent()
    {
        int winner = 0;
        rules.GameEnded += w => winner = w;
        rules.StartGame();

        rules.Forfeit(1);
        Assert.AreEqual(2, winner);
        Assert.AreEqual(2, rules.GameWinner);
        Assert.IsTrue(rules.EndedByForfeit);
        Assert.IsFalse(rules.isPlaying());
    }

    [Test]
    public void TurnTable()
    {
        int[] phases = { 1, 2, 1, 2, 3, 3 };
        int[] players = { 2, 2, 1, 1, 2, 1 };
        for (int i = 0; i < 6; i++)
        {
            GameRules.GetTurn(i, 2, out int phase, out int player);
            Assert.AreEqual(phases[i], phase, "Phase du tour " + i);
            Assert.AreEqual(players[i], player, "Joueur du tour " + i);
        }
        Assert.AreEqual(2, GameRules.Opponent(1));
        Assert.AreEqual(1, GameRules.Opponent(2));
        Assert.AreEqual(0, GameRules.Opponent(0));
    }
}
