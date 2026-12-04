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

    [UnityTest]
    public IEnumerator UnitSpritesAreDrawnAboveGroundAndBuildings()
    {
        // Même structure que les prefabs : le sprite est sur un enfant, à l'ordre 0.
        GameObject unit = new GameObject("Unit");
        SpriteRenderer visual = new GameObject("Visual").AddComponent<SpriteRenderer>();
        visual.transform.SetParent(unit.transform);
        unit.AddComponent<Paladin>();

        Assert.AreEqual(UnitObject.UnitSortingOrder, visual.sortingOrder);

        Object.DestroyImmediate(unit);
        yield return null;
    }
}
