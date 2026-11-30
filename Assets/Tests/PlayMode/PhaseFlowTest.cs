using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Combat limité à la phase d'attaque, bouton « Prêt » et chrono des phases.</summary>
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
        rules.NextPhase();
        yield return null; // Start : la partie commence en construction
    }

    [TearDown]
    public void TearDown()
    {
        if (unitObject != null) Object.DestroyImmediate(unitObject);
        if (buildingObject != null) Object.DestroyImmediate(buildingObject);
        Object.DestroyImmediate(manager);
    }

    private Paladin CreateAttacker()
    {
        BaseBuilding target = (buildingObject = new GameObject("Cible")).AddComponent<BaseBuilding>();
        target.transform.position = new Vector3(10f, 0f, 0f);
        target.SetTeamId(1);
        target.SetHpMax(100);
        target.SetHp(100);

        Paladin paladin = (unitObject = new GameObject("Paladin")).AddComponent<Paladin>();
        paladin.SetTeamId(2);
        paladin.SetHpMax(100);
        paladin.SetHp(100);
        paladin.SetSpeed(5f);
        paladin.SetRange(0.5f);
        paladin.SetAtkSpeed(1f);
        paladin.SetTargetType(TargetType.Building);
        return paladin;
    }

    [UnityTest]
    public IEnumerator UnitsWaitUntilTheAttackPhase()
    {
        Paladin paladin = CreateAttacker();
        Assert.IsFalse(CombatState.IsActive, "Pas de combat pendant la construction.");

        for (int i = 0; i < 5; i++) yield return null;
        Assert.AreEqual(0f, paladin.transform.position.x, 0.001f, "L'unité ne bouge pas en construction.");

        timers.SkipPhase();
        for (int i = 0; i < 5; i++) yield return null;
        Assert.AreEqual(0f, paladin.transform.position.x, 0.001f, "L'unité ne bouge pas en préparation.");

        timers.SkipPhase();
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        Assert.IsTrue(CombatState.IsActive);
        for (int i = 0; i < 5; i++) yield return null;
        Assert.Greater(paladin.transform.position.x, 0f, "L'unité avance pendant l'attaque.");
    }

    [UnityTest]
    public IEnumerator ReadySkipsBuildAndPreparationButNotTheAttack()
    {
        Assert.IsTrue(timers.CanSkipPhase);
        timers.SkipPhase();
        Assert.AreEqual(GameRules.PreparationPhase, rules.getPhase());
        Assert.AreEqual(45f, timers.RemainingTime, 0.5f, "Le chrono repart avec la durée de la préparation.");

        timers.SkipPhase();
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        Assert.IsFalse(timers.CanSkipPhase);

        timers.SkipPhase();
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase(), "L'attaque va jusqu'au bout.");
        yield return null;
    }

    [UnityTest]
    public IEnumerator CombatStopsWhenTheRoundEnds()
    {
        timers.SkipPhase();
        timers.SkipPhase();
        Assert.IsTrue(CombatState.IsActive);

        timers.Tick(1000f);
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        Assert.IsFalse(CombatState.IsActive);
        yield return null;
    }
}
