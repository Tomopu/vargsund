using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vargsund.UI.EditorTools
{
    /// <summary>
    /// 後から足した品物の「調べる」の形。1点ずつ自分の色・凹凸・つやの画像を持つので、肉や野菜も近くで見られる。開いた時だけ読み込む。
    /// 元は Tools/items/bake.py の examine。-executeMethod Vargsund.UI.EditorTools.ExamineMore.Run
    /// </summary>
    public static class ExamineMore
    {
        const string Dir = "Assets/_Project/Art/Examine/More/", Out = "Assets/_Project/Art/Examine/Resources/Examine/";
        [Serializable] class Item { public string id; public float metal; public float[] glass; }

        public static void Run()
        {
            AssetDatabase.Refresh(); int n = 0, tri = 0;
            foreach (var file in Directory.GetFiles(Dir, "*.json").OrderBy(f => f))
            {
                var i = JsonUtility.FromJson<Item>(File.ReadAllText(file)); string at = Dir + i.id;
                var model = (ModelImporter)AssetImporter.GetAtPath(at + ".fbx"); model.materialImportMode = ModelImporterMaterialImportMode.None; model.importAnimation = false; model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.CalculateMikk; model.isReadable = false; model.meshCompression = ModelImporterMeshCompression.Low; model.SaveAndReimport();
                var root = new GameObject(i.id);
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(at + ".fbx").OfType<Mesh>())
                {
                    var o = new GameObject(mesh.name); o.transform.SetParent(root.transform, false); o.AddComponent<MeshFilter>().sharedMesh = mesh; tri += (int)mesh.GetIndexCount(0) / 3; Material m;
                    if (mesh.name == "body") { m = Make(at, false); Use(m, "_BaseMap", at + "_color.png", 0, null); Use(m, "_BumpMap", at + "_normal.png", 1, "_NORMALMAP"); Use(m, "_MetallicGlossMap", at + "_mask.png", 2, "_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1); m.SetFloat("_Cull", i.id == "honey" ? 2 : 0); }      // 葉や箱のふたは薄い1枚なので、裏からも見せる。はちみつは札の裏紙が透けるので片面
                    else if (mesh.name == "label") { m = Make(at + "_label", false); Use(m, "_BaseMap", at + "_label.png", 3, null); Use(m, "_BumpMap", at + "_label_normal.png", 1, "_NORMALMAP"); m.SetColor("_BaseColor", new Color(0.88f, 0.88f, 0.87f)); m.SetFloat("_Metallic", i.metal * 0.7f); m.SetFloat("_Smoothness", i.metal > 0.3f ? 0.52f : i.metal > 0.05f ? 0.46f : 0.34f); }
                    else { m = Make(at + "_glass", true); m.SetColor("_BaseColor", new Color(i.glass[0], i.glass[1], i.glass[2], 0.16f)); m.SetFloat("_Smoothness", 0.95f); m.renderQueue = 3010; o.transform.localScale = new Vector3(0.985f, 1, 0.985f); }      // 軽くしたガラスが、外に貼った札の上へ出ないように
                    o.AddComponent<MeshRenderer>().sharedMaterial = m;
                }
                PrefabUtility.SaveAsPrefabAsset(root, Out + i.id + ".prefab"); UnityEngine.Object.DestroyImmediate(root); n++;
            }
            AssetDatabase.SaveAssets(); Debug.Log($"[Vargsund] examine more 品物={n} 三角形={tri}");
        }

        static Material Make(string at, bool clear)
        {
            string p = at + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            if (clear) { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetFloat("_Metallic", 0); }
            EditorUtility.SetDirty(m); return m;
        }

        /// <param name="kind">0 色、1 凹凸、2 つや、3 札</param>
        static void Use(Material m, string slot, string p, int kind, string word)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(p); if (t == null) throw new FileNotFoundException(p); int most = kind == 3 ? 4096 : 2048; t.textureType = kind == 1 ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = kind is 0 or 3; t.mipmapEnabled = true; t.npotScale = TextureImporterNPOTScale.None; t.maxTextureSize = most; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear;
            var i = t.GetPlatformTextureSettings("iPhone"); i.overridden = true; i.maxTextureSize = most; i.compressionQuality = 100; i.format = kind == 3 ? TextureImporterFormat.ASTC_5x5 : kind == 2 ? TextureImporterFormat.ASTC_8x8 : TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(i); t.SaveAndReimport();
            m.SetTexture(slot, AssetDatabase.LoadAssetAtPath<Texture2D>(p)); if (word != null) m.EnableKeyword(word);
        }
    }
}
