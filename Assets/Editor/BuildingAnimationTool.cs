using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Menu SAE « Animer les bâtiments » : découpe les planches générées par Tools/ArtGen/building_anim.py
/// (Assets/Sprites/Buildings/Anim/*.png + .json, Assets/Sprites/Effects/BuildingEffects.png + .json),
/// puis ajoute et remplit le <see cref="BuildingVisual"/> de chaque prefab de bâtiment (repos, états de dégâts,
/// ruine, attaque, tourelle orientable, effets). Relançable ; appelé aussi par « Mettre à jour la scène ».
/// Le sprite du prefab reste l'image fixe (icônes, aperçu de pose) : l'animation ne joue qu'en jeu.
/// </summary>
public static class BuildingAnimationTool
{
    public const string AnimFolder = "Assets/Sprites/Buildings/Anim/";
    public const string EffectsPath = "Assets/Sprites/Effects/BuildingEffects.png";
    private const string PrefabFolder = "Assets/Prefabs/Building/";
    private const int PixelsPerCell = 64;
    private const int EffectPixelsPerUnit = 32;

    /// <summary>Planches animées : nom du prefab = nom de la planche.</summary>
    public static readonly string[] Animated =
    {
        "Maison", "Banque", "Ferme", "Chapiteau", "Laboratoire", "Atelier", "Dojo", "Chapelle", "Rempart",
        "Arene", "Bombe", "Brasero", "Canon", "Mortier", "Baliste",
    };

    private static readonly Color CannonFlash = new Color(1f, 0.85f, 0.55f);
    private static readonly Color ArcaneFlash = new Color(0.85f, 0.55f, 1f);

    [Serializable] private class SheetSprite { public string name; public int x, y, w, h; }
    [Serializable] private class SheetPoint { public float x, y; }

    [Serializable]
    private class Sheet
    {
        public string name;
        public int[] cell;
        public int idle = 1, states = 1, attack, turretDirs, turretVariants = 1;
        public SheetPoint[] muzzle;
        public float[] debris;
        public SheetSprite[] sprites;
    }

    [MenuItem("SAE/Animer les bâtiments")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Quittez le mode Play avant d'animer les bâtiments.");
            return;
        }
        ConfigureAll();
    }

    /// <summary>Découpe toutes les planches et câble les prefabs. Rend le nombre de prefabs animés.</summary>
    public static int ConfigureAll()
    {
        Sheet fxSheet = ImportSheet(EffectsPath, EffectPixelsPerUnit, new Vector2(0.5f, 0.5f));
        Sprite[] effects = fxSheet != null ? Ordered(EffectsPath, fxSheet.sprites.Select(s => s.name)) : new Sprite[0];
        Dictionary<string, Sprite> fx = SpritesByName(EffectsPath);

        int done = 0;
        foreach (string name in Animated)
        {
            string sheetPath = AnimFolder + name + ".png";
            string prefabPath = PrefabFolder + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.LogWarning("Animation : prefab " + prefabPath + " introuvable, ignoré.");
                continue;
            }
            Sheet sheet = ImportSheet(sheetPath, PixelsPerCell, Vector2.zero);
            if (sheet == null) continue;
            Dictionary<string, Sprite> sprites = SpritesByName(sheetPath);
            EditPrefab(prefabPath, root => Configure(root, sheet, sprites, effects, fx));
            done++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Bâtiments animés : " + done + " / " + Animated.Length + ".");
        return done;
    }

    private static void Configure(GameObject root, Sheet sheet, Dictionary<string, Sprite> sprites, Sprite[] effects,
        Dictionary<string, Sprite> fx)
    {
        BuildingObject building = root.GetComponent<BuildingObject>();
        if (building == null)
        {
            Debug.LogError(root.name + " n'a pas de BuildingObject.");
            return;
        }
        BuildingVisual visual = root.GetComponent<BuildingVisual>();
        if (visual == null) visual = root.AddComponent<BuildingVisual>();

        var idle = new List<Sprite>();
        for (int s = 0; s < sheet.states; s++)
            for (int f = 0; f < sheet.idle; f++) idle.Add(Get(sprites, $"idle_s{s}_f{f}"));
        var attack = new List<Sprite>();
        for (int s = 0; s < sheet.states && sheet.attack > 0; s++)
            for (int f = 0; f < sheet.attack; f++)
            {
                Sprite sprite = Get(sprites, $"attack_s{s}_f{f}", false);
                if (sprite != null) attack.Add(sprite);
            }
        int attackStates = sheet.attack > 0 ? attack.Count / sheet.attack : 0;
        var turret = new List<Sprite>();
        for (int s = 0; s < sheet.states && sheet.turretDirs > 0; s++)
            for (int v = 0; v < sheet.turretVariants; v++)
                for (int d = 0; d < sheet.turretDirs; d++) turret.Add(Get(sprites, $"turret_s{s}_v{v}_d{d}"));

        int cellHeight = sheet.cell != null && sheet.cell.Length > 1 ? sheet.cell[1] : PixelsPerCell;
        Vector2[] muzzles = (sheet.muzzle ?? new SheetPoint[0])
            .Select(p => new Vector2(p.x / PixelsPerCell, (cellHeight - p.y) / PixelsPerCell)).ToArray();
        Color debris = sheet.debris != null && sheet.debris.Length >= 3
            ? new Color(sheet.debris[0], sheet.debris[1], sheet.debris[2]) : new Color(0.6f, 0.6f, 0.65f);
        bool arcane = building is MortarBuilding || building is BallistaBuilding;

        visual.Configure(idle.ToArray(), sheet.idle, attack.ToArray(), attackStates > 0 ? sheet.attack : 0,
            Get(sprites, "rubble", false), turret.ToArray(), sheet.turretDirs, sheet.turretVariants, muzzles, effects,
            debris, building is DefenseBuilding, arcane ? ArcaneFlash : CannonFlash);
        EditorUtility.SetDirty(visual);

        if (building is BallistaBuilding ballista && fx.TryGetValue("bolt", out Sprite bolt))
            ballista.SetBoltSprite(bolt);
    }

    private static Sprite Get(Dictionary<string, Sprite> sprites, string name, bool required = true)
    {
        if (sprites.TryGetValue(name, out Sprite sprite)) return sprite;
        if (required) Debug.LogError("Animation : image « " + name + " » absente de la planche.");
        return null;
    }

    private static Dictionary<string, Sprite> SpritesByName(string path)
    {
        var result = new Dictionary<string, Sprite>();
        foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()) result[sprite.name] = sprite;
        return result;
    }

    private static Sprite[] Ordered(string path, IEnumerable<string> names)
    {
        Dictionary<string, Sprite> sprites = SpritesByName(path);
        return names.Select(n => sprites.TryGetValue(n, out Sprite s) ? s : null).ToArray();
    }

    // ------------------------------------------------------------------
    // Découpe d'une planche d'après son .json
    // ------------------------------------------------------------------

    private static Sheet ImportSheet(string pngPath, int pixelsPerUnit, Vector2 pivot)
    {
        string jsonPath = Path.ChangeExtension(pngPath, ".json");
        TextureImporter importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
        if (importer == null || !File.Exists(jsonPath))
        {
            Debug.LogError("Planche introuvable : " + pngPath + " (lancer python Tools/ArtGen/building_anim.py).");
            return null;
        }
        Sheet sheet = JsonUtility.FromJson<Sheet>(File.ReadAllText(jsonPath));

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = true;
        importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        importer.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        // On garde l'identifiant des sprites déjà découpés : les prefabs gardent leurs références.
        Dictionary<string, SpriteRect> existing = provider.GetSpriteRects().ToDictionary(r => r.name);
        var rects = new List<SpriteRect>();
        foreach (SheetSprite sprite in sheet.sprites)
        {
            SpriteRect rect = existing.TryGetValue(sprite.name, out SpriteRect old)
                ? old : new SpriteRect { name = sprite.name, spriteID = GUID.Generate() };
            rect.rect = new Rect(sprite.x, sprite.y, sprite.w, sprite.h);
            rect.alignment = SpriteAlignment.Custom;
            rect.pivot = pivot;
            rect.border = Vector4.zero;
            rects.Add(rect);
        }
        provider.SetSpriteRects(rects.ToArray());
        var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (names != null) names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
        provider.Apply();
        importer.SaveAndReimport();
        return sheet;
    }

    private static void EditPrefab(string path, Action<GameObject> edit)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
