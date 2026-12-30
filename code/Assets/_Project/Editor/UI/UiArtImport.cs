using UnityEditor;
using UnityEngine;

namespace Vargsund.UI.EditorTools
{
    /// <summary>画面の絵の読み込み方をそろえる。縮めて出すので mip を持たせ、縁のにじみを防ぐため透過の外側へ色を広げる。</summary>
    public sealed class UiArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/_Project/Art/UI/Resources/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default; t.sRGBTexture = true; t.alphaIsTransparency = !assetPath.Contains("/tool_"); t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.mipmapEnabled = true; t.mipmapFilter = TextureImporterMipFilter.KaiserFilter; t.mipMapBias = -0.4f; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 1;
            // 端末の圧縮（ASTC）は、縮小用の段を持つ時は縦横とも2のべき乗でないと効かず、素のまま何倍もの大きさで入る。
            // 絵ごとに、2のべき乗へそろえるか、段を外すかを決める
            string n = System.IO.Path.GetFileNameWithoutExtension(assetPath); bool plain = n == "launch_screen" || n.StartsWith("tool_ruler"); if (plain) t.mipmapEnabled = false;
            t.npotScale = plain ? TextureImporterNPOTScale.None : TextureImporterNPOTScale.ToNearest; int most = n.StartsWith("tool_") && !plain ? 1024 : 2048; t.maxTextureSize = most; t.isReadable = false;
            var kind = n.StartsWith("ui_atlas") ? TextureImporterFormat.ASTC_4x4 : n is "launch_screen" or "letter_paper" || n.Contains("shadow") ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "iPhone", overridden = true, maxTextureSize = most, format = kind, compressionQuality = 100 });
        }
    }
}
