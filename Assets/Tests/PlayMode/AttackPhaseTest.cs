using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Fin anticipée de l'attaque et bombe invisible qui apparaît avant d'exploser.</summary>
public class AttackPhaseTest
{
    private readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        CombatState.IsActive = true;
    }

    private T Create<T>(string name, Vector3 position) where T : Component
    {
        GameObject go = new GameObject(name);
        go.transform.position = position;
        created.Add(go);
        return go.AddComponent<T>();
    }

    private Paladin CreateTroop(Vector3 position)
    {
        Paladin paladin = Create<Paladin>("Paladin", position);
        paladin.SetTeamId(2);
        paladin.SetHpMax(100);
        paladin.SetHp(100);
        return paladin;
    }

    // ------------------------------------------------------------------
    // Fin de l'attaque
    // ------------------------------------------------------------------

    [UnityTest]
    public IEnumerator AttackIsOverOnlyWithoutTroopsToPlaceOrAlive()
    {
        yield return null;
        Assert.IsTrue(UnitPlacementSystem.IsAttackOver(0, 2), "Rien à placer, personne sur le terrain.");
        Assert.IsFalse(UnitPlacementSystem.IsAttackOver(3, 2), "Il reste des troupes à placer.");

        Paladin troop = CreateTroop(Vector3.zero);
        yield return null;
        Assert.IsFalse(UnitPlacementSystem.IsAttackOver(0, 2), "Une troupe attaque encore.");
        Assert.IsTrue(UnitPlacementSystem.IsAttackOver(0, 1), "Les troupes de l'autre équipe ne comptent pas.");

        troop.TakeDamage(1000);
        yield return null;
        Assert.IsTrue(UnitPlacementSystem.IsAttackOver(0, 2), "Une troupe morte ne compte plus.");
    }

    [UnityTest]
    public IEnumerator EndAttackGoesToTheSecondAttackThenEndsTheRound()
    {
        GameRules rules = Create<GameRules>("Rules", Vector3.zero);
        GameTimers timers = rules.gameObject.AddComponent<GameTimers>();
        rules.setMaxRounds(5);
        yield return null;
        rules.StartGame();
        TestTurns.Ready(rules);

        timers.EndAttack();
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase(), "Sans effet hors de l'attaque.");

        TestTurns.SkipToAttack(rules, timers);
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        Assert.AreEqual(1, rules.ActivePlayer);

        timers.EndAttack();
        Assert.AreEqual(2, rules.ActivePlayer, "Au tour de l'autre joueur d'attaquer.");
        timers.EndAttack();
        Assert.AreEqual(2, rules.ActivePlayer, "Sans effet pendant l'écran de transition.");

        TestTurns.Ready(rules);
        timers.EndAttack();
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        Assert.AreEqual(2, rules.getRound());
        Assert.IsFalse(CombatState.IsActive);
    }

    // ------------------------------------------------------------------
    // Bombe
    // ------------------------------------------------------------------

    private TrapBuilding CreateBomb()
    {
        GameObject go = new GameObject("Bombe");
        created.Add(go);
        go.SetActive(false); // le sprite doit exister avant l'Awake du piège
        SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = SpriteFactory.Square;
        TrapBuilding bomb = go.AddComponent<TrapBuilding>();
        bomb.SetTeamId(1);
        bomb.SetHpMax(1);
        bomb.SetHp(1);
        go.SetActive(true);
        return bomb;
    }

    [UnityTest]
    public IEnumerator BombIsVisibleOutsideTheAttack()
    {
        CombatState.IsActive = false;
        TrapBuilding bomb = CreateBomb();
        yield return null;
        Assert.IsTrue(bomb.IsVisible, "Le propriétaire voit sa bombe pendant la construction.");
    }

    [UnityTest]
    public IEnumerator BombAppearsThenExplodesAfterTheDelay()
    {
        CombatState.IsActive = true;
        TrapBuilding bomb = CreateBomb();
        Paladin troop = CreateTroop(new Vector3(20f, 0f, 0f));
        yield return null;

        Assert.IsFalse(bomb.IsVisible, "Invisible pendant l'attaque.");
        Assert.IsFalse(bomb.IsTriggered);

        troop.transform.position = new Vector3(0.5f, 0f, 0f);
        yield return null;
        yield return null;
        Assert.IsTrue(bomb.IsTriggered, "Une troupe ennemie la déclenche.");
        Assert.IsTrue(bomb.IsVisible, "Elle apparaît une fois déclenchée.");

        yield return new WaitForSeconds(0.5f);
        Assert.IsTrue(bomb != null, "Pas encore explosée avant 0,75 s.");
        Assert.AreEqual(100, troop.GetHp());

        yield return new WaitForSeconds(0.5f);
        Assert.IsTrue(bomb.IsSpent, "Explosée après 0,75 s.");
        Assert.IsFalse(bomb.IsVisible);
        Assert.Less(troop.GetHp(), 100, "La troupe a subi l'explosion.");

        CombatState.IsActive = false;
        bomb.Restore();
        Assert.IsFalse(bomb.IsSpent, "La bombe revient à la manche suivante.");
        Assert.IsTrue(bomb.IsVisible);
    }
}
