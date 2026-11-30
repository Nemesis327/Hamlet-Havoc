using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Deux attaques successives par manche et vainqueur de la manche.</summary>
public class RoundFlowTest
{
    private GameObject manager;
    private GameRules rules;
    private GameTimers timers;
    private readonly List<GameObject> buildings = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        manager = new GameObject("Game Manager");
        rules = manager.AddComponent<GameRules>();
        timers = manager.AddComponent<GameTimers>();
        rules.setMaxRounds(5);
        rules.StartGame();
    }

    [TearDown]
    public void TearDown()
    {
        // Les bâtiments détruits restent en ruine : il faut les retirer entre les tests.
        foreach (GameObject go in buildings) if (go != null) Object.DestroyImmediate(go);
        buildings.Clear();
        Object.DestroyImmediate(manager);
        CombatState.IsActive = true;
    }

    private T CreateBuilding<T>(int team, bool central = false) where T : BuildingObject
    {
        T building = new GameObject(typeof(T).Name).AddComponent<T>();
        buildings.Add(building.gameObject);
        building.SetTeamId(team);
        building.SetHpMax(10);
        building.SetHp(10);
        building.SetCentral(central);
        return building;
    }

    [UnityTest]
    public IEnumerator EachPlayerAttacksOnceThenTheRoundEnds()
    {
        TestTurns.SkipToAttack(rules, timers);
        Assert.AreEqual(1, rules.ActivePlayer);
        timers.Tick(100f);
        Assert.AreEqual(2, rules.ActivePlayer, "Le joueur 2 attaque ensuite.");
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());

        TestTurns.Ready(rules);
        timers.Tick(100f);
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        Assert.AreEqual(0, rules.GetWins(1) + rules.GetWins(2), "Rien de détruit : manche nulle.");
        Assert.IsTrue(rules.IsReplay);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DestroyedHouseEndsTheAttackButTheOtherPlayerStillAttacks()
    {
        TestTurns.SkipToAttack(rules, timers);
        timers.Tick(20f);
        CreateBuilding<BaseBuilding>(2, true).TakeDamage(10);
        timers.Tick(0f);

        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        Assert.AreEqual(2, rules.ActivePlayer, "La manche continue avec l'attaque du joueur 2.");
        Assert.AreEqual(0, rules.GetWins(1));

        TestTurns.Ready(rules);
        timers.Tick(100f);
        Assert.AreEqual(1, rules.GetWins(1), "Seule Maison détruite : le joueur 1 gagne.");
        Assert.AreEqual(20f, timers.LastRoundScore.GetCentralTime(1), 0.01f);
        yield return null;
    }

    [UnityTest]
    public IEnumerator BothHousesDestroyedTheFastestWins()
    {
        TestTurns.SkipToAttack(rules, timers);
        timers.Tick(30f);
        CreateBuilding<BaseBuilding>(2, true).TakeDamage(10);
        timers.Tick(0f);

        TestTurns.Ready(rules);
        timers.Tick(12f);
        CreateBuilding<BaseBuilding>(1, true).TakeDamage(10);
        timers.Tick(0f);

        Assert.AreEqual(1, rules.GetWins(2), "Le joueur 2 a détruit la Maison plus vite.");
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        yield return null;
    }

    [UnityTest]
    public IEnumerator OnlyTheDefendersBuildingsCount()
    {
        TestTurns.SkipToAttack(rules, timers);
        CreateBuilding<BaseBuilding>(1).TakeDamage(10); // bâtiment de l'attaquant : ne compte pas
        CreateBuilding<WallBuilding>(2).TakeDamage(10); // rempart : ne compte pas
        CreateBuilding<BaseBuilding>(2).TakeDamage(10); // compte
        Assert.AreEqual(1, timers.Score.GetScore(1));
        timers.Tick(100f);

        TestTurns.Ready(rules);
        timers.Tick(100f);
        Assert.AreEqual(1, rules.GetWins(1), "Le plus de bâtiments détruits gagne.");
        yield return null;
    }

    [UnityTest]
    public IEnumerator ThreeWinsEndTheGame()
    {
        int gameWinner = 0;
        rules.GameEnded += winner => gameWinner = winner;
        yield return null;

        for (int i = 0; i < 3; i++)
        {
            TestTurns.SkipToAttack(rules, timers);
            if (rules.ActivePlayer != 2) { timers.Tick(100f); TestTurns.Ready(rules); }
            CreateBuilding<BaseBuilding>(1, true).TakeDamage(10);
            timers.Tick(0f);
            if (rules.getPhase() == GameRules.AttackPhase) { TestTurns.Ready(rules); timers.Tick(100f); }
        }

        Assert.AreEqual(2, gameWinner);
        Assert.IsFalse(rules.isPlaying());
    }
}
