using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Événements de GameRules utilisés par l'économie et l'interface, et format BO5.</summary>
public class GameRulesEventsTest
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

    [Test]
    public void EveryTurnIsAnnouncedWithItsPhaseAndPlayer()
    {
        List<int> phases = new List<int>();
        List<int> players = new List<int>();
        rules.PhaseChanged += phases.Add;
        rules.TurnStarted += (phase, player) => players.Add(player);

        rules.StartGame();
        for (int i = 0; i < 5; i++) rules.NextTurn();
        rules.NextRound(1);

        CollectionAssert.AreEqual(new[] { 1, 2, 1, 2, 3, 3, GameRules.ConstructionPhase }, phases);
        CollectionAssert.AreEqual(new[] { 1, 1, 2, 2, 1, 2, 2 }, players, "La manche 2 commence par le joueur 2.");
    }

    [Test]
    public void ConfirmingTheTransitionIsAnnounced()
    {
        int ready = 0;
        rules.PlayerReady += () => ready++;
        rules.StartGame();
        rules.ConfirmPlayerReady();
        rules.ConfirmPlayerReady();
        Assert.AreEqual(1, ready, "Une seule confirmation par transition.");
    }

    [Test]
    public void RoundEndIsAnnouncedWithItsWinner()
    {
        int announced = -1;
        rules.RoundEnded += winner => announced = winner;

        rules.NextRound(2);
        Assert.AreEqual(2, announced);
        Assert.AreEqual(2, rules.LastRoundWinner);

        rules.NextRound(GameRules.Draw);
        Assert.AreEqual(GameRules.Draw, announced);
        Assert.AreEqual(GameRules.Draw, rules.LastRoundWinner);
    }

    [Test]
    public void Bo5NeedsThreeWins()
    {
        rules.NextRound(1);
        rules.NextRound(1);
        Assert.AreEqual(0, rules.GameWinner, "2 victoires ne suffisent pas en BO5.");

        rules.NextRound(GameRules.Draw);
        rules.NextRound(2);
        rules.NextRound(2);
        Assert.AreEqual(0, rules.GameWinner, "Une égalité ne compte pour personne.");

        rules.NextRound(1);
        Assert.AreEqual(1, rules.GameWinner);
        Assert.AreEqual(3, rules.WinsNeeded);
    }
}
