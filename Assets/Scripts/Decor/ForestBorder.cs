using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Forêt animée autour de la carte, purement décorative : aucune collision, aucune case de la grille
/// (on ne peut rien y poser). Arbres qui se balancent par vagues de vent, mares aux reflets mouvants,
/// chemins d'entrée du village avec panneau et lanternes, papillons près de la lisière, lucioles au loin.
/// Plus on s'éloigne de la carte, plus elle s'assombrit. Créée au lancement, d'après <see cref="ForestLayout"/>.
/// </summary>
public class ForestBorder : MonoBehaviour
{
    // Ordres d'affichage (calque Default), tous sous le terrain (0) : la forêt ne touche jamais la carte.
    // Chaque élément debout a son propre ordre (du fond vers l'avant) : deux arbres n'ont jamais le même,
    // sinon Unity les départage différemment d'une image à l'autre et ils clignotent.
    // La lisière de la carte (MapEdge.SortingOrder = -31999) passe entre les chemins et les mares.
    private const int FloorOrder = -32002;
    private const int PathEdgeOrder = -32001;
    private const int PathOrder = -32000;
    private const int PondOrder = -31997;
    private const int GroundOrder = -31996;
    private const int ShadowOrder = -31995;
    private const int FirstStandingOrder = -31000;
    private const int DarknessOrder = -700;
    private const int GlowOrder = -650;
    private const int CreatureOrder = -500;

    private static readonly int[] SwayCycle = { 0, 1, 2, 3, 2, 1 };
    private static readonly int[] WaterCycle = { 0, 1, 2, 1 };

    [SerializeField] private ForestSprites sprites = new ForestSprites();

    [Header("Disposition")]
    [SerializeField] private int seed = 1234;
    [SerializeField, Min(0.5f)] private float spacing = ForestLayout.DefaultSpacing;
    [SerializeField, Min(0)] private int pondCount = 6;
    [Tooltip("Teinte des éléments les plus éloignés de la carte (la forêt s'assombrit vers l'extérieur).")]
    [SerializeField] private Color farTint = new Color(0.45f, 0.5f, 0.6f, 1f);
    [Tooltip("Distance à la carte où l'assombrissement commence, en cases.")]
    [SerializeField, Min(0f)] private float darkenFrom = 6f;
    [Tooltip("Largeur de la bande sombre au bord extérieur, en cases.")]
    [SerializeField, Min(0f)] private float darknessWidth = 10f;

    [Header("Animation")]
    [SerializeField, Min(0.1f)] private float swayFps = 4f;
    [SerializeField, Min(0.1f)] private float waterFps = 2.5f;
    [SerializeField, Min(0)] private int butterflyCount = 16;
    [SerializeField, Min(0)] private int fireflyCount = 35;

    /// <summary>Élément dont l'image change en boucle (balancement, reflets).</summary>
    private struct Animated
    {
        public SpriteRenderer renderer;
        public Sprite[] frames;
        public int[] cycle;
        public float fps;
        public float phase;
        public int shown;
    }

    /// <summary>Petite bête qui erre autour de son point de départ, sans jamais entrer sur la carte.</summary>
    private struct Creature
    {
        public Transform transform;
        public SpriteRenderer renderer;
        public Sprite[] frames;
        public Vector2 home;
        public float seed;
        public float range;
        public bool butterfly;
    }

    private struct Lantern
    {
        public SpriteRenderer renderer;
        public SpriteRenderer glow;
        public float seed;
    }

    private readonly List<Animated> animated = new List<Animated>();
    private readonly List<Creature> creatures = new List<Creature>();
    private readonly List<Lantern> lanterns = new List<Lantern>();
    private Rect playable;
    private Transform root;
    private int nextStandingOrder;

    /// <summary>Nombre d'arbres et de buissons posés (pour les vérifications).</summary>
    public int PlantCount { get; private set; }

    /// <summary>Câblage par l'outil éditeur.</summary>
    public void Configure(ForestSprites forestSprites) => sprites = forestSprites;

    private void Start()
    {
        // Le simulateur en ligne (sans écran) n'a pas besoin du décor.
        if (Application.isBatchMode) return;
        Build();
    }

    /// <summary>(Re)crée toute la forêt.</summary>
    public void Build()
    {
        if (root != null) Destroy(root.gameObject);
        animated.Clear();
        creatures.Clear();
        lanterns.Clear();
        PlantCount = 0;
        nextStandingOrder = FirstStandingOrder;
        root = new GameObject("Forest (généré)").transform;
        root.SetParent(transform, false);

        playable = CameraBounds.PlayableRect();
        Rect outer = CameraBounds.OuterRect(playable);
        ForestLayout.Result layout = ForestLayout.Generate(BuildInput(outer), seed);

        BuildFloor(outer);
        foreach (ForestPath path in layout.paths) BuildPath(path);
        BuildPlacements(layout.placements);
        BuildDarkness(outer);
        BuildCreatures(sprites.butterflies, butterflyCount, 0.8f, 9f, true);
        if (sprites.firefly.Length > 0)
            BuildCreatures(new[] { new ForestPlant { frames = sprites.firefly } }, fireflyCount, 6f, 22f, false);
    }

    private ForestLayout.Input BuildInput(Rect outer)
    {
        var input = new ForestLayout.Input
        {
            playable = playable,
            outer = outer,
            treeShapes = Shapes(sprites.trees),
            treeWeights = new List<float>(),
            treeConifers = new List<bool>(),
            bushShapes = Shapes(sprites.bushes),
            standingShapes = Shapes(sprites.standing),
            groundShapes = Shapes(sprites.ground),
            pondShapes = Shapes(sprites.ponds),
            signShape = Shape(sprites.signpost),
            lanternShape = sprites.lantern.Length > 0 ? Shape(sprites.lantern[0]) : new Rect(),
            spacing = spacing,
            pondCount = pondCount,
        };
        foreach (ForestPlant tree in sprites.trees)
        {
            input.treeWeights.Add(tree.weight);
            input.treeConifers.Add(tree.conifer);
        }
        return input;
    }

    private void BuildFloor(Rect outer)
    {
        if (sprites.floor == null) return;
        // Un peu plus grand que la zone visible, pour les écrans très larges.
        Rect area = Rect.MinMaxRect(outer.xMin - 8f, outer.yMin - 8f, outer.xMax + 8f, outer.yMax + 8f);
        SpriteRenderer renderer = CreateRenderer("Sol", sprites.floor, area.center, FloorOrder);
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.tileMode = SpriteTileMode.Continuous;
        renderer.size = area.size;
    }

    /// <summary>Chemin de terre fait de morceaux qui se chevauchent, avec un liseré plus sombre dessous.</summary>
    private void BuildPath(ForestPath path)
    {
        if (sprites.path.Length == 0) return;
        var random = new System.Random(seed + Mathf.RoundToInt(path.toX));
        float step = 0.4f * Mathf.Sign(path.toX - path.fromX);
        int count = Mathf.CeilToInt(Mathf.Abs(path.toX - path.fromX) / Mathf.Abs(step));
        for (int i = 0; i <= count; i++)
        {
            float x = path.fromX + step * i;
            float y = path.YAt(x);
            Color tint = Tint(Mathf.Abs(x - path.fromX), 1f);
            foreach (float row in new[] { -0.42f, 0.42f })
            {
                Vector2 position = new Vector2(x + (float)(random.NextDouble() - 0.5) * 0.2f, y + row);
                int variant = random.Next(sprites.path.Length);
                bool flip = random.NextDouble() < 0.5;
                if (variant < sprites.pathEdge.Length)
                {
                    SpriteRenderer edge = CreateRenderer("Bord du chemin", sprites.pathEdge[variant], position, PathEdgeOrder);
                    edge.flipX = flip;
                    edge.color = tint;
                }
                SpriteRenderer dirt = CreateRenderer("Chemin", sprites.path[variant], position, PathOrder);
                dirt.flipX = flip;
                dirt.color = tint;
            }
        }
    }

    private void BuildPlacements(List<ForestLayout.Placement> placements)
    {
        // Du fond (haut de l'écran) vers l'avant : l'ordre d'affichage des éléments debout suit cet ordre.
        placements.Sort((a, b) => b.position.y.CompareTo(a.position.y));
        var random = new System.Random(seed + 1);

        foreach (ForestLayout.Placement placement in placements)
        {
            Color tint = Tint(placement.distance, (float)(0.94 + random.NextDouble() * 0.06));
            bool flip = random.NextDouble() < 0.5;
            switch (placement.category)
            {
                case ForestLayout.Category.Tree:
                case ForestLayout.Category.Bush:
                    ForestPlant kind = placement.category == ForestLayout.Category.Tree
                        ? sprites.trees[placement.index] : sprites.bushes[placement.index];
                    SpriteRenderer plant = CreateStanding(placement.category == ForestLayout.Category.Tree ? "Arbre" : "Buisson",
                                                          kind.frames[0], placement.position, tint, flip);
                    AddShadow(kind.frames[0], placement);
                    // Vagues de vent qui traversent la forêt en diagonale, plus un peu de hasard.
                    Animate(plant, kind.frames, SwayCycle, swayFps,
                            placement.position.x * 0.35f + placement.position.y * 0.12f + (float)random.NextDouble() * 0.8f);
                    PlantCount++;
                    break;
                case ForestLayout.Category.Standing:
                    CreateStanding("Décor", sprites.standing[placement.index], placement.position, tint, flip);
                    break;
                case ForestLayout.Category.Ground:
                    SpriteRenderer ground = CreateRenderer("Décor au sol", sprites.ground[placement.index], placement.position, GroundOrder);
                    ground.color = tint;
                    ground.flipX = flip;
                    break;
                case ForestLayout.Category.Pond:
                    ForestPlant pond = sprites.ponds[placement.index];
                    SpriteRenderer water = CreateRenderer("Mare", pond.frames[0], placement.position, PondOrder);
                    water.color = tint;
                    water.flipX = flip;
                    Animate(water, pond.frames, WaterCycle, waterFps, (float)random.NextDouble() * 4f);
                    break;
                case ForestLayout.Category.Sign:
                    CreateStanding("Panneau", sprites.signpost, placement.position, tint, false);
                    break;
                case ForestLayout.Category.Lantern:
                    SpriteRenderer lantern = CreateStanding("Lanterne", sprites.lantern[0], placement.position, tint, false);
                    SpriteRenderer halo = null;
                    if (sprites.glow != null)
                    {
                        // Halo centré sur la flamme (en haut du poteau).
                        Vector2 flame = placement.position + new Vector2(0f, sprites.lantern[0].bounds.max.y - 0.5f);
                        halo = CreateRenderer("Halo", sprites.glow, flame, GlowOrder);
                        halo.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
                    }
                    lanterns.Add(new Lantern { renderer = lantern, glow = halo, seed = (float)random.NextDouble() * 50f });
                    break;
            }
        }
    }

    private SpriteRenderer CreateStanding(string objectName, Sprite sprite, Vector2 position, Color tint, bool flip)
    {
        SpriteRenderer renderer = CreateRenderer(objectName, sprite, position, nextStandingOrder++);
        renderer.color = tint;
        renderer.flipX = flip;
        return renderer;
    }

    private void AddShadow(Sprite plant, ForestLayout.Placement placement)
    {
        if (sprites.shadow == null || placement.distance > 12f) return;
        SpriteRenderer shadow = CreateRenderer("Ombre", sprites.shadow, placement.position, ShadowOrder);
        float width = plant.bounds.size.x / Mathf.Max(0.01f, sprites.shadow.bounds.size.x);
        shadow.transform.localScale = new Vector3(width, width, 1f);
    }

    private void Animate(SpriteRenderer renderer, Sprite[] frames, int[] cycle, float fps, float phase)
    {
        if (frames == null || frames.Length < 2) return;
        animated.Add(new Animated { renderer = renderer, frames = frames, cycle = cycle, fps = fps, phase = phase, shown = 0 });
    }

    /// <summary>Teinte d'après la distance à la carte : clair près du village, sombre au loin.</summary>
    private Color Tint(float distance, float shade)
    {
        float far = Mathf.Clamp01((distance - darkenFrom) / Mathf.Max(0.01f, CameraBounds.ForestBorder - darkenFrom));
        Color tint = Color.Lerp(Color.white, farTint, far) * shade;
        tint.a = 1f;
        return tint;
    }

    /// <summary>Bandes sombres au bord extérieur : la forêt devient plus noire en s'éloignant.</summary>
    private void BuildDarkness(Rect outer)
    {
        if (sprites.edge == null || darknessWidth <= 0f) return;
        Vector2 size = sprites.edge.bounds.size;
        float length = Mathf.Max(outer.width, outer.height) + 2f * darknessWidth;
        // Le sprite est transparent en haut, sombre en bas, pied au milieu du bas.
        AddDarkness(new Vector2(outer.center.x, outer.yMin), 0f, length, size);
        AddDarkness(new Vector2(outer.center.x, outer.yMax), 180f, length, size);
        AddDarkness(new Vector2(outer.xMin, outer.center.y), -90f, length, size);
        AddDarkness(new Vector2(outer.xMax, outer.center.y), 90f, length, size);
    }

    private void AddDarkness(Vector2 position, float angle, float length, Vector2 spriteSize)
    {
        SpriteRenderer renderer = CreateRenderer("Ombre du bord", sprites.edge, position, DarknessOrder);
        renderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        renderer.transform.localScale = new Vector3(length / spriteSize.x, darknessWidth / spriteSize.y, 1f);
    }

    private void BuildCreatures(ForestPlant[] kinds, int count, float minDistance, float maxDistance, bool butterfly)
    {
        if (kinds == null || kinds.Length == 0) return;
        var random = new System.Random(seed + (butterfly ? 2 : 3));
        int made = 0;
        for (int attempt = 0; attempt < count * 30 && made < count; attempt++)
        {
            Vector2 home = new Vector2(
                Mathf.Lerp(playable.xMin - maxDistance, playable.xMax + maxDistance, (float)random.NextDouble()),
                Mathf.Lerp(playable.yMin - maxDistance, playable.yMax + maxDistance, (float)random.NextDouble()));
            float distance = ForestLayout.DistanceToRect(home, playable);
            if (distance < minDistance || distance > maxDistance) continue;

            ForestPlant kind = kinds[random.Next(kinds.Length)];
            if (kind.frames == null || kind.frames.Length == 0) continue;
            SpriteRenderer renderer = CreateRenderer(butterfly ? "Papillon" : "Luciole", kind.frames[0], home, CreatureOrder);
            creatures.Add(new Creature
            {
                transform = renderer.transform,
                renderer = renderer,
                frames = kind.frames,
                home = home,
                seed = (float)random.NextDouble() * 100f,
                range = butterfly ? 5f : 3f,
                butterfly = butterfly,
            });
            made++;
        }
    }

    private void Update()
    {
        float time = Time.time;

        for (int i = 0; i < animated.Count; i++)
        {
            Animated item = animated[i];
            int frame = item.cycle[Mod(Mathf.FloorToInt(time * item.fps + item.phase), item.cycle.Length)];
            frame = Mathf.Min(frame, item.frames.Length - 1);
            if (frame == item.shown) continue;
            item.shown = frame;
            item.renderer.sprite = item.frames[frame];
            animated[i] = item;
        }

        for (int i = 0; i < creatures.Count; i++) UpdateCreature(creatures[i], time);

        for (int i = 0; i < lanterns.Count; i++)
        {
            Lantern lantern = lanterns[i];
            float flicker = Mathf.PerlinNoise(lantern.seed, time * 3f);
            if (sprites.lantern.Length > 1) lantern.renderer.sprite = sprites.lantern[flicker > 0.5f ? 0 : 1];
            if (lantern.glow != null)
            {
                Color color = lantern.glow.color;
                color.a = 0.65f + flicker * 0.35f;
                lantern.glow.color = color;
            }
        }
    }

    private void UpdateCreature(Creature creature, float time)
    {
        float s = creature.seed;
        float speed = creature.butterfly ? 0.25f : 0.15f;
        Vector2 offset = new Vector2(Mathf.PerlinNoise(s, time * speed) - 0.5f,
                                     Mathf.PerlinNoise(time * speed, s) - 0.5f) * (2f * creature.range);
        Vector2 position = creature.home + offset;
        if (ForestLayout.DistanceToRect(position, playable) < 0.6f) position = creature.home;
        float previousX = creature.transform.localPosition.x;
        creature.transform.localPosition = position;

        if (creature.butterfly)
        {
            // Battement d'ailes rapide ; regarde dans le sens où il vole.
            int frame = Mathf.FloorToInt(time * 9f + s) % 2;
            creature.renderer.sprite = creature.frames[Mathf.Min(frame, creature.frames.Length - 1)];
            if (Mathf.Abs(position.x - previousX) > 0.0005f) creature.renderer.flipX = position.x < previousX;
            return;
        }

        float glow = Mathf.PerlinNoise(s * 3f, time * 0.8f);
        creature.renderer.sprite = creature.frames[glow > 0.45f || creature.frames.Length == 1 ? 0 : 1];
        Color color = creature.renderer.color;
        color.a = Mathf.Clamp01((glow - 0.25f) * 2.2f);
        creature.renderer.color = color;
    }

    private SpriteRenderer CreateRenderer(string objectName, Sprite sprite, Vector2 position, int order)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(root, false);
        go.transform.localPosition = position;
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }

    private static List<Rect> Shapes(ForestPlant[] kinds)
    {
        var shapes = new List<Rect>();
        foreach (ForestPlant kind in kinds)
            shapes.Add(kind.frames != null && kind.frames.Length > 0 ? WidestShape(kind.frames) : new Rect());
        return shapes;
    }

    private static List<Rect> Shapes(Sprite[] items)
    {
        var shapes = new List<Rect>();
        foreach (Sprite item in items) shapes.Add(SymmetricShape(Shape(item)));
        return shapes;
    }

    /// <summary>Rectangle couvrant toutes les images, symétrique (l'image peut être retournée).</summary>
    private static Rect WidestShape(Sprite[] frames)
    {
        Rect shape = Shape(frames[0]);
        foreach (Sprite frame in frames)
        {
            Rect other = Shape(frame);
            shape = Rect.MinMaxRect(Mathf.Min(shape.xMin, other.xMin), Mathf.Min(shape.yMin, other.yMin),
                                    Mathf.Max(shape.xMax, other.xMax), Mathf.Max(shape.yMax, other.yMax));
        }
        return SymmetricShape(shape);
    }

    private static Rect SymmetricShape(Rect shape)
    {
        float half = Mathf.Max(-shape.xMin, shape.xMax);
        return Rect.MinMaxRect(-half, shape.yMin, half, shape.yMax);
    }

    private static Rect Shape(Sprite sprite)
    {
        if (sprite == null) return new Rect();
        Bounds bounds = sprite.bounds;
        return Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
    }

    private static int Mod(int value, int length) => ((value % length) + length) % length;
}
