using UnityEditor;
using UnityEngine;

/// <summary>
/// Réglages d'import des sprites de bâtiments (Assets/Sprites/Buildings) :
/// 64 px par case, sans compression, pivot en bas à gauche. Filtrage bilinéaire avec mipmaps (comme les unités) :
/// les sprites sont presque toujours affichés plus petits que leur taille réelle, un filtrage « Point » y ferait
/// disparaître des traits fins
/// (le pivot d'un bâtiment est le coin bas-gauche de son emprise).
/// </summary>
public class BuildingSpriteImporter : AssetPostprocessor
{
    public const string Folder = "Assets/Sprites/Buildings/";
    public const int PixelsPerCell = 64;

    private void OnPreprocessTexture()
    {
        // Les planches d'animation (sous-dossier Anim) sont découpées par BuildingAnimationTool.
        if (!assetPath.StartsWith(Folder) || assetPath.StartsWith(Folder + "Anim/")) return;
        Apply((TextureImporter)assetImporter);
    }

    public static void Apply(TextureImporter importer)
    {
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = PixelsPerCell;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = true;
        importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        importer.alphaIsTransparency = true;

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
    }
}
