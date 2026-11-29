using NUnit.Framework;
using UnityEngine;

public class GameRulesTest
{
    GameRules rules = new GameRules();

    [Test]
    public void TestPhases()
    {
        Assert.AreEqual(rules.getPhase(), 0);

        rules.NextPhase();
        Assert.AreEqual(rules.getPhase(), 1);

        rules.NextPhase();
        Assert.AreEqual(rules.getPhase(), 2);

        rules.NextPhase();
        Assert.AreEqual(rules.getPhase(), 3);
    }
    [Test]
    public void TestRounds()
    {
        Assert.AreEqual(rules.getRound(), 0);

        rules.setMaxRounds(3);
        rules.NextRound(1);
        Assert.AreEqual(rules.getRound(), 1);

        rules.NextRound(2);
        Assert.AreEqual(rules.getRound(), 2);

        rules.NextRound(1);
        Assert.AreEqual(rules.getRound(), 2);
    }
}
