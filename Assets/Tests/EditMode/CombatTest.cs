using NUnit.Framework;
using UnityEngine;

public class CombatTest
{
    private GameObject go;

    [TearDown]
    public void TearDown()
    {
        if (go != null) Object.DestroyImmediate(go);
    }

    private BaseBuilding CreateBuilding(int hp, int armor)
    {
        go = new GameObject("Building");
        BaseBuilding building = go.AddComponent<BaseBuilding>();
        building.SetHpMax(hp);
        building.SetHp(hp);
        building.SetArmor(armor);
        return building;
    }

    [Test]
    public void ArmorReducesDamage()
    {
        BaseBuilding building = CreateBuilding(100, 5);
        building.TakeDamage(20);
        Assert.AreEqual(85, building.GetHp());
    }

    [Test]
    public void ArmorAlwaysLetsAtLeastOneDamageThrough()
    {
        BaseBuilding building = CreateBuilding(100, 50);
        building.TakeDamage(10);
        Assert.AreEqual(99, building.GetHp());
    }

    [Test]
    public void DiedEventIsRaisedOnce()
    {
        BaseBuilding building = CreateBuilding(10, 0);
        int deaths = 0;
        building.Died += _ => deaths++;

        building.TakeDamage(10);
        Assert.AreEqual(1, deaths);
    }

    [Test]
    public void HealNeverExceedsMaxHealth()
    {
        BaseBuilding building = CreateBuilding(100, 0);
        building.TakeDamage(30);
        building.Heal(50);
        Assert.AreEqual(100, building.GetHp());
    }

    [Test]
    public void SameTeamIsNotAnEnemy()
    {
        BaseBuilding building = CreateBuilding(10, 0);
        GameObject other = new GameObject("Other");
        BaseBuilding otherBuilding = other.AddComponent<BaseBuilding>();
        try
        {
            otherBuilding.SetTeamId(building.TeamId);
            Assert.IsFalse(building.IsEnemyOf(otherBuilding));
            otherBuilding.SetTeamId(building.TeamId + 1);
            Assert.IsTrue(building.IsEnemyOf(otherBuilding));
        }
        finally
        {
            Object.DestroyImmediate(other);
        }
    }

    [Test]
    public void DistanceIsMeasuredToTheEdge()
    {
        BaseBuilding building = CreateBuilding(10, 0);
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(2f, 2f);
        box.offset = new Vector2(1f, 1f); // occupe [0;2] x [0;2]
        Physics2D.SyncTransforms();

        Assert.AreEqual(3f, building.DistanceFrom(new Vector2(5f, 1f)), 0.01f);
        Assert.AreEqual(0f, building.DistanceFrom(new Vector2(1f, 1f)), 0.01f);
    }
}
