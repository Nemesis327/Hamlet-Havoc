using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Tests du flow field et de l'A* sur de petites cartes, sans scène Unity.</summary>
public class PathfindingTest
{
    // Carte 10x10 avec un mur vertical en x = 5, de y = 0 à y = 8 (passage en haut, y = 9).
    private static readonly Func<int, int, bool> WallWithGap = (x, y) => !(x == 5 && y <= 8);
    // Carte coupée en deux par un mur complet en x = 5.
    private static readonly Func<int, int, bool> FullWall = (x, y) => x != 5;

    private static FlowField FieldTo(Func<int, int, bool> walkable, params Vector2Int[] targets)
    {
        var ids = new List<int>();
        for (int i = 0; i < targets.Length; i++) ids.Add(i);
        var field = new FlowField(10, 10);
        field.Compute(walkable, targets, ids);
        return field;
    }

    [Test]
    public void FlowField_ContourneLeMur()
    {
        FlowField field = FieldTo(WallWithGap, new Vector2Int(8, 0));
        Assert.AreNotEqual(FlowField.UNREACHABLE, field.GetDistance(4, 0));
        Assert.Greater(field.GetDistance(4, 0), 4 * FlowField.STRAIGHT_COST);
    }

    [Test]
    public void FlowField_SuivreLesFlechesMeneALaCible()
    {
        FlowField field = FieldTo(WallWithGap, new Vector2Int(8, 0));
        Vector2Int cell = new Vector2Int(0, 0);
        bool reached = false;
        for (int step = 0; step < 100 && !reached; step++)
        {
            Assert.IsTrue(field.TryGetNextCell(cell.x, cell.y, out Vector2Int next, out reached));
            if (reached) break;
            Assert.IsTrue(WallWithGap(next.x, next.y), "Case bloquée sur le chemin : " + next);
            cell = next;
        }
        Assert.IsTrue(reached);
    }

    [Test]
    public void FlowField_ChoisitLePlusProcheEnMarche()
    {
        // (6,0) est plus proche à vol d'oiseau depuis (4,0), mais il faut faire le tour du mur.
        FlowField field = FieldTo(WallWithGap, new Vector2Int(6, 0), new Vector2Int(0, 9));
        Assert.AreEqual(1, field.GetOrigin(4, 0));
    }

    [Test]
    public void FlowField_CibleInaccessible()
    {
        FlowField field = FieldTo(FullWall, new Vector2Int(8, 0));
        Assert.AreEqual(FlowField.UNREACHABLE, field.GetDistance(0, 0));
        Assert.IsFalse(field.TryGetNextCell(0, 0, out _, out _));
    }

    [Test]
    public void FlowField_PasDeDiagonaleAuRasDUnCoin()
    {
        var field = new FlowField(3, 3);
        field.Compute((x, y) => !(x == 1 && y == 0), new[] { new Vector2Int(2, 1) }, new[] { 0 });
        field.TryGetNextCell(0, 0, out Vector2Int next, out _);
        Assert.AreEqual(new Vector2Int(0, 1), next);
    }

    [Test]
    public void AStar_TrouveLeMemeCoutQueLeFlowField()
    {
        var aStar = new AStar(10, 10);
        var path = new List<Vector2Int>();
        Assert.IsTrue(aStar.FindPath(WallWithGap, new Vector2Int(0, 0), new Vector2Int(8, 0), new Vector2Int(8, 0), path));
        Assert.AreEqual(new Vector2Int(8, 0), path[path.Count - 1]);

        int cost = 0;
        Vector2Int previous = new Vector2Int(0, 0);
        foreach (Vector2Int cell in path)
        {
            cost += (cell.x != previous.x && cell.y != previous.y) ? FlowField.DIAGONAL_COST : FlowField.STRAIGHT_COST;
            previous = cell;
        }
        Assert.AreEqual(FieldTo(WallWithGap, new Vector2Int(8, 0)).GetDistance(0, 0), cost);
    }

    [Test]
    public void AStar_ArriveSurLEmpriseDUnBatiment()
    {
        Func<int, int, bool> walkable = (x, y) => !(x >= 6 && x <= 7 && y >= 6 && y <= 7);
        var aStar = new AStar(10, 10);
        var path = new List<Vector2Int>();
        Assert.IsTrue(aStar.FindPath(walkable, new Vector2Int(0, 0), new Vector2Int(6, 6), new Vector2Int(7, 7), path));
        Assert.AreEqual(new Vector2Int(6, 6), path[path.Count - 1]);
    }

    [Test]
    public void FlowField_CoutSupplementaireTraverseLeMur()
    {
        // Le mur complet devient traversable, mais chaque case de mur coûte 100.
        var field = new FlowField(10, 10);
        field.Compute((x, y) => x != 5, new[] { new Vector2Int(8, 0) }, new[] { 0 },
                      (x, y) => x == 5 ? 100 : 0);
        Assert.AreEqual(8 * FlowField.STRAIGHT_COST + 100, field.GetDistance(0, 0));
    }

    [Test]
    public void FlowField_PrefereLeMoinsDeRemparts()
    {
        // Rempart en x = 5 sur toute la hauteur, doublé en x = 6 sous y = 5 :
        // le chemin doit passer par le haut, où il n'y a qu'une épaisseur.
        Func<int, int, bool> isWall = (x, y) => x == 5 || (x == 6 && y < 5);
        var field = new FlowField(10, 10);
        field.Compute((x, y) => !isWall(x, y), new[] { new Vector2Int(9, 2) }, new[] { 0 },
                      (x, y) => isWall(x, y) ? 100 : 0);

        Vector2Int cell = new Vector2Int(0, 2);
        int wallsCrossed = 0;
        bool reached = false;
        for (int step = 0; step < 100 && !reached; step++)
        {
            Assert.IsTrue(field.TryGetNextCell(cell.x, cell.y, out Vector2Int next, out reached));
            if (isWall(next.x, next.y)) wallsCrossed++;
            cell = next;
        }
        Assert.IsTrue(reached);
        Assert.AreEqual(1, wallsCrossed);
    }

    [Test]
    public void AStar_PasDeChemin()
    {
        var aStar = new AStar(10, 10);
        var path = new List<Vector2Int>();
        Assert.IsFalse(aStar.FindPath(FullWall, new Vector2Int(0, 0), new Vector2Int(8, 0), new Vector2Int(8, 0), path));
    }

    // ------------------------------------------------------------------
    // Remparts : cases bloquées mais franchissables avec un coût (HybridPathfinder.WallPenalty)
    // ------------------------------------------------------------------

    private const int Penalty = 100000;

    /// <summary>Suit le champ depuis start et compte les cases à coût traversées.</summary>
    private static int CountPenalizedCells(FlowField field, Vector2Int start)
    {
        int count = 0;
        Vector2Int cell = start;
        for (int step = 0; step < 200; step++)
        {
            Assert.IsTrue(field.TryGetNextCell(cell.x, cell.y, out Vector2Int next, out bool reached));
            if (reached) return count;
            if (field.GetPenalty(next.x, next.y) > 0) count++;
            cell = next;
        }
        Assert.Fail("Le chemin n'arrive pas à la cible.");
        return count;
    }

    [Test]
    public void FlowField_RempartAvecPassage_LeCheminLeContourne()
    {
        var field = new FlowField(10, 10);
        field.Compute(WallWithGap, new[] { new Vector2Int(8, 0) }, new[] { 0 },
                      (x, y) => WallWithGap(x, y) ? 0 : Penalty);
        Assert.Less(field.GetDistance(0, 0), Penalty);
        Assert.AreEqual(0, CountPenalizedCells(field, new Vector2Int(0, 0)));
    }

    [Test]
    public void FlowField_CibleEncerclee_TraverseUnSeulRempart()
    {
        // Cible en (5,5) entourée d'un anneau de remparts de (3,3) à (7,7) : double épaisseur à droite.
        Func<int, int, bool> isWall = (x, y) =>
            (x >= 3 && x <= 7 && y >= 3 && y <= 7 && (x == 3 || x == 7 || y == 3 || y == 7)) || (x == 8 && y >= 3 && y <= 7);
        var field = new FlowField(10, 10);
        field.Compute((x, y) => !isWall(x, y), new[] { new Vector2Int(5, 5) }, new[] { 0 },
                      (x, y) => isWall(x, y) ? Penalty : 0);

        Assert.That(field.GetDistance(0, 5), Is.InRange(Penalty, 2 * Penalty - 1));
        Assert.AreEqual(1, CountPenalizedCells(field, new Vector2Int(0, 5)));
        // Depuis la droite, percer la double épaisseur coûterait deux remparts : un seul suffit en passant ailleurs.
        Assert.AreEqual(1, CountPenalizedCells(field, new Vector2Int(9, 5)));
    }

    [Test]
    public void FlowField_PasDeDiagonaleEntreDeuxRemparts()
    {
        // Remparts en diagonale (1,0) et (0,1) : passer de (0,0) à (1,1) sans en détruire un est interdit.
        Func<int, int, bool> isWall = (x, y) => (x == 1 && y == 0) || (x == 0 && y == 1);
        var field = new FlowField(3, 3);
        field.Compute((x, y) => !isWall(x, y), new[] { new Vector2Int(2, 2) }, new[] { 0 },
                      (x, y) => isWall(x, y) ? Penalty : 0);
        Assert.GreaterOrEqual(field.GetDistance(0, 0), Penalty);
    }

    [Test]
    public void FlowField_SansCoutLeComportementNeChangePas()
    {
        var field = new FlowField(10, 10);
        field.Compute(FullWall, new[] { new Vector2Int(8, 0) }, new[] { 0 }, (x, y) => 0);
        Assert.AreEqual(FlowField.UNREACHABLE, field.GetDistance(0, 0));
    }

    [Test]
    public void DistanceToRect_MesureDepuisLeCentreDeLaCase()
    {
        Vector2Int min = new Vector2Int(10, 10), max = new Vector2Int(10, 10);
        Assert.AreEqual(0.5f, HybridPathfinder.DistanceToRect(9, 10, min, max), 0.001f);
        Assert.AreEqual(2.5f, HybridPathfinder.DistanceToRect(7, 10, min, max), 0.001f);
        Assert.AreEqual(0, HybridPathfinder.RangeKey(1f));
        Assert.AreEqual(10, HybridPathfinder.RangeKey(5f));
    }
}
