using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Disposition de la forêt autour de la carte : deux chemins d'entrée du village (gauche et droite),
/// des mares, des zones de sapins ou de feuillus, des arbres d'autant plus rares qu'ils sont grands,
/// et des petits décors. Rien ne déborde sur la carte. Calcul pur et déterministe (même graine, même forêt).
/// </summary>
public static class ForestLayout
{
    public enum Category { Tree, Bush, Standing, Ground, Pond, Sign, Lantern }

    public struct Placement
    {
        public Category category;
        /// <summary>Indice de la sorte dans sa liste (arbres, buissons, décors...).</summary>
        public int index;
        /// <summary>Pied de l'élément (centre pour une mare), en coordonnées du monde.</summary>
        public Vector2 position;
        /// <summary>Distance au bord de la carte, en cases.</summary>
        public float distance;
    }

    /// <summary>Formes des sprites, chacune par rapport à son pivot, en unités du monde.</summary>
    public class Input
    {
        public Rect playable;
        public Rect outer;
        public IList<Rect> treeShapes = new Rect[0];
        public IList<float> treeWeights;
        public IList<bool> treeConifers;
        public IList<Rect> bushShapes = new Rect[0];
        public IList<Rect> standingShapes = new Rect[0];
        public IList<Rect> groundShapes = new Rect[0];
        public IList<Rect> pondShapes = new Rect[0];
        public Rect signShape;
        public Rect lanternShape;
        public float spacing = DefaultSpacing;
        public int pondCount = 6;
    }

    public class Result
    {
        public readonly List<Placement> placements = new List<Placement>();
        public readonly List<ForestPath> paths = new List<ForestPath>();
    }

    /// <summary>Écart entre deux arbres voisins, en cases.</summary>
    public const float DefaultSpacing = 2.9f;
    /// <summary>Marge laissée entre la carte et le décor, en cases.</summary>
    public const float Margin = 0.1f;
    /// <summary>Demi-largeur des chemins, en cases.</summary>
    public const float PathHalfWidth = 1.2f;

    public static Result Generate(Input input, int seed)
    {
        var result = new Result();
        var random = new System.Random(seed);
        Rect playable = input.playable;
        Rect outer = input.outer;
        Rect forbidden = Inflate(playable, Margin);
        var reserved = new List<Rect>();       // mares et entrées : rien d'autre dessus
        float spacing = Mathf.Max(0.5f, input.spacing);

        AddPaths(result, playable, outer, random);
        AddEntrances(result, input, reserved, forbidden);
        AddPonds(result, input, reserved, random);

        // Arbres sur une grille irrégulière ; buisson ou décor là où un arbre ne tient pas.
        float zoneX = (float)random.NextDouble() * 100f;
        float zoneY = (float)random.NextDouble() * 100f;
        for (float y = outer.yMin - 1f; y < outer.yMax + 1f; y += spacing * 0.8f)
        for (float x = outer.xMin - 1f; x < outer.xMax + 1f; x += spacing)
        {
            Vector2 position = new Vector2(x + Jitter(random, spacing), y + Jitter(random, spacing * 0.8f));
            float distance = DistanceToRect(position, playable);
            if (distance < 0.25f) continue;
            if (random.NextDouble() < (distance < 6f ? 0.25 : 0.12)) continue;   // clairières

            // Zones de sapins et zones de feuillus, qui se mélangent sur les bords.
            float zone = Mathf.PerlinNoise(zoneX + position.x * 0.06f, zoneY + position.y * 0.06f);
            if (input.treeShapes.Count > 0)
            {
                int tree = PickTree(random, input, zone);
                // Le feuillage peut déborder un peu sur le chemin, pas le tronc.
                if (IsFree(input.treeShapes[tree], position, forbidden, reserved, result.paths, -0.35f))
                {
                    Add(result, Category.Tree, tree, position, distance);
                    continue;
                }
            }
            if (input.bushShapes.Count > 0)
            {
                int bush = random.Next(input.bushShapes.Count);
                if (IsFree(input.bushShapes[bush], position, forbidden, reserved, result.paths, 0.1f))
                {
                    Add(result, Category.Bush, bush, position, distance);
                    continue;
                }
            }
            if (input.standingShapes.Count > 0 && random.NextDouble() < 0.5)
            {
                int standing = random.Next(input.standingShapes.Count);
                if (IsFree(input.standingShapes[standing], position, forbidden, reserved, result.paths, 0.1f))
                    Add(result, Category.Standing, standing, position, distance);
            }
        }

        // Petits décors semés partout, plus nombreux près de la carte.
        float area = outer.width * outer.height - playable.width * playable.height;
        Scatter(result, random, Category.Ground, input.groundShapes, Mathf.RoundToInt(area * 0.05f), playable, outer, forbidden, reserved);
        Scatter(result, random, Category.Standing, input.standingShapes, Mathf.RoundToInt(area * 0.025f), playable, outer, forbidden, reserved);
        return result;
    }

    /// <summary>Un chemin de chaque côté du village, au milieu de la hauteur de la carte.</summary>
    private static void AddPaths(Result result, Rect playable, Rect outer, System.Random random)
    {
        float y = playable.center.y;
        result.paths.Add(new ForestPath(playable.xMin, outer.xMin - 2f, y, PathHalfWidth, 2.2f,
                                        (float)random.NextDouble() * 6f, (float)random.NextDouble() * 6f));
        result.paths.Add(new ForestPath(playable.xMax, outer.xMax + 2f, y, PathHalfWidth, 2.2f,
                                        (float)random.NextDouble() * 6f, (float)random.NextDouble() * 6f));
    }

    /// <summary>Entrée du village : un panneau et deux lanternes au bord de chaque chemin.</summary>
    private static void AddEntrances(Result result, Input input, List<Rect> reserved, Rect forbidden)
    {
        foreach (ForestPath path in result.paths)
        {
            float outward = Mathf.Sign(path.toX - path.fromX);
            float top = path.baseY + path.halfWidth + 0.3f;
            float bottom = path.baseY - path.halfWidth - 0.15f;
            Reserve(result, reserved, forbidden, Category.Sign, input.signShape, new Vector2(path.fromX + outward * 2.6f, top));
            Reserve(result, reserved, forbidden, Category.Lantern, input.lanternShape, new Vector2(path.fromX + outward * 1.1f, top));
            Reserve(result, reserved, forbidden, Category.Lantern, input.lanternShape, new Vector2(path.fromX + outward * 1.1f, bottom));
        }
    }

    private static void Reserve(Result result, List<Rect> reserved, Rect forbidden, Category category, Rect shape, Vector2 position)
    {
        if (shape.width <= 0f || !Fits(shape, position, forbidden)) return;
        Add(result, category, 0, position, DistanceToRect(position, forbidden));
        reserved.Add(Inflate(Place(shape, position), 0.4f));
    }

    private static void AddPonds(Result result, Input input, List<Rect> reserved, System.Random random)
    {
        if (input.pondShapes.Count == 0) return;
        Rect nearMap = Inflate(input.playable, 3f);
        var ponds = new List<Rect>();
        for (int attempt = 0; attempt < 300 && ponds.Count < input.pondCount; attempt++)
        {
            Vector2 position = new Vector2(
                Mathf.Lerp(input.outer.xMin, input.outer.xMax, (float)random.NextDouble()),
                Mathf.Lerp(input.outer.yMin, input.outer.yMax, (float)random.NextDouble()));
            float distance = DistanceToRect(position, input.playable);
            if (distance < 4f || distance > 18f) continue;

            int index = random.Next(input.pondShapes.Count);
            Rect rect = Place(input.pondShapes[index], position);
            if (rect.Overlaps(nearMap) || OverlapsAny(Inflate(rect, 1f), result.paths, 0.5f)) continue;
            bool tooClose = false;
            foreach (Rect other in ponds) tooClose |= Inflate(rect, 5f).Overlaps(other);
            foreach (Rect other in reserved) tooClose |= rect.Overlaps(other);
            if (tooClose) continue;

            ponds.Add(rect);
            reserved.Add(Inflate(rect, 0.2f));
            Add(result, Category.Pond, index, position, distance);
        }
    }

    private static void Scatter(Result result, System.Random random, Category category, IList<Rect> shapes, int count,
                                Rect playable, Rect outer, Rect forbidden, List<Rect> reserved)
    {
        if (shapes.Count == 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector2 position = new Vector2(
                Mathf.Lerp(outer.xMin, outer.xMax, (float)random.NextDouble()),
                Mathf.Lerp(outer.yMin, outer.yMax, (float)random.NextDouble()));
            float distance = DistanceToRect(position, playable);
            if (distance < 0.3f) continue;
            if (distance > 12f && random.NextDouble() < 0.5) continue;
            int index = random.Next(shapes.Count);
            if (!IsFree(shapes[index], position, forbidden, reserved, result.paths, 0.1f)) continue;
            Add(result, category, index, position, distance);
        }
    }

    private static int PickTree(System.Random random, Input input, float zone)
    {
        int count = input.treeShapes.Count;
        float total = 0f;
        var weights = new float[count];
        for (int i = 0; i < count; i++)
        {
            float weight = input.treeWeights != null && i < input.treeWeights.Count ? Mathf.Max(0f, input.treeWeights[i]) : 1f;
            bool conifer = input.treeConifers != null && i < input.treeConifers.Count && input.treeConifers[i];
            weights[i] = weight * (conifer ? 0.3f + 1.4f * zone : 1.7f - 1.4f * zone);
            total += weights[i];
        }
        if (total <= 0f) return random.Next(count);

        float pick = (float)random.NextDouble() * total;
        for (int i = 0; i < count; i++)
        {
            pick -= weights[i];
            if (pick <= 0f) return i;
        }
        return count - 1;
    }

    /// <summary>Vrai si l'élément ne touche ni la carte, ni une mare ou une entrée, ni un chemin.</summary>
    public static bool IsFree(Rect shape, Vector2 position, Rect forbidden, IList<Rect> reserved, IList<ForestPath> paths, float pathMargin)
    {
        if (!Fits(shape, position, forbidden)) return false;
        Rect placed = Place(shape, position);
        foreach (Rect rect in reserved)
            if (placed.Overlaps(rect)) return false;
        return !OverlapsAny(placed, paths, pathMargin);
    }

    private static bool OverlapsAny(Rect rect, IList<ForestPath> paths, float margin)
    {
        foreach (ForestPath path in paths)
            if (path.Overlaps(rect, margin)) return true;
        return false;
    }

    private static void Add(Result result, Category category, int index, Vector2 position, float distance)
    {
        result.placements.Add(new Placement { category = category, index = index, position = position, distance = distance });
    }

    /// <summary>Distance d'un point au rectangle (0 à l'intérieur).</summary>
    public static float DistanceToRect(Vector2 point, Rect rect)
    {
        float dx = Mathf.Max(rect.xMin - point.x, 0f, point.x - rect.xMax);
        float dy = Mathf.Max(rect.yMin - point.y, 0f, point.y - rect.yMax);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Vrai si la forme posée à <paramref name="position"/> ne touche pas la zone interdite.</summary>
    public static bool Fits(Rect shape, Vector2 position, Rect forbidden)
    {
        return !Place(shape, position).Overlaps(forbidden);
    }

    public static Rect Place(Rect shape, Vector2 position) => new Rect(shape.position + position, shape.size);

    private static Rect Inflate(Rect rect, float amount)
    {
        return Rect.MinMaxRect(rect.xMin - amount, rect.yMin - amount, rect.xMax + amount, rect.yMax + amount);
    }

    private static float Jitter(System.Random random, float range)
    {
        // Écart limité : deux voisins ne tombent jamais l'un sur l'autre.
        return ((float)random.NextDouble() - 0.5f) * range * 0.55f;
    }
}
