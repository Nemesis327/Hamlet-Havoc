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

    [Test]
    public void SpendingMoreThanBalanceKeepsBalance()
    {
        money.setBuildingMoney(100);
        money.SetFood(100);
        money.LoseBuildingMoney(150);
        money.LoseFood(150);
        Assert.AreEqual(100, money.getBuildingMoney());
        Assert.AreEqual(100, money.GetFood());
    }

    [Test]
    public void SpendingZeroOrLessKeepsBalance()
    {
        money.setBuildingMoney(100);
        money.SetFood(100);
        money.LoseBuildingMoney(0);
        money.LoseFood(0);
        money.LoseBuildingMoney(-50);
        money.LoseFood(-50);
        Assert.AreEqual(100, money.getBuildingMoney());
        Assert.AreEqual(100, money.GetFood());
    }

    // Nourriture
    [Test]
    public void TestFood()
    {
        money.SetFood(100);
        Assert.AreEqual(money.GetFood(), 100);

        money.SetFood(-100);
        Assert.AreEqual(money.GetFood(), 100);

        money.SetFood(0);
        Assert.AreEqual(money.GetFood(), 0);
    }
    [Test]
    public void TestGainFood()
    {
        money.SetFood(100);
        money.GainFood(100);
        Assert.AreEqual(money.GetFood(), 200);

        money.GainFood(-100);
        Assert.AreEqual(money.GetFood(), 200);
    }
    [Test]
    public void TestLoseFood()
    {
        money.SetFood(100);
        money.LoseFood(100);
        Assert.AreEqual(money.GetFood(), 0);

        money.LoseFood(1);
        Assert.AreEqual(money.GetFood(), 0);

        money.LoseFood(-50);
        Assert.AreEqual(money.GetFood(), 0);
    }
}
