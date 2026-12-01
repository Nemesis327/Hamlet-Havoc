using NUnit.Framework;
using UnityEngine;

public class BuildingTest
{
    BuildingObject building = new BaseBuilding();

    [Test]
    public void TestName()
    {
        Assert.IsNull(building.GetName());

        building.SetName("Test");
        Assert.AreEqual(building.GetName(), "Test");
    }
    [Test]
    public void TestSprite()
    {
        Assert.IsNull(building.GetSprite());

        Sprite sprite = Resources.Load<Sprite>("");
        building.SetSprite(sprite);
        Assert.AreEqual(building.GetSprite(), sprite);
    }
    [Test]
    public void TestPrice()
    {
        Assert.AreEqual(building.GetPrice(), 0);

        building.SetPrice(100);
        Assert.AreEqual(building.GetPrice(), 100);

        building.SetPrice(-100);
        Assert.AreEqual(building.GetPrice(), 100);

        building.SetPrice(0);
        Assert.AreEqual(building.GetPrice(), 0);
    }
    [Test]
    public void TestSize()
    {
        Vector2Int vec2 = new Vector2Int(0, 0);
        Assert.AreEqual(building.GetSize(), vec2);

        vec2 = new Vector2Int(100, 100);
        building.SetSize(vec2);
        Assert.AreEqual(building.GetSize(),
            new Vector2Int(100,100));

        vec2 = new Vector2Int(-100, 100);
        building.SetSize(vec2);
        Assert.AreEqual(building.GetSize(),
            new Vector2Int(100, 100));

        vec2 = new Vector2Int(100, -100);
        building.SetSize(vec2);
        Assert.AreEqual(building.GetSize(),
            new Vector2Int(100, 100));
    }
    [Test]
    public void TestHpMax()
    {
        building.SetHpMax(100);
        Assert.AreEqual(building.GetHpMax(), 100);

        building.SetHpMax(-100);
        Assert.AreEqual(building.GetHpMax(), 100);

        building.SetHpMax(0);
        Assert.AreEqual(building.GetHpMax(), 100);
    }
    [Test]
    public void TestHp()
    {
        building.SetHpMax(50);
        building.SetHp(50);
        Assert.AreEqual(building.GetHp(), 50);

        building.SetHp(100);
        Assert.AreEqual(building.GetHp(), 50);

        building.SetHp(0);
        Assert.AreEqual(building.GetHp(), 0);

        building.SetHp(-50);
        Assert.AreEqual(building.GetHp(), 0);
    }
    [Test]
    public void TestDamage()
    {
        building.SetHpMax(50);
        building.SetHp(50);
        Assert.AreEqual(building.GetHp(), 50);

        building.TakeDamage(20);
        Assert.AreEqual(building.GetHp(), 30);

        building.TakeDamage(-20);
        Assert.AreEqual(building.GetHp(), 30);

        building.TakeDamage(0);
        Assert.AreEqual(building.GetHp(), 30);

        // Impossible de tester la destruction du bâtiment,
        // Test de la destruction en Play Mode
    }
}
