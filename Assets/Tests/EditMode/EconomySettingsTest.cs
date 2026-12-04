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
        Assert.AreEqual(400, settings.GetFoodRation(1));
        Assert.AreEqual(450, settings.GetFoodRation(2));
        Assert.AreEqual(500, settings.GetFoodRation(3));
        Assert.AreEqual(550, settings.GetFoodRation(4));
        Assert.AreEqual(550, settings.GetFoodRation(5));
        Assert.AreEqual(550, settings.GetFoodRation(8), "Manches nulles au-delà de la 5e : ration plafonnée.");
    }

    [Test]
    public void FoodRationNeverGoesBelowTheBase()
    {
        Assert.AreEqual(400, settings.GetFoodRation(0));
        Assert.AreEqual(400, settings.GetFoodRation(-3));
    }

    [Test]
    public void RoundMoneyAddsBankIncomeAndLoserBonus()
    {
        Assert.AreEqual(400, settings.GetRoundMoney(0, false));
        Assert.AreEqual(640, settings.GetRoundMoney(240, false), "2 banques à 120.");
        Assert.AreEqual(790, settings.GetRoundMoney(240, true), "Bonus du perdant : +150.");
        Assert.AreEqual(400, settings.GetRoundMoney(-50, false), "Production négative ignorée.");
    }

    [Test]
    public void PreparationFoodAddsFarmsAndLoserBonus()
    {
        Assert.AreEqual(400, settings.GetPreparationFood(1, 0, false));
        Assert.AreEqual(540, settings.GetPreparationFood(1, 140, false), "2 fermes à 70.");
        Assert.AreEqual(640, settings.GetPreparationFood(2, 140, true), "Ration 450 + fermes 140 + bonus 50.");
    }

    [Test]
    public void ADestroyedProducerPaysHalf()
    {
        Assert.AreEqual(60, settings.GetReducedProduction(120));
        Assert.AreEqual(35, settings.GetReducedProduction(70));
        Assert.AreEqual(0, settings.GetReducedProduction(-10));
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
