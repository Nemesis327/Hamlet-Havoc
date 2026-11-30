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
    public IEnumerator DestroyedHouseDoesNotEndTheAttack()
    {
        TestTurns.SkipToAttack(rules, timers);
        BaseBuilding house = CreateBuilding<BaseBuilding>(2, true);
        CreateBuilding<BaseBuilding>(2);
        CreateBuilding<BaseBuilding>(2);
        house.TakeDamage(10);
        timers.Tick(20f);

        Assert.AreEqual(1, rules.ActivePlayer, "Il reste des bâtiments : l'attaque continue.");
        Assert.AreEqual(1, timers.Score.GetBadges(1));
        timers.Tick(100f);

        TestTurns.Ready(rules);
        timers.Tick(100f);
        Assert.AreEqual(1, rules.GetWins(1), "1 badge contre 0.");
        Assert.AreEqual(1, timers.LastRoundScore.GetBadges(1));
        Assert.AreEqual(33, timers.LastRoundScore.GetPercent(1));
        yield return null;
    }

    [UnityTest]
    public IEnumerator DestroyingEverythingEndsTheAttackAndTheFastestWins()
    {
        BaseBuilding house1 = CreateBuilding<BaseBuilding>(1, true);
        BaseBuilding house2 = CreateBuilding<BaseBuilding>(2, true);
        CreateBuilding<WallBuilding>(2); // un rempart debout n'empêche pas le 100 %

        TestTurns.SkipToAttack(rules, timers);
        timers.Tick(30f);
        house2.TakeDamage(10);
        timers.Tick(0f);
        Assert.AreEqual(2, rules.ActivePlayer, "Plus rien à détruire : au tour du joueur 2.");

        TestTurns.Ready(rules);
        timers.Tick(12f);
        house1.TakeDamage(10);
        timers.Tick(0f);

        Assert.AreEqual(1, rules.GetWins(2), "3 badges chacun, le joueur 2 a été plus rapide.");
        Assert.AreEqual(3, timers.LastRoundScore.GetBadges(1));
        Assert.AreEqual(12f, timers.LastRoundScore.GetFullDestructionTime(2), 0.01f);
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        yield return null;
    }

    [UnityTest]
    public IEnumerator OnlyTheDefendersBuildingsCount()
    {
        TestTurns.SkipToAttack(rules, timers);
        BaseBuilding own = CreateBuilding<BaseBuilding>(1);
        WallBuilding wall = CreateBuilding<WallBuilding>(2);
        BaseBuilding target = CreateBuilding<BaseBuilding>(2);
        CreateBuilding<BaseBuilding>(2);
        own.TakeDamage(10);    // bâtiment de l'attaquant : ne compte pas
        wall.TakeDamage(10);   // rempart : ne compte pas
        target.TakeDamage(10); // compte
        Assert.AreEqual(1, timers.Score.GetScore(1));
        Assert.AreEqual(2, timers.Score.GetTotal(1));
        Assert.AreEqual(1, timers.Score.GetBadges(1), "50 % détruits.");
        timers.Tick(100f);

        TestTurns.Ready(rules);
        timers.Tick(100f);
        Assert.AreEqual(1, rules.GetWins(1), "1 badge contre 0.");
        yield return null;
    }

    [UnityTest]
    public IEnumerator ThreeWinsEndTheGame()
    {
        int gameWinner = 0;
        rules.GameEnded += winner => gameWinner = winner;
        // Une seule Maison, restaurée à chaque manche.
        BaseBuilding house = CreateBuilding<BaseBuilding>(1, true);
        yield return null;

        for (int i = 0; i < 3; i++)
        {
            TestTurns.SkipToAttack(rules, timers);
            if (rules.ActivePlayer != 2) { timers.Tick(100f); TestTurns.Ready(rules); }
            house.TakeDamage(10);
            timers.Tick(0f);
            if (rules.getPhase() == GameRules.AttackPhase) { TestTurns.Ready(rules); timers.Tick(100f); }
        }

        Assert.AreEqual(2, gameWinner);
        Assert.IsFalse(rules.isPlaying());
    }
}
