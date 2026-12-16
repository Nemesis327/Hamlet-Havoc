using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Badges d'une manche 1v1 (50 %, Maison, 100 % ; remparts et bombes exclus) et départage :
/// badges, puis pourcentage détruit, puis vitesse.
/// </summary>
public class RoundScoreTest
{
    private RoundScore score;
    private readonly List<GameObject> created = new List<GameObject>();

    [SetUp]
    public void SetUp() => score = new RoundScore();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
    }

    private void Destroyed<T>(int team, float time = 0f, bool central = false) where T : BuildingObject
    {
        GameObject go = new GameObject(typeof(T).Name);
        created.Add(go);
        T building = go.AddComponent<T>();
        building.SetTeamId(team);
        building.SetCentral(central);
        score.Register(building, time);
    }

    /// <summary>Le joueur détruit <paramref name="others"/> bâtiments, plus la Maison si demandé.</summary>
    private void Attack(int attacker, int total, int others, bool house = false, float time = 10f)
    {
        int defender = 3 - attacker;
        score.SetTotal(attacker, total);
        for (int i = 0; i < others; i++) Destroyed<BaseBuilding>(defender, time);
        if (house) Destroyed<BaseBuilding>(defender, time, true);
    }

    [Test]
    public void NothingDestroyedGivesNoBadgeAndADraw()
    {
        score.SetTotal(1, 4);
        score.SetTotal(2, 4);
        Assert.AreEqual(0, score.GetBadges(1));
        Assert.AreEqual(GameRules.Draw, score.Winner);
    }

    [Test]
    public void HalfOfTheBuildingsGivesOneBadge()
    {
        Attack(1, 4, 1);
        Assert.AreEqual(0, score.GetBadges(1), "25 % : pas de badge.");
        Destroyed<BaseBuilding>(2);
        Assert.AreEqual(1, score.GetBadges(1), "50 % : un badge.");
        Assert.AreEqual(50, score.GetPercent(1));
    }

    [Test]
    public void HalfIsAtLeastFiftyPercentWithAnOddNumber()
    {
        Attack(1, 5, 2);
        Assert.AreEqual(0, score.GetBadges(1), "40 %.");
        Destroyed<BaseBuilding>(2);
        Assert.AreEqual(1, score.GetBadges(1), "60 %.");
    }

    [Test]
    public void TheHouseGivesItsOwnBadge()
    {
        Attack(1, 5, 0, true);
        Assert.AreEqual(1, score.GetBadges(1), "Maison seule : un badge.");
        Assert.AreEqual(20, score.GetPercent(1), "La Maison compte dans le pourcentage.");

        score.Reset();
        Attack(1, 4, 1, true);
        Assert.AreEqual(2, score.GetBadges(1), "Maison + 50 %.");
    }

    [Test]
    public void DestroyingEverythingGivesThreeBadges()
    {
        Attack(2, 4, 3, true, 42f);
        Assert.AreEqual(3, score.GetBadges(2));
        Assert.IsTrue(score.DestroyedEverything(2));
        Assert.AreEqual(100, score.GetPercent(2));
        Assert.AreEqual(42f, score.GetDestructionTime(2), 0.001f);
        Assert.AreEqual(RoundScore.NotDestroyed, score.GetDestructionTime(1));
    }

    [Test]
    public void WallsAndBombsCountNeitherForBadgesNorPercent()
    {
        score.SetTotal(1, 2);
        Destroyed<WallBuilding>(2);
        Destroyed<WallBuilding>(2);
        Destroyed<TrapBuilding>(2);
        Assert.AreEqual(0, score.GetScore(1));
        Assert.AreEqual(0, score.GetBadges(1));
    }

    [Test]
    public void MoreBadgesWinEvenWithALowerPercentage()
    {
        Attack(1, 10, 6);          // 60 % : 1 badge
        Attack(2, 10, 4, true);    // 50 % + Maison : 2 badges
        Assert.AreEqual(2, score.Winner);
    }

    [Test]
    public void SameBadgesAreDecidedByThePercentage()
    {
        Attack(1, 10, 0, true);    // Maison seule : 1 badge, 10 %
        Attack(2, 3, 2);           // 66 % : 1 badge
        Assert.AreEqual(2, score.Winner);

        score.Reset();
        Attack(1, 10, 3);          // 30 %, 0 badge
        Attack(2, 10, 2);          // 20 %, 0 badge
        Assert.AreEqual(1, score.Winner, "Même sans badge, le pourcentage départage.");
    }

    [Test]
    public void PercentagesAreComparedExactly()
    {
        Attack(1, 3, 1);
        Attack(2, 9, 3);
        Assert.AreEqual(GameRules.Draw, score.Winner, "1/3 et 3/9 sont égaux.");
    }

    [Test]
    public void SpeedDecidesWhenBadgesAndPercentageAreEqual()
    {
        Attack(1, 3, 2, true, 30f);
        Attack(2, 5, 4, true, 12f);
        Assert.AreEqual(2, score.Winner, "Tout détruit des deux côtés : le plus rapide.");
        Assert.IsTrue(score.DecidedBySpeed);

        score.Reset();
        Attack(1, 4, 1, true, 5f);
        Attack(2, 4, 1, true, 50f);
        Assert.AreEqual(1, score.Winner, "Sans les 3 badges aussi, le plus rapide gagne.");
        Assert.IsTrue(score.DecidedBySpeed);

        score.Reset();
        Attack(1, 10, 3, false, 40f);
        Attack(2, 10, 3, false, 25f);
        Assert.AreEqual(2, score.Winner, "Même sans badge, la vitesse départage.");

        score.Reset();
        Attack(1, 10, 7, false, 80f);
        Attack(2, 10, 6, false, 10f);
        Assert.AreEqual(1, score.Winner, "Le pourcentage passe avant la vitesse.");
        Assert.IsFalse(score.DecidedBySpeed);
    }

    [Test]
    public void EverythingEqualIsADraw()
    {
        Attack(1, 2, 1, true, 20f);
        Attack(2, 2, 1, true, 20f);
        Assert.AreEqual(GameRules.Draw, score.Winner);
    }

    [Test]
    public void ResetAndCloneKeepRoundsSeparate()
    {
        Attack(2, 1, 0, true);
        RoundScore copy = score.Clone();
        score.Reset();
        Assert.AreEqual(0, score.GetScore(2));
        Assert.AreEqual(GameRules.Draw, score.Winner);
        Assert.AreEqual(2, copy.Winner, "La copie garde le résultat de la manche terminée.");
    }

    [Test]
    public void SetAttackRebuildsAServerResult()
    {
        score.SetAttack(1, 5, 5, true, 42f);
        score.SetAttack(2, 2, 5, false, -1f);
        Assert.AreEqual(3, score.GetBadges(1));
        Assert.AreEqual(100, score.GetPercent(1));
        Assert.AreEqual(42f, score.GetDestructionTime(1));
        Assert.AreEqual(0, score.GetBadges(2));
        Assert.AreEqual(40, score.GetPercent(2));
        Assert.AreEqual(1, score.Winner);
        Assert.IsFalse(score.DecidedBySpeed);
    }
}
