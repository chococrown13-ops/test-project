#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Ssuksuk.EditorTools
{
    /// <summary>Pixel art (Assets/Idle/Resources/Pixel) imports sharp: point filtering, no mipmaps, no compression, no resizing.</summary>
    public sealed class PixelImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Idle/Resources/Pixel/")) return;
            var t = (TextureImporter)assetImporter;
            t.filterMode = FilterMode.Point;
            t.mipmapEnabled = false;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.npotScale = TextureImporterNPOTScale.None;
            t.alphaIsTransparency = true;
            t.wrapMode = TextureWrapMode.Clamp;
        }
    }
}
#endif
