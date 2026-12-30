using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Vargsund.Characters;
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>近接用の手と袖（Tools/characters/hand_bake.py）を取り込み、体と同じ骨に付ける。</summary>
    public static class CloseSetup
    {
        static string Folder(string who) => $"{CharacterPostprocessor.Root}{who}/Close/";

        static void Publish(string who)
        {
            string from = Path.GetFullPath($"Tools/characters/work/stage_close/{who}/"), to = Folder(who); if (!File.Exists(from + "ready")) return;
            Directory.CreateDirectory(to); foreach (var p in Directory.GetFiles(from)) if (!p.EndsWith("_raw.png") && (p.EndsWith(".png") || p.EndsWith(".fbx"))) File.Copy(p, to + Path.GetFileName(p), true); File.Delete(from + "ready"); AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var p in Directory.GetFiles(to, "*.png"))
            {
                var t = (TextureImporter)AssetImporter.GetAtPath(p); bool normal = p.EndsWith("_Normal.png"), mask = p.EndsWith("_Mask.png"); t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = !normal && !mask; t.maxTextureSize = 2048; t.mipmapEnabled = true; t.streamingMipmaps = true; t.anisoLevel = 8; t.alphaSource = mask ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                foreach (var os in new[] { "iPhone", "Standalone" }) { var s = t.GetPlatformTextureSettings(os); s.overridden = os == "iPhone"; s.maxTextureSize = 2048; s.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6; if (os == "iPhone") t.SetPlatformTextureSettings(s); } t.SaveAndReimport();
            }
            var m = (ModelImporter)AssetImporter.GetAtPath(to + "close.fbx"); m.animationType = ModelImporterAnimationType.Generic; m.avatarSetup = ModelImporterAvatarSetup.NoAvatar; m.importAnimation = false; m.materialImportMode = ModelImporterMaterialImportMode.None; m.importTangents = ModelImporterTangents.CalculateMikk; m.importNormals = ModelImporterNormals.Import; m.optimizeGameObjects = false; m.meshCompression = ModelImporterMeshCompression.Off; m.skinWeights = ModelImporterSkinWeights.Standard; m.SaveAndReimport();
        }

        static Material Mat(string who, string kind)
        {
            string d = Folder(who); var m = AssetDatabase.LoadAssetAtPath<Material>($"{d}{kind}.mat"); if (!m) { m = new Material(Shader.Find("Vargsund/Character")); AssetDatabase.CreateAsset(m, $"{d}{kind}.mat"); }
            Texture2D T(string s) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{d}{kind}_{s}.png"); m.shader = Shader.Find("Vargsund/Character"); m.SetTexture("_BaseMap", T("Albedo")); m.SetTexture("_BumpMap", T("Normal")); m.SetTexture("_MaskMap", T("Mask")); bool skin = kind == "Skin";
            // きめや織り目は 2048 の画像に入っているので、繰り返しの細部は使わない
            m.SetFloat("_SkinDetail", 0); m.SetFloat("_ClothDetail", 0); m.SetFloat("_Scatter", skin ? .75f : 0); m.SetColor("_ScatterColor", new Color(.85f, .22f, .12f)); m.SetFloat("_Cutout", 0); m.DisableKeyword("_CUTOUT"); m.SetFloat("_Head", 0); m.DisableKeyword("_HEAD"); m.SetFloat("_Cull", skin || kind == "Glove" ? 2 : 0); m.SetFloat("_AlphaToMask", 0); m.renderQueue = 2000; EditorUtility.SetDirty(m); return m;
        }

        public static void Attach(GameObject g, Dictionary<string, Transform> b, Outfit o)
        {
            string who = g.name.StartsWith("SurvivorF") ? "SurvivorF" : "SurvivorM"; Publish(who); var src = AssetDatabase.LoadAssetAtPath<GameObject>(Folder(who) + "close.fbx"); if (src == null) { Debug.LogWarning("[近接の手] まだ無い " + who); return; }
            var all = g.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(x => x.Key, x => x.First()); var temp = Object.Instantiate(src); var list = new List<Outfit.Close>();
            foreach (var r in temp.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string kind = r.name.Split('_')[1]; var q = new GameObject(r.name) { layer = g.layer }; q.transform.SetParent(g.transform, false); var s = q.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = r.sharedMesh; s.bones = r.bones.Select(x => all.TryGetValue(x.name, out var y) ? y : x.name.Contains("ForeTwist") && all.TryGetValue(x.name[..x.name.IndexOf("ForeTwist", StringComparison.Ordinal)] + "Forearm", out var z) ? z : throw new Exception("骨が無い " + x.name)).ToArray(); s.rootBone = b[r.name.EndsWith("_L") ? "L Hand" : "R Hand"];
                s.sharedMaterial = Mat(who, kind); s.localBounds = new Bounds(Vector3.zero, Vector3.one * .7f); s.quality = SkinQuality.Bone4; s.updateWhenOffscreen = false; s.skinnedMotionVectors = false; s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; s.enabled = false; list.Add(new Outfit.Close { shape = s, kind = kind });
            }
            Object.DestroyImmediate(temp); if (list.Count < 12) throw new Exception($"[近接の手] {who} の部品が足りない（{list.Count}）"); o.close = list.ToArray(); Debug.Log($"[近接の手] {who} {list.Count} 部品、{string.Join(" ", list.Select(x => $"{x.shape.name}:{x.shape.sharedMesh.triangles.Length / 3}"))}");
        }
    }
}
