using UnityEditor;
using UnityEngine;

/// <summary>
/// Réglages d'import des sprites de bâtiments (Assets/Sprites/Buildings) :
/// pixel art à 64 px par case, sans filtrage ni compression, pivot en bas à gauche
/// (le pivot d'un bâtiment est le coin bas-gauche de son emprise).
/// </summary>
public class BuildingSpriteImporter : AssetPostprocessor
{
    public const string Folder = "Assets/Sprites/Buildings/";
    public const int PixelsPerCell = 64;

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Folder)) return;
        Apply((TextureImporter)assetImporter);
    }

    public static void Apply(TextureImporter importer)
    {
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerCell;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
    }
}
