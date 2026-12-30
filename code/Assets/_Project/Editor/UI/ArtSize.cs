using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Vargsund.UI.EditorTools
{
    /// <summary>画面担当の画像を読み込み直し、アプリに入る大きさを書き出す。圧縮されていない物があれば失敗にする。-executeMethod Vargsund.UI.EditorTools.ArtSize.Run</summary>
    public static class ArtSize
    {
        static readonly string[] places = { "Assets/_Project/Art/UI/Resources", "Assets/_Project/Art/Examine", "Assets/_Project/Art/Loot", "Assets/_Project/Art/Fonts" };
        public static void Run()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { places[0] })) AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate); Report();
        }
        public static void Report()
        {
            var size = typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil").GetMethod("GetStorageMemorySizeLong", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); long all = 0; int bad = 0;
            var rows = AssetDatabase.FindAssets("t:Texture2D", places).Select(AssetDatabase.GUIDToAssetPath).Distinct().Select(p => (p, t: AssetDatabase.LoadAssetAtPath<Texture2D>(p))).Where(x => x.t != null).Select(x => (x.p, x.t, n: (long)size.Invoke(null, new object[] { x.t }))).OrderByDescending(x => x.n);
            foreach (var (p, t, n) in rows) { all += n; bool raw = !t.format.ToString().StartsWith("ASTC") && n > 200000; if (raw) bad++; Debug.Log($"ARTSIZE {n / 1048576f:F2} {t.width}x{t.height} {t.format} mip{t.mipmapCount} {p.Substring(20)}{(raw ? "  圧縮されていない" : "")}"); }
            Debug.Log($"ARTSIZE 合計 {all / 1048576f:F1} MB 圧縮されていない={bad}"); if (bad > 0) throw new System.Exception("圧縮されていない画像がある");
        }

        /// <summary>
        /// アプリに入る画像の全部。組み立てるシーンと Resources からたどれる物を集め、大きい順に書き出す。設定は変えない。
        /// -executeMethod Vargsund.UI.EditorTools.ArtSize.All　結果は Logs/art_size.tsv
        /// </summary>
        public static void All()
        {
            var size = typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil").GetMethod("GetStorageMemorySizeLong", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(); var loose = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && p.Contains("/Resources/") && !AssetDatabase.IsValidFolder(p)).ToArray(); var always = new[] { "ProjectSettings/GraphicsSettings.asset", "ProjectSettings/QualitySettings.asset" };
            var from = new System.Collections.Generic.Dictionary<string, string>(); foreach (var root in scenes.Concat(loose)) foreach (var d in AssetDatabase.GetDependencies(root, true)) if (!from.ContainsKey(d)) from[d] = root;
            foreach (var root in always) foreach (var d in AssetDatabase.GetDependencies(root, true)) if (!from.ContainsKey(d)) from[d] = root;
            var rows = new System.Collections.Generic.List<(long n, string line)>(); long all = 0;
            foreach (var p in from.Keys.Where(p => !p.EndsWith(".cs") && !p.EndsWith(".unity") && !p.EndsWith(".shader")))
            {
                foreach (var t in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Texture>())
                {
                    if (t is RenderTexture) continue; long n = (long)size.Invoke(null, new object[] { t }); all += n; int layers = t is Texture2DArray a ? a.depth : t is Texture3D v ? v.depth : t is Cubemap ? 6 : 1; string kind = t is Texture2D x ? x.format.ToString() : t is Texture2DArray y ? y.format.ToString() : t is Texture3D z ? z.format.ToString() : t is Cubemap c ? c.format.ToString() : "?";
                    var im = AssetImporter.GetAtPath(p) as TextureImporter; int sw = 0, sh = 0; if (im != null) im.GetSourceTextureWidthAndHeight(out sw, out sh);
                    rows.Add((n, string.Join("\t", n, t.width, t.height, layers, kind, t.mipmapCount, t.isReadable ? "read" : "", im == null ? "-" : im.textureType.ToString(), im == null ? "" : im.streamingMipmaps ? "stream" : "", sw + "x" + sh, p + (t.name == System.IO.Path.GetFileNameWithoutExtension(p) ? "" : " #" + t.name), from[p])));
                }
            }
            System.IO.File.WriteAllLines("Logs/art_size.tsv", rows.OrderByDescending(r => r.n).Select(r => r.line)); Debug.Log($"ARTALL {rows.Count} 枚 {all / 1048576f:F1} MB シーン={string.Join(",", scenes)}");
        }

        /// <summary>
        /// 照準器・銃・草木の画像を、それぞれの取り込み処理が決めた大きさで読み込み直す。形や prefab は作り直さない。大きさの値は SightBuilder・GunBuilder・WorldAssets にだけある。
        /// -executeMethod Vargsund.UI.EditorTools.ArtSize.Apply
        /// </summary>
        public static void Apply()
        {
            System.Reflection.MethodInfo Of(string type) => System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetTypes().FirstOrDefault(t => t.Name == type)).First(t => t != null).GetMethod("Tex", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var sight = Of("SightBuilder"); var gun = Of("GunBuilder"); var world = Of("WorldAssets"); int n = 0;
            foreach (var (dir, how) in new[] { ("Assets/_Project/Art/Sights", sight), ("Assets/_Project/Art/Guns", gun) })
                foreach (var p in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".png"))) { how.Invoke(null, new object[] { p, p.EndsWith("_Albedo.png"), p.EndsWith("_Normal.png") }); n++; }
            world.Invoke(null, new object[] { "veg_albedo", 4096, true, TextureImporterFormat.ASTC_6x6, 0f, false }); AssetDatabase.SaveAssets(); Debug.Log($"ARTSIZE 読み込み直し {n + 1} 枚");
        }
    }
}
