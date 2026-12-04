using NUnit.Framework;
using UnityEngine;

public class UnitTest
{
    private UnitObject unit;

    // Un MonoBehaviour ne se crée pas avec new : il doit être porté par un GameObject.
    [SetUp]
    public void SetUp() => unit = new GameObject("Unit").AddComponent<Paladin>();

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(unit.gameObject);

    [Test]
    public void TestName()
    {
        Assert.IsTrue(string.IsNullOrEmpty(unit.GetName()));

        unit.SetName("Test");
        Assert.AreEqual(unit.GetName(), "Test");
    }
    [Test]
    public void TestSprite()
    {
        Assert.IsNull(unit.GetSprite());

        Sprite sprite = Resources.Load<Sprite>("");
        unit.SetSprite(sprite);
        Assert.AreEqual(unit.GetSprite(), sprite);
    }
    [Test]
    public void TestPrice()
    {
        Assert.AreEqual(unit.GetPrice(), 0);

        unit.SetPrice(100);
        Assert.AreEqual(unit.GetPrice(), 100);

        unit.SetPrice(-100);
        Assert.AreEqual(unit.GetPrice(), 100);

        unit.SetPrice(0);
        Assert.AreEqual(unit.GetPrice(), 0);
    }
    [Test]
    public void TestHpMax()
    {
        unit.SetHpMax(100);
        Assert.AreEqual(unit.GetHpMax(), 100);

        unit.SetHpMax(-100);
        Assert.AreEqual(unit.GetHpMax(), 100);

        unit.SetHpMax(0);
        Assert.AreEqual(unit.GetHpMax(), 100);
    }
    [Test]
    public void TestHp()
    {
        unit.SetHpMax(50);
        unit.SetHp(50);
        Assert.AreEqual(unit.GetHp(), 50);

        unit.SetHp(100);
        Assert.AreEqual(unit.GetHp(), 50);

        unit.SetHp(0);
        Assert.AreEqual(unit.GetHp(), 0);

        unit.SetHp(-50);
        Assert.AreEqual(unit.GetHp(), 0);
    }
    [Test]
    public void TestDamage()
    {
        unit.SetHpMax(50);
        unit.SetHp(50);
        Assert.AreEqual(unit.GetHp(), 50);

        unit.TakeDamage(20);
        Assert.AreEqual(unit.GetHp(), 30);

        unit.TakeDamage(-20);
        Assert.AreEqual(unit.GetHp(), 30);

        unit.TakeDamage(0);
        Assert.AreEqual(unit.GetHp(), 30);

        // Impossible de tester la mort de l'unité,
        // Test de la mort en Play Mode
    }
    [Test]
    public void TestAtkEnemy()
    {
        Assert.AreEqual(unit.GetAtkOnEnemy(), 0);

        unit.SetAtkOnEnemy(100);
        Assert.AreEqual(unit.GetAtkOnEnemy(), 100);

        unit.SetAtkOnEnemy(-100);
        Assert.AreEqual(unit.GetAtkOnEnemy(), 100);

        unit.SetAtkOnEnemy(0);
        Assert.AreEqual(unit.GetAtkOnEnemy(), 100);
    }
    [Test]
    public void TestAtkBuilding()
    {
        Assert.AreEqual(unit.GetAtkOnBuilding(), 0);

        unit.SetAtkOnBuilding(100);
        Assert.AreEqual(unit.GetAtkOnBuilding(), 100);

        unit.SetAtkOnBuilding(-100);
        Assert.AreEqual(unit.GetAtkOnBuilding(), 100);

        unit.SetAtkOnBuilding(0);
        Assert.AreEqual(unit.GetAtkOnBuilding(), 100);
    }
    [Test]
    public void TestAtkSpeed()
    {
        Assert.AreEqual(unit.GetAtkSpeed(), 0);

        unit.SetAtkSpeed(100);
        Assert.AreEqual(unit.GetAtkSpeed(), 100);

        unit.SetAtkSpeed(-100);
        Assert.AreEqual(unit.GetAtkSpeed(), 100);

        unit.SetAtkSpeed(0);
        Assert.AreEqual(unit.GetAtkSpeed(), 100);
    }
    [Test]
    public void TestSpeed()
    {
        Assert.AreEqual(unit.GetMoveSpeed(), 0);

        unit.SetSpeed(100);
        Assert.AreEqual(unit.GetMoveSpeed(), 100);

        unit.SetSpeed(-100);
        Assert.AreEqual(unit.GetMoveSpeed(), 100);

        unit.SetSpeed(0);
        Assert.AreEqual(unit.GetMoveSpeed(), 100);
    }
    [Test]
    public void TestRange()
    {
        Assert.AreEqual(unit.GetRange(), 0);

        unit.SetRange(100);
        Assert.AreEqual(unit.GetRange(), 100);

        unit.SetRange(-100);
        Assert.AreEqual(unit.GetRange(), 100);

        unit.SetRange(0);
        Assert.AreEqual(unit.GetRange(), 100);
    }
}
