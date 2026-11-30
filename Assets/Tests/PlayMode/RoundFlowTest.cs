using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Enchaînement des phases et vainqueur d'une manche.</summary>
public class RoundFlowTest
{
    private GameObject manager;
    private GameRules rules;
    private GameTimers timers;

    [SetUp]
    public void SetUp()
    {
        manager = new GameObject("Game Manager");
        rules = manager.AddComponent<GameRules>();
        timers = manager.AddComponent<GameTimers>();
        rules.setMaxRounds(3);
        rules.NextPhase();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(manager);

    private void ReachAttackPhase()
    {
        timers.Tick(100f);
        timers.Tick(100f);
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
    }

    private static BaseBuilding CreateBuilding(bool central)
    {
        BaseBuilding building = new GameObject("Building").AddComponent<BaseBuilding>();
        building.SetHpMax(10);
        building.SetHp(10);
        building.SetScoreValue(2);
        building.SetCentral(central);
        return building;
    }

    [UnityTest]
    public IEnumerator PhasesFollowEachOther()
    {
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        timers.Tick(100f);
        Assert.AreEqual(GameRules.PreparationPhase, rules.getPhase());
        timers.Tick(100f);
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        timers.Tick(100f);
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        Assert.AreEqual(0, rules.GetWins(1) + rules.GetWins(2), "Rien de détruit : manche nulle.");
        yield return null;
    }

    [UnityTest]
    public IEnumerator DestroyedCentralBuildingEndsTheRound()
    {
        ReachAttackPhase();
        CreateBuilding(true).TakeDamage(10);
        timers.Tick(0f);
        Assert.AreEqual(1, rules.GetWins(2));
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        yield return null;
    }

    [UnityTest]
    public IEnumerator ScoreDecidesWhenTimeRunsOut()
    {
        ReachAttackPhase();
        CreateBuilding(false).TakeDamage(10);
        timers.Tick(100f);
        Assert.AreEqual(1, rules.GetWins(2));
        yield return null;
    }

    [UnityTest]
    public IEnumerator SecondWinEndsTheGame()
    {
        int gameWinner = 0;
        rules.GameEnded += winner => gameWinner = winner;
        yield return null;

        for (int i = 0; i < 2; i++)
        {
            ReachAttackPhase();
            CreateBuilding(true).TakeDamage(10);
            timers.Tick(0f);
        }

        Assert.AreEqual(2, gameWinner);
        Assert.IsFalse(rules.isPlaying());
    }
}
