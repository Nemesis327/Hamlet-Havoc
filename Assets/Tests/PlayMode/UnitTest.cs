using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class UnitTest
{
    [UnityTest]
    public IEnumerator TestDeath()
    {
        GameObject unit = GameObject.CreatePrimitive(PrimitiveType.Cube);
        unit.AddComponent<Paladin>();
        UnitObject script =
            unit.GetComponent<UnitObject>();
        script.SetHpMax(50);
        script.SetHp(50);
        Assert.AreEqual(script.GetHp(), 50);

        script.TakeDamage(50);
        Assert.AreEqual(script.GetHp(), 0);

        script.TakeDamage(50);
        Assert.AreEqual(script.GetHp(), 0);

        yield return null;
    }
}
