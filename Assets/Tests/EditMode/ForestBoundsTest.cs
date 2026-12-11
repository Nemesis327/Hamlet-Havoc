using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Caméra bornée à la carte et à sa forêt, forêt qui ne déborde jamais sur la carte.</summary>
public class ForestBoundsTest
{
    private static readonly Rect Playable = new Rect(0f, 0f, 40f, 40f);
    private static Rect Outer => CameraBounds.OuterRect(Playable);

    [TestCase(16f / 9f)]
    [TestCase(4f / 3f)]
    [TestCase(21f / 9f)]
    public void ZoomNeverShowsBeyondForest(float aspect)
    {
        float size = CameraBounds.ClampSize(1000f, aspect, Outer, 4f, 24f);

        Assert.LessOrEqual(size * 2f, Outer.height + 0.001f);
        Assert.LessOrEqual(size * 2f * aspect, Outer.width + 0.001f);
    }

    [Test]
    public void ZoomKeepsItsMinimumAndMaximum()
    {
        Assert.AreEqual(4f, CameraBounds.ClampSize(1f, 16f / 9f, Outer, 4f, 24f));
        Assert.AreEqual(10f, CameraBounds.ClampSize(10f, 16f / 9f, Outer, 4f, 24f));
    }

    [TestCase(-500f, -500f)]
    [TestCase(500f, 500f)]
    [TestCase(-500f, 20f)]
    [TestCase(20f, 500f)]
    public void CenterStaysOnMapAndViewInsideForest(float x, float y)
    {
        const float aspect = 16f / 9f;
        foreach (float wanted in new[] { 4f, 12f, 24f })
        {
            float size = CameraBounds.ClampSize(wanted, aspect, Outer, 4f, 24f);
            Vector2 center = CameraBounds.ClampCenter(new Vector2(x, y), size, aspect, Playable, Outer);

            // Bords compris (Rect.Contains exclut le bord haut et droit).
            Assert.IsTrue(center.x >= Playable.xMin && center.x <= Playable.xMax
                          && center.y >= Playable.yMin && center.y <= Playable.yMax,
                          $"centre {center} hors de la carte (zoom {size})");
            Assert.GreaterOrEqual(center.x - size * aspect, Outer.xMin - 0.001f);
            Assert.LessOrEqual(center.x + size * aspect, Outer.xMax + 0.001f);
            Assert.GreaterOrEqual(center.y - size, Outer.yMin - 0.001f);
            Assert.LessOrEqual(center.y + size, Outer.yMax + 0.001f);
        }
    }

    [Test]
    public void CenterInsideMapIsUnchangedWhenZoomedIn()
    {
        Vector2 center = CameraBounds.ClampCenter(new Vector2(20f, 17f), 6f, 16f / 9f, Playable, Outer);
        Assert.AreEqual(new Vector2(20f, 17f), center);
    }

    private static readonly List<Rect> Trees = new List<Rect> { new Rect(-1f, -0.1f, 2f, 3f), new Rect(-1.5f, -0.1f, 3f, 4f) };
    private static readonly List<Rect> Bushes = new List<Rect> { new Rect(-0.6f, -0.05f, 1.25f, 0.8f) };
    private static readonly List<Rect> Small = new List<Rect> { new Rect(-0.4f, -0.05f, 0.8f, 0.5f) };
    private static readonly List<Rect> Ponds = new List<Rect> { new Rect(-2.4f, -1.4f, 4.8f, 2.9f) };

    private static ForestLayout.Input Input() => new ForestLayout.Input
    {
        playable = Playable,
        outer = Outer,
        treeShapes = Trees,
        treeWeights = new List<float> { 1f, 0.3f },
        treeConifers = new List<bool> { true, false },
        bushShapes = Bushes,
        standingShapes = Small,
        groundShapes = Small,
        pondShapes = Ponds,
        signShape = new Rect(-0.55f, -0.05f, 1.1f, 1.4f),
        lanternShape = new Rect(-0.3f, -0.05f, 0.6f, 1.6f),
    };

    private static Rect ShapeOf(ForestLayout.Placement placement, ForestLayout.Input input)
    {
        switch (placement.category)
        {
            case ForestLayout.Category.Tree: return input.treeShapes[placement.index];
            case ForestLayout.Category.Bush: return input.bushShapes[placement.index];
            case ForestLayout.Category.Pond: return input.pondShapes[placement.index];
            case ForestLayout.Category.Sign: return input.signShape;
            case ForestLayout.Category.Lantern: return input.lanternShape;
            default: return Small[placement.index];
        }
    }

    [Test]
    public void ForestNeverOverlapsTheMap()
    {
        ForestLayout.Input input = Input();
        ForestLayout.Result result = ForestLayout.Generate(input, 1234);

        Assert.Greater(result.placements.Count, 300, "forêt trop clairsemée");
        Rect forbidden = Rect.MinMaxRect(-ForestLayout.Margin, -ForestLayout.Margin,
                                         40f + ForestLayout.Margin, 40f + ForestLayout.Margin);
        foreach (ForestLayout.Placement placement in result.placements)
            Assert.IsTrue(ForestLayout.Fits(ShapeOf(placement, input), placement.position, forbidden),
                          $"{placement.category} en {placement.position} déborde sur la carte");
    }

    [Test]
    public void TwoPathsLeadToTheVillageAndStayClearOfTrunks()
    {
        ForestLayout.Result result = ForestLayout.Generate(Input(), 1234);

        Assert.AreEqual(2, result.paths.Count);
        Assert.AreEqual(0f, result.paths[0].fromX);
        Assert.AreEqual(40f, result.paths[1].fromX);
        foreach (ForestPath path in result.paths)
        {
            Assert.AreEqual(20f, path.YAt(path.fromX), 0.001f, "le chemin arrive au milieu du bord de la carte");
            foreach (ForestLayout.Placement placement in result.placements)
                if (placement.category == ForestLayout.Category.Tree)
                    Assert.Greater(path.DistanceY(placement.position), path.halfWidth - 0.35f,
                                   $"arbre en {placement.position} planté sur le chemin");
        }
    }

    [Test]
    public void BigTreesAreRarerThanSmallOnes()
    {
        ForestLayout.Result result = ForestLayout.Generate(Input(), 1234);
        int small = 0, big = 0;
        foreach (ForestLayout.Placement placement in result.placements)
            if (placement.category == ForestLayout.Category.Tree)
            {
                if (placement.index == 0) small++;
                else big++;
            }
        Assert.Greater(small, big);
    }

    [Test]
    public void ForestIsTheSameForTheSameSeed()
    {
        var first = ForestLayout.Generate(Input(), 7).placements;
        var second = ForestLayout.Generate(Input(), 7).placements;

        Assert.AreEqual(first.Count, second.Count);
        Assert.AreEqual(first[10].position, second[10].position);
    }
}
