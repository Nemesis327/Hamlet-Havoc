using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Combat limité aux attaques commencées, bouton « Prêt », chrono arrêté pendant les transitions.</summary>
public class PhaseFlowTest
{
    private GameObject manager;
    private GameRules rules;
    private GameTimers timers;
    private GameObject unitObject;
    private GameObject buildingObject;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        manager = new GameObject("Game Manager");
        rules = manager.AddComponent<GameRules>();
        timers = manager.AddComponent<GameTimers>();
        rules.setMaxRounds(5);
        yield return null;
        rules.StartGame();
    }

    [TearDown]
    public void TearDown()
    {
        if (unitObject != null) Object.DestroyImmediate(unitObject);
        if (buildingObject != null) Object.DestroyImmediate(buildingObject);
        Object.DestroyImmediate(manager);
        CombatState.IsActive = true;
    }

    private Paladin CreateAttacker()
    {
        BaseBuilding target = (buildingObject = new GameObject("Cible")).AddComponent<BaseBuilding>();
        target.transform.position = new Vector3(10f, 0f, 0f);
        target.SetTeamId(2);
        target.SetHpMax(100);
        target.SetHp(100);

        Paladin paladin = (unitObject = new GameObject("Paladin")).AddComponent<Paladin>();
        paladin.SetTeamId(1);
        paladin.SetHpMax(100);
        paladin.SetHp(100);
        paladin.SetSpeed(5f);
        paladin.SetRange(0.5f);
        paladin.SetAtkSpeed(1f);
        paladin.SetTargetType(TargetType.Building);
        return paladin;
    }

    [UnityTest]
    public IEnumerator UnitsWaitUntilTheAttackReallyStarts()
    {
        Paladin paladin = CreateAttacker();
        Assert.IsFalse(CombatState.IsActive, "Pas de combat pendant la construction.");

        TestTurns.Ready(rules);
        for (int i = 0; i < 5; i++) yield return null;
        Assert.AreEqual(0f, paladin.transform.position.x, 0.001f, "L'unité ne bouge pas en construction.");

        while (rules.getPhase() != GameRules.AttackPhase)
        {
            TestTurns.Ready(rules);
            timers.SkipPhase();
        }
        Assert.IsTrue(rules.IsAwaitingPlayer, "Écran de transition avant l'attaque.");
        Assert.IsFalse(CombatState.IsActive, "Pas de combat tant que l'attaquant n'a pas confirmé.");
        for (int i = 0; i < 5; i++) yield return null;
        Assert.AreEqual(0f, paladin.transform.position.x, 0.001f, "L'unité ne bouge pas pendant la transition.");

        rules.ConfirmPlayerReady();
        Assert.IsTrue(CombatState.IsActive);
        for (int i = 0; i < 5; i++) yield return null;
        Assert.Greater(paladin.transform.position.x, 0f, "L'unité avance pendant l'attaque.");
    }

    [UnityTest]
    public IEnumerator TheTimerStopsDuringTransitions()
    {
        Assert.IsTrue(rules.IsAwaitingPlayer);
        Assert.IsFalse(timers.IsRunning);
        timers.Tick(1000f);
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase(), "Rien ne bouge avant la confirmation.");
        Assert.AreEqual(60f, timers.RemainingTime, 0.01f);

        rules.ConfirmPlayerReady();
        timers.Tick(59f);
        Assert.AreEqual(1f, timers.RemainingTime, 0.01f);
        timers.Tick(2f);
        Assert.AreEqual(GameRules.PreparationPhase, rules.getPhase(), "Fin du chrono : tour suivant.");
        Assert.AreEqual(45f, timers.RemainingTime, 0.5f, "Le chrono repart avec la durée de la préparation.");
        yield return null;
    }

    [UnityTest]
    public IEnumerator ReadySkipsBuildAndPreparationButNotTheAttack()
    {
        TestTurns.Ready(rules);
        Assert.IsTrue(timers.CanSkipPhase);
        timers.SkipPhase();
        Assert.AreEqual(GameRules.PreparationPhase, rules.getPhase());

        TestTurns.SkipToAttack(rules, timers);
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        Assert.IsFalse(timers.CanSkipPhase);

        timers.SkipPhase();
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase(), "L'attaque va jusqu'au bout.");
        Assert.AreEqual(1, rules.ActivePlayer);
        yield return null;
    }

    [UnityTest]
    public IEnumerator CombatStopsBetweenTheTwoAttacksAndWhenTheRoundEnds()
    {
        TestTurns.SkipToAttack(rules, timers);
        Assert.IsTrue(CombatState.IsActive);

        timers.Tick(1000f);
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase(), "Seconde attaque.");
        Assert.AreEqual(2, rules.ActivePlayer);
        Assert.IsFalse(CombatState.IsActive, "Transition avant la seconde attaque.");

        rules.ConfirmPlayerReady();
        Assert.IsTrue(CombatState.IsActive);
        timers.Tick(1000f);
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        Assert.AreEqual(2, rules.getRound());
        Assert.IsFalse(CombatState.IsActive);
        yield return null;
    }
}
