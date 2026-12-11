using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Installe la forêt décorative autour de la carte (menu SAE, relançable) :
/// règle l'import et le découpage des sprites générés par Tools/ArtGen/forest.py,
/// puis crée ou met à jour l'objet « Forest » de la scène et le fond de la caméra.
/// </summary>
public static class ForestSetupTool
{
    private const string Folder = "Assets/Sprites/Forest/";
    private const string SheetPath = Folder + "ForestSheet.png";
    private const string LayoutPath = Folder + "ForestSheet.json";
    private const string FloorPath = Folder + "ForestFloor.png";
    private const int PixelsPerUnit = 64;
    private const string ObjectName = "Forest";
    private static readonly Color Background = new Color32(38, 70, 46, 255);

    [Serializable]
    private class SheetLayout
    {
        public int pixelsPerUnit;
        public SheetSprite[] sprites;
    }

    [Serializable]
    private class SheetSprite
    {
        public string name;
        public float x, y, w, h, pivotX, pivotY;
    }

    [MenuItem("SAE/Installer la forêt")]
    public static void Install()
    {
        ImportSheet();
        ImportFloor();
        SetupScene();
    }

    /// <summary>Variante pour la ligne de commande : installe et enregistre la scène.</summary>
    public static void InstallAndSaveScene()
    {
        Install();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    private static void ImportSheet()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
        if (importer == null) throw new FileNotFoundException("Planche introuvable : lancer python Tools/ArtGen/forest.py", SheetPath);
        SheetLayout layout = JsonUtility.FromJson<SheetLayout>(File.ReadAllText(LayoutPath));

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = layout.pixelsPerUnit > 0 ? layout.pixelsPerUnit : PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        var editCapability = provider.GetDataProvider<ISpriteFrameEditCapability>();
        if (editCapability == null)
            throw new Exception("L'importeur ne permet pas de découper la planche : opération annulée.");
        EditCapability capability = editCapability.GetEditCapability();
        if (!capability.HasCapability(EEditCapability.CreateAndDeleteSprite)
            || !capability.HasCapability(EEditCapability.EditSpriteRect)
            || !capability.HasCapability(EEditCapability.EditPivot))
            throw new Exception("L'importeur ne permet pas de découper la planche : opération annulée.");

        // On garde l'identifiant des sprites déjà découpés (références stables d'une génération à l'autre).
        Dictionary<string, SpriteRect> existing = provider.GetSpriteRects().ToDictionary(r => r.name);
        var rects = new List<SpriteRect>();
        foreach (SheetSprite sprite in layout.sprites)
        {
            SpriteRect rect = existing.TryGetValue(sprite.name, out SpriteRect old) ? old : new SpriteRect { name = sprite.name, spriteID = GUID.Generate() };
            rect.rect = new Rect(sprite.x, sprite.y, sprite.w, sprite.h);
            rect.alignment = SpriteAlignment.Custom;
            rect.pivot = new Vector2(sprite.pivotX, sprite.pivotY);
            rect.border = Vector4.zero;
            rects.Add(rect);
        }
        provider.SetSpriteRects(rects.ToArray());

        var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (names != null)
            names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());

        provider.Apply();
        importer.SaveAndReimport();
    }

    private static void ImportFloor()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(FloorPath);
        if (importer == null) throw new FileNotFoundException("Sol introuvable : lancer python Tools/ArtGen/forest.py", FloorPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Repeat;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        // Obligatoire pour l'affichage en mosaïque (SpriteDrawMode.Tiled).
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    private static void SetupScene()
    {
        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToDictionary(s => s.name);
        Sprite floor = AssetDatabase.LoadAssetAtPath<Sprite>(FloorPath);

        Sprite[] Frames(string prefix, int count) => Enumerable.Range(0, count).Select(i => sprites[$"{prefix}_{i}"]).ToArray();
        ForestPlant Plant(string prefix, float weight, bool conifer = false, int count = 4) =>
            new ForestPlant { frames = Frames(prefix, count), weight = weight, conifer = conifer };
        Sprite[] Named(params string[] names) => names.Select(n => sprites[n]).ToArray();

        var forestSprites = new ForestSprites
        {
            floor = floor,
            // Plus l'arbre est grand, plus il est rare.
            trees = new[]
            {
                Plant("pineS", 1.3f, true), Plant("pineM", 0.8f, true), Plant("pineL", 0.3f, true),
                Plant("oakS", 1.3f), Plant("oakM", 0.7f), Plant("oakL", 0.25f), Plant("birch", 0.6f),
            },
            bushes = new[] { Plant("bush0", 1f), Plant("bush1", 1f), Plant("bush2", 0.6f) },
            standing = Named("fern0", "fern1", "grass0", "grass1", "mushRed", "mushBrown", "stump", "boulder"),
            ground = Named("rock0", "rock1", "rock2", "log0", "log1",
                           "flowers0", "flowers1", "flowers2", "flowers3", "flowers4"),
            ponds = new[] { Plant("pond0", 1f, false, 3), Plant("pond1", 1f, false, 3) },
            path = Named("path0", "path1", "path2"),
            pathEdge = Named("pathEdge0", "pathEdge1", "pathEdge2"),
            signpost = sprites["signpost"],
            lantern = Frames("lantern", 2),
            glow = sprites["glow"],
            butterflies = new[] { Plant("butterfly0", 1f, false, 2), Plant("butterfly1", 1f, false, 2), Plant("butterfly2", 1f, false, 2) },
            shadow = sprites["shadow"],
            firefly = Frames("firefly", 2),
            edge = sprites["edge"],
        };

        ForestBorder forest = UnityEngine.Object.FindAnyObjectByType<ForestBorder>(FindObjectsInactive.Include);
        if (forest == null)
        {
            var go = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Installer la forêt");
            forest = go.AddComponent<ForestBorder>();
        }
        Undo.RecordObject(forest, "Installer la forêt");
        forest.Configure(forestSprites);
        EditorUtility.SetDirty(forest);

        Camera camera = Camera.main != null ? Camera.main : UnityEngine.Object.FindAnyObjectByType<Camera>();
        if (camera != null)
        {
            Undo.RecordObject(camera, "Installer la forêt");
            camera.backgroundColor = Background;
            EditorUtility.SetDirty(camera);
        }

        EditorSceneManager.MarkSceneDirty(forest.gameObject.scene);
        Debug.Log("[SAE] Forêt installée : enregistrer la scène.");
    }
}
