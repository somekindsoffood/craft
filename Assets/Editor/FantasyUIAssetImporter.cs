using UnityEditor;
using UnityEngine;

// Keep the small Kenney masks crisp and readable for the shared IMGUI theme.
public sealed class FantasyUIAssetImporter : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/UI/FantasyBorders/",
                System.StringComparison.Ordinal)) return;

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.isReadable = true;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.filterMode = assetPath.Contains("/magic_border_") ||
                              assetPath.Contains("/magic_panel_") ||
                              assetPath.Contains("/magic_botton_")
            ? FilterMode.Bilinear
            : FilterMode.Point;
        importer.wrapMode = assetPath.Contains("/magic_panel_")
            ? TextureWrapMode.Repeat
            : TextureWrapMode.Clamp;
    }
}
