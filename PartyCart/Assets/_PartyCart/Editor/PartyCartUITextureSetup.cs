using UnityEditor;
using UnityEngine;

/// <summary>
/// Ensures Party Cart UI cutout PNGs never get NPOT-squashed (e.g. Robber Car 782x732 -> 1024x512)
/// and always import with alphaIsTransparency=true and mipmaps disabled for crisp UI rendering.
/// </summary>
internal sealed class PartyCartUITextureSetup : AssetPostprocessor
{
    private static readonly string[] UiFolders =
    {
        "Assets/Resources/PartyCart/UI/",
        "Assets/_PartyCart/UI/Art/"
    };

    private void OnPreprocessTexture()
    {
        if (!IsPartyCartUiTexture(assetPath)) return;
        var importer = assetImporter as TextureImporter;
        if (importer == null) return;

        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
    }

    [InitializeOnLoadMethod]
    private static void EnsureUiTexturesImportedCleanly()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string folder in UiFolders)
            {
                string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder.TrimEnd('/') });
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;
                    bool dirty = false;
                    if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                    if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
                    if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                    if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (dirty) importer.SaveAndReimport();
                }
            }
        };
    }

    private static bool IsPartyCartUiTexture(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        for (int i = 0; i < UiFolders.Length; i++)
        {
            if (path.StartsWith(UiFolders[i], System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
