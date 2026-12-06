#if UNITY_EDITOR
using UnityEditor;

namespace DemonKing.EditorTools
{
    /// <summary>Pixel art stays pixel art: point filter, no compression, no mipmaps for everything under Resources/Art.</summary>
    public class ArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Art/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Sprite;
            t.filterMode = UnityEngine.FilterMode.Point;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.mipmapEnabled = false;
            t.spritePixelsPerUnit = 16;
            t.alphaIsTransparency = true;
        }
    }
}
#endif
