using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.EditorTools
{
    /// <summary>落ちている品物の形と、共通の材質を用意する。-executeMethod Vargsund.EditorTools.LootShapesBuilder.Run</summary>
    public static class LootShapesBuilder
    {
        const string Dir = "Assets/_Project/Art/Loot/", Asset = "Assets/_Project/Resources/LootShapes.asset";

        public static void Run()
        {
            AssetDatabase.Refresh();
            var model = (ModelImporter)AssetImporter.GetAtPath(Dir + "Loot.fbx");
            model.materialImportMode = ModelImporterMaterialImportMode.None; model.importAnimation = false; model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.CalculateMikk; model.isReadable = false; model.SaveAndReimport();
            var color = Picture("color", true, false); var normal = Picture("normal", false, true); var mask = Picture("mask", false, false);
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Loot.mat"); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, Dir + "Loot.mat"); }
            m.SetTexture("_BaseMap", color); m.SetTexture("_BumpMap", normal); m.SetTexture("_MetallicGlossMap", mask); m.SetFloat("_Smoothness", 1);
            m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.enableInstancing = false; EditorUtility.SetDirty(m);
            var s = AssetDatabase.LoadAssetAtPath<LootShapes>(Asset); if (s == null) { s = ScriptableObject.CreateInstance<LootShapes>(); AssetDatabase.CreateAsset(s, Asset); }
            var c = AssetDatabase.LoadAssetAtPath<Material>(Dir + "LootContact.mat"); if (c == null) { c = new Material(Shader.Find("Vargsund/Contact")); AssetDatabase.CreateAsset(c, Dir + "LootContact.mat"); }
            c.SetFloat("_Strength", 0.95f); EditorUtility.SetDirty(c); s.contact = c;
            s.material = m; s.shapes = AssetDatabase.LoadAllAssetsAtPath(Dir + "Loot.fbx").OfType<Mesh>().Select(x => new LootShapes.Shape { id = x.name, mesh = x }).ToArray();
            // 2枚目の画像の品物（弾・照準器）と、実際の銃の遠い形。1枚目に同じ名前があれば入れ替える
            var more = AssetDatabase.LoadAllAssetsAtPath(Dir + "Loot2.fbx").OfType<Mesh>().Select(x => new LootShapes.Shape { id = x.name, mesh = x, material = AssetDatabase.LoadAssetAtPath<Material>(Dir + "Loot2.mat") })
                .Concat(AssetDatabase.LoadAllAssetsAtPath(Dir + "LootGuns.asset").OfType<Mesh>().Where(x => x.vertexCount > 0).Select(x => new LootShapes.Shape { id = x.name, mesh = x, material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Art/Guns/{x.name}/{x.name}.mat") })).ToArray();
            for (int n = 3; System.IO.File.Exists(Dir + $"Loot{n}.fbx"); n++) more = more.Concat(Sheet(n)).ToArray();      // 3枚目から。Tools/items/pack_loot.py が作る
            foreach (var x in more) if (x.material == null) throw new Exception("材質が無い品物: " + x.id);
            s.shapes = s.shapes.Where(a => more.All(b => b.id != a.id)).Concat(more).ToArray();
            EditorUtility.SetDirty(s); AssetDatabase.SaveAssets();
            var missing = Catalog.All.Select(t => t.Id).Except(s.shapes.Select(x => x.id)).ToArray();
            Debug.Log($"[Vargsund] loot shapes={s.shapes.Length} triangles={s.shapes.Sum(x => x.mesh.triangles.Length / 3)} missing={string.Join(",", missing)}");
            if (missing.Length > 0) throw new Exception("形が無い品物: " + string.Join(",", missing));
        }

        static LootShapes.Shape[] Sheet(int n)
        {
            string head = Dir + "Loot" + n; var model = (ModelImporter)AssetImporter.GetAtPath(head + ".fbx");
            model.materialImportMode = ModelImporterMaterialImportMode.None; model.importAnimation = false; model.importNormals = ModelImporterNormals.Import; model.importTangents = ModelImporterTangents.CalculateMikk; model.isReadable = false; model.SaveAndReimport();
            var m = AssetDatabase.LoadAssetAtPath<Material>(head + ".mat"); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, head + ".mat"); }
            m.SetTexture("_BaseMap", Picture($"{n}_color", true, false)); m.SetTexture("_BumpMap", Picture($"{n}_normal", false, true)); m.SetTexture("_MetallicGlossMap", Picture($"{n}_mask", false, false)); m.SetFloat("_Smoothness", 1); m.SetFloat("_Cull", 0); m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICSPECGLOSSMAP"); EditorUtility.SetDirty(m);
            return AssetDatabase.LoadAllAssetsAtPath(head + ".fbx").OfType<Mesh>().Select(x => new LootShapes.Shape { id = x.name, mesh = x, material = m }).ToArray();
        }

        /// <param name="tag">1枚目は color など、3枚目からは 3_color など</param>
        static Texture2D Picture(string tag, bool srgb, bool normal)
        {
            string p = Dir + (char.IsDigit(tag[0]) ? "Loot" : "Loot_") + tag + ".png"; var t = (TextureImporter)AssetImporter.GetAtPath(p);
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = srgb; t.mipmapEnabled = true; t.maxTextureSize = 2048; t.anisoLevel = 4;
            var i = t.GetPlatformTextureSettings("iPhone"); i.overridden = true; i.maxTextureSize = 2048; i.format = TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(i); t.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
    }
}
