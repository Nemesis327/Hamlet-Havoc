using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flow field : UN calcul (Dijkstra multi-sources) donne, pour chaque case de la carte,
/// la distance jusqu'au bâtiment cible le plus proche ET la direction à suivre.
/// Toutes les unités qui visent "le bâtiment le plus proche" partagent ce même calcul.
///
/// Les coordonnées utilisées ici sont des INDICES (0..width-1, 0..height-1).
/// La conversion case Unity -> indice (case - GridManager.Origin) est faite par HybridPathfinder.
///
/// Une case bloquée peut recevoir un coût de traversée (penaltyAt) : elle devient franchissable,
/// mais chaque passage coûte ce supplément. Sert aux remparts, que l'unité doit détruire pour passer.
/// Un passage en diagonale n'est jamais permis entre deux cases bloquées, même franchissables.
/// </summary>
public class FlowField
{
    public const int UNREACHABLE = int.MaxValue;
    public const int NO_ORIGIN = -1;
    public const int STRAIGHT_COST = 10;
    public const int DIAGONAL_COST = 14;

    private static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] DY = { 0, 0, 1, -1, 1, -1, 1, -1 };

    private readonly int width;
    private readonly int height;
    private readonly int[] distance;
    private readonly int[] origin;
    private readonly bool[] walkable;
    private readonly int[] penalty;
    private readonly bool[] isSource;
    private readonly MinHeap heap = new MinHeap();

    public int Width => width;
    public int Height => height;

    public FlowField(int width, int height)
    {
        this.width = Mathf.Max(1, width);
        this.height = Mathf.Max(1, height);
        int count = this.width * this.height;
        distance = new int[count];
        origin = new int[count];
        walkable = new bool[count];
        penalty = new int[count];
        isSource = new bool[count];
        Reset();
    }

    public bool IsInside(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;

    private int Index(int x, int y) => y * width + x;

    private void Reset()
    {
        for (int i = 0; i < distance.Length; i++)
        {
            distance[i] = UNREACHABLE;
            origin[i] = NO_ORIGIN;
            walkable[i] = false;
            penalty[i] = 0;
            isSource[i] = false;
        }
    }

    /// <summary>
    /// Calcule le champ.
    /// isWalkable : vrai si une unité peut marcher sur la case (indices).
    /// sources : cases des cibles (l'emprise des bâtiments, même si elle n'est pas marchable).
    /// sourceIds : pour chaque source, un numéro (ex. index du bâtiment dans une liste).
    /// </summary>
    public void Compute(Func<int, int, bool> isWalkable, IList<Vector2Int> sources, IList<int> sourceIds)
    {
        Compute(isWalkable, sources, sourceIds, null);
    }

    /// <summary>
    /// Comme Compute, avec un coût de traversée : penaltyAt(x, y) &gt; 0 rend franchissable une case bloquée
    /// (ce coût s'ajoute à chaque passage). La distance d'une case compte le coût de la case elle-même.
    /// </summary>
    public void Compute(Func<int, int, bool> isWalkable, IList<Vector2Int> sources, IList<int> sourceIds,
                        Func<int, int, int> penaltyAt)
    {
        Reset();
        heap.Clear();

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = Index(x, y);
            walkable[i] = isWalkable(x, y);
            if (!walkable[i] && penaltyAt != null) penalty[i] = Mathf.Max(0, penaltyAt(x, y));
        }

        for (int s = 0; s < sources.Count; s++)
        {
            Vector2Int c = sources[s];
            if (!IsInside(c.x, c.y)) continue;
            int i = Index(c.x, c.y);
            if (isSource[i]) continue;
            isSource[i] = true;
            distance[i] = 0;
            origin[i] = sourceIds[s];
            heap.Push(i, 0);
        }

        while (heap.Count > 0)
        {
            int current = heap.Pop(out int currentDistance);
            if (currentDistance > distance[current]) continue;
            int cx = current % width;
            int cy = current / width;

            for (int d = 0; d < 8; d++)
            {
                int nx = cx + DX[d];
                int ny = cy + DY[d];
                if (!IsInside(nx, ny)) continue;
                int n = Index(nx, ny);
                if (!walkable[n] && penalty[n] <= 0) continue;
                if (!CanMove(cx, cy, d)) continue;

                int newDistance = currentDistance + (d < 4 ? STRAIGHT_COST : DIAGONAL_COST) + penalty[n];
                if (newDistance < distance[n])
                {
                    distance[n] = newDistance;
                    origin[n] = origin[current];
                    heap.Push(n, newDistance);
                }
            }
        }
    }

    /// <summary>Une case est "passable" si on peut y marcher ou si c'est une cible.</summary>
    private bool IsPassable(int x, int y)
    {
        if (!IsInside(x, y)) return false;
        int i = Index(x, y);
        return walkable[i] || isSource[i];
    }

    /// <summary>Case où l'on peut entrer : passable, ou bloquée mais franchissable (avec son coût).</summary>
    private bool CanEnter(int x, int y)
    {
        return IsPassable(x, y) || penalty[Index(x, y)] > 0;
    }

    /// <summary>Règle des coins : pas de diagonale si une des deux cases voisines est bloquée.</summary>
    private bool CanMove(int x, int y, int direction)
    {
        if (direction < 4) return true;
        return IsPassable(x + DX[direction], y) && IsPassable(x, y + DY[direction]);
    }

    /// <summary>Coût de traversée de la case (0 si elle est libre).</summary>
    public int GetPenalty(int x, int y) => IsInside(x, y) ? penalty[Index(x, y)] : 0;

    public int GetDistance(int x, int y) => IsInside(x, y) ? distance[Index(x, y)] : UNREACHABLE;

    /// <summary>Numéro (sourceId) de la cible la plus proche depuis cette case, ou NO_ORIGIN.</summary>
    public int GetOrigin(int x, int y) => IsInside(x, y) ? origin[Index(x, y)] : NO_ORIGIN;

    public bool IsSource(int x, int y) => IsInside(x, y) && isSource[Index(x, y)];

    /// <summary>
    /// Case suivante depuis (x, y) : le voisin qui a la plus petite distance.
    /// Renvoie false si la case est inaccessible. Si la case suivante est une cible,
    /// reachedTarget vaut true : l'unité est collée à son bâtiment.
    /// </summary>
    public bool TryGetNextCell(int x, int y, out Vector2Int next, out bool reachedTarget)
    {
        next = new Vector2Int(x, y);
        reachedTarget = false;
        int here = GetDistance(x, y);
        if (here == UNREACHABLE) return false;
        if (here == 0)
        {
            reachedTarget = true;
            return true;
        }

        int best = here;
        for (int d = 0; d < 8; d++)
        {
            int nx = x + DX[d];
            int ny = y + DY[d];
            if (!IsInside(nx, ny) || !CanEnter(nx, ny) || !CanMove(x, y, d)) continue;
            int nd = distance[Index(nx, ny)];
            if (nd < best)
            {
                best = nd;
                next = new Vector2Int(nx, ny);
            }
        }

        if (best == here) return false;
        reachedTarget = isSource[Index(next.x, next.y)];
        return true;
    }
}
