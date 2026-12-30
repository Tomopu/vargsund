using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Vargsund.Characters;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>服と袋を着けたまま動かし、下の体が布を突き抜けていないかを数えて撮る。</summary>
    public static class OutfitCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/outfit/");
        public static void BuildAndRun() { foreach (var n in (Environment.GetEnvironmentVariable("CHARS") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }

        // twist は、構えたまま横へ動く時に背骨へ掛けるねじり（Motions.cs の Walk と同じ掛け方）
        static readonly (string label, string clip, float t, float twist, string hand)[] Poses =
        {
            ("立つ", "Idle", .5f, 0, null), ("歩く", "Walk", .3f, 0, null), ("走る左", "Run", 0, 0, null), ("走る右", "Run", .366f, 0, null), ("全力", "Sprint", .15f, 0, null), ("しゃがむ", "CrouchIdle", .5f, 0, null), ("しゃがみ歩き", "CrouchWalk", .4f, 0, null),
            ("拳銃", "Pistol_Aim", .5f, 0, "pistol"), ("猟銃", "Rifle_Aim", .5f, 0, "rifle"), ("猟銃ねじり右95", "Rifle_Aim", .5f, 95, "rifle"), ("猟銃ねじり左95", "Rifle_Aim", .5f, -95, "rifle"), ("振る", "Melee2H_Swing", .4f, 0, "bat"), ("拾う", "PickUp", .8f, 0, null), ("片ひざ", "WorkFill", 1f, 0, null), ("座る", "SitIdle", 1f, 0, null)
        };

        static readonly (string look, bool sack, int clothes)[] Looks = { ("ベスト", false, Outfit.Bit("work_vest")), ("ベスト＋袋", true, Outfit.Bit("work_vest")), ("毛織りの上着", false, Outfit.Bit("wool_coat")), ("防水の上着＋帽子＋袋", true, Outfit.Bit("oilskin") | Outfit.Bit("wool_cap")), ("毛織りの上着＋ベスト＋帽子＋袋", true, Outfit.Bit("wool_coat") | Outfit.Bit("work_vest") | Outfit.Bit("wool_cap")), ("手袋＋厚手のズボン＋長靴", false, Outfit.Bit("work_gloves") | Outfit.Bit("thick_trousers") | Outfit.Bit("rubber_boots")), ("古いズボン＋短靴", false, Outfit.Bit("worn_trousers") | Outfit.Bit("worn_shoes")),
            ("防水の上着＋手袋＋古いズボン＋長靴", false, Outfit.Bit("oilskin") | Outfit.Bit("work_gloves") | Outfit.Bit("worn_trousers") | Outfit.Bit("rubber_boots")), ("元のズボン＋長靴", false, Outfit.Bit("rubber_boots")) };
        /// <summary>LOOKS に番号を並べると、その姿だけを調べる（例 "5 6 7 8"）。</summary>
        static bool Skip(string look) { var w = Environment.GetEnvironmentVariable("LOOKS"); return !string.IsNullOrEmpty(w) && !w.Split(' ').Contains(Array.FindIndex(Looks, x => x.look == look).ToString()); }

        public static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false;
            RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); Physics.queriesHitBackfaces = true; var csv = new System.Text.StringBuilder("人物,姿,姿勢,調べた点,突き抜けた点,最大の深さmm\n");
            foreach (var n in new[] { "SurvivorM", "SurvivorF" }) foreach (var (look, sack, clothes) in Looks)
            { if (Skip(look)) continue;
                List<(string part, int v)> under = null;
                foreach (var p in Poses)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; g.GetComponent<Outfit>().Show(p.hand, null, null, sack ? "canvas_bag" : null, clothes);
                    if (under == null) { var still0 = Bake(g, out var body0, out var cloth0); under = Covered(body0, cloth0); UnityEngine.Object.DestroyImmediate(still0); }
                    var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{p.clip}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var graph = PlayableGraph.Create(); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var play = AnimationClipPlayable.Create(graph, clip); AnimationPlayableOutput.Create(graph, "o", an).SetSourcePlayable(play); play.SetTime(p.t); play.SetTime(p.t); graph.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    if (p.twist != 0) foreach (var h in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }) { var s = an.GetBoneTransform(h); s.rotation = Quaternion.AngleAxis(p.twist / 3, Vector3.up) * s.rotation; }
                    var still = Bake(g, out var body, out var cloth); int bad = 0; float deep = 0; foreach (var (part, v) in under) { var q = body[part]; float d = Poke(q.t.TransformPoint(q.v[v]), q.t.TransformDirection(q.n[v]).normalized, cloth); if (d > .0015f) { bad++; deep = Mathf.Max(deep, d); } }
                    csv.AppendLine($"{n},{look},{p.label},{under.Count},{bad},{deep * 1000:F1}");
                    foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.enabled = false; var at = new Vector3(0, p.label.StartsWith("しゃ") || p.label is "拾う" or "片ひざ" or "座る" ? .72f : 1.12f, 0); int k = 0;
                    foreach (var dir in new[] { new Vector3(.5f, .12f, 1), new Vector3(-.7f, .2f, -1) }) { cam.fieldOfView = 25; cam.transform.position = at + dir.normalized * 3.1f; cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Out}{n}_{Array.FindIndex(Looks, x => x.look == look)}_{Array.IndexOf(Poses, p):00}_{k++}.png", 380, 440); }
                    graph.Destroy(); UnityEngine.Object.DestroyImmediate(still); UnityEngine.Object.DestroyImmediate(g);
                }
            }
            File.WriteAllText(Out + "outfit.csv", csv.ToString()); Physics.queriesHitBackfaces = false; Debug.Log("[服] 検査 完了");
        }

        /// <summary>上着の袖：深く曲げたひじを4方向から寄って撮り、着替えの組み合わせで必ず1着だけ出ることも調べる。</summary>
        public static void Elbows()
        {
            foreach (var n in (Environment.GetEnvironmentVariable("CHARS") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Directory.CreateDirectory(Out);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); int wrong = 0, tried = 0;
            foreach (var n in new[] { "SurvivorM", "SurvivorF" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab"); { var g = UnityEngine.Object.Instantiate(prefab); var o = g.GetComponent<Outfit>(); int[] looks = { 0, 1, 2, 4, 3, 5, 10, 2, 4, 0, 13 }; foreach (int c in looks) { o.Show(null, null, null, null, c); int coats = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(r => r.enabled && (r.name.EndsWith("_wool_coat") || r.name.EndsWith("_oilskin"))), vests = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(r => r.enabled && r.name.Contains("work_vest")); tried++; if (coats != ((c & 6) != 0 ? 1 : 0) || vests != (c & 1)) wrong++; } UnityEngine.Object.DestroyImmediate(g); }
                for (int k = 0; k < 2; k++) for (int q = 0; q < 4; q++)
                {
                    var (clipName, t) = new[] { ("Rifle_Ready", .5f), ("Rifle_Aim", .5f), ("Rifle_Reload", 1.97f), ("DeathBack", .5f) }[q]; var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab); var an = g.GetComponent<Animator>(); an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; g.GetComponent<Outfit>().Show("rifle", null, null, null, Outfit.Bit(k == 0 ? "wool_coat" : "oilskin"));
                    var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{clipName}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var graph = PlayableGraph.Create(); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var play = AnimationClipPlayable.Create(graph, clip); AnimationPlayableOutput.Create(graph, "o", an).SetSourcePlayable(play); play.SetTime(t); play.SetTime(t); graph.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var elbow = CharacterBuilder.Bones(g)["R Forearm"].position; var still = CharacterPreview.Freeze(g); int s = 0; foreach (var d in new[] { new Vector3(1, .1f, .2f), new Vector3(.4f, .1f, -1), new Vector3(.6f, -.5f, .8f) }) { cam.fieldOfView = 26; cam.transform.position = elbow + d.normalized * 1.5f; cam.transform.LookAt(elbow); CharacterPreview.Save(cam, $"{Out}elbow_{n}_{k}{q}{s++}.png", 300, 300); } graph.Destroy(); UnityEngine.Object.DestroyImmediate(still); UnityEngine.Object.DestroyImmediate(g);
                }
            }
            Debug.Log($"[服] 着替え {tried} 通り、上着とベストの数が合わない {wrong}"); EditorApplication.Exit(0);
        }

        /// <summary>遊ぶ時と同じ、後ろ 3.5m・肩越しのカメラで、世界の中の背中を撮る。</summary>
        public static void Behind()
        {
            foreach (var n in (Environment.GetEnvironmentVariable("CHARS") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Directory.CreateDirectory(Out);
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/World.unity"); var w = UnityEngine.Object.FindFirstObjectByType<Vargsund.World.WorldEnvironment>(); var cam = CharacterPreview.Cam(); cam.farClipPlane = 900; cam.nearClipPlane = .08f; w.Snap(10.5f, Vargsund.World.Weather.Overcast); var at = new Vector3(2, 5.53f, -45);
            foreach (var n in new[] { "SurvivorM", "SurvivorF" }) for (int k = 0; k < 3; k++) for (int q = 0; q < 3; q++)
            {
                var (clipName, t) = new[] { ("Idle", .5f), ("Run", .1f), ("CrouchWalk", .4f) }[q]; var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                g.GetComponent<Outfit>().Show(null, null, null, null, k == 0 ? Outfit.Bit("wool_coat") : k == 1 ? Outfit.Bit("oilskin") : Outfit.Bit("wool_coat") | Outfit.Bit("work_vest") | Outfit.Bit("wool_cap"));
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{clipName}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var graph = PlayableGraph.Create(); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var play = AnimationClipPlayable.Create(graph, clip); AnimationPlayableOutput.Create(graph, "o", an).SetSourcePlayable(play); play.SetTime(t); play.SetTime(t); graph.Evaluate(0); g.transform.SetPositionAndRotation(at, Quaternion.identity);
                var still = CharacterPreview.Freeze(g); cam.fieldOfView = 34; cam.transform.position = at + new Vector3(.55f, 1.7f, -3.45f); cam.transform.LookAt(at + new Vector3(.08f, 1.02f, 0)); CharacterPreview.Save(cam, $"{Out}behind_{n}_{k}{q}.png", 520, 640); graph.Destroy(); UnityEngine.Object.DestroyImmediate(still); UnityEngine.Object.DestroyImmediate(g);
            }
            EditorApplication.Exit(0);
        }

        sealed class Skin { public Transform t; public Vector3[] v, n; }
        static GameObject Bake(GameObject g, out Dictionary<string, Skin> body, out List<Collider> cloth)
        {
            body = new Dictionary<string, Skin>(); cloth = new List<Collider>(); var o = new GameObject("still");
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.enabled) continue; var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; r.BakeMesh(m, true); var q = new GameObject(r.name); q.transform.SetParent(o.transform); q.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); q.AddComponent<MeshFilter>().sharedMesh = m; q.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                if (r.name.Contains("_Wear_") && !r.name.Contains("canvas_bag") && !r.name.Contains("cap") && r.name.Split('_').Length > 2) { var c = q.AddComponent<MeshCollider>(); c.sharedMesh = m; cloth.Add(c); } else if (r.name.Contains("_Body_")) body[r.name] = new Skin { t = q.transform, v = m.vertices, n = m.normals };
            }
            Physics.SyncTransforms(); return o;
        }
        static bool Hit(List<Collider> cloth, Vector3 at, Vector3 dir, float far, out float d) { d = far; bool any = false; foreach (var c in cloth) if (c.Raycast(new Ray(at, dir), out var h, d)) { d = h.distance; any = true; } return any; }
        /// <summary>基本の姿勢で、布のすぐ下にある点。</summary>
        static List<(string, int)> Covered(Dictionary<string, Skin> body, List<Collider> cloth)
        {
            var L = new List<(string, int)>(); foreach (var (k, q) in body) for (int i = 0; i < q.v.Length; i++) if (Hit(cloth, q.t.TransformPoint(q.v[i]), q.t.TransformDirection(q.n[i]).normalized, .035f, out _)) L.Add((k, i)); return L;
        }
        /// <summary>布の外へ出た深さ。外向きに布が無く、すぐ内側に布がある時だけ数える。</summary>
        static float Poke(Vector3 at, Vector3 n, List<Collider> cloth) => Hit(cloth, at, n, .05f, out _) ? 0 : Hit(cloth, at, -n, .03f, out float d) ? d : 0;
    }
}
