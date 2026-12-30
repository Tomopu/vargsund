using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vargsund.UI.EditorTools
{
    /// <summary>
    /// 地面に置く品物の2枚目の共通画像（弾・照準器）の材質と、床に寝かせた銃の形を用意する。銃は世界の銃の遠い形と材質をそのまま使う。
    /// -executeMethod Vargsund.UI.EditorTools.LootMore.Run
    /// </summary>
    public static class LootMore
    {
        const string Dir = "Assets/_Project/Art/Loot/"; public const string GunFile = Dir + "LootGuns.asset";
        static readonly string[] guns = { "pistol", "rifle", "assault_ak", "pistol_45", "revolver" };

        public static void Run()
        {
            AssetDatabase.Refresh(); var model = (ModelImporter)AssetImporter.GetAtPath(Dir + "Loot2.fbx"); model.materialImportMode = ModelImporterMaterialImportMode.None; model.importAnimation = false; model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.CalculateMikk; model.isReadable = false; model.SaveAndReimport();
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Loot2.mat"); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, Dir + "Loot2.mat"); }
            m.SetTexture("_BaseMap", Picture("color", true, false)); m.SetTexture("_BumpMap", Picture("normal", false, true)); m.SetTexture("_MetallicGlossMap", Picture("mask", false, false)); m.SetFloat("_Smoothness", 1); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICSPECGLOSSMAP"); EditorUtility.SetDirty(m);
            if (AssetDatabase.LoadMainAssetAtPath(GunFile) == null) AssetDatabase.CreateAsset(new Mesh(), GunFile);      // 入れ物。中の銃の名前が、ファイルの名前に変わらないように
            var had = AssetDatabase.LoadAllAssetsAtPath(GunFile).OfType<Mesh>().ToDictionary(x => x.name); int n = 0;
            foreach (var id in guns)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Resources/Guns/{id}.prefab"); var far = prefab.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == "far"); if (far == null) { Debug.LogError("[Vargsund] 遠い形が無い: " + id); continue; }
                var made = Lay(far.sharedMesh, prefab.transform.worldToLocalMatrix * far.transform.localToWorldMatrix); made.name = id; n++;
                if (had.TryGetValue(id, out var old)) { EditorUtility.CopySerialized(made, old); Object.DestroyImmediate(made); EditorUtility.SetDirty(old); } else AssetDatabase.AddObjectToAsset(made, GunFile);
            }
            AssetDatabase.SaveAssets(); Debug.Log($"[Vargsund] loot2 形={AssetDatabase.LoadAllAssetsAtPath(Dir + "Loot2.fbx").OfType<Mesh>().Count()} 銃={n} {string.Join(" / ", AssetDatabase.LoadAllAssetsAtPath(GunFile).OfType<Mesh>().Select(x => x.name + " " + x.bounds.size.ToString("F3") + " " + x.triangles.Length / 3))}");
        }

        /// <summary>立っている銃を右の面を上にして寝かせ、一番低い所を床に合わせる。真ん中が原点。</summary>
        static Mesh Lay(Mesh from, Matrix4x4 place)
        {
            var all = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90)) * place; var turn = all.inverse.transpose; var v = from.vertices.Select(p => all.MultiplyPoint3x4(p)).ToArray(); var lo = v.Aggregate(Vector3.Min); var hi = v.Aggregate(Vector3.Max); var off = new Vector3((lo.x + hi.x) / 2, lo.y, (lo.z + hi.z) / 2);
            var m = new Mesh { indexFormat = from.indexFormat, vertices = v.Select(p => p - off).ToArray(), normals = from.normals.Select(q => turn.MultiplyVector(q).normalized).ToArray(), uv = from.uv, triangles = from.triangles };
            m.tangents = from.tangents.Select(t => { var q = all.MultiplyVector(t).normalized; return new Vector4(q.x, q.y, q.z, t.w); }).ToArray(); m.RecalculateBounds(); return m;
        }

        static Texture2D Picture(string tag, bool srgb, bool normal)
        {
            string p = Dir + $"Loot2_{tag}.png"; var t = (TextureImporter)AssetImporter.GetAtPath(p); t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = srgb; t.mipmapEnabled = true; t.maxTextureSize = 1024; t.anisoLevel = 4;
            var i = t.GetPlatformTextureSettings("iPhone"); i.overridden = true; i.maxTextureSize = 1024; i.format = TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(i); t.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
    }
}
