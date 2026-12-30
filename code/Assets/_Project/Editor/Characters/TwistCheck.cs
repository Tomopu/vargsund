using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vargsund.Characters;
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>手首を前腕の軸で回した時に、前腕の筒が細くつぶれないかを測る。太さは、元の姿勢の同じ所に対する割合。</summary>
    public static class TwistCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/twist/");
        public static void Run() { Check(); EditorApplication.Exit(0); }
        public static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f);
            var csv = new System.Text.StringBuilder("人物,形,回す角度,最も細い所の太さ%,その場所（手首からcm）\n");
            foreach (var n in new[] { "SurvivorM", "SurvivorF" }) foreach (var (look, clothes, near) in new[] { ("素手", 0, false), ("手袋", Outfit.Bit("work_gloves"), false), ("毛織り", Outfit.Bit("wool_coat"), false), ("防水", Outfit.Bit("oilskin"), false), ("近接 素手", 0, true), ("近接 毛織り", Outfit.Bit("wool_coat"), true) })
            {
                Dictionary<int, float> flat = null;
                foreach (float turn in new[] { 0f, -80f, 80f, 120f })
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var o = g.GetComponent<Outfit>(); o.Show(null, null, null, null, clothes); if (near) { o.ShowCloseHands(true); if (!o.CloseHands) { Object.DestroyImmediate(g); continue; } }
                    var h = g.GetComponent<GunHands>(); Transform fore = h.right[1], hand = h.right[2]; var axis = (hand.position - fore.position).normalized; hand.rotation = Quaternion.AngleAxis(turn, axis) * hand.rotation; foreach (var t in g.GetComponents<ForearmTwist>()) t.Solve();
                    var now = Rings(g, fore.position, hand.position, near); if (turn == 0) flat = now; else { float worst = 9; int at = 0; foreach (var (k, v) in now) if (flat.TryGetValue(k, out float f) && f > .005f && v / f < worst) { worst = v / f; at = k; } csv.AppendLine($"{n},{look},{turn:F0},{worst * 100:F0},{at}"); }
                    if (turn is 0 or 120) { foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (near && !r.name.StartsWith("Close_")) r.enabled = false; var still = Freeze(g); var c = Vector3.Lerp(fore.position, hand.position, .8f); cam.fieldOfView = 30; cam.nearClipPlane = .05f; cam.transform.position = c + new Vector3(.45f, .1f, .75f).normalized * .8f; cam.transform.LookAt(c); CharacterPreview.Save(cam, $"{Out}{n}_{look}_{turn:F0}.png", 700, 600); Object.DestroyImmediate(still); }
                    Object.DestroyImmediate(g);
                }
            }
            File.WriteAllText(Out + "twist.csv", csv.ToString()); Debug.Log("[ねじれ] 検査 完了");
        }
        /// <summary>前腕に沿って1cmごとに、軸からの平均の距離を出す。</summary>
        static Dictionary<int, float> Rings(GameObject g, Vector3 elbow, Vector3 wrist, bool near)
        {
            var sum = new Dictionary<int, (float, int)>(); var d = (wrist - elbow).normalized; float L = Vector3.Distance(elbow, wrist);
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.enabled || r.name.StartsWith("Close_") != near || r.name.EndsWith("_L")) continue; var m = new Mesh(); r.BakeMesh(m, true);
                foreach (var v in m.vertices) { var p = r.transform.TransformPoint(v); float t = Vector3.Dot(p - elbow, d); if (t < L * .25f || t > L + .015f) continue; float q = (p - elbow - d * t).magnitude; if (q > .10f) continue; int k = Mathf.RoundToInt((L - t) * 100); var (a, c) = sum.TryGetValue(k, out var x) ? x : (0, 0); sum[k] = (a + q, c + 1); } Object.DestroyImmediate(m);
            }
            return sum.Where(x => x.Value.Item2 >= 6).ToDictionary(x => x.Key, x => x.Value.Item1 / x.Value.Item2);
        }
        static GameObject Freeze(GameObject g)
        {
            var o = new GameObject("still"); foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { bool on = r.enabled; r.enabled = false; if (!on) continue; var m = new Mesh(); r.BakeMesh(m, true); var q = new GameObject(r.name); q.transform.SetParent(o.transform); q.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); q.AddComponent<MeshFilter>().sharedMesh = m; q.AddComponent<MeshRenderer>().sharedMaterial = r.sharedMaterial; } return o;
        }
    }
}
