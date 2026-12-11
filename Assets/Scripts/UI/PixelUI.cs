using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Habillage « pixel art » du menu, aux couleurs du logo Hamlet Havoc (bois, pierre, feu) :
/// cadres, boutons, icônes et dégradés générés à l'exécution, sans asset à câbler.
/// </summary>
public static class PixelUI
{
    public static readonly Color Night = new Color32(22, 25, 33, 255);
    public static readonly Color Parchment = new Color32(244, 232, 208, 255);
    public static readonly Color Muted = new Color32(185, 190, 204, 255);
    public static readonly Color Gold = new Color32(246, 190, 74, 255);
    public static readonly Color Fire = new Color32(236, 104, 38, 255);

    public static readonly Color FireFill = new Color32(190, 70, 30, 255);
    public static readonly Color SlateFill = new Color32(62, 72, 98, 255);
    public static readonly Color DangerFill = new Color32(112, 42, 46, 255);
    public static readonly Color PanelFill = new Color32(30, 34, 45, 250);
    public static readonly Color CardFill = new Color32(43, 49, 65, 255);

    public static readonly Color WoodBorder = new Color32(134, 90, 52, 255);
    public static readonly Color GoldBorder = new Color32(222, 160, 62, 255);

    /// <summary>Taille d'un « gros pixel » en unités du Canvas.</summary>
    private const float PixelSize = 4f;

    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static readonly string[] SwordIcon =
    {
        ".........##",
        "........###",
        ".......###.",
        "......###..",
        ".#...###...",
        ".##.###....",
        "..####.....",
        "...##......",
        "..####.....",
        ".##..##....",
        "##.........",
    };

    public static readonly string[] BookIcon =
    {
        "...........",
        ".####.####.",
        "#....#....#",
        "#.##.#.##.#",
        "#....#....#",
        "#.##.#.##.#",
        "#....#....#",
        "#.##.#.##.#",
        "#....#....#",
        ".####.####.",
        ".....#.....",
    };

    public static readonly string[] DoorIcon =
    {
        "..#######..",
        ".##.....##.",
        ".#.......#.",
        ".#.......#.",
        ".#.......#.",
        ".#....##.#.",
        ".#....##.#.",
        ".#.......#.",
        ".#.......#.",
        ".#.......#.",
        "###########",
    };

    public static readonly string[] StarIcon =
    {
        ".....#.....",
        "....###....",
        "....###....",
        "###########",
        ".#########.",
        "..#######..",
        "...#####...",
        "..#######..",
        "..###.###..",
        ".##.....##.",
        ".#.......#.",
    };

    public static readonly string[] CupIcon =
    {
        "###########",
        "#.#######.#",
        "#.#######.#",
        "###########",
        "..#######..",
        "...#####...",
        "....###....",
        ".....#.....",
        "....###....",
        "..#######..",
        "..#######..",
    };

    public static readonly string[] CoinIcon =
    {
        "...#####...",
        ".#########.",
        ".####.####.",
        "####...####",
        "###.#.#####",
        "####...####",
        "#####.#.###",
        "####...####",
        ".####.####.",
        ".#########.",
        "...#####...",
    };

    public static readonly string[] WheatIcon =
    {
        ".....#.....",
        "....###....",
        ".##.###.##.",
        ".###.#.###.",
        "..##.#.##..",
        ".##.###.##.",
        ".###.#.###.",
        "..##.#.##..",
        "....###....",
        ".....#.....",
        "....###....",
    };

    public static readonly string[] FlameIcon =
    {
        ".....#.....",
        "....##.....",
        "....###....",
        "...####.#..",
        "..#####.#..",
        "..########.",
        ".#########.",
        ".####.####.",
        ".###...###.",
        ".###...###.",
        "..##...##..",
    };

    public static readonly string[] ArrowIcon =
    {
        "......#....",
        "......##...",
        "......###..",
        "#########..",
        "##########.",
        "###########",
        "##########.",
        "#########..",
        "......###..",
        "......##...",
        "......#....",
    };

    public static readonly string[] HammerIcon =
    {
        "...........",
        ".#########.",
        "###########",
        "###########",
        ".#########.",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
    };

    public static readonly string[] HelmetIcon =
    {
        "....###....",
        "..#######..",
        ".#########.",
        ".#########.",
        "###########",
        "##.......##",
        "###########",
        "####.#.####",
        "####.#.####",
        ".###...###.",
        "..#.....#..",
    };

    public static readonly string[] PauseIcon =
    {
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
    };

    public static readonly string[] ShieldIcon =
    {
        "###########",
        "###########",
        "##.#####.##",
        "##.......##",
        "##.#####.##",
        "###########",
        ".#########.",
        ".#########.",
        "..#######..",
        "...#####...",
        ".....#.....",
    };

    public static readonly string[] BombIcon =
    {
        "........#.#",
        ".........#.",
        "......###.#",
        ".....##....",
        "...#####...",
        ".#########.",
        ".##.######.",
        "##.########",
        "###########",
        ".#########.",
        "...#####...",
    };

    public static readonly string[] HouseIcon =
    {
        ".....#.....",
        "....###....",
        "...#####...",
        "..#######..",
        ".#########.",
        "###########",
        ".#########.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
        ".###...###.",
    };

    public static readonly string[] LockIcon =
    {
        "...#####...",
        "..##...##..",
        "..#.....#..",
        "..#.....#..",
        ".#########.",
        ".#########.",
        ".####.####.",
        ".###...###.",
        ".####.####.",
        ".####.####.",
        ".#########.",
    };

    public static readonly string[] HeartIcon =
    {
        "...........",
        ".###...###.",
        "#####.#####",
        "###########",
        "###########",
        ".#########.",
        "..#######..",
        "...#####...",
        "....###....",
        ".....#.....",
        "...........",
    };

    public static readonly string[] BootIcon =
    {
        "..#####....",
        "..#####....",
        "...####....",
        "...####....",
        "...####....",
        "...####....",
        "...#####...",
        "..########.",
        ".##########",
        "###########",
        "###########",
    };

    public static readonly string[] RangeIcon =
    {
        "...#####...",
        ".##.....##.",
        ".#..###..#.",
        "#..#...#..#",
        "#.#..#..#.#",
        "#.#.###.#.#",
        "#.#..#..#.#",
        "#..#...#..#",
        ".#..###..#.",
        ".##.....##.",
        "...#####...",
    };

    public static readonly string[] HiddenIcon =
    {
        "#..........",
        ".#.........",
        "..#####....",
        ".##....##..",
        "#..#.....#.",
        "#..###...##",
        "#..####..#.",
        ".#..###.#..",
        "..#####.#..",
        ".........#.",
        "..........#",
    };

    public static readonly string[] PlusIcon =
    {
        "...........",
        "....###....",
        "....###....",
        "....###....",
        ".#########.",
        ".#########.",
        ".#########.",
        "....###....",
        "....###....",
        "....###....",
        "...........",
    };

    public static readonly string[] UpIcon =
    {
        ".....#.....",
        "....###....",
        "...#####...",
        "..#######..",
        ".#########.",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
    };

    public static readonly string[] TauntIcon =
    {
        "....###....",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
        ".....#.....",
        "...........",
        "....###....",
        "....###....",
        "...........",
    };

    public static readonly string[] PipeIcon =
    {
        "...........",
        "#########..",
        "#########..",
        ".#######...",
        ".######....",
        ".#####.....",
        ".#####.....",
        ".#####.....",
        "#######....",
        "#######....",
        "...........",
    };

    public static readonly string[] CrownIcon =
    {
        "...........",
        "#....#....#",
        "##..###..##",
        "###.###.###",
        "###########",
        "###########",
        "###########",
        "###########",
        "...........",
        "###########",
        "###########",
    };

    public static readonly string[] SizeIcon =
    {
        "#####.#####",
        "#...#.#...#",
        "#...#.#...#",
        "#...#.#...#",
        "#####.#####",
        "...........",
        "#####.#####",
        "#...#.#...#",
        "#...#.#...#",
        "#...#.#...#",
        "#####.#####",
    };

    public static readonly string[] LimitIcon =
    {
        "...#####...",
        "...#...#...",
        "...#####...",
        "...........",
        ".#########.",
        ".#.......#.",
        ".#########.",
        "...........",
        "###########",
        "#.........#",
        "###########",
    };

    public static readonly string[] HourglassIcon =
    {
        "###########",
        ".#.......#.",
        "..#.....#..",
        "...#####...",
        "....###....",
        ".....#.....",
        "....#.#....",
        "...#...#...",
        "..#.###.#..",
        ".#.#####.#.",
        "###########",
    };

    public static readonly string[] HandIcon =
    {
        "....#......",
        "...#.#.....",
        "...#.#.....",
        "...#.###...",
        "...#.#.###.",
        "##.#.#.#.##",
        "#.##.....#.",
        "#.#......#.",
        ".#.......#.",
        "..#.....#..",
        "...#####...",
    };

    public static readonly string[] AnkhIcon =
    {
        "...#####...",
        "..##...##..",
        "..#.....#..",
        "..##...##..",
        "...##.##...",
        "###########",
        "###########",
        "....###....",
        "....###....",
        "....###....",
        "....###....",
    };

    public static readonly string[] NoStarIcon =
    {
        "#....#....#",
        ".#..###..#.",
        "..#.###.#..",
        "####.#.####",
        ".####.####.",
        "..##.#.##..",
        "...#.#.#...",
        "..##...##..",
        "..#.....#..",
        ".#.......#.",
        "#.........#",
    };

    // Illustrations en couleurs : chaque lettre renvoie à la palette de <see cref="Art"/>.
    public static readonly string[] CoinsArt =
    {
        ".....oooo.....",
        "...ooYYYYoo...",
        "..oYYyyyyYYo..",
        ".oYyydddddyyo.",
        ".oYyddYYddyyo.",
        "oYyyddyyyyyydo",
        "oYyyyddddyyydo",
        "oYyyyyyyddyydo",
        ".oyyYYyyddydo.",
        ".oyyddddddydo.",
        "..oyyyddyydo..",
        "...ooddddoo...",
        ".....oooo.....",
    };

    public static readonly string[] BreadArt =
    {
        "..............",
        "....oooooo....",
        "..ooCCCCCCoo..",
        ".oCCcccCcccco.",
        "oCccwccwccwcbo",
        "oCcwccwccwccbo",
        "occccccccccbbo",
        "obccccccccbbbo",
        "obbccccccbbbbo",
        ".obbbbbbbbbbo.",
        "..oobbbbbboo..",
        "....oooooo....",
        "..............",
    };

    public static readonly string[] HelmetArt =
    {
        "......rr......",
        ".....rrrr.....",
        "....oorroo....",
        "..ooSSssssoo..",
        ".oSSsssssssso.",
        ".oSssssssssso.",
        "oSsooooooooego",
        "oSsoooyyooosgo",
        "oSssssoosssggo",
        ".oSsssoossggo.",
        ".oSsssoosggo..",
        "..osooooooo...",
        "...oo....oo...",
    };

    /// <summary>Cadre découpé en 9 : contour sombre, bordure colorée, coins en pierre, fond uni.</summary>
    public static Sprite Frame(Color fill, Color border, bool stoneCorners = true)
    {
        string key = "frame" + ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border) + stoneCorners;
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int size = 18;
        const int slice = 7;
        Color outline = new Color32(16, 14, 18, 255);
        Texture2D texture = NewTexture(size, size, FilterMode.Point);
        for (int x = 0; x < size; x++)
        for (int y = 0; y < size; y++)
        {
            int edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
            Color color = fill;
            if (edge == 0) color = outline;
            else if (edge == 1) color = y > size / 2 ? Shade(border, 1.3f) : Shade(border, 0.8f);
            else if (edge == 2) color = border;
            else if (edge == 3) color = outline;
            else if (y == size - 5) color = Shade(fill, 1.35f);
            else if (y <= 5) color = Shade(fill, 0.72f);
            texture.SetPixel(x, y, color);
        }

        if (stoneCorners)
        {
            Color stone = new Color32(150, 156, 168, 255);
            for (int cornerX = 0; cornerX < 2; cornerX++)
            for (int cornerY = 0; cornerY < 2; cornerY++)
            for (int x = 0; x < 6; x++)
            for (int y = 0; y < 6; y++)
            {
                int px = cornerX == 0 ? x : size - 6 + x;
                int py = cornerY == 0 ? y : size - 6 + y;
                Color color = stone;
                if (x == 0 || y == 0 || x == 5 || y == 5) color = outline;
                else if (y == 4 || x == 1) color = Shade(stone, 1.3f);
                else if (y == 1 || x == 4) color = Shade(stone, 0.7f);
                texture.SetPixel(px, py, color);
            }
        }

        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            100f / PixelSize, 0, SpriteMeshType.FullRect, new Vector4(slice, slice, slice, slice));
        cache[key] = sprite;
        return sprite;
    }

    /// <summary>Tons de l'herbe du terrain (Tools/ArtGen/terrain.py), du plus sombre au plus clair.</summary>
    private static readonly Color32[] GrassTones =
    {
        new Color32(68, 118, 60, 255), new Color32(82, 136, 66, 255), new Color32(98, 152, 72, 255),
        new Color32(116, 168, 80, 255), new Color32(144, 188, 94, 255),
    };

    /// <summary>Motif d'herbe raccordable, de la couleur du terrain, à afficher en mosaïque (vignettes, cartes).</summary>
    public static Sprite GrassPattern()
    {
        const string key = "grass";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int size = 16;
        var random = new System.Random(7);
        var tones = new int[size, size];
        for (int x = 0; x < size; x++)
        for (int y = 0; y < size; y++)
            tones[x, y] = (x * 5 + y * 3) % 7 == 0 ? 2 : 1;
        // Taches plus claires et touffes : brin clair, pied sombre (motif raccordable).
        for (int i = 0; i < 9; i++)
        {
            int x = random.Next(size), y = random.Next(size);
            tones[x, y] = 3;
            tones[x, (y + 1) % size] = 2;
            tones[(x + 1) % size, (y + 1) % size] = 2;
            tones[x, (y + size - 1) % size] = 0;
        }
        for (int i = 0; i < 3; i++) tones[random.Next(size), random.Next(size)] = 4;

        Texture2D texture = NewTexture(size, size, FilterMode.Point);
        texture.wrapMode = TextureWrapMode.Repeat;
        for (int x = 0; x < size; x++)
        for (int y = 0; y < size; y++)
            texture.SetPixel(x, y, GrassTones[tones[x, y]]);
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            100f / PixelSize, 0, SpriteMeshType.FullRect);
        cache[key] = sprite;
        return sprite;
    }

    /// <summary>Affiche l'herbe du terrain dans une image (mosaïque, gros pixels de la taille de l'interface).</summary>
    public static void ApplyGrass(Image image)
    {
        image.sprite = GrassPattern();
        image.type = Image.Type.Tiled;
        image.color = Color.white;
    }

    /// <summary>Fond des écrans pleins : pierres sombres à peine marquées, à afficher en mosaïque.</summary>
    public static Sprite Backdrop()
    {
        const string key = "backdrop";
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int width = 32;
        const int height = 16;
        Color32 stone = new Color32(27, 30, 40, 255);
        Color32 dark = new Color32(23, 26, 35, 255);
        Color32 light = new Color32(34, 38, 50, 255);
        Color32 mortar = new Color32(17, 19, 26, 255);
        Texture2D texture = NewTexture(width, height, FilterMode.Point);
        texture.wrapMode = TextureWrapMode.Repeat;
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
        {
            // Deux rangées de pierres décalées de moitié.
            int row = y / 8;
            int localY = y % 8;
            int localX = (x + row * 8) % 16;
            int brick = ((x + row * 8) / 16 + row * 3) % 4;
            Color32 color = brick == 1 ? dark : stone;
            if (localY == 0 || localX == 0) color = mortar;
            else if (localY == 7 || localX == 1) color = light;
            texture.SetPixel(x, y, color);
        }
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
            100f / PixelSize, 0, SpriteMeshType.FullRect);
        cache[key] = sprite;
        return sprite;
    }

    /// <summary>Fond plein écran en pierres sombres, qui cache le jeu et bloque les clics.</summary>
    public static Image CreateBackdrop(string name, Transform parent)
    {
        Image image = UIFactory.CreateImage(name, parent, Color.white);
        image.sprite = Backdrop();
        image.type = Image.Type.Tiled;
        UIFactory.Stretch(image.rectTransform);
        return image;
    }

    /// <summary>Icône dessinée en caractères : « # » = pixel plein.</summary>
    public static Sprite Icon(string[] rows)
    {
        string key = string.Join("/", rows);
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int height = rows.Length;
        int width = rows[0].Length;
        Texture2D texture = NewTexture(width, height, FilterMode.Point);
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            texture.SetPixel(x, y, rows[height - 1 - y][x] == '#' ? Color.white : Color.clear);
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f / PixelSize);
        cache[key] = sprite;
        return sprite;
    }

    /// <summary>Dégradé horizontal d'opacité, de gauche à droite : paires (position 0-1, opacité).</summary>
    public static Sprite HorizontalFade(params Vector2[] stops)
    {
        const int width = 256;
        Texture2D texture = NewTexture(width, 1, FilterMode.Bilinear);
        for (int x = 0; x < width; x++)
        {
            float position = x / (width - 1f);
            float alpha = stops[stops.Length - 1].y;
            for (int i = 0; i < stops.Length - 1; i++)
            {
                if (position > stops[i + 1].x) continue;
                float t = Mathf.InverseLerp(stops[i].x, stops[i + 1].x, position);
                alpha = Mathf.Lerp(stops[i].y, stops[i + 1].y, t);
                break;
            }
            texture.SetPixel(x, 0, new Color(1f, 1f, 1f, alpha));
        }
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, width, 1), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Palette des illustrations en couleurs.</summary>
    private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
    {
        { 'o', new Color32(30, 20, 18, 255) },                                              // contour
        { 'Y', new Color32(255, 232, 130, 255) }, { 'y', new Color32(244, 190, 54, 255) },  // or
        { 'd', new Color32(176, 112, 26, 255) },
        { 'C', new Color32(240, 188, 112, 255) }, { 'c', new Color32(208, 142, 68, 255) },  // pain
        { 'b', new Color32(150, 92, 44, 255) },   { 'w', new Color32(255, 226, 170, 255) },
        { 'S', new Color32(232, 238, 246, 255) }, { 's', new Color32(168, 180, 198, 255) }, // acier
        { 'g', new Color32(112, 122, 142, 255) }, { 'e', new Color32(190, 200, 216, 255) },
        { 'r', new Color32(214, 62, 48, 255) },                                             // panache
    };

    /// <summary>Illustration en couleurs dessinée en caractères (« . » = transparent).</summary>
    public static Sprite Art(string[] rows)
    {
        string key = "art" + string.Join("/", rows);
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        int height = rows.Length;
        int width = rows[0].Length;
        Texture2D texture = NewTexture(width, height, FilterMode.Point);
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            texture.SetPixel(x, y, Palette.TryGetValue(rows[height - 1 - y][x], out Color32 color) ? (Color)color : Color.clear);
        texture.Apply();
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f / PixelSize);
        cache[key] = sprite;
        return sprite;
    }

    /// <summary>Image non cliquable montrant une icône ou une illustration.</summary>
    public static Image CreatePicture(string name, Transform parent, Sprite sprite, Color color)
    {
        Image image = UIFactory.CreateImage(name, parent, color);
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>Cadre fin (gros pixels deux fois plus petits), pour les petits éléments.</summary>
    public static Image CreateSmallFrame(string name, Transform parent, Color fill, Color border)
    {
        Image image = CreateFrame(name, parent, fill, border, false);
        image.pixelsPerUnitMultiplier = 2f;
        return image;
    }

    public static Image CreateFrame(string name, Transform parent, Color fill, Color border, bool stoneCorners = true)
    {
        Image image = UIFactory.CreateImage(name, parent, Color.white);
        image.sprite = Frame(fill, border, stoneCorners);
        image.type = Image.Type.Sliced;
        return image;
    }

    /// <summary>Bouton encadré avec icône facultative ; il grossit légèrement au survol.</summary>
    public static Button CreateButton(Transform parent, string text, Color fill, Color border, string[] icon,
        float height, float fontSize, UnityEngine.Events.UnityAction onClick)
    {
        Image background = CreateFrame(text + " Button", parent, fill, border);
        UIFactory.SetSize(background, -1f, height);
        Button button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.9f, 0.9f, 0.9f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = new Color(0.9f, 0.9f, 0.9f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        button.colors = colors;
        button.onClick.AddListener(onClick);
        background.gameObject.AddComponent<MenuButtonEffect>();

        if (icon != null)
        {
            Image image = UIFactory.CreateImage("Icon", background.transform, Parchment);
            image.sprite = Icon(icon);
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(62f, 0f);
            rect.sizeDelta = Vector2.one * 44f;
        }

        TextMeshProUGUI label = CreateTitle("Label", background.transform, text, fontSize, Parchment);
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = fontSize;
        float side = icon != null ? 90f : 24f;
        UIFactory.Stretch(label.rectTransform, side, side, 0f, 0f);
        return button;
    }

    /// <summary>Texte de titre : gras, espacé, avec ombre portée.</summary>
    public static TextMeshProUGUI CreateTitle(string name, Transform parent, string text, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        TextMeshProUGUI label = UIFactory.CreateText(name, parent, text, size, color, alignment, FontStyles.Bold);
        label.characterSpacing = 4f;
        AddShadow(label);
        return label;
    }

    /// <summary>Ombre portée d'un texte, pour qu'il reste lisible sur le décor.</summary>
    public static void AddShadow(TextMeshProUGUI label)
    {
        Material material = label.fontMaterial; // copie propre à ce texte
        material.EnableKeyword("UNDERLAY_ON");
        material.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.85f));
        material.SetFloat("_UnderlayOffsetX", 0.6f);
        material.SetFloat("_UnderlayOffsetY", -0.6f);
        material.SetFloat("_UnderlaySoftness", 0.1f);
        label.UpdateMeshPadding();
    }

    private static Texture2D NewTexture(int width, int height, FilterMode filter) =>
        new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = filter, wrapMode = TextureWrapMode.Clamp };

    private static Color Shade(Color color, float factor) =>
        new Color(Mathf.Clamp01(color.r * factor), Mathf.Clamp01(color.g * factor), Mathf.Clamp01(color.b * factor), color.a);
}
