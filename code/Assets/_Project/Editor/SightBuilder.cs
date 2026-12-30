using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vargsund.App;

namespace Vargsund.EditorTools
{
    /// <summary>Tools/guns/sights.py で作った照準器と、レールの台をプレハブにする。手前だけ別の画角で描く設定も入れる。</summary>
    public static class SightBuilder
    {
        const string Art = "Assets/_Project/Art/Sights/", Out = "Assets/_Project/Resources/Sights/", Pipe = "Assets/_Project/Settings/Mobile_Renderer.asset";

        public static void Run()
        {
            AssetDatabase.Refresh(); View(); Directory.CreateDirectory(Out);
            foreach (var id in new[] { "dot_sight", "scope_4x", "scope_8x", "rail_base" }) if (File.Exists($"{Art}{id}/{id}.fbx")) Build(id, $"{Art}{id}/");
            AssetDatabase.SaveAssets(); Debug.Log("[Vargsund] sights ok");
        }

        /// <summary>確認用の写しだけで使う。人物の組み立て直しを待たずに、新しい銃を手に持たせる。</summary>
        public static void RunWithGuns()
        {
            Run(); foreach (var who in new[] { "SurvivorM", "SurvivorF" }) foreach (var p in AssetDatabase.FindAssets(who + " t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileNameWithoutExtension(p) == who))
            {
                var g = PrefabUtility.LoadPrefabContents(p); var o = g.GetComponent<Vargsund.Characters.Outfit>(); if (o != null) { foreach (var f in Directory.GetFiles("Assets/_Project/Resources/Guns", "*.prefab")) { var w = AssetDatabase.LoadAssetAtPath<GameObject>(f); o.weapons = o.weapons.Where(q => q.id != w.name).Append(new Vargsund.Characters.Outfit.Weapon { id = w.name, prefab = w }).ToArray(); } PrefabUtility.SaveAsPrefabAsset(g, p); Debug.Log("[照準器] 銃を差し替えた " + p); } PrefabUtility.UnloadPrefabContents(g);
            }
        }

        static void View()
        {
            var d = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Pipe); int near = 1 << WorldLink.NearLayer; d.opaqueLayerMask &= ~near; d.transparentLayerMask &= ~near; d.prepassLayerMask &= ~near;
            foreach (bool glass in new[] { false, true })
            {
                string n = glass ? "NearGlass" : "NearSolid"; if (d.rendererFeatures.Any(f => f != null && f.name == n)) continue; var v = NearView.Make(glass); AssetDatabase.AddObjectToAsset(v, d); AssetDatabase.TryGetGUIDAndLocalFileIdentifier(v, out _, out long id);
                var s = new SerializedObject(d); var l = s.FindProperty("m_RendererFeatures"); var m = s.FindProperty("m_RendererFeatureMap"); int i = l.arraySize; l.arraySize = i + 1; l.GetArrayElementAtIndex(i).objectReferenceValue = v; m.arraySize = i + 1; m.GetArrayElementAtIndex(i).longValue = id; s.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(d);
        }

        static void Tex(string p, bool srgb, bool normal)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(p); int most = p.Contains("/rail_base/") ? 512 : 1024; /* 覗いた画面で見比べて、差の出ない大きさ */ if (t.userData == "s2") return; t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = srgb; t.anisoLevel = 4; t.filterMode = FilterMode.Trilinear;
            foreach (var pl in new[] { "iPhone", "Standalone" }) { var s = t.GetPlatformTextureSettings(pl); s.overridden = true; s.maxTextureSize = most; s.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(s); }
            t.userData = "s2"; t.SaveAndReimport();
        }

        /// <summary>筒の内側を、光を返さない黒にする。艶消しで塗っても、浅い角度では空が映って灰色に光るため、面を分けて別の材質にする。</summary>
        static void Blacken(GameObject root, string id, string dir, Material body, Material black)
        {
            Vector3 eye = root.transform.Find("eye").position; float open = root.transform.Find("lens_rear").GetComponent<MeshRenderer>().bounds.extents.y, front = root.transform.Find("lens_front").GetComponent<MeshRenderer>().bounds.extents.y; float most = Mathf.Max(open, front) + 0.0035f; int all = 0;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                if (f.name.StartsWith("lens_")) continue; var src = f.sharedMesh; var v = src.vertices; var t = src.triangles; var outer = new System.Collections.Generic.List<int>(); var inner = new System.Collections.Generic.List<int>(); var to = f.transform.localToWorldMatrix;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = to.MultiplyPoint3x4(v[t[i]]), b = to.MultiplyPoint3x4(v[t[i + 1]]), c = to.MultiplyPoint3x4(v[t[i + 2]]), n = Vector3.Cross(b - a, c - a).normalized, r = (a + b + c) / 3 - eye; r.z = 0;
                    var list = r.magnitude < most && Vector3.Dot(n, -r.normalized) > 0.55f ? inner : outer; list.Add(t[i]); list.Add(t[i + 1]); list.Add(t[i + 2]);
                }
                if (inner.Count == 0) continue; all += inner.Count / 3; var m = Object.Instantiate(src); m.name = id + "_" + f.name; m.subMeshCount = 2; m.SetTriangles(outer, 0); m.SetTriangles(inner, 1); string p = $"{dir}{id}_{f.name}.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(p);
                if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); m = old; } else AssetDatabase.CreateAsset(m, p);
                f.sharedMesh = m; f.GetComponent<MeshRenderer>().sharedMaterials = new[] { body, black };
            }
            if (all == 0) throw new System.Exception("筒の内側が見つからない: " + id); Debug.Log($"[照準器] {id} 内側の黒い面 {all}");
        }

        static void Build(string id, string dir)
        {
            Tex($"{dir}{id}_Albedo.png", true, false); Tex($"{dir}{id}_Normal.png", false, true); Tex($"{dir}{id}_Mask.png", false, false);
            var mi = (ModelImporter)AssetImporter.GetAtPath($"{dir}{id}.fbx"); mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None; mi.SaveAndReimport();
            Texture2D T(string s) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}{id}_{s}.png");
            Material M(string n, System.Action<Material> f) { string p = $"{dir}{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); } f(m); EditorUtility.SetDirty(m); return m; }
            var body = M(id, m => { m.SetTexture("_BaseMap", T("Albedo")); m.SetTexture("_BumpMap", T("Normal")); m.EnableKeyword("_NORMALMAP"); m.SetTexture("_MetallicGlossMap", T("Mask")); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1); m.SetTexture("_OcclusionMap", T("Mask")); m.EnableKeyword("_OCCLUSIONMAP"); });
            var root = new GameObject(id); var src = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}{id}.fbx"));
            foreach (var c in src.GetComponentsInChildren<Transform>().Where(q => q != src.transform && q.name != id).ToList()) { if (c.name == "far") { Object.DestroyImmediate(c.gameObject); continue; } c.SetParent(root.transform, true); }
            Object.DestroyImmediate(src);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = r.name.StartsWith("lens_") ? M(r.name, m => { m.SetColor("_BaseColor", new Color(0.05f, 0.09f, 0.11f)); m.SetFloat("_Smoothness", 0.95f); }) : body;
            var eye = root.transform.Find("eye"); if (id != "rail_base") { var lens = root.transform.Find("lens_rear"); if (eye == null || lens == null || eye.localPosition.z >= lens.localPosition.z) throw new System.Exception("目かレンズの位置がおかしい: " + id); }
            if (id != "rail_base") Blacken(root, id, dir, body, M("tube_inside", m => { m.shader = Shader.Find("Universal Render Pipeline/Unlit"); m.SetColor("_BaseColor", new Color(0.008f, 0.009f, 0.010f)); }));
            Debug.Log($"[照準器] {id} {string.Join(" ", root.GetComponentsInChildren<MeshFilter>().Select(f => f.name + ":" + f.sharedMesh.GetIndexCount(0) / 3))} 目 {(eye != null ? eye.localPosition * 1000 : Vector3.zero):0}"); PrefabUtility.SaveAsPrefabAsset(root, $"{Out}{id}.prefab"); Object.DestroyImmediate(root);
        }
    }
}
