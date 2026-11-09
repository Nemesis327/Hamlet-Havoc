using NUnit.Framework;

public class MoneyTest
{
    Money money = new Money();

    //Building Money
    [Test]
    public void TestBuildingMoney()
    {
        money.setBuildingMoney(100);
        Assert.AreEqual(money.getBuildingMoney(), 100);

        money.setBuildingMoney(-100);
        Assert.AreEqual(money.getBuildingMoney(), 100);

        money.setBuildingMoney(0);
        Assert.AreEqual(money.getBuildingMoney(), 0);
    }
    [Test]
    public void TestGainBuildingMoney()
    {
        money.setBuildingMoney(100);
        money.GainBuildingMoney(100);
        Assert.AreEqual(money.getBuildingMoney(), 200);

        money.GainBuildingMoney(-100);
        Assert.AreEqual(money.getBuildingMoney(), 200);
    }
    [Test]
    public void TestLoseBuildingMoney()
    {
        money.setBuildingMoney(100);
        money.LoseBuildingMoney(100);
        Assert.AreEqual(money.getBuildingMoney(), 0);

        money.LoseBuildingMoney(1);
        Assert.AreEqual(money.getBuildingMoney(), 0);

        money.LoseBuildingMoney(-50);
        Assert.AreEqual(money.getBuildingMoney(), 0);
    }

    //Unit Money
    [Test]
    public void TestUnitMoney()
    {
        money.setUnitMoney(100);
        Assert.AreEqual(money.getUnitMoney(), 100);

        money.setUnitMoney(-100);
        Assert.AreEqual(money.getUnitMoney(), 100);

        money.setUnitMoney(0);
        Assert.AreEqual(money.getUnitMoney(), 0);
    }
    [Test]
    public void TestGainUnitMoney()
    {
        money.setUnitMoney(100);
        money.GainUnitMoney(100);
        Assert.AreEqual(money.getUnitMoney(), 200);

        money.GainUnitMoney(-100);
        Assert.AreEqual(money.getUnitMoney(), 200);
    }
    [Test]
    public void TestLoseUnitMoney()
    {
        money.setUnitMoney(100);
        money.LoseUnitMoney(100);
        Assert.AreEqual(money.getUnitMoney(), 0);

        money.LoseUnitMoney(1);
        Assert.AreEqual(money.getUnitMoney(), 0);

        money.LoseUnitMoney(-50);
        Assert.AreEqual(money.getUnitMoney(), 0);
    }
}
