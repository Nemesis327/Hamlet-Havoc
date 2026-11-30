using NUnit.Framework;

/// <summary>Règles chiffrées de l'économie (ration de nourriture, dotation d'argent, bonus du perdant).</summary>
public class EconomySettingsTest
{
    private EconomySettings settings;

    [SetUp]
    public void SetUp() => settings = new EconomySettings();

    [Test]
    public void FoodRationGrowsEachRoundUpToTheCap()
    {
        Assert.AreEqual(300, settings.GetFoodRation(1));
        Assert.AreEqual(350, settings.GetFoodRation(2));
        Assert.AreEqual(400, settings.GetFoodRation(3));
        Assert.AreEqual(450, settings.GetFoodRation(4));
        Assert.AreEqual(500, settings.GetFoodRation(5));
        Assert.AreEqual(500, settings.GetFoodRation(8), "Manches nulles au-delà de la 5e : ration plafonnée.");
    }

    [Test]
    public void FoodRationNeverGoesBelowTheBase()
    {
        Assert.AreEqual(300, settings.GetFoodRation(0));
        Assert.AreEqual(300, settings.GetFoodRation(-3));
    }

    [Test]
    public void RoundMoneyAddsBankIncomeAndLoserBonus()
    {
        Assert.AreEqual(300, settings.GetRoundMoney(0, false));
        Assert.AreEqual(460, settings.GetRoundMoney(160, false), "2 banques à 80.");
        Assert.AreEqual(560, settings.GetRoundMoney(160, true), "Bonus du perdant : +100.");
        Assert.AreEqual(300, settings.GetRoundMoney(-50, false), "Production négative ignorée.");
    }

    [Test]
    public void PreparationFoodAddsFarmsAndLoserBonus()
    {
        Assert.AreEqual(300, settings.GetPreparationFood(1, 0, false));
        Assert.AreEqual(400, settings.GetPreparationFood(1, 100, false), "2 fermes à 50.");
        Assert.AreEqual(500, settings.GetPreparationFood(2, 100, true), "Ration 350 + fermes 100 + bonus 50.");
    }

    [Test]
    public void FoodIsReplacingElixirInMoney()
    {
        Money money = new UnityEngine.GameObject("Money").AddComponent<Money>();
        money.SetFood(300);
        money.LoseFood(120);
        Assert.AreEqual(180, money.GetFood());
        UnityEngine.Object.DestroyImmediate(money.gameObject);
    }
}
