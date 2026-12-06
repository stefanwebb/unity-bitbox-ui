using UnityEditor;
using UnityEngine;

namespace BitboxUI.Editor
{
    /// <summary>
    /// Import settings for cursor art under a "Cursors" folder: readable (PixelCursors rescales it at
    /// runtime), uncompressed, point-filtered, no mipmaps, no power-of-two padding.
    /// </summary>
    public class PixelCursorImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Cursors/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.isReadable = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var ps = ti.GetDefaultPlatformTextureSettings();
            ps.format = TextureImporterFormat.RGBA32;
            ti.SetPlatformTextureSettings(ps);
        }
    }
}
