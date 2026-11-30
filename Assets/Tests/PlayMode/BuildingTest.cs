using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class BuildingTest
{
    [UnityTest]
    public IEnumerator TestDeath()
    {
        GameObject unit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        unit.AddComponent<BaseBuilding>();
        BuildingObject script =
            unit.GetComponent<BuildingObject>();
        bool destroyed = false;
        script.Destroyed += b => destroyed = true;
        script.SetHpMax(50);
        script.SetHp(50);
        Assert.AreEqual(script.GetHp(), 50);

        script.TakeDamage(50);
        Assert.AreEqual(script.GetHp(), 0);

        script.TakeDamage(50);
        Assert.AreEqual(script.GetHp(), 0);

        yield return null;
        Assert.IsTrue(destroyed);
    }
}
