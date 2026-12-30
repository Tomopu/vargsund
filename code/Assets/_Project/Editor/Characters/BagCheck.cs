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
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>背負い袋が背中と肩に載っているかを、服と姿勢ごとに測って撮る。すき間は、袋の背当ての面から服の面まで（負はめり込み）。</summary>
    public static class BagCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/bag/");
        public static readonly (string label, int clothes)[] Looks = { ("シャツ", 0), ("ベスト", Outfit.Bit("work_vest")), ("毛織り", Outfit.Bit("wool_coat")), ("雨具", Outfit.Bit("oilskin")), ("毛織り＋ベスト", Outfit.Bit("wool_coat") | Outfit.Bit("work_vest")), ("雨具＋ベスト", Outfit.Bit("oilskin") | Outfit.Bit("work_vest")) };
        static readonly (string label, string clip, float t)[] Poses = { ("立つ", "Idle", .5f), ("歩く", "Walk", .3f), ("走る", "Run", .1f), ("全力", "Sprint", .15f), ("しゃがむ", "CrouchIdle", .5f), ("構える", "gun", 0), ("越える", "Vault", .4f) };
        static string[] Names => (Environment.GetEnvironmentVariable("CHARS") ?? "SurvivorM SurvivorF").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        public static void Run() { Check(); EditorApplication.Exit(0); }
        public static void BuildAndRun() { WeaponSetup.Build(); foreach (var n in Names) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }

        static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f);
            var csv = new System.Text.StringBuilder("人物,服,姿勢,背当て すき間mm 最小,中央,9割の点,上の段の中央,15mm以下の割合%,肩ひも 肩の上mm 中央,最大,前の中央,最大\n");
            foreach (var n in Names) foreach (var (look, clothes) in Looks) foreach (var p in Poses)
            {
                var g = Pose(n, p.clip, p.t, clothes); var (pad, top, over, front) = Measure(g); string Mm(float x) => (x * 1000).ToString("F0");
                csv.AppendLine($"{n},{look},{p.label},{Mm(At(pad, 0))},{Mm(At(pad, .5f))},{Mm(At(pad, .9f))},{Mm(At(top, .5f))},{(pad.Count == 0 ? 0 : 100f * pad.Count(x => x <= .015f) / pad.Count):F0},{Mm(At(over, .5f))},{Mm(At(over, 1))},{Mm(At(front, .5f))},{Mm(At(front, 1))}");
                var spine = CharacterBuilder.Bones(g)["Spine2"].position; var still = CharacterPreview.Freeze(g); int k = 0; foreach (var d in new[] { new Vector3(-1, .08f, -.12f), new Vector3(1, .08f, -.12f), new Vector3(.12f, .25f, -1) }) { cam.nearClipPlane = .05f; cam.fieldOfView = 26; cam.transform.position = spine + d.normalized * 2.1f; cam.transform.LookAt(spine); CharacterPreview.Save(cam, $"{Out}{n}_{look}_{p.label}_{k++}.png", 420, 420); }
                Object.DestroyImmediate(still); Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "bag.csv", csv.ToString()); Debug.Log("[袋] 検査 完了");
        }
        static float At(List<float> v, float q) => v.Count == 0 ? 0 : v.OrderBy(x => x).ElementAt(Mathf.Min(v.Count - 1, (int)(q * v.Count)));

        static GameObject Pose(string n, string clip, float t, int clothes)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; g.GetComponent<Outfit>().Show(clip == "gun" ? "pistol" : null, null, null, "canvas_bag", clothes);
            if (clip == "gun") { an.Rebind(); an.SetInteger("Weapon", 3); an.SetInteger("WeaponKind", 1); an.SetBool("Aim", true); var h = g.GetComponent<GunHands>(); h.Look = Quaternion.identity; for (float s = 0; s < 1.5f; s += 1 / 60f) { an.Update(1 / 60f); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(1 / 60f); } }
            else { an.runtimeAnimatorController = null; var c = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{clip}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var gr = PlayableGraph.Create(); gr.SetTimeUpdateMode(DirectorUpdateMode.Manual); var q = AnimationClipPlayable.Create(gr, c); AnimationPlayableOutput.Create(gr, "o", an).SetSourcePlayable(q); q.SetTime(t); q.SetTime(t); gr.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); gr.Destroy(); }
            foreach (var x in g.GetComponents<ForearmTwist>()) x.Solve(); if (g.TryGetComponent<ShoulderTwist>(out var st)) st.Solve(); if (g.TryGetComponent<BagRide>(out var ride)) ride.Solve(); return g;
        }

        /// <summary>背当て全体・その上の段・肩の上のひも・胸側のひもの、すき間。</summary>
        public static (List<float> pad, List<float> top, List<float> over, List<float> front) Measure(GameObject g)
        {
            var made = new List<GameObject>(); var cloth = new List<MeshCollider>(); Mesh strap = null; Transform strapAt = null; bool back = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            MeshCollider Solid(Mesh m, Transform at) { var o = new GameObject("c"); o.transform.SetPositionAndRotation(at.position, at.rotation); var c = o.AddComponent<MeshCollider>(); c.sharedMesh = m; made.Add(o); return c; }
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (!r.enabled || !r.gameObject.activeInHierarchy || r.name.StartsWith("Close_") || r.name.Contains("LOD1") || r.name.Contains("LOD2") || r.name.Contains("_Head_")) continue; var m = new Mesh(); r.BakeMesh(m, true); if (r.name.Contains("canvas_bag")) { strap = m; strapAt = r.transform; } else cloth.Add(Solid(m, r.transform)); }
            var bag = g.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "canvas_bag" && t.GetComponentInChildren<MeshFilter>() != null); var pad = new List<float>(); var top = new List<float>();
            if (bag != null)
            {
                var sack = bag.GetComponentsInChildren<MeshFilter>().Select(f => { var c = Solid(f.sharedMesh, f.transform); c.transform.localScale = f.transform.lossyScale; return c; }).ToArray(); Physics.SyncTransforms(); var bd = new Bounds(Vector3.zero, Vector3.zero); foreach (var f in bag.GetComponentsInChildren<MeshFilter>()) foreach (var v in f.sharedMesh.vertices) bd.Encapsulate(bag.InverseTransformPoint(f.transform.TransformPoint(v))); float x1 = bd.extents.x * .62f;
                for (int i = 0; i <= 8; i++) for (int j = 0; j <= 10; j++)
                {
                    float x = Mathf.Lerp(-x1, x1, i / 8f), y = Mathf.Lerp(bd.min.y + bd.size.y * .12f, bd.max.y - .11f, j / 10f); var from = bag.TransformPoint(new Vector3(x, y, .30f)); float face = 9; foreach (var c in sack) if (c.Raycast(new Ray(from, -bag.forward), out var h, .6f)) face = Mathf.Min(face, h.distance); if (face > 8) continue;
                    var rear = bag.TransformPoint(new Vector3(x, y, -.45f)); float skin = 9; foreach (var c in cloth) if (c.Raycast(new Ray(rear, bag.forward), out var h, .9f)) skin = Mathf.Min(skin, h.distance); if (skin > 8) continue; float gap = skin - (.75f - face); pad.Add(gap); if (j >= 9) top.Add(gap);
                }
            }
            var over = new List<float>(); var front = new List<float>(); Physics.SyncTransforms();
            if (strap != null)
            {
                var v = strap.vertices; var nrm = strap.normals; float hi = v.Max(q => strapAt.TransformPoint(q).y); var chest = CharacterBuilder.Bones(g)["Spine2"]; var ahead = g.GetComponent<Outfit>().bag.forward;
                for (int i = 0; i < v.Length; i++) { Vector3 w = strapAt.TransformPoint(v[i]), d = strapAt.TransformDirection(nrm[i]).normalized; float best = 9; foreach (var c in cloth) if (c.Raycast(new Ray(w + d * .03f, -d), out var h, .16f)) best = Mathf.Min(best, h.distance - .03f); if (best > 8) continue; bool up = (w - chest.position).y > (hi - chest.position.y) - .05f; if (up) over.Add(best); else if (Vector3.Dot(w - chest.position, ahead) > .03f) front.Add(best); }
            }
            foreach (var o in made) Object.DestroyImmediate(o); Physics.queriesHitBackfaces = back; return (pad, top, over, front);
        }
    }
}
