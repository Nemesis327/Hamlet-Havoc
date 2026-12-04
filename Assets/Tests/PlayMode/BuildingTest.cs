using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Un bâtiment détruit reste en ruine puis retrouve son état d'origine.</summary>
public class BuildingTest
{
    [UnityTest]
    public IEnumerator DestroyedBuildingStaysAsARuinThenIsRestored()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        BuildingObject script = go.AddComponent<BaseBuilding>();
        bool destroyed = false;
        script.Destroyed += b => destroyed = true;
        script.SetHpMax(50);
        script.SetHp(50);
        Assert.AreEqual(50, script.GetHp());

        script.TakeDamage(50);
        Assert.AreEqual(0, script.GetHp());

        script.TakeDamage(50);
        Assert.AreEqual(0, script.GetHp());

        yield return null;
        Assert.IsFalse(destroyed, "Le bâtiment ne disparaît pas.");
        Assert.IsTrue(go != null);
        Assert.IsTrue(script.IsRuined);
        Assert.IsFalse(script.IsAlive, "Une ruine n'est plus une cible.");

        BuildingObject.RestoreAll();
        Assert.IsFalse(script.IsRuined);
        Assert.AreEqual(50, script.GetHp(), "PV au maximum après restauration.");

        Object.DestroyImmediate(go);
    }

    [UnityTest]
    public IEnumerator DamagedBuildingGetsItsFullHealthBackAtTheEndOfTheRound()
    {
        GameRules rules = new GameObject("Rules").AddComponent<GameRules>();
        rules.setMaxRounds(5);
        BaseBuilding building = new GameObject("Building").AddComponent<BaseBuilding>();
        building.SetHpMax(100);
        building.SetHp(100);
        yield return null;

        building.TakeDamage(40);
        rules.NextRound(GameRules.Draw);
        Assert.AreEqual(100, building.GetHp());

        Object.DestroyImmediate(building.gameObject);
        Object.DestroyImmediate(rules.gameObject);
        CombatState.IsActive = true;
    }
}
