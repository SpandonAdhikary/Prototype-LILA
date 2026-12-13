using UnityEditor;
using UnityEngine;

namespace Hearthwitch.EditorTools
{
    /// <summary>
    /// Import settings for the baked character sheets (Resources/Characters): pixel art, so point filtering,
    /// no mipmaps and no compression on any platform (compression smears the 1 px outlines). The sheets are
    /// sliced at runtime from their JSON (CharacterSheet), so they import as plain textures.
    /// </summary>
    public class CharacterSheetImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Characters/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.sRGBTexture = true;
            ti.isReadable = assetPath.EndsWith("/horde.png"); // the kill burn reads the horde's pixels (CoreLooks)
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            foreach (var platform in new[] { "WebGL", "Standalone", "Android", "iPhone" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true;
                s.maxTextureSize = 2048;
                s.format = TextureImporterFormat.RGBA32;
                s.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SetPlatformTextureSettings(s);
            }
        }
    }
}
