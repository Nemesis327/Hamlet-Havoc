using NUnit.Framework;
using UnityEngine;

public class VisualAndTrapTest
{
    [Test]
    public void BombExplodesAfterThreeQuartersOfASecondWithLargerTrigger()
    {
        GameObject go = new GameObject("Bomb");
        try
        {
            TrapBuilding trap = go.AddComponent<TrapBuilding>();
            Assert.AreEqual(0.75f, trap.GetFuseDelay(), 0.001f);
            Assert.Greater(trap.GetTriggerRadius(), 1f, "portée de déclenchement augmentée");
            Assert.IsFalse(trap.IsArmed);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void DamageStageFollowsRemainingHealth()
    {
        float[] thresholds = { 1f, 0.75f, 0.5f, 0.25f };
        Assert.AreEqual(0, BuildingVisual.SelectStage(1f, thresholds), "intact");
        Assert.AreEqual(0, BuildingVisual.SelectStage(0.8f, thresholds));
        Assert.AreEqual(1, BuildingVisual.SelectStage(0.75f, thresholds));
        Assert.AreEqual(2, BuildingVisual.SelectStage(0.4f, thresholds));
        Assert.AreEqual(3, BuildingVisual.SelectStage(0.1f, thresholds), "presque détruit");
    }

    [Test]
    public void FrameIndexLoopsOrStopsOnLastFrame()
    {
        Assert.AreEqual(0, FrameAnimation.GetFrameIndex(0f, 4, 8f, true));
        Assert.AreEqual(1, FrameAnimation.GetFrameIndex(0.13f, 4, 8f, true));
        Assert.AreEqual(0, FrameAnimation.GetFrameIndex(0.5f, 4, 8f, true), "boucle");
        Assert.AreEqual(3, FrameAnimation.GetFrameIndex(10f, 4, 8f, false), "reste sur la dernière image");
    }
}
