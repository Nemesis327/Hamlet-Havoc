using NUnit.Framework;
using UnityEngine;

public class RoundScoreTest
{
    private RoundScore score;
    private GameObject go;

    [SetUp]
    public void SetUp() => score = new RoundScore();

    [TearDown]
    public void TearDown()
    {
        if (go != null) Object.DestroyImmediate(go);
    }

    private void Destroyed(int team, int value, bool central = false)
    {
        if (go != null) Object.DestroyImmediate(go);
        go = new GameObject("Building");
        BaseBuilding building = go.AddComponent<BaseBuilding>();
        building.SetTeamId(team);
        building.SetScoreValue(value);
        building.SetCentral(central);
        score.Register(building);
    }

    [Test]
    public void NothingDestroyedIsADraw()
    {
        Assert.AreEqual(GameRules.Draw, score.Winner);
    }

    [Test]
    public void DestroyedBuildingScoresForTheOpponent()
    {
        Destroyed(1, 3);
        Assert.AreEqual(3, score.GetScore(2));
        Assert.AreEqual(0, score.GetScore(1));
        Assert.AreEqual(2, score.Winner);
    }

    [Test]
    public void HighestScoreWins()
    {
        Destroyed(1, 2);
        Destroyed(2, 3);
        Assert.AreEqual(1, score.Winner);
    }

    [Test]
    public void CentralBuildingBeatsHigherScore()
    {
        Destroyed(2, 10);
        Destroyed(2, 0, true);
        Destroyed(1, 20);
        Assert.AreEqual(1, score.CentralWinner);
        Assert.AreEqual(1, score.Winner);
    }

    [Test]
    public void ResetClearsTheRound()
    {
        Destroyed(1, 3, true);
        score.Reset();
        Assert.AreEqual(0, score.GetScore(2));
        Assert.AreEqual(GameRules.Draw, score.Winner);
    }
}
