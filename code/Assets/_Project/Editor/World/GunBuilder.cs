using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>Tools/guns で焼いた銃を Resources/Guns のプレハブにする。前 +Z、上 +Y、原点は握り。照準器は全体の担当が作るので扱わない。</summary>
    public static class GunBuilder
    {
        const string Art = "Assets/_Project/Art/Guns/"; static readonly string[] Sights = { "dot_sight", "scope_4x", "scope_8x" }; static readonly string[] Marks = { "grip", "support", "muzzle", "eject", "eye" };
        /// <summary>起動の引数 -gun 名前 があれば、その 1 丁だけ。</summary>
        public static string Only() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-gun"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        public static void Run()
        {
            AssetDatabase.Refresh(); var log = new StringBuilder(); int bad = 0; foreach (var dir in Directory.GetDirectories(Art)) { var id = Path.GetFileName(dir); if (!Sights.Contains(id) && (Only() ?? id) == id && File.Exists($"{dir}/{id}.fbx")) bad += Build(id, dir + "/", log); }
            AssetDatabase.SaveAssets(); Directory.CreateDirectory("Preview/guns"); File.WriteAllText(Only() == null ? "Preview/guns/check.txt" : $"Preview/guns/check_{Only()}.txt", log.ToString()); Debug.Log("[gun]\n" + log); if (bad > 0) EditorApplication.Exit(7);
        }
        static void Tex(string p, bool srgb, bool normal)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(p); int most = p.EndsWith("_Mask.png") ? 1024 : 2048; /* 金属・つやの画像は半分で足りる */ if (t.userData == "g2") return; t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = srgb; t.maxTextureSize = most; t.mipmapEnabled = true; t.anisoLevel = 4; t.filterMode = FilterMode.Trilinear; t.streamingMipmaps = true;
            foreach (var pl in new[] { "iPhone", "Standalone" }) { var s = t.GetPlatformTextureSettings(pl); s.overridden = true; s.maxTextureSize = most; s.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(s); } t.userData = "g2"; t.SaveAndReimport();
        }
        static int Build(string id, string dir, StringBuilder log)
        {
            bool sight = Sights.Contains(id); Tex($"{dir}{id}_Albedo.png", true, false); Tex($"{dir}{id}_Normal.png", false, true); Tex($"{dir}{id}_Mask.png", false, false); var mi = (ModelImporter)AssetImporter.GetAtPath($"{dir}{id}.fbx"); if (mi.userData != "g1") { mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.isReadable = false; mi.meshCompression = ModelImporterMeshCompression.Off; mi.userData = "g1"; mi.SaveAndReimport(); }
            Material M(string n, System.Action<Material> f) { var p = $"{dir}{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); } f(m); EditorUtility.SetDirty(m); return m; } Texture2D T(string s) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}{id}_{s}.png");
            var mat = M(id, m => { m.SetTexture("_BaseMap", T("Albedo")); m.SetTexture("_BumpMap", T("Normal")); m.EnableKeyword("_NORMALMAP"); m.SetTexture("_MetallicGlossMap", T("Mask")); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1); m.SetTexture("_OcclusionMap", T("Mask")); m.EnableKeyword("_OCCLUSIONMAP"); m.SetFloat("_OcclusionStrength", 1); m.enableInstancing = true; });
            var root = new GameObject(id); var src = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}{id}.fbx")); PrefabUtility.UnpackPrefabInstance(src, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); foreach (var c in src.GetComponentsInChildren<Transform>().Where(q => q != src.transform).ToList()) { if (c.name == id) continue; c.SetParent(root.transform, true); } Object.DestroyImmediate(src);
            var rs = root.GetComponentsInChildren<MeshRenderer>(); foreach (var r in rs) { r.sharedMaterial = r.name.StartsWith("lens_") ? M(r.name, m => { m.SetColor("_BaseColor", new Color(.05f, .09f, .11f)); m.SetFloat("_Smoothness", .95f); }) : mat; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; }
            var far = rs.FirstOrDefault(r => r.name == "far"); var near = rs.Where(r => r != far).Cast<Renderer>().ToArray(); if (far) { var lg = root.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(.12f, near), new LOD(.004f, new Renderer[] { far }) }); lg.RecalculateBounds(); }
            // 向き・目印・照準線の検査
            Transform F(string n) => root.transform.Find(n); int bad = 0; void P(bool ok, string s) { if (!ok) bad++; log.AppendLine($"{(ok ? "合格" : "不合格")} {id} {s}"); } int Tri(MeshRenderer r) => (int)r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3;
            var b = near[0].bounds; foreach (var r in near) b.Encapsulate(r.bounds); P(b.size.z > b.size.x && b.size.y > b.size.x * .5f, $"大きさ 前後 {b.size.z * 1000:0} 高さ {b.size.y * 1000:0} 幅 {b.size.x * 1000:0} mm"); if (sight) { P(F("mount") && F("eye") && F("lens_rear") && F("lens_front"), "目印とレンズ"); P(F("eye").localPosition.z < F("lens_rear").localPosition.z, "目はレンズの後ろ"); }
            else { P(Marks.All(m => F(m)), "目印 " + string.Join(" ", Marks.Where(m => !F(m)))); P(F("muzzle").localPosition.z > 0 && F("grip").localPosition.magnitude < .001f && F("muzzle").localPosition.y > 0, $"銃口 {F("muzzle").localPosition * 1000:0}"); if (F("sight_rear") && F("sight_front")) { var d = F("sight_front").localPosition - F("sight_rear").localPosition; P(d.z > 0 && Mathf.Abs(Mathf.Atan2(d.y, d.z)) * Mathf.Rad2Deg < .3f && Mathf.Abs(d.x) < 1e-4f, $"照準線 {Mathf.Atan2(d.y, d.z) * Mathf.Rad2Deg:0.000} 度"); } P(b.min.x < -.005f && b.max.x > .005f, "左右"); foreach (var r in near) log.AppendLine($"  {id} 軸 {r.name} {r.transform.localPosition * 1000:0.0} 形の中心 {(root.transform.InverseTransformPoint(r.bounds.center)) * 1000:0.0}"); }
            log.AppendLine($"  部品 {string.Join(" ", near.Select(r => r.name + ":" + Tri((MeshRenderer)r)))} 計 {near.Sum(r => Tri((MeshRenderer)r))} / 遠い形 {(far ? Tri(far) : 0)}"); foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
            var dst = "Assets/_Project/Resources/" + (sight ? "Sights/" : "Guns/"); Directory.CreateDirectory(dst); PrefabUtility.SaveAsPrefabAsset(root, dst + id + ".prefab"); Object.DestroyImmediate(root); return bad;
        }
    }
}
