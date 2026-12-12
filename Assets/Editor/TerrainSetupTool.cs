using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Installe le sol de la carte (menu SAE, relançable) : découpe l'herbe générée par Tools/ArtGen/terrain.py
/// en une tuile par case, crée les tuiles dans Assets/Tiles/Terrain/, repeint les cases déjà peintes de la
/// Tilemap du terrain (la zone constructible ne change pas) et pose la lisière décorative autour de la carte.
/// </summary>
public static class TerrainSetupTool
{
    private const string SpriteFolder = "Assets/Sprites/Terrain/";
    private const string GrassPath = SpriteFolder + "Grass.png";
    private const string EdgeSidePath = SpriteFolder + "EdgeSide.png";
    private const string EdgeCornerPath = SpriteFolder + "EdgeCorner.png";
    private const string TileFolder = "Assets/Tiles/Terrain";
    private const int PixelsPerUnit = 64;
    private const string EdgeObjectName = "MapEdge";
    // L'ancienne teinte (0.28, 0.48, 0.24) était faite pour l'herbe vert vif : sur la nouvelle herbe,
    // une teinte plus douce suffit à montrer la zone autour des bâtiments.
    private static readonly Color RestrictedTint = new Color(0.62f, 0.72f, 0.6f, 1f);

    [MenuItem("SAE/Installer le terrain")]
    public static void Install()
    {
        int period = ImportGrass();
        ImportEdge(EdgeSidePath, new Vector2(0.5f, 0f));
        ImportEdge(EdgeCornerPath, Vector2.zero);
        Tile[,] tiles = CreateTiles(period);
        PaintTerrain(tiles, period);
        SetupEdge();
    }

    /// <summary>Variante pour la ligne de commande : installe et enregistre la scène.</summary>
    public static void InstallAndSaveScene()
    {
        Install();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    private static string GrassName(int x, int y) => $"Grass_{x}_{y}";

    /// <summary>Importe l'herbe et la découpe en cases de 64 px ; renvoie le nombre de cases par côté.</summary>
    private static int ImportGrass()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(GrassPath);
        if (importer == null) throw new FileNotFoundException("Herbe introuvable : lancer python Tools/ArtGen/terrain.py", GrassPath);

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        // L'herbe est raccordable : une case voisine dans le monde est aussi voisine dans l'image.
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.maxTextureSize = 2048;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        if (width != height || width % PixelsPerUnit != 0)
            throw new Exception($"Herbe de {width}x{height} px : attendu un carré multiple de {PixelsPerUnit} px.");
        int period = width / PixelsPerUnit;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        // On garde l'identifiant des sprites déjà découpés (les tuiles y restent liées d'une génération à l'autre).
        Dictionary<string, SpriteRect> existing = provider.GetSpriteRects().ToDictionary(r => r.name);
        var rects = new List<SpriteRect>();
        for (int y = 0; y < period; y++)
        for (int x = 0; x < period; x++)
        {
            string name = GrassName(x, y);
            SpriteRect rect = existing.TryGetValue(name, out SpriteRect old) ? old : new SpriteRect { name = name, spriteID = GUID.Generate() };
            rect.rect = new Rect(x * PixelsPerUnit, y * PixelsPerUnit, PixelsPerUnit, PixelsPerUnit);
            rect.alignment = SpriteAlignment.Center;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.border = Vector4.zero;
            rects.Add(rect);
        }
        provider.SetSpriteRects(rects.ToArray());
        var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        if (names != null)
            names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
        provider.Apply();
        importer.SaveAndReimport();
        return period;
    }

    private static void ImportEdge(string path, Vector2 pivot)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException("Lisière introuvable : lancer python Tools/ArtGen/terrain.py", path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        // Obligatoire pour l'affichage en mosaïque (SpriteDrawMode.Tiled).
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    private static Tile[,] CreateTiles(int period)
    {
        if (!AssetDatabase.IsValidFolder(TileFolder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(TileFolder).Replace('\\', '/'), Path.GetFileName(TileFolder));

        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(GrassPath).OfType<Sprite>().ToDictionary(s => s.name);
        var tiles = new Tile[period, period];
        for (int y = 0; y < period; y++)
        for (int x = 0; x < period; x++)
        {
            string name = GrassName(x, y);
            string path = $"{TileFolder}/{name}.asset";
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null)
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, path);
            }
            tile.sprite = sprites[name];
            tile.color = Color.white;
            tile.colliderType = Tile.ColliderType.None;
            EditorUtility.SetDirty(tile);
            tiles[x, y] = tile;
        }
        AssetDatabase.SaveAssets();
        return tiles;
    }

    /// <summary>Remplace la tuile de chaque case déjà peinte : la case (x, y) reçoit la tuile (x mod n, y mod n).</summary>
    private static void PaintTerrain(Tile[,] tiles, int period)
    {
        GridManager gridManager = UnityEngine.Object.FindAnyObjectByType<GridManager>(FindObjectsInactive.Include);
        Tilemap tilemap = gridManager != null ? gridManager.TerrainTilemap : null;
        if (tilemap == null)
        {
            Grid grid = UnityEngine.Object.FindAnyObjectByType<Grid>();
            tilemap = grid != null ? grid.GetComponentInChildren<Tilemap>() : null;
        }
        if (tilemap == null) throw new Exception("Tilemap du terrain introuvable dans la scène ouverte.");

        Undo.RecordObject(tilemap, "Installer le terrain");
        BoundsInt bounds = tilemap.cellBounds;
        int painted = 0;
        foreach (Vector3Int cell in bounds.allPositionsWithin)
        {
            if (!tilemap.HasTile(cell)) continue;
            int x = ((cell.x % period) + period) % period;
            int y = ((cell.y % period) + period) % period;
            tilemap.SetTile(cell, tiles[x, y]);
            tilemap.SetColor(cell, Color.white);
            painted++;
        }
        tilemap.color = Color.white;
        EditorUtility.SetDirty(tilemap);

        if (gridManager != null)
        {
            var serialized = new SerializedObject(gridManager);
            SerializedProperty tint = serialized.FindProperty("restrictedGrassTint");
            if (tint != null) tint.colorValue = RestrictedTint;
            serialized.ApplyModifiedProperties();
        }
        EditorSceneManager.MarkSceneDirty(tilemap.gameObject.scene);
        Debug.Log($"[SAE] Terrain : {painted} cases repeintes.");
    }

    private static void SetupEdge()
    {
        Sprite side = AssetDatabase.LoadAssetAtPath<Sprite>(EdgeSidePath);
        Sprite corner = AssetDatabase.LoadAssetAtPath<Sprite>(EdgeCornerPath);

        MapEdge edge = UnityEngine.Object.FindAnyObjectByType<MapEdge>(FindObjectsInactive.Include);
        if (edge == null)
        {
            var go = new GameObject(EdgeObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Installer le terrain");
            edge = go.AddComponent<MapEdge>();
        }
        Undo.RecordObject(edge, "Installer le terrain");
        edge.Configure(side, corner);
        EditorUtility.SetDirty(edge);
        EditorSceneManager.MarkSceneDirty(edge.gameObject.scene);
        Debug.Log("[SAE] Terrain installé : enregistrer la scène.");
    }
}
