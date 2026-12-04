using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A* : calcule UN chemin, d'une case de départ vers une zone d'arrivée (rectangle de cases).
/// Utilisé quand la cible est propre à une unité (une autre unité qui bouge, un bâtiment précis).
/// Coordonnées en INDICES (0..width-1, 0..height-1), comme FlowField.
/// </summary>
public class AStar
{
    private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };

    private readonly int width;
    private readonly int height;
    private readonly int[] gCost;
    private readonly int[] parent;
    private readonly int[] visitStamp;
    private readonly bool[] closed;
    private readonly MinHeap open = new MinHeap();
    private int stamp;

    /// <summary>Nombre maximum de cases explorées avant d'abandonner (protection anti-lag).</summary>
    public int MaxExploredCells { get; set; } = 5000;

    public AStar(int width, int height)
    {
        this.width = Mathf.Max(1, width);
        this.height = Mathf.Max(1, height);
        int count = this.width * this.height;
        gCost = new int[count];
        parent = new int[count];
        visitStamp = new int[count];
        closed = new bool[count];
    }

    public int Width => width;
    public int Height => height;

    private bool IsInside(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;

    private static bool InGoal(int x, int y, Vector2Int goalMin, Vector2Int goalMax)
    {
        return x >= goalMin.x && x <= goalMax.x && y >= goalMin.y && y <= goalMax.y;
    }

    /// <summary>Distance "octile" jusqu'au rectangle d'arrivée (ne surestime jamais).</summary>
    private static int Heuristic(int x, int y, Vector2Int goalMin, Vector2Int goalMax)
    {
        int dx = x < goalMin.x ? goalMin.x - x : (x > goalMax.x ? x - goalMax.x : 0);
        int dy = y < goalMin.y ? goalMin.y - y : (y > goalMax.y ? y - goalMax.y : 0);
        int diag = Math.Min(dx, dy);
        int straight = Math.Max(dx, dy) - diag;
        return diag * FlowField.DIAGONAL_COST + straight * FlowField.STRAIGHT_COST;
    }

    /// <summary>
    /// Cherche un chemin de start vers le rectangle [goalMin, goalMax] (bornes incluses).
    /// Les cases du rectangle sont toujours acceptées comme arrivée, même si elles sont bloquées
    /// (c'est le cas d'un bâtiment). Le chemin rendu ne contient pas la case de départ
    /// et se termine par une case du rectangle. Renvoie false s'il n'existe pas de chemin.
    /// </summary>
    public bool FindPath(Func<int, int, bool> isWalkable, Vector2Int start,
                         Vector2Int goalMin, Vector2Int goalMax, List<Vector2Int> path)
    {
        path.Clear();
        if (!IsInside(start.x, start.y)) return false;
        if (InGoal(start.x, start.y, goalMin, goalMax)) return true;

        stamp++;
        if (stamp == int.MaxValue)
        {
            Array.Clear(visitStamp, 0, visitStamp.Length);
            stamp = 1;
        }
        open.Clear();

        int startIndex = start.y * width + start.x;
        Visit(startIndex, 0, -1);
        open.Push(startIndex, Heuristic(start.x, start.y, goalMin, goalMax));

        int explored = 0;
        while (open.Count > 0)
        {
            int current = open.Pop(out _);
            if (closed[current]) continue;
            closed[current] = true;

            int cx = current % width;
            int cy = current / width;
            if (InGoal(cx, cy, goalMin, goalMax))
            {
                BuildPath(current, startIndex, path);
                return true;
            }

            if (++explored > MaxExploredCells) return false;

            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DX[d];
                int ny = cy + DY[d];
                if (!IsInside(nx, ny)) continue;
                bool goal = InGoal(nx, ny, goalMin, goalMax);
                if (!goal && !isWalkable(nx, ny)) continue;
                if (d >= 4 && !CornerFree(isWalkable, cx, cy, d, goalMin, goalMax)) continue;

                int n = ny * width + nx;
                int g = gCost[current] + (d < 4 ? FlowField.STRAIGHT_COST : FlowField.DIAGONAL_COST);
                if (visitStamp[n] == stamp && (closed[n] || g >= gCost[n])) continue;

                Visit(n, g, current);
                open.Push(n, g + Heuristic(nx, ny, goalMin, goalMax));
            }
        }

        return false;
    }

    private void Visit(int index, int g, int from)
    {
        if (visitStamp[index] != stamp)
        {
            visitStamp[index] = stamp;
            closed[index] = false;
        }
        gCost[index] = g;
        parent[index] = from;
    }

    private bool CornerFree(Func<int, int, bool> isWalkable, int x, int y, int d, Vector2Int goalMin, Vector2Int goalMax)
    {
        int ax = x + DX[d], ay = y;
        int bx = x, by = y + DY[d];
        bool a = IsInside(ax, ay) && (isWalkable(ax, ay) || InGoal(ax, ay, goalMin, goalMax));
        bool b = IsInside(bx, by) && (isWalkable(bx, by) || InGoal(bx, by, goalMin, goalMax));
        return a && b;
    }

    private void BuildPath(int end, int startIndex, List<Vector2Int> path)
    {
        int current = end;
        while (current != startIndex && current >= 0)
        {
            path.Add(new Vector2Int(current % width, current / width));
            current = parent[current];
        }
        path.Reverse();
    }
}
