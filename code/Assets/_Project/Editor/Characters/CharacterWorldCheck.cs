using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Vargsund.World;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>世界の場面で人物を調べる。異常な画素、三角形の数、全員を並べた画像。</summary>
    public static class CharacterWorldCheck
    {
        const string Root = CharacterPostprocessor.Root; static readonly string Out = Path.GetFullPath("Preview/characters/unity/");
        static GameObject Put(string n, Vector3 p, float yaw) { var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}{n}/{n}.prefab")); g.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); return g; }
        static readonly string[] All = { "SurvivorM", "SurvivorF", "InfectedFisher", "InfectedMedic", "InfectedWoods", "InfectedDrifter", "InfectedTowns" };

        public static void Run()
        {
            Directory.CreateDirectory(Out); LineUp(); EditorSceneManager.OpenScene("Assets/_Project/Scenes/World.unity"); var w = UnityEngine.Object.FindFirstObjectByType<WorldEnvironment>(); var cam = CharacterPreview.Cam(); cam.farClipPlane = 900; cam.fieldOfView = 58; cam.nearClipPlane = .08f; Pixels(w, cam); Count(w, cam); EditorApplication.Exit(0);
        }

        /// <summary>CHARS の人物と動きを作り直してから撮る。取り込みと材質・プレハブを1回で終える。</summary>
        public static void RefreshAndHero() { foreach (var n in (Environment.GetEnvironmentVariable("CHARS") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); AnimationSetup.Run(); Hero(); }
        /// <summary>主人公が世界の中で正しく写るか。肩越しの近さで、着ている物を変えて撮る。</summary>
        public static void Hero()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.OpenScene("Assets/_Project/Scenes/World.unity"); var w = UnityEngine.Object.FindFirstObjectByType<WorldEnvironment>(); var cam = CharacterPreview.Cam(); cam.farClipPlane = 900; cam.fieldOfView = 45; cam.nearClipPlane = .08f; w.Snap(10.5f, Weather.Overcast); var at = new Vector3(2, 5.53f, -45);
            foreach (var n in new[] { "SurvivorM", "SurvivorF", "InfectedFisher" }) for (int k = 0; k < (n.StartsWith("Inf") ? 1 : 3); k++)
            {
                var g = Put(n, at, 0); CharacterPreview.Relax(g); if (g.TryGetComponent<Vargsund.Characters.Outfit>(out var fit)) fit.Show(null, k == 0 ? null : "rifle", "pistol", k == 2 ? "canvas_bag" : null, k == 0 ? Vargsund.Characters.Outfit.Bit("wool_coat") : k == 1 ? Vargsund.Characters.Outfit.Bit("oilskin") | Vargsund.Characters.Outfit.Bit("wool_cap") : Vargsund.Characters.Outfit.Bit("wool_coat") | Vargsund.Characters.Outfit.Bit("work_vest") | Vargsund.Characters.Outfit.Bit("wool_cap"));
                for (int s = 0; s < 2; s++) { cam.transform.position = at + (s == 0 ? new Vector3(-.9f, 1.6f, -2.6f) : new Vector3(1.0f, 1.5f, 2.6f)); cam.transform.LookAt(at + Vector3.up * .98f); CharacterPreview.Save(cam, $"{Out}hero_{n}_{k}{s}.png", 640, 760); }
                UnityEngine.Object.DestroyImmediate(g);
            }
            EditorApplication.Exit(0);
        }

        static void Pixels(WorldEnvironment w, Camera cam)
        {
            var spots = new System.Collections.Generic.List<(string, Vector3)> { ("村の屋外", new Vector3(2, 5.53f, -45)) };
            for (float x = -80; x < 80 && spots.Count < 2; x += 1.5f) for (float z = -120; z < 60 && spots.Count < 2; z += 1.5f) if (Physics.Raycast(new Vector3(x, 60, z), Vector3.down, out var top, 90)) for (float y = top.point.y - 2.2f; y > top.point.y - 6 && spots.Count < 2; y -= .5f) { var q = new Vector3(x, y, z); if (w.Sample(q).indoor && Physics.Raycast(q, Vector3.down, out var fl, 3) && !Physics.CheckSphere(fl.point + Vector3.up * 1.0f, .5f)) spots.Add(("屋内", fl.point)); }
            const int W = 240, H = 180; var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBFloat); var t = new Texture2D(W, H, TextureFormat.RGBAFloat, false); cam.GetUniversalAdditionalCameraData().renderPostProcessing = false; cam.targetTexture = rt; int shots = 0, bad = 0, neg = 0, hot = 0; float peak = 0; string where = "";
            foreach (var (label, at) in spots) foreach (var n in new[] { "SurvivorM", "SurvivorF", "InfectedMedic", "InfectedWoods" })
            {
                var g = Put(n, at, 0); foreach (var r in g.GetComponentsInChildren<Renderer>()) r.gameObject.layer = 31;
                foreach (Weather we in Enum.GetValues(typeof(Weather))) foreach (float hour in new[] { 0f, 5.5f, 7f, 12f, 18f, 21f })
                {
                    w.Snap(hour, we);
                    for (int a = 0; a < 8; a++) for (int e = 0; e < 2; e++)
                    {
                        float d = label == "屋内" ? .9f : e == 0 ? 2.7f : 1.0f; var dir = Quaternion.Euler(0, a * 45, 0) * Vector3.back; cam.transform.position = at + dir * d + Vector3.up * (e == 0 ? 1.66f : 2.1f); cam.transform.LookAt(at + Vector3.up * 1.45f); int keep = cam.cullingMask; cam.cullingMask = 1 << 31; var cf = cam.clearFlags; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear;
                        cam.Render(); cam.cullingMask = keep; cam.clearFlags = cf; RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; shots++;
                        foreach (var c in t.GetRawTextureData<Vector4>()) { float m = Mathf.Max(c.x, Mathf.Max(c.y, c.z)); if (float.IsNaN(c.x + c.y + c.z) || float.IsInfinity(c.x + c.y + c.z)) bad++; else if (Mathf.Min(c.x, Mathf.Min(c.y, c.z)) < 0) neg++; else { if (m > 4) hot++; if (m > peak) { peak = m; where = $"{label} {n} {we} {hour}時 向き{a * 45}"; } } }
                    }
                }
                UnityEngine.Object.DestroyImmediate(g);
            }
            cam.targetTexture = null; Debug.Log($"[検査] 場所 {string.Join("・", spots.Select(s => s.Item1 + s.Item2.ToString("F1")))} 撮影 {shots} 枚：非数・無限大 {bad}、負 {neg}、4 を超える明るい画素 {hot}、最大の明るさ {peak:F2}（{where}）"); cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        static void Count(WorldEnvironment w, Camera cam)
        {
            w.Snap(10.5f, Weather.Overcast); var at = new Vector3(2, 5.53f, -45); var rt = new RenderTexture(1748, 804, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.aspect = 1748f / 804; var rnd = new System.Random(5); var set = new System.Collections.Generic.List<GameObject>();
            cam.transform.position = at + new Vector3(.38f, 1.72f, -2.7f); cam.transform.rotation = Quaternion.identity; cam.Render(); cam.Render(); int t0 = UnityStats.triangles, d0 = UnityStats.drawCalls, b0 = UnityStats.batches; set.Add(Put("SurvivorM", at, 0)); string[] inf = All.Where(x => x.StartsWith("Inf")).ToArray();
            foreach (var (label, lo, hi) in new[] { ("散らばった時 8〜35m", 8f, 35f), ("囲まれた時 1.5〜9m", 1.5f, 9f) })
            {
                while (set.Count > 1) { UnityEngine.Object.DestroyImmediate(set[^1]); set.RemoveAt(set.Count - 1); }
                for (int i = 0; i < 12; i++) { float d = Mathf.Lerp(lo, hi, i / 11f), a = ((float)rnd.NextDouble() - .5f) * 62 * Mathf.Deg2Rad; var p = at + new Vector3(Mathf.Sin(a) * d, 0, Mathf.Cos(a) * d); if (Physics.Raycast(p + Vector3.up * 12, Vector3.down, out var h, 30)) p = h.point; set.Add(Put(inf[i % inf.Length], p, 180)); }
                cam.Render(); cam.Render(); int sum = 0, meshes = 0; int[] lv = new int[4]; float k = 1 / (2 * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad));
                foreach (var g in set) { var lg = g.GetComponent<LODGroup>(); float rel = lg.size * k / Vector3.Distance(cam.transform.position, g.transform.TransformPoint(lg.localReferencePoint)) * QualitySettings.lodBias; var L = lg.GetLODs(); int q = 0; while (q < L.Length && rel < L[q].screenRelativeTransitionHeight) q++; lv[q < L.Length ? q : 3]++; if (q < L.Length) foreach (var r in L[q].renderers) if (r.enabled) { var m = ((SkinnedMeshRenderer)r).sharedMesh; sum += (int)(Enumerable.Range(0, m.subMeshCount).Sum(x => (long)m.GetIndexCount(x)) / 3); meshes += m.subMeshCount; } }
                Debug.Log($"[検査] {label}：人物13体の三角形 {sum}（近/中/遠/消える {string.Join("/", lv)}）、描画 {meshes}。エンジンの表示：背景 {t0} → 人物込み {UnityStats.triangles} 三角形（影を含む）、描画命令 {d0} → {UnityStats.drawCalls}、lodBias {QualitySettings.lodBias}"); CharacterPreview.Save(cam, $"{Out}village_{(lo < 5 ? "near" : "spread")}.png", 1748, 804); cam.targetTexture = rt;
            }
            cam.targetTexture = null; foreach (var g in set) UnityEngine.Object.DestroyImmediate(g);
        }

        static void LineUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; cam.orthographic = true; cam.orthographicSize = 1.0f; RenderSettings.fog = false;
            for (int side = 0; side < 2; side++) { var L = All.Select((n, i) => { var g = Put(n, new Vector3((3 - i) * .95f, 0, 0), side == 0 ? 0 : 90); CharacterPreview.Relax(g); return g; }).ToArray(); cam.transform.position = new Vector3(0, .93f, 8); cam.transform.rotation = Quaternion.Euler(0, 180, 0); CharacterPreview.Save(cam, $"{Out}lineup_{(side == 0 ? "front" : "side")}.png", 2400, 700); foreach (var g in L) UnityEngine.Object.DestroyImmediate(g); }
        }
    }
}
