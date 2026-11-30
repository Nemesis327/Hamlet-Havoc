using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Vainqueur d'une manche 1v1 : Maison détruite (la plus rapide si les deux tombent),
/// sinon le plus de bâtiments détruits (remparts et bombes exclus), sinon égalité.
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

    [Test]
    public void NothingDestroyedIsADraw()
    {
        Assert.AreEqual(GameRules.Draw, score.Winner);
    }

    [Test]
    public void DestroyedBuildingCountsForTheOpponent()
    {
        Destroyed<BaseBuilding>(1);
        Assert.AreEqual(1, score.GetScore(2));
        Assert.AreEqual(0, score.GetScore(1));
        Assert.AreEqual(2, score.Winner);
    }

    [Test]
    public void BuildingsCountOneEachWhateverTheirScoreValue()
    {
        Destroyed<BaseBuilding>(1);
        Destroyed<BaseBuilding>(2);
        Destroyed<BaseBuilding>(2);
        Assert.AreEqual(2, score.GetScore(1));
        Assert.AreEqual(1, score.Winner);
    }

    [Test]
    public void WallsAndBombsDoNotCount()
    {
        Destroyed<WallBuilding>(2);
        Destroyed<WallBuilding>(2);
        Destroyed<TrapBuilding>(2);
        Destroyed<BaseBuilding>(1);
        Assert.AreEqual(0, score.GetScore(1));
        Assert.AreEqual(2, score.Winner);
    }

    [Test]
    public void EqualCountIsADraw()
    {
        Destroyed<BaseBuilding>(1);
        Destroyed<BaseBuilding>(2);
        Assert.AreEqual(GameRules.Draw, score.Winner);
    }

    [Test]
    public void OnlyOneHouseDestroyedWinsAgainstMoreBuildings()
    {
        for (int i = 0; i < 5; i++) Destroyed<BaseBuilding>(1);
        Destroyed<BaseBuilding>(1, 40f, true);   // le joueur 2 détruit 6 bâtiments, Maison comprise
        Assert.AreEqual(2, score.Winner, "Le joueur 2 a détruit la Maison.");

        score.Reset();
        for (int i = 0; i < 5; i++) Destroyed<BaseBuilding>(2);
        Destroyed<BaseBuilding>(1, 80f, true);
        Assert.AreEqual(2, score.Winner, "Seule Maison détruite : son attaquant gagne malgré moins de bâtiments.");
        Assert.AreEqual(80f, score.GetCentralTime(2), 0.001f);
        Assert.IsFalse(score.DestroyedCentral(1));
    }

    [Test]
    public void BothHousesDestroyedTheFastestWins()
    {
        Destroyed<BaseBuilding>(2, 30f, true); // le joueur 1 détruit la Maison en 30 s
        Destroyed<BaseBuilding>(1, 12f, true); // le joueur 2 en 12 s
        Assert.AreEqual(2, score.Winner);

        score.Reset();
        Destroyed<BaseBuilding>(2, 5f, true);
        Destroyed<BaseBuilding>(1, 12f, true);
        Assert.AreEqual(1, score.Winner);
    }

    [Test]
    public void BothHousesAtTheSameTimeIsADraw()
    {
        Assert.AreEqual(GameRules.Draw, RoundScore.DecideWinner(3, 20f, 1, 20f));
    }

    [Test]
    public void ResetAndCloneKeepRoundsSeparate()
    {
        Destroyed<BaseBuilding>(1, 10f, true);
        RoundScore copy = score.Clone();
        score.Reset();
        Assert.AreEqual(0, score.GetScore(2));
        Assert.AreEqual(GameRules.Draw, score.Winner);
        Assert.AreEqual(2, copy.Winner, "La copie garde le résultat de la manche terminée.");
    }
}
