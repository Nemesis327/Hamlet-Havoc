using NUnit.Framework;

/// <summary>Règles liées aux phases : revente et noms affichés.</summary>
public class PhaseRulesTest
{
    [Test]
    public void SellingRefundsFullPriceOnlyDuringTheSamePhase()
    {
        Assert.AreEqual(150, PlacementSystem.GetSellValue(150, true), "Annulation : prix entier.");
        Assert.AreEqual(75, PlacementSystem.GetSellValue(150, false), "Après la phase : moitié.");
        Assert.AreEqual(12, PlacementSystem.GetSellValue(25, false), "Arrondi à l'inférieur.");
        Assert.AreEqual(0, PlacementSystem.GetSellValue(0, false));
    }

    [Test]
    public void PhasesHaveReadableNames()
    {
        Assert.AreEqual("Construction", GameRules.PhaseName(GameRules.ConstructionPhase));
        Assert.AreEqual("Préparation des troupes", GameRules.PhaseName(GameRules.PreparationPhase));
        Assert.AreEqual("Attaque", GameRules.PhaseName(GameRules.AttackPhase));
    }
}
