using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vargsund.UI.EditorTools
{
    /// <summary>「調べる」で見せる品物を組み立てる。1点ずつ別にしまい、開いた時だけ読み込む。-executeMethod Vargsund.UI.EditorTools.ExamineBuilder.Run</summary>
    public static class ExamineBuilder
    {
        const string Dir = "Assets/_Project/Art/Examine/", Out = Dir + "Resources/Examine/";
        [Serializable] class Item { public string id; public float size, metal; public float[] glass, liquid; }
        [Serializable] class Sheet { public Item[] items; }

        public static void Run()
        {
            AssetDatabase.Refresh(); Directory.CreateDirectory(Out); AssetDatabase.Refresh(); var model = (ModelImporter)AssetImporter.GetAtPath(Dir + "Examine.fbx"); model.materialImportMode = ModelImporterMaterialImportMode.None; model.importAnimation = false; model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.None; model.isReadable = false; model.meshCompression = ModelImporterMeshCompression.Medium; model.SaveAndReimport();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(Dir + "Examine.fbx").OfType<Mesh>().ToDictionary(m => m.name); var body = Make("Examine", false); body.SetTexture("_BaseMap", Picture(Dir + "Examine_color.png", true, 2048)); body.SetTexture("_MetallicGlossMap", Picture(Dir + "Examine_mask.png", false, 2048)); body.SetFloat("_Smoothness", 1); body.EnableKeyword("_METALLICSPECGLOSSMAP"); int n = 0;
            foreach (var i in JsonUtility.FromJson<Sheet>(File.ReadAllText(Dir + "examine.json")).items)
            {
                var root = new GameObject(i.id);
                void Part(string tag, Material m) { if (!mesh.TryGetValue(i.id + "_" + tag, out var g)) return; var o = new GameObject(tag); o.transform.SetParent(root.transform, false); o.AddComponent<MeshFilter>().sharedMesh = g; o.AddComponent<MeshRenderer>().sharedMaterial = m; }
                Part("body", body); if (mesh.ContainsKey(i.id + "_label")) { var l = Make(i.id + "_label", false); l.SetTexture("_BaseMap", Picture(Dir + i.id + "_label.png", true, 4096)); l.SetColor("_BaseColor", new Color(0.88f, 0.88f, 0.87f)); l.SetFloat("_Metallic", i.metal * 0.7f); l.SetFloat("_Smoothness", i.metal > 0.3f ? 0.52f : 0.34f); Part("label", l); }
                Color C(float[] c, float a) => new Color(Mathf.LinearToGammaSpace(c[0]), Mathf.LinearToGammaSpace(c[1]), Mathf.LinearToGammaSpace(c[2]), a);
                if (mesh.ContainsKey(i.id + "_liquid")) { var l = Make(i.id + "_liquid", true); l.SetColor("_BaseColor", C(i.liquid, 0.5f)); l.SetFloat("_Smoothness", 0.9f); l.renderQueue = 3000; Part("liquid", l); }
                if (mesh.ContainsKey(i.id + "_glass")) { var g = Make(i.id + "_glass", true); g.SetColor("_BaseColor", C(i.glass, i.id == "charcoal" ? 0.13f : 0.26f)); g.SetFloat("_Smoothness", 0.93f); g.renderQueue = 3010; Part("glass", g); }
                PrefabUtility.SaveAsPrefabAsset(root, Out + i.id + ".prefab"); UnityEngine.Object.DestroyImmediate(root); n++;
            }
            AssetDatabase.SaveAssets(); Debug.Log($"[Vargsund] examine 品物={n} 三角形={mesh.Values.Sum(m => m.triangles.Length / 3)}");
        }

        static Material Make(string name, bool clear)
        {
            string p = Dir + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            if (clear) { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetFloat("_Metallic", 0); }
            EditorUtility.SetDirty(m); return m;
        }

        static Texture2D Picture(string p, bool srgb, int most)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(p); t.textureType = TextureImporterType.Default; t.sRGBTexture = srgb; t.mipmapEnabled = true; t.npotScale = TextureImporterNPOTScale.None; t.maxTextureSize = most; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear;
            var i = t.GetPlatformTextureSettings("iPhone"); i.overridden = true; i.maxTextureSize = most; i.compressionQuality = 100; i.format = p.EndsWith("_label.png") && !p.Contains("soda") ? TextureImporterFormat.ASTC_5x5 : p.EndsWith("_mask.png") ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(i); t.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
    }
}
