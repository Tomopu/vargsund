using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using WA = Vargsund.World.EditorTools.WorldAssets;

namespace Vargsund.World.EditorTools
{
    /// <summary>たき火のプレハブ（Resources/Campfire.prefab）を形から組み立てる。撮影の検査も兼ねる。</summary>
    [InitializeOnLoad]
    public static class WorldFire
    {
        public const string Path = "Assets/_Project/Resources/Campfire.prefab";
        static readonly List<Vector3> p = new(), n = new(); static readonly List<Vector4> t = new(); static readonly List<Vector2> u = new(), s = new(); static readonly List<Color> c = new(); static readonly List<int> ix = new();
        static int V(Vector3 a, Vector3 b, Vector2 uv, float slice, float kind, Color col, Vector4 tan = default) { p.Add(a); n.Add(b.normalized); u.Add(uv); s.Add(new Vector2(slice, kind)); c.Add(col); t.Add(tan); return p.Count - 1; }
        static Mesh Done(string name, Bounds b) { var m = new Mesh { name = name }; m.SetVertices(p); if (n.Any(q => q != Vector3.zero)) m.SetNormals(n); m.SetTangents(t); m.SetUVs(0, u); m.SetUVs(1, s); m.SetColors(c); m.SetTriangles(ix, 0); m.bounds = b; p.Clear(); n.Clear(); t.Clear(); u.Clear(); s.Clear(); c.Clear(); ix.Clear(); return Put(m, WA.Gen + "Mesh/" + name + ".asset"); }
        static Mesh Put(Mesh m, string path) { var o = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (!o) { AssetDatabase.CreateAsset(m, path); return m; } EditorUtility.CopySerialized(m, o); Object.DestroyImmediate(m); EditorUtility.SetDirty(o); return o; }
        static Material Mat(string name, string shader) { string q = WA.Gen + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(q); if (!m) { m = new Material(Shader.Find("Vargsund/" + shader)); AssetDatabase.CreateAsset(m, q); } m.shader = Shader.Find("Vargsund/" + shader); EditorUtility.SetDirty(m); return m; }

        static void Log(System.Random r, Vector3 a, Vector3 b, float r0, float r1, float kind, int sides = 9)
        {   // 断面がいびつで、少し曲がった薪。割った面は平らで明るい
            float R(float x, float y) => x + (float)r.NextDouble() * (y - x); const int rows = 7; var ax = b - a; var d = ax.normalized; var e = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized; var f = Vector3.Cross(d, e); var bow = (e * R(-1, 1) + f * R(-1, 1)) * .022f; float seed = R(0, 1), split = R(0, 6.28f), u0 = R(0, 1); var rad = new float[sides]; for (int k = 0; k < sides; k++) rad[k] = R(.88f, 1.10f); int o = p.Count; float len = ax.magnitude;
            for (int j = 0; j < rows; j++) for (int k = 0; k <= sides; k++)
            {
                float v = j / (rows - 1f), w = k * 6.2832f / sides; var dir = e * Mathf.Cos(w) + f * Mathf.Sin(w); float cut = Mathf.Cos(w - split); float q = rad[k % sides] * Mathf.Lerp(r0, r1, v); if (cut > .45f) q *= .45f / cut * 1.06f; var nn = cut > .45f ? e * Mathf.Cos(split) + f * Mathf.Sin(split) : dir; var col = cut > .45f ? new Color(.62f, .47f, .31f, seed) : new Color(.30f, .23f, .17f, seed);
                V(a + ax * v + bow * Mathf.Sin(v * 3.14f) + dir * q, nn, new Vector2(k / (float)sides * .30f + u0, v * len * .55f), 12, kind, col, new Vector4(ax.x, ax.y, ax.z, v)); if (j > 0 && k > 0) { int z = o + j * (sides + 1) + k; ix.AddRange(new[] { z, z - 1, z - sides - 2, z, z - sides - 2, z - sides - 1 }); }
            }
            foreach (int end in new[] { 0, rows - 1 }) { float v = end / (rows - 1f); var nn = end == 0 ? -d : d; int m = V(a + ax * v, nn, new Vector2(u0, .2f), 2, kind, new Color(.66f, .52f, .36f, seed), new Vector4(ax.x, ax.y, ax.z, v)), st = p.Count; for (int k = 0; k <= sides; k++) V(p[o + end * (sides + 1) + k], nn, new Vector2(u0 + Mathf.Cos(k * .7f) * .04f, .2f + Mathf.Sin(k * .7f) * .04f), 2, kind, new Color(.66f, .52f, .36f, seed), new Vector4(ax.x, ax.y, ax.z, v)); for (int k = 0; k < sides; k++) ix.AddRange(end == 0 ? new[] { m, st + k, st + k + 1 } : new[] { m, st + k + 1, st + k }); }
        }
        static void Orient() { for (int i = 0; i < ix.Count; i += 3) if (Vector3.Dot(Vector3.Cross(p[ix[i + 1]] - p[ix[i]], p[ix[i + 2]] - p[ix[i]]), n[ix[i]] + n[ix[i + 1]] + n[ix[i + 2]]) < 0) (ix[i + 1], ix[i + 2]) = (ix[i + 2], ix[i + 1]); }

        public static void Make()
        {
            var r = new System.Random(41); float R(float x, float y) => x + (float)r.NextDouble() * (y - x); Directory.CreateDirectory(WA.Gen + "Mesh"); Directory.CreateDirectory("Assets/_Project/Resources");
            // 石の輪: 手元の岩の形を縮め、大きさと向きを変えて 12 個
            string[] rock = { "moss1", "moss2", "moss3", "moss4", "moss5", "moss6", "boulder" }; const int N = 12;
            for (int i = 0; i < N; i++)
            {
                var m = WA.Get("p_" + rock[r.Next(rock.Length)] + "_LOD1")["prop"]; var mb = m.bounds; float a = (i + R(-.16f, .16f)) * 6.2832f / N, rr = .47f + R(-.025f, .03f), size = R(.19f, .27f) / Mathf.Max(mb.size.x, mb.size.z); var q = Quaternion.Euler(R(-14, 14), R(0, 360), R(-14, 14)); var sc = new Vector3(size, size * R(1.05f, 1.5f), size); var at = new Vector3(Mathf.Sin(a) * rr, 0, Mathf.Cos(a) * rr); float tone = R(.75f, 1.25f), warm = R(-.03f, .04f); var col = new Color(.34f * tone + warm, .33f * tone, .32f * tone - warm, 1); int o = p.Count; var mv = m.vertices; var mn = m.normals;
                float low = mv.Min(z => (q * Vector3.Scale(z - mb.center, sc)).y); for (int k = 0; k < mv.Length; k++) { var w = q * Vector3.Scale(mv[k] - mb.center, sc); w.y -= low + .045f; w += at; V(w, q * new Vector3(mn[k].x / sc.x, mn[k].y / sc.y, mn[k].z / sc.z), new Vector2(w.x + w.y * .6f, w.z + w.y * .4f) * .9f, 8, 0, col); } ix.AddRange(m.triangles.Select(k => k + o));
            }
            // 灰の山
            { const int A = 20, B = 5; int o = p.Count; for (int j = 0; j <= B; j++) for (int k = 0; k <= A; k++) { float q = j / (float)B * .43f, w = k * 6.2832f / A, h = .052f * Mathf.Pow(1 - j / (float)B, .8f) + .010f * Mathf.Sin(w * 3 + j) * (1 - j / (float)B); V(new Vector3(Mathf.Sin(w) * q, h - .006f, Mathf.Cos(w) * q), new Vector3(Mathf.Sin(w) * .25f, 1, Mathf.Cos(w) * .25f), new Vector2(Mathf.Sin(w), Mathf.Cos(w)) * q * 1.4f, 8, 2, new Color(.13f, .115f, .10f, 1)); if (j > 0 && k > 0) { int z = o + j * (A + 1) + k; ix.AddRange(new[] { z, z - 1, z - A - 2, z, z - A - 2, z - A - 1 }); } } }
            // 炭のかけら
            for (int i = 0; i < 16; i++) { float a = R(0, 6.28f), q = Mathf.Sqrt(R(0, 1)) * .26f, l = R(.03f, .07f), w = R(0, 6.28f); var m = new Vector3(Mathf.Sin(a) * q, .045f * (1 - q * 2.2f) + .012f, Mathf.Cos(a) * q); var d = new Vector3(Mathf.Cos(w), R(-.2f, .3f), Mathf.Sin(w)) * l; Log(r, m - d, m + d, R(.014f, .026f), R(.010f, .020f), 3, 5); }
            // 薪: 中央で支え合う 6 本と、横に渡した 2 本
            for (int i = 0; i < 6; i++) { float a = (i + R(-.18f, .18f)) * 6.2832f / 6, b = a + 3.14f + R(-.5f, .5f); Log(r, new Vector3(Mathf.Sin(a) * .33f, .035f, Mathf.Cos(a) * .33f), new Vector3(Mathf.Sin(b) * R(.01f, .05f), R(.34f, .44f), Mathf.Cos(b) * R(.01f, .05f)), R(.036f, .048f), R(.028f, .038f), 1); }
            for (int i = 0; i < 2; i++) { float a = 1.1f + i * 1.35f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); Log(r, d * -.30f + Vector3.up * (.055f + i * .06f), d * .24f + Vector3.up * (.065f + i * .06f), .045f, .040f, 1); }
            Orient(); int tris = ix.Count / 3; var body = Done("fire_body", new Bounds(new Vector3(0, .25f, 0), new Vector3(1.4f, .8f, 1.4f)));

            // 炎の舌 16 枚と火の粉 26 個
            void Quad(Vector3 at, float seed, float kind, Color col) { int o = p.Count; for (int k = 0; k < 4; k++) V(at, Vector3.zero, new Vector2(k is 1 or 2 ? 1 : 0, k > 1 ? 1 : 0), seed, kind, col); ix.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 }); }
            for (int i = 0; i < 16; i++) { bool core = i < 6; float a = R(0, 6.28f), q = core ? R(0, .07f) : R(.10f, .24f); Quad(new Vector3(Mathf.Sin(a) * q, core ? R(.08f, .20f) : R(.03f, .10f), Mathf.Cos(a) * q), R(0, 1), 0, new Color(core ? R(.42f, .60f) : R(.22f, .36f), core ? R(.42f, .60f) : R(.18f, .34f), R(0, 1), core ? R(.55f, .75f) : R(.65f, .95f))); }
            for (int i = 0; i < 26; i++) Quad(Vector3.zero, (i + R(.1f, .9f)) / 26, 1, Color.white); var flame = Done("fire_flame", new Bounds(new Vector3(0, 1.2f, 0), new Vector3(5, 3.6f, 5)));
            for (int i = 0; i < 18; i++) Quad(Vector3.zero, (i + R(.2f, .8f)) / 18, 0, Color.white); var smoke = Done("fire_smoke", new Bounds(new Vector3(0, 2.4f, 0), new Vector3(11, 6, 11)));
            // 低い当たり判定: 石の輪だけ
            for (int k = 0; k <= 16; k++) { float a = k * 6.2832f / 16; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); foreach (var (q, h) in new[] { (.60f, -.05f), (.56f, .13f), (.40f, .13f), (.36f, -.05f) }) V(d * q + Vector3.up * h, Vector3.zero, default, 0, 0, Color.white); if (k > 0) for (int e = 0; e < 3; e++) { int z = k * 4 + e; ix.AddRange(new[] { z, z - 4, z - 3, z, z - 3, z + 1 }); } } var ring = Done("fire_ring", new Bounds(Vector3.zero, new Vector3(1.2f, .4f, 1.2f)));

            var me = Mat("FireBody", "Ember"); me.SetTexture("_Albedo", AssetDatabase.LoadAssetAtPath<Texture>(WA.Art + "Textures/arch_albedo.png")); var g = new GameObject("Campfire"); MeshRenderer Rd(string k, Mesh m, Material mt, bool shadow) { var o = new GameObject(k); o.transform.SetParent(g.transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var d = o.AddComponent<MeshRenderer>(); d.sharedMaterial = mt; d.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; d.receiveShadows = shadow; d.lightProbeUsage = LightProbeUsage.Off; d.reflectionProbeUsage = ReflectionProbeUsage.Off; return d; }
            var rb = Rd("body", body, me, true); var rf = Rd("flame", flame, Mat("FireFlame", "Flame"), false); var rs = Rd("smoke", smoke, Mat("FireSmoke", "Smoke"), false); rf.enabled = rs.enabled = false; var lo = new GameObject("glow"); lo.transform.SetParent(g.transform, false); lo.transform.localPosition = new Vector3(0, .6f, 0); var li = lo.AddComponent<Light>(); li.type = LightType.Point; li.color = new Color(1, .56f, .24f); li.range = 10; li.shadows = LightShadows.None; li.enabled = false; g.AddComponent<MeshCollider>().sharedMesh = ring;
            g.AddComponent<Campfire>().Setup(rb, rf, rs, li); PrefabUtility.SaveAsPrefabAsset(g, Path); Object.DestroyImmediate(g); Debug.Log($"[world] たき火 本体 {tris} 三角形");
        }
        public static void Build() { AssetDatabase.Refresh(); Make(); AssetDatabase.SaveAssets(); }

        // ---- 再生して撮る（-quit は付けない）
        const string Key = "VargsundFireCheck"; static IEnumerator<float> run; static float until; static int bad;
        static WorldFire() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }
        public static void Run() { EditorSceneManager.OpenScene(WorldBuilder.Scene); SessionState.SetBool(Key, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode(); }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return; run ??= Steps(); if (Time.time < until) return; try { if (run.MoveNext()) { until = Time.time + run.Current; return; } } catch (System.Exception e) { bad++; Debug.LogException(e); }
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; EditorApplication.Exit(bad == 0 ? 0 : 7);
        }
        static IEnumerator<float> Steps()
        {
            yield return .5f; var env = Object.FindFirstObjectByType<WorldEnvironment>(); env.run = false; var d = Object.FindFirstObjectByType<WorldScatter>().data; var cam = WorldShots.Cam(); cam.tag = "MainCamera"; var pre = Resources.Load<GameObject>("Campfire"); Campfire At(float x, float z) { var o = Object.Instantiate(pre); o.transform.position = new Vector3(x, d.Height(x, z), z); o.transform.up = d.Normal(x, z); return o.GetComponent<Campfire>(); }
            var f = At(24, -72); var q = f.transform.position; void S(string k, float dist, float h, float yaw = 200, float fov = 50, float look = .35f) { var a = q + Quaternion.Euler(0, yaw, 0) * Vector3.forward * dist; a.y = Mathf.Max(d.Height(a.x, a.z) + .3f, q.y + h); WorldShots.Shoot(cam, "fire/" + k, a, q + Vector3.up * look, fov); }
            env.Snap(11.5f, Weather.Overcast); yield return .3f; S("0_unlit", 1.7f, 1.1f); f.Light(); yield return 24; S("1_day", 1.9f, 1.0f); S("1_day_far", 5.5f, 1.7f, 135, 50, .9f); yield return .35f; S("1_day_b", 1.9f, 1.0f);
            f.Fuel = .25f; yield return 1.5f; S("2_low", 1.9f, 1.0f); f.Fuel = 1; env.Snap(22.5f, Weather.Clear); yield return 1; S("3_night", 2.4f, 1.2f); S("3_night_far", 7.5f, 1.7f, 135, 50, .9f); f.Fuel = .2f; yield return 1; S("4_night_low", 2.4f, 1.2f); f.Fuel = .7f; env.Snap(16, Weather.Rain); yield return 1; S("5_rain", 2.6f, 1.2f); env.Snap(22.5f, Weather.Storm); yield return 1; S("6_storm_night", 3.2f, 1.4f, 200, 50, .7f);
            env.Snap(11.5f, Weather.Overcast); f.Die(); yield return 6; S("7_out", 1.9f, 1.0f); yield return 75; S("8_cold", 1.7f, 1.1f);
            // 描画命令: 火がある時と無い時の差
            f.Fuel = 1; f.Light(); yield return 5; var rt = new RenderTexture(1600, 740, 24) { antiAliasing = 4 }; cam.targetTexture = rt; cam.transform.position = q + new Vector3(0, 1.2f, -2.4f); cam.transform.LookAt(q + Vector3.up * .5f); var dc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count"); yield return .5f; long on = dc.LastValue; foreach (var r in f.GetComponentsInChildren<Renderer>()) r.gameObject.SetActive(false); yield return .5f; Debug.Log($"[fire] 描画命令 {on} → 火なし {dc.LastValue}（差 {on - dc.LastValue}）"); dc.Dispose();
        }
    }
}
