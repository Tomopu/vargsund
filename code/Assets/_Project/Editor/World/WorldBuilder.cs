using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using L = Vargsund.World.EditorTools.WorldLayout;
using WA = Vargsund.World.EditorTools.WorldAssets;
using UMesh = UnityEngine.Mesh;

namespace Vargsund.World.EditorTools
{
    /// <summary>同じ種から毎回同じ世界を作り、Scenes/World.unity に保存する。Unity -executeMethod Vargsund.World.EditorTools.WorldBuilder.Run</summary>
    public static class WorldBuilder
    {
        public const string Scene = "Assets/_Project/Scenes/World.unity";
        const int M = 1024, C = 2048, RoofRes = 2048; const float Half = L.Half, RoofMax = 14;
        static L lay; static Transform root; static ScatterData data; static byte[,] roadK; static float[,] forest, roadD, padD, rivD; static double t0;

        public static void Run()
        {
            AssetDatabase.Refresh(); WA.Shadows(); WA.Textures(); WA.Materials(); WA.ClearCache(); t0 = EditorApplication.timeSinceStartup;
            var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); lay = new L(); lay.Build(); Log("地形"); root = new GameObject("World").transform; Fields();
            data = AssetDatabase.LoadAssetAtPath<ScatterData>(WA.Gen + "Scatter.asset"); if (!data) { data = ScriptableObject.CreateInstance<ScatterData>(); AssetDatabase.CreateAsset(data, WA.Gen + "Scatter.asset"); }
            Ground(); Log("地面"); Buildings(); MergeFences(); Extras(); Log("建物"); var roof = Roofs(); Water(); WorldFire.Make(); Vegetation(); Log("木と岩"); Backdrop(); Physics.SyncTransforms(); Markers(); FitRocks(); Physics.SyncTransforms(); FitDoors(); WorldLife.Birds(root, lay, data);
            var env = WorldShots.Env(data, HeightTex(), roof); env.transform.SetParent(root); env.rain = WA.RainMesh(env.transform); var s = new GameObject("Scatter").AddComponent<WorldScatter>(); s.transform.SetParent(root); s.data = data; root.gameObject.AddComponent<AdaptiveQuality>().scatter = s;
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssets(); Nav(); Log("経路"); EditorSceneManager.SaveScene(sc, Scene);
            StaticOcclusionCulling.Clear(); // 遮蔽は使わない。窓越しの地面が消えて穴があくため（外した分の増加は実測で最大3.8万三角形）
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene); AssetDatabase.SaveAssets(); Debug.Log("[world] ok");
        }
        static void Log(string s) { double t = EditorApplication.timeSinceStartup; Debug.Log($"[world] {s} {t - t0:0.0}s"); t0 = t; }
        static T SaveA<T>(T o, string n) where T : UnityEngine.Object { string p = WA.Gen + n; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(o, p); return o; }
        static Transform Kid(string n) { var t = root.Find(n); if (!t) { t = new GameObject(n).transform; t.SetParent(root); } return t; }
        static Vector2 V(float x, float z) => new(x, z);

        // ---- 1m ごとの距離の地図
        static void Fields()
        {
            roadD = new float[M, M]; roadK = new byte[M, M]; padD = new float[M, M]; rivD = new float[M, M]; forest = new float[M, M];
            for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) roadD[j, i] = padD[j, i] = rivD[j, i] = 99;
            void Stamp(float[,] f, Vector2 p, float R, float half, byte k)
            {
                int x = Mathf.FloorToInt(p.x + Half), z = Mathf.FloorToInt(p.y + Half), r = Mathf.CeilToInt(R);
                for (int j = Mathf.Max(0, z - r); j <= Mathf.Min(M - 1, z + r); j++) for (int i = Mathf.Max(0, x - r); i <= Mathf.Min(M - 1, x + r); i++) { float d = Vector2.Distance(p, V(i + .5f - Half, j + .5f - Half)) - half; if (d < f[j, i]) { f[j, i] = d; if (k > 0) roadK[j, i] = k; } }
            }
            foreach (var r in lay.roads) foreach (var p in r.p) Stamp(roadD, p, 14, r.half, (byte)r.layer);
            foreach (var p in lay.river) Stamp(rivD, p, 22, L.RiverHalf, 0);
            foreach (var q in lay.places.Where(q => q.pad))
            {
                var inv = Quaternion.Euler(0, -q.yaw, 0); int R = (int)(q.ext.magnitude + 14);
                for (int j = -R; j <= R; j++) for (int i = -R; i <= R; i++) { int x = Mathf.FloorToInt(q.p.x + Half) + i, z = Mathf.FloorToInt(q.p.y + Half) + j; if (x < 0 || z < 0 || x >= M || z >= M) continue; var o = inv * new Vector3(x + .5f - Half - q.p.x, 0, z + .5f - Half - q.p.y); padD[z, x] = Mathf.Min(padD[z, x], new Vector2(Mathf.Max(0, Mathf.Abs(o.x) - q.ext.x + .6f), Mathf.Max(0, Mathf.Abs(o.z) - q.ext.y + .6f)).magnitude); }
            }
            for (int j = 0; j < M; j++) for (int i = 0; i < M; i++)
            {
                float x = i + .5f - Half, z = j + .5f - Half, h = lay.H(x, z), d = lay.D(x, z), s = lay.Slope(x, z), n = L.Fbm(x, z, 88, 3, 200) * .9f + L.Fbm(x, z, 26, 2, 210) * .35f + .42f;
                n *= L.S(14, 46, d) * (1 - L.S(.75f, 1.05f, s)) * L.S(1.5f, 3.5f, h) * (1 - L.S(62, 78, h) * .6f);
                n -= 1.1f * Bump(x, z, 6, -50, 62) + .9f * Bump(x, z, 104, 36, 40) + Bump(x, z, -22, 206, 34) + Bump(x, z, 96, 387, 44) + 1.2f * Bump(x, z, -345, 192, 55) + .5f * Bump(x, z, 232, -92, 14) + .9f * Bump(x, z, -80, -385, 60) + .7f * Bump(x, z, 24, 100, 34);
                n += .75f * Bump(x, z, -100, 214, 40); n *= L.S(.4f, 4, roadD[j, i]) * L.S(1.5f, 6, padD[j, i]) * L.S(1, 5, rivD[j, i]) * L.S(L.LakeR + 1, L.LakeR + 9, Vector2.Distance(V(x, z), L.Lake)); forest[j, i] = Mathf.Clamp01(n);
            }
        }
        static float Bump(float x, float z, float cx, float cz, float r) { float d = ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / (r * r); return Mathf.Exp(-d * d * .7f); }
        static float F(float[,] f, float x, float z)
        {
            float u = Mathf.Clamp(x + Half - .5f, 0, M - 1.001f), v = Mathf.Clamp(z + Half - .5f, 0, M - 1.001f); int i = (int)u, j = (int)v; u -= i; v -= j;
            return Mathf.Lerp(Mathf.Lerp(f[j, i], f[j, i + 1], u), Mathf.Lerp(f[j + 1, i], f[j + 1, i + 1], u), v);
        }

        // ---- 地面
        static void Ground()
        {
            int N = L.N; var hs = new float[N, N]; data.heights = new ushort[N * N]; data.heightRes = N; data.heightMin = L.Min; data.heightRange = L.Range; data.origin = V(-Half, -Half); data.worldSize = 1024; data.roofMax = RoofMax; data.mapRes = M; data.roofRes = RoofRes;
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { hs[j, i] = Mathf.Clamp01((lay.h[j, i] - L.Min) / L.Range); data.heights[j * N + i] = (ushort)Mathf.RoundToInt(hs[j, i] * 65535); }
            var td = new TerrainData { heightmapResolution = N, size = new Vector3(1024, L.Range, 1024), name = "Terrain" }; td.SetHeights(0, 0, hs); td = SaveA(td, "Terrain.asset");
            var a = new Color32[C * C]; var b = new Color32[C * C]; var w = new float[8]; void Over(int k, float v) { v = Mathf.Clamp01(v); if (v <= 0) return; for (int i = 0; i < 8; i++) w[i] *= 1 - v; w[k] += v; }
            for (int j = 0; j < C; j++) for (int i = 0; i < C; i++)
            {
                float x = (i + .5f) * .5f - Half, z = (j + .5f) * .5f - Half, h = lay.H(x, z), s = lay.Slope(x, z), fo = F(forest, x, z), n = L.Fbm(x, z, 9, 3, 300), n2 = L.Fbm(x, z, 3.1f, 2, 310), n3 = L.Fbm(x, z, 47, 3, 320), be = L.Beach(V(x, z)), rd = F(roadD, x, z), pd = F(padD, x, z), rv = F(rivD, x, z); Array.Clear(w, 0, 8);
                w[1] = L.S(.12f, .42f, fo + n * .16f); float mossy = w[1] * L.S(-.05f, .35f, L.Fbm(x, z, 5.5f, 3, 340) + n3 * .5f); w[6] = (1 - w[1]) * Mathf.Clamp01(L.S(.05f, .45f, n3 + n * .3f) * .8f + L.S(38, 60, h) * .7f); w[0] = Mathf.Max(0, 1 - w[1] - w[6]);
                Over(6, mossy * .8f); Over(2, Mathf.Max(L.S(.60f, .95f, s + n * .20f + n2 * .08f), (1 - be) * L.S(3.8f, 1.3f, h + n * 1.4f) * .92f)); Over(3, L.S(2.5f, 1.2f, h + n * .7f + n2 * .3f) * L.S(.12f, .42f, be)); if (h < -1.5f) Over(3, .8f); if (be > .15f) { float bk = L.S(.15f, .5f, be); Over(4, bk * L.S(.62f, .22f, Mathf.Abs(h - 1.65f - n * .55f)) * .95f); Over(4, bk * L.S(.30f, .10f, Mathf.Abs(h - .55f - n * .25f)) * .85f); Over(4, bk * L.S(.05f, .4f, n3 + n * .5f) * L.S(3.2f, 1.8f, h) * .7f); Over(5, bk * L.S(.20f, .05f, Mathf.Abs(h - 1.02f - n * .25f - n2 * .1f)) * .62f); } // 浜: 砂利の帯と、波が残した黒い線
                Over(4, L.S(1.8f, -.3f, rv + n2 * .8f) * .75f); if (Vector2.Distance(V(x, z), L.Lake) < 60) Over(4, L.S(.45f, .05f, h - L.LakeY + n2 * .12f) * .8f); Over(5, L.S(4.2f, 0, pd + n * 1.6f + n2) * .62f);
                if (rd < 5)
                {   // 道: ふちは雑音で崩し、わだちは土、中央に草
                    int k = roadK[Mathf.Clamp(Mathf.FloorToInt(z + Half), 0, M - 1), Mathf.Clamp(Mathf.FloorToInt(x + Half), 0, M - 1)]; float half = k == 7 ? 2.5f : k == 4 ? 2.05f : .9f, c = rd + half, e = L.S(.75f, -.45f, rd + n * .75f + n2 * .5f), rut = L.S(.45f, .12f, Mathf.Abs(c - .82f));
                    if (k == 7) { Over(4, e); Over(7, L.S(.55f, -.35f, rd + n2 * .8f + n * .7f) * L.S(-.42f, -.05f, L.Fbm(x, z, 21, 3, 330) + .22f) * L.S(-215, -150, z)); Over(5, L.S(.2f, .5f, n + n2 * .4f) * .35f * e + rut * .2f * e); }
                    else if (k == 4) { Over(4, e); Over(5, rut * .8f * e); Over(0, L.S(.42f, .1f, c + n2 * .22f) * .7f * L.S(-.3f, .2f, n)); } else { Over(5, e * .92f); Over(4, L.S(.1f, .45f, n2 + n * .3f) * .5f * e); }
                }
                float sum = 0; for (int k = 0; k < 8; k++) sum += w[k]; byte B(int k) => (byte)Mathf.RoundToInt(w[k] / sum * 255); int q = j * C + i; a[q] = new Color32(B(0), B(1), B(2), B(3)); b[q] = new Color32(B(4), B(5), B(6), B(7));
            }
            WA.Ground.SetTexture("_W0", Control(a, "Control0")); WA.Ground.SetTexture("_W1", Control(b, "Control1")); EditorUtility.SetDirty(WA.Ground);
            var g = Terrain.CreateTerrainGameObject(td); g.name = "Terrain"; g.transform.SetParent(root); g.transform.position = new Vector3(-Half, L.Min, -Half); var t = g.GetComponent<Terrain>(); t.materialTemplate = WA.Ground; t.drawInstanced = true; t.heightmapPixelError = 9; t.basemapDistance = 4000; t.shadowCastingMode = ShadowCastingMode.Off; t.reflectionProbeUsage = ReflectionProbeUsage.Off; t.allowAutoConnect = false; GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.OccluderStatic); // 地面そのものは消させない（窓越しに穴があくため）
        }
        static Texture2D Control(Color32[] c, string n) { var t = new Texture2D(C, C, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; t.SetPixels32(c); t.Apply(true); EditorUtility.CompressTexture(t, TextureFormat.ASTC_4x4, 50); t.Apply(false, true); return SaveA(t, n + ".asset"); }
        static Texture2D HeightTex()
        {
            var t = new Texture2D(M, M, TextureFormat.R16, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var a = new ushort[M * M]; for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) a[j * M + i] = (ushort)Mathf.RoundToInt(Mathf.Clamp01((lay.H(i + .5f - Half, j + .5f - Half) - L.Min) / L.Range) * 65535); t.SetPixelData(a, 0); t.Apply(false, true); return SaveA(t, "HeightTex.asset");
        }

        // ---- 建物と置き物
        static readonly Dictionary<string, Color> Paint = new() { ["ochre"] = new(.56f, .33f, .10f), ["white"] = new(.74f, .72f, .66f), ["blue"] = new(.15f, .22f, .28f), ["green"] = new(.14f, .20f, .13f), ["red"] = new(.36f, .075f, .05f) };
        static bool Near(Color c, float r, float g, float b) => Mathf.Abs(c.r - r) < .01f && Mathf.Abs(c.g - g) < .01f && Mathf.Abs(c.b - b) < .01f;
        /// <summary>広げた家を軽い形へ替える距離。家が大きくなった分と、村の三角形を上限に収める分だけ短くする。</summary>
        const float HouseNear = 42;
        /// <summary>組み立て直さずに、保存した場面の切り替え距離だけを今の決まりに合わせる。</summary>
        public static void Relod()
        {
            EditorSceneManager.OpenScene(Scene); int n = 0; foreach (Transform t in GameObject.Find("Places").transform) { int c = t.name.LastIndexOf('_'); if (c < 0) continue; string b = t.name[..c]; if (!System.IO.File.Exists(WA.Art + "Meshes/b_" + b + ".json") || WA.MetaOf(b).k <= 1.001f) continue; var g = t.GetComponent<LODGroup>(); var l = g.GetLODs(); if (l.Length != 3) continue; var s = t.Find("shell").GetComponent<Renderer>().bounds.size; float size = Mathf.Max(s.x, s.y, s.z); l[1].screenRelativeTransitionHeight = Mathf.Clamp(size / (2 * (HouseNear + size * .5f) * Mathf.Tan(30 * Mathf.Deg2Rad)), .001f, .99f); g.SetLODs(l); n++; }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene); Debug.Log("[relod] " + n);
        }
        static void Buildings()
        {
            foreach (var q in lay.places)
            {
                if (q.b == "") continue; Func<Color, Color> tint = null; string v = "";
                if ((q.b.StartsWith("cottage") || q.b == "van") && Paint.TryGetValue(q.variant, out var pc)) { v = "_" + q.variant; tint = c => Near(c, .36f, .075f, .05f) || Near(c, .62f, .38f, .12f) || Near(c, .30f, .38f, .36f) ? new Color(pc.r, pc.g, pc.b, c.a) : c; }
                var g = WA.Building(q.b, Kid("Places"), new Vector3(q.p.x, q.y, q.p.y), q.yaw, q.site, q.tier, q.b == "fence" ? 26 : 18, /* 広げた家は中心から遠くまで家具を描くので、その分だけ縮める */ q.b == "fence" ? 45 : q.b == "wreck" ? 90 : q.b is "outhouse" or "pump" or "noticeboard" or "woodpile" or "rack" or "signpost" or "boat" or "van" or "flotsam" or "flotsam_b" ? 34 : WA.MetaOf(q.b).k > 1.001f ? HouseNear : 46, v, tint); g.name = q.b + "_" + q.site; if (q.b is "van" or "flotsam" or "flotsam_b" or "boat") g.transform.rotation = Quaternion.FromToRotation(Vector3.up, data.Normal(q.p.x, q.p.y)) * g.transform.rotation; if (q.roll != 0) g.transform.rotation *= Quaternion.Euler(1.5f, 0, q.roll);
            }
        }
        /// <summary>柵の列を 6 枚ずつ1つの形にまとめ、描画命令を減らす。当たり判定は1枚ごとに残す。</summary>
        static void MergeFences()
        {
            int id = 0; foreach (var g in Kid("Places").Cast<Transform>().Where(t => t.name.StartsWith("fence")).Select((t, i) => (t, i)).GroupBy(q => (q.t.eulerAngles.y > 45, Mathf.Round(q.t.eulerAngles.y > 45 ? q.t.position.x : q.t.position.z), Mathf.FloorToInt((q.t.eulerAngles.y > 45 ? q.t.position.z : q.t.position.x) / 18))).ToArray())
            {
                var ts = g.Select(q => q.t).ToArray(); var go = new GameObject("fence_group"); go.transform.SetParent(Kid("Places")); go.transform.position = ts[0].position; var rs = new List<Renderer>(); var inv = go.transform.worldToLocalMatrix;
                foreach (var name in new[] { "shell", "mesh" }) { var mf = ts.SelectMany(t => t.GetComponentsInChildren<MeshFilter>()).Where(m => m.name == name).ToArray(); if (mf.Length == 0) continue; var vp = new List<Vector3>(); var vn = new List<Vector3>(); var u1 = new List<Vector2>(); var u2 = new List<Vector2>(); var vc = new List<Color>(); var vi = new List<int>(); foreach (var m in mf) { var x = inv * m.transform.localToWorldMatrix; int o0 = vp.Count; var s = m.sharedMesh; vp.AddRange(s.vertices.Select(q => x.MultiplyPoint3x4(q))); vn.AddRange(s.normals.Select(q => x.inverse.transpose.MultiplyVector(q).normalized)); u1.AddRange(s.uv); u2.AddRange(s.uv2.Length > 0 ? s.uv2 : s.uv); vc.AddRange(s.colors); vi.AddRange(s.triangles.Select(q => q + o0)); }
                    var cm = WA.Pack(name, vp.ToArray(), vn.ToArray(), u1.ToArray(), u2.ToArray(), vc.ToArray(), vi.ToArray()); var o = new GameObject(name); o.transform.SetParent(go.transform, false); o.AddComponent<MeshFilter>().sharedMesh = WA.Save(cm, $"fence_{id}_{name}"); var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mf[0].GetComponent<MeshRenderer>().sharedMaterial; r.shadowCastingMode = name == "shell" ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; rs.Add(r); GameObjectUtility.SetStaticEditorFlags(o, StaticEditorFlags.OccludeeStatic); }
                foreach (var t in ts) { UnityEngine.Object.DestroyImmediate(t.GetComponent<LODGroup>()); foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) UnityEngine.Object.DestroyImmediate(r.gameObject); t.SetParent(Kid("FenceColliders")); } var lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(.055f, rs.ToArray()) }); lg.RecalculateBounds(); id++;
            }
        }
        static readonly List<Vector2> placed = new(); // 置いた小物の位置。流木がめり込まないように避ける
        static void Prop(string n, float x, float z, float yaw)
        {
            placed.Add(new Vector2(x, z));
            var a = WA.Get("p_" + n + "_LOD0")["prop"]; var b = WA.Get("p_" + n + "_LOD1")["prop"]; var g = new GameObject(n); g.transform.SetParent(Kid("Props")); g.transform.SetPositionAndRotation(new Vector3(x, data.Height(x, z) - .025f, z), Quaternion.FromToRotation(Vector3.up, data.Normal(x, z)) * Quaternion.Euler(0, yaw, 0)); var rs = new List<Renderer>();
            foreach (var m in new[] { a, b }) { var q = new GameObject("lod"); q.transform.SetParent(g.transform, false); q.AddComponent<MeshFilter>().sharedMesh = m; var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = WA.Prop; if (m == b) r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; rs.Add(r); GameObjectUtility.SetStaticEditorFlags(q, StaticEditorFlags.OccludeeStatic); }
            float s = Mathf.Max(a.bounds.size.x, a.bounds.size.y, a.bounds.size.z); float H(float d) => Mathf.Clamp(s / (2 * d * .577f), .002f, .95f); var lg = g.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(H(s > 2 ? 22 : 13), new[] { rs[0] }), new LOD(H(s > 2 ? 130 : 46), new[] { rs[1] }) }); lg.RecalculateBounds(); var bc = g.AddComponent<BoxCollider>(); bc.center = a.bounds.center; bc.size = a.bounds.size * .96f;
        }
        /// <summary>残された手紙。棟の中の位置（x, 高さ, 奥行き）で1枚ずつ置く。目印は紙の位置。</summary>
        static void Notes()
        {
            const float F = .35f; void N(string place, Vector2 near, string site, bool wall, Vector3 at, float yaw)
            {
                var t = Kid("Places").Cast<Transform>().Where(q => q.name == place).OrderBy(q => Vector2.Distance(V(q.position.x, q.position.z), near)).FirstOrDefault(); if (!t) { Debug.LogError("手紙を置く棟が無い " + place); return; }
                at = WA.MetaOf(lay.places.Select(q => q.b).Where(q => q != "" && place.StartsWith(q + "_")).OrderByDescending(q => q.Length).First()).Moved(at); var g = new GameObject("note_" + site); g.transform.SetParent(Kid("Notes")); g.transform.SetPositionAndRotation(t.TransformPoint(at), t.rotation * Quaternion.Euler(0, yaw, 0)); var r = new GameObject("mesh").AddComponent<MeshRenderer>(); r.transform.SetParent(g.transform, false); r.gameObject.AddComponent<MeshFilter>().sharedMesh = WA.Get(wall ? "b_note_wall_LOD0" : "b_note_table_LOD0")["arch"]; r.sharedMaterial = WA.Arch; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var lg = g.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(Mathf.Clamp(.3f / (2 * 11 * .577f), .002f, .9f), new Renderer[] { r }) }); lg.RecalculateBounds(); WA.Marker(g.transform, "note", site, Vector3.zero, 0, site, 1, false);
            }
            // 元からある3枚（座礁船・山小屋・池の小屋）は目印だけだったので、机や木箱の天面に紙を置く
            foreach (var m in root.GetComponentsInChildren<WorldMarker>().Where(q => q.type == MarkerType.Note && q.transform.parent.parent && q.transform.parent.parent.name == "Places").ToList())
            {
                var t = m.transform.parent; bool ship = t.name.StartsWith("wreck"); var at = m.transform.localPosition; if (ship) at = new Vector3(-1.2f, 1.2f, -6.8f); var cs = new List<MeshCollider>(); foreach (var k in new[] { "furniture", "clutter", "shell" }) { var o = t.Find(k); if (!o) continue; var mc = o.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = o.GetComponent<MeshFilter>().sharedMesh; cs.Add(mc); } Physics.SyncTransforms();
                float Top(float x, float z) { var o = t.TransformPoint(new Vector3(x, at.y + .45f, z)); float b = -9; foreach (var c in cs) if (c.Raycast(new Ray(o, -t.up), out var h, 1.6f)) b = Mathf.Max(b, t.InverseTransformPoint(h.point).y); return b; }
                float best = 9; var pos = at; float yaw = 0; for (int i = -5; i <= 5; i++) for (int j = -5; j <= 5; j++) for (int a = 0; a < 4; a++)
                {   // 四隅と中央の高さがそろう所を探す
                    float x = at.x + i * .05f, z = at.z + j * .05f, y0 = Top(x, z), dev = 0; if (y0 < at.y - 1.1f) continue; var q = Quaternion.Euler(0, a * 45 + 8, 0); foreach (var (u, w) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1), (0, 1), (0, -1) }) { var c = q * new Vector3(u * .105f, 0, w * .148f); dev = Mathf.Max(dev, Mathf.Abs(Top(x + c.x, z + c.z) - y0)); }
                    float cost = dev * 30 + new Vector2(i, j).magnitude * .012f; if (cost < best) { best = cost; pos = new Vector3(x, y0, z); yaw = a * 45 + 8; }
                }
                foreach (var c in cs) UnityEngine.Object.DestroyImmediate(c); m.transform.localPosition = pos + Vector3.up * (ship ? 0 : .007f); /* 机の白紙の上に重ねる */ m.transform.localRotation = Quaternion.Euler(0, yaw, 0); var r = new GameObject("mesh").AddComponent<MeshRenderer>(); r.transform.SetParent(m.transform, false); r.gameObject.AddComponent<MeshFilter>().sharedMesh = WA.Get("b_note_table_LOD0")["arch"]; r.sharedMaterial = WA.Arch; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var lg = m.gameObject.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(Mathf.Clamp(.3f / (2 * 11 * .577f), .002f, .9f), new Renderer[] { r }) }); lg.RecalculateBounds(); Debug.Log($"[note] {t.name} {m.site} {at} → {pos} 高さのずれ {best:0.000}");
            }
            N("cottage_a_village", V(-6, -104), "village", false, new(-2.06f, F + .769f, .50f), 72); N("store_village", V(-30, -30), "village2", true, new(.72f, F + 1.22f, -4.135f), 0); N("sawmill_sawmill", V(112, 36), "sawmill", true, new(0, .22f + 1.42f, -4.655f), 180); N("clinic_clinic", V(-32, 208), "clinic", false, new(.46f, F + 1.122f, -3.36f), -12);
            N("cottage_b2_lighthouse", V(-322, 206), "lighthouse", false, new(-4.36f, F + .580f, 1.74f), 12); N("tent_camp", V(90, 372), "camp", true, new(0, 1.45f, 3.352f), 0); N("noticeboard_checkpoint", V(50, 456), "checkpoint", true, new(.05f, 1.45f, -.032f), 0);
        }
        static void Extras()
        {
            Notes();
            placed.Clear();
            foreach (var (n, x, z, a) in new[] { // 検問の障害物、野営地と港の荷、浜の漂着物
                ("barrier", 53.2f, 462f, 4f), ("barrier", 55.4f, 463f, -8f), ("barrier", 58.3f, 462.4f, 10f), ("barrier", 60.6f, 463.2f, -4f), ("barrier", 46.4f, 357f, 12f), ("barrier", 54.6f, 366f, 70f), ("barrier", 55.6f, 361f, 84f), ("barrier", 64f, 379.6f, 0f), ("barrier", 64f, 391f, 0f),
                ("milcrate", 88f, 380f, 20f), ("milcrate", 89.4f, 380.4f, -5f), ("milcrate", 106f, 396f, 80f), ("drum2", 74f, 393f, 0f), ("drum2", 74.7f, 393.4f, 60f), ("drum", 73.9f, 394f, 30f), ("firepit", 93f, 390f, 0f), ("crate", 111f, 379f, 90f), ("crate", 111f, 377.8f, 84f), ("jerrycan", 75.6f, 393.2f, 10f), ("utilbox", 121f, 380f, -90f), ("picnic", 104f, 385f, 14f),
                ("drum", 17f, -26f, 0f), ("tyre", 21f, -47f, 0f), ("crate", -23f, -14f, 30f), ("crate", -24.4f, -14.6f, 12f), ("crate", -42f, -10f, 75f), ("drum2", -20.4f, -20f, 0f), ("picnic", 22f, -80f, 30f), ("firepit", -82f, -372f, 0f), ("crate", -98f, -372f, 40f), ("drum", -76f, -379f, 0f), ("crate", -128f, -371f, 10f), ("jerrycan", -88f, -375f, 200f),
                ("firepit", 224f, -103f, 0f), ("drum", 96f, 46f, 0f), ("tyre", 95f, 44.6f, 0f), ("utilbox", -19.5f, 222f, 90f), ("picnic", -18f, 196f, 80f), ("firepit", 215f, 222f, 0f), ("carton", -21f, 201f, 25f), ("tyre", 5f, 133f, 40f), ("crate", 71f, 28.5f, 0f), ("firepit", -226f, 152f, 0f) }) Prop(n, x, z, a);
            // 電柱と電線
            var main = lay.roads[0]; var tops = new List<Vector3>(); float acc = 24;
            for (int i = 60; i < main.p.Count - 90; i++)
            {
                acc += Vector2.Distance(main.p[i], main.p[i - 1]); if (acc < 31) continue; var dir = (main.p[i + 4] - main.p[i - 4]).normalized; var p = main.p[i] + new Vector2(dir.y, -dir.x) * 4.6f; if (F(padD, p.x, p.y) < .8f || F(rivD, p.x, p.y) < 1.5f) continue; acc = 0;
                var g = WA.Building("pole", Kid("Poles"), new Vector3(p.x, data.Height(p.x, p.y), p.y), Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg, "road", 1, 14, 30); tops.Add(g.transform.position + Vector3.up * 6.98f); if (tops.Count > 1) foreach (var o in new[] { -.75f, 0, .75f }) Cable(tops[^2] + g.transform.right * o, tops[^1] + g.transform.right * o, .55f);
            }
            foreach (var m in Kid("Places").GetComponentsInChildren<WorldMarker>().Where(m => m.kind == "inlet").ToArray()) { var p = m.transform.position; if (tops.Count > 0) { var t = tops.OrderBy(q => (q - p).sqrMagnitude).First(); if (Vector3.Distance(t, p) < 46) Cable(p, t - Vector3.up * .1f, .5f); } UnityEngine.Object.DestroyImmediate(m.gameObject); }
            if (cp.Count == 0) return; var cm = WA.Save(WA.Pack("cables", cp.ToArray(), cn.ToArray(), new Vector2[cp.Count], Enumerable.Repeat(V(15, 0), cp.Count).ToArray(), Enumerable.Repeat(new Color(.03f, .03f, .03f, 1), cp.Count).ToArray(), ci.ToArray()), "cables"); var cg = new GameObject("Cables"); cg.transform.SetParent(root); cg.AddComponent<MeshFilter>().sharedMesh = cm; var r = cg.AddComponent<MeshRenderer>(); r.sharedMaterial = WA.Prop2(); r.shadowCastingMode = ShadowCastingMode.Off; cp.Clear(); cn.Clear(); ci.Clear();
        }
        static readonly List<Vector3> cp = new(), cn = new(); static readonly List<int> ci = new();
        static void Cable(Vector3 a, Vector3 b, float sag)
        {   // 三角の断面。表だけで足りる
            const int n = 10; const float r = .013f; var s = Vector3.Cross((b - a).normalized, Vector3.up).normalized; var ring = new[] { s * r + Vector3.down * r * .6f, Vector3.up * r, -s * r + Vector3.down * r * .6f }; int o = cp.Count;
            for (int i = 0; i <= n; i++) { float t = (float)i / n; var p = Vector3.Lerp(a, b, t) - Vector3.up * (4 * sag * t * (1 - t)); foreach (var q in ring) { cp.Add(p + q); cn.Add(q.normalized); } }
            for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { int p = o + i * 3 + k, q = o + i * 3 + (k + 1) % 3; var fn = Vector3.Cross(cp[p + 3] - cp[p], cp[q] - cp[p]); if (Vector3.Dot(fn, cn[p] + cn[q]) > 0) ci.AddRange(new[] { p, p + 3, q, q, p + 3, q + 3 }); else ci.AddRange(new[] { p, q, p + 3, q, q + 3, p + 3 }); }
        }
        static Texture2D Roofs()
        {
            data.roofMap = new byte[RoofRes * RoofRes]; Physics.SyncTransforms();
            foreach (Transform b in Kid("Places"))
            {
                var rs = b.GetComponentsInChildren<BoxCollider>().Where(c => { string n = c.name == "b" ? c.transform.parent.name : c.name; return n is "col_roof" or "col_ceil" or "col_floor"; }).ToArray(); if (rs.Length == 0) continue; var bo = rs[0].bounds; foreach (var r in rs) bo.Encapsulate(r.bounds);
                for (float z = bo.min.z; z <= bo.max.z + .4f; z += .5f) for (float x = bo.min.x; x <= bo.max.x + .4f; x += .5f)
                {
                    int i = Mathf.FloorToInt((x + Half) * 2), j = Mathf.FloorToInt((z + Half) * 2); if (i < 0 || j < 0 || i >= RoofRes || j >= RoofRes) continue; float px = (i + .5f) / 2 - Half, pz = (j + .5f) / 2 - Half, g = data.Height(px, pz), best = 0; var ray = new Ray(new Vector3(px, bo.max.y + 2, pz), Vector3.down);
                    foreach (var r in rs) if (r.Raycast(ray, out var hit, 60) && hit.point.y - g > 1.7f) best = Mathf.Max(best, hit.point.y - g); if (best > 0) data.roofMap[j * RoofRes + i] = (byte)Mathf.Clamp(Mathf.RoundToInt(best / RoofMax * 255), data.roofMap[j * RoofRes + i], 255);
                }
            }
            var t = new Texture2D(RoofRes, RoofRes, TextureFormat.R8, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; t.SetPixelData(data.roofMap, 0); t.Apply(true, true); return SaveA(t, "RoofTex.asset");
        }

        // ---- 水
        static GameObject Obj(string n, string parent, UMesh m, Material mat) { var g = new GameObject(n); g.transform.SetParent(Kid(parent)); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return g; }
        static UMesh Flat(string n, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> ix) { var m = new UMesh(); m.SetVertices(v); m.SetUVs(0, uv ?? v.Select(p => V(p.x, p.z)).ToList()); m.SetColors(c ?? v.Select(_ => Color.black).ToList()); m.SetTriangles(ix, 0); m.RecalculateBounds(); return WA.Save(m, n); }
        /// <summary>海。沖は粗い板、浜の波打ちぎわだけ 1m の網目にして、うねりと寄せ引きを頂点で動かす。</summary>
        static void Sea()
        {
            const int S = 1024; var beach = new float[S + 1, S + 1]; var edge = new List<Vector2>(); for (int j = 0; j <= S; j++) for (int i = 0; i <= S; i++) { float x = i - Half, z = j - Half; beach[j, i] = L.S(.35f, .62f, L.Beach(V(x, z))); if (beach[j, i] <= 0 || i == S || j == S) continue; float a = lay.H(x, z), b = lay.H(x + 1, z), c = lay.H(x, z + 1); if (a > 0 != b > 0) edge.Add(V(x + a / (a - b), z)); if (a > 0 != c > 0) edge.Add(V(x, z + a / (a - c))); }
            var bins = edge.GroupBy(p => (Mathf.FloorToInt(p.x / 20), Mathf.FloorToInt(p.y / 20))).ToDictionary(g => g.Key, g => g.ToList());
            var dist = new float[S + 1, S + 1]; for (int j = 0; j <= S; j++) for (int i = 0; i <= S; i++) { float x = i - Half, z = j - Half, h = lay.H(x, z), m = 1e9f; dist[j, i] = h > 0 ? -99 : 99; if (beach[j, i] <= 0 || h > .9f || h < -4) continue; int bx = Mathf.FloorToInt(x / 20), bz = Mathf.FloorToInt(z / 20); for (int q = -1; q <= 1; q++) for (int p = -1; p <= 1; p++) if (bins.TryGetValue((bx + p, bz + q), out var l)) foreach (var e in l) m = Mathf.Min(m, (e - V(x, z)).sqrMagnitude); if (m < 400) dist[j, i] = Mathf.Sqrt(m) * (h > 0 ? -1 : 1); }
            float DD(int i, int j) { float s = 0, w = 0; for (int q = -2; q <= 2; q++) for (int p = -2; p <= 2; p++) { float d = dist[Mathf.Clamp(j + q, 0, S), Mathf.Clamp(i + p, 0, S)]; if (Mathf.Abs(d) > 90) continue; s += d; w++; } return w > 0 ? s / w : 20; }
            bool Surf(int i, int j) => beach[j, i] > 0 && dist[j, i] < 14.5f && dist[j, i] > -9 && lay.H(i - Half, j - Half) < .42f;
            var parts = new Dictionary<string, (List<Vector3> v, List<Vector2> u, List<Color> c, List<int> ix, Dictionary<int, int> at)>(); (List<Vector3> v, List<Vector2> u, List<Color> c, List<int> ix, Dictionary<int, int> at) Part(string n) { if (!parts.TryGetValue(n, out var p)) parts[n] = p = (new(), new(), new(), new(), new()); return p; }
            void Quad(string n, int i, int j, int s)
            {
                var p = Part(n); int Vx(int a, int b)
                {
                    int key = b * 4096 + a; if (p.at.TryGetValue(key, out int o)) return o; o = p.at[key] = p.v.Count; p.v.Add(new Vector3(a - Half, 0, b - Half)); float d = 20, w = 0; var g = Vector2.zero; if (n != "Sea" && beach[b, a] > 0) { d = DD(a, b); w = beach[b, a] * L.S(14.3f, 12.5f, d); g = V(DD(Mathf.Min(S, a + 2), b) - DD(Mathf.Max(0, a - 2), b), DD(a, Mathf.Min(S, b + 2)) - DD(a, Mathf.Max(0, b - 2))).normalized; } p.u.Add(V(d, 0)); p.c.Add(new Color(w, g.x * .5f + .5f, g.y * .5f + .5f, 1)); return o;
                }
                int k0 = Vx(i, j), k1 = Vx(i, j + s), k2 = Vx(i + s, j + s), k3 = Vx(i + s, j); p.ix.AddRange(new[] { k0, k1, k2, k0, k2, k3 });
            }
            bool Any(int i, int j, int s, Func<int, int, bool> f) { for (int q = j; q <= j + s; q++) for (int p = i; p <= i + s; p++) if (f(p, q)) return true; return false; }
            bool Wet(int i, int j) => lay.H(i - Half, j - Half) < .42f;
            void Cut(string n, int i, int j, int s) { if (!Any(i, j, s, Wet)) return; if (s > 1 && Any(i, j, s, Surf)) { int h = s / 2; Cut(n, i, j, h); Cut(n, i + h, j, h); Cut(n, i, j + h, h); Cut(n, i + h, j + h, h); return; } Quad(n, i, j, s); }
            for (int j = 0; j < S; j += 64) for (int i = 0; i < S; i += 64) { bool f = Any(i, j, 64, Surf); Cut(!f ? "Sea" : j - Half + 32 < -200 ? "Surf_south" : "Surf_bay", i, j, 64); }
            {   // 半島の外側の沖
                var p = Part("Sea"); foreach (var (x0, z0, x1, z1) in new[] { (-2600f, -2600f, 2600f, -Half), (-2600f, Half, 2600f, 2600f), (-2600f, -Half, -Half, Half), (Half, -Half, 2600f, Half) }) { int nx = x1 - x0 > 3000 ? 4 : 2, nz = z1 - z0 > 3000 ? 4 : 2; for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { int o = p.v.Count; for (int q = 0; q < 4; q++) { p.v.Add(new Vector3(Mathf.Lerp(x0, x1, (i + (q is 2 or 3 ? 1 : 0)) / (float)nx), 0, Mathf.Lerp(z0, z1, (j + (q is 1 or 2 ? 1 : 0)) / (float)nz))); p.u.Add(V(20, 0)); p.c.Add(new Color(0, .5f, .5f, 1)); } p.ix.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); } }
            }
            foreach (var (n, p) in parts.Select(q => (q.Key, q.Value))) { var m = Flat(n == "Sea" ? "sea" : n.ToLowerInvariant(), p.v, p.u, p.c, p.ix); var b = m.bounds; b.Expand(new Vector3(0, 1.2f, 0)); m.bounds = b; Obj(n, "Water", m, WA.Sea); Debug.Log($"[world] {n} {p.ix.Count / 3} 三角形"); }
        }
        /// <summary>磯の岩に当たるしぶき。波の高さが届く沖側の岩を選び、しぶきと泡の板を1つの形にまとめる。</summary>
        static void Splashes(Dictionary<string, List<Inst>> K)
        {
            var pick = new List<(Vector3 p, float r, Vector2 dir, Vector3 hit)>(); var tmp = new GameObject("tmp").AddComponent<MeshCollider>(); foreach (var (k, l) in K.Select(q => (q.Key, q.Value))) { if (k is not ("boulder" or "cliff") && !Moss.Contains(k)) continue; var b = WA.Get("p_" + k + "_LOD0")["prop"].bounds; foreach (var q in l)
            {
                float h = lay.H(q.x, q.z), top = q.y + b.max.y * q.s, r = Mathf.Max(b.extents.x, b.extents.z) * q.s; if (h > .05f || h < -1.9f || top < .28f || r < .42f || Vector2.Distance(V(q.x, q.z), L.Lake) < 60 || F(rivD, q.x, q.z) < 6) continue; var d = Vector2.zero; for (int a = 0; a < 16; a++) { var e = V(Mathf.Cos(a * .3927f), Mathf.Sin(a * .3927f)); if (lay.H(q.x + e.x * 9, q.z + e.y * 9) < -.9f && lay.H(q.x + e.x * 22, q.z + e.y * 22) < -1.5f) d += e; } if (d.magnitude < 2) continue; d.Normalize();
                // 沖から岩へ光線を当て、水面のすぐ上で波が当たる面を求める
                tmp.sharedMesh = WA.Get("p_" + k + "_LOD0")["prop"]; tmp.transform.SetPositionAndRotation(new Vector3(q.x, q.y, q.z), Quaternion.Euler(0, q.yaw, 0)); tmp.transform.localScale = Vector3.one * q.s; Physics.SyncTransforms(); var o3 = new Vector3(q.x + d.x * (r + 4), .22f, q.z + d.y * (r + 4)); if (!tmp.Raycast(new Ray(o3, new Vector3(-d.x, 0, -d.y)), out var hit, r + 6)) continue; pick.Add((new Vector3(q.x, 0, q.z), Mathf.Min(r, 3.4f), d, new Vector3(hit.point.x, 0, hit.point.z)));
            } }
            UnityEngine.Object.DestroyImmediate(tmp.gameObject); var sel = new List<(Vector3 p, float r, Vector2 dir, Vector3 hit)>(); foreach (var q in pick.OrderByDescending(q => q.r)) if (sel.All(o => (o.p - q.p).sqrMagnitude > 20)) sel.Add(q); var rr = new System.Random(9); float U() => (float)rr.NextDouble(); int id = 0;
            foreach (var g in sel.GroupBy(q => (Mathf.FloorToInt((q.p.x + Half) / 256), Mathf.FloorToInt((q.p.z + Half) / 256))))
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var s = new List<Vector4>(); var c = new List<Color>(); var ix = new List<int>(); foreach (var q in g.Take(26)) for (int i = 0; i < 23; i++) { int o = v.Count; float r = U(); for (int k = 0; k < 4; k++) { v.Add(i == 0 ? q.p : q.hit); uv.Add(V(k is 2 or 3 ? 1 : 0, k is 1 or 2 ? 1 : 0)); s.Add(new Vector4(r, q.r, q.dir.x, q.dir.y)); c.Add(new Color(i == 0 ? 1 : 0, 0, 0, 1)); } ix.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); }
                var m = new UMesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, s); m.SetColors(c); m.SetTriangles(ix, 0); m.RecalculateBounds(); var b = m.bounds; b.Expand(new Vector3(7, 7, 7)); m.bounds = b; m = WA.Save(m, "splash_" + id); m.bounds = b; Obj("Splash_" + id++, "Water", m, WA.Splash);
            }
            Debug.Log($"[world] しぶきの岩 {sel.Count} 個 / {id} 組: " + string.Join(" ", sel.Take(12).Select(q => $"({q.p.x:0},{q.p.z:0})r{q.r:0.0}")));
        }
        static void Water()
        {
            data.waterMap = new byte[M * M]; data.waterY = new ushort[M * M]; ushort E(float y) => (ushort)Mathf.RoundToInt((y - L.Min) / L.Range * 65535);
            for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) { float x = i + .5f - Half, z = j + .5f - Half; int k = j * M + i; if (lay.H(x, z) < .25f) { data.waterMap[k] = 1; data.waterY[k] = E(0); } if (Vector2.Distance(V(x, z), L.Lake) < L.LakeR + 9) { data.waterMap[k] = 3; data.waterY[k] = E(L.LakeY); } }
            // 沖とつながっていないくぼ地は、海の高さより低くても水は無い
            { var ok = new bool[M * M]; var st0 = new Stack<int>(); for (int i = 0; i < M; i++) foreach (int k in new[] { i, (M - 1) * M + i, i * M, i * M + M - 1 }) if (data.waterMap[k] == 1 && !ok[k]) { ok[k] = true; st0.Push(k); } while (st0.Count > 0) { int k = st0.Pop(), i = k % M, j = k / M; foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int x = i + a, y = j + b; if (x < 0 || y < 0 || x >= M || y >= M) continue; int q = y * M + x; if (data.waterMap[q] == 1 && !ok[q]) { ok[q] = true; st0.Push(q); } } } for (int k = 0; k < M * M; k++) if (data.waterMap[k] == 1 && !ok[k]) data.waterMap[k] = 0; }
            // 水面の縁は、必ず地面の中で終わらせる。中心から外へたどり、地面が水面より上に出た所を縁にする
            Sea(); var v = new List<Vector3>(); var ix = new List<int>(); const int NA = 160; var rim = new float[NA];
            v = new() { Vector3.zero }; ix = new(); for (int i = 0; i < NA; i++) { float a = i / (float)NA * Mathf.PI * 2, r = L.LakeR - 8; var u = V(Mathf.Cos(a), Mathf.Sin(a)); while (r < L.LakeR + 10 && data.Height(L.Lake.x + u.x * r, L.Lake.y + u.y * r) < L.LakeY + .10f) r += .2f; if (r >= L.LakeR + 10) r = L.LakeR + 3; else r += .4f; rim[i] = r; } for (int i = 0; i < NA; i++) { float a = i / (float)NA * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rim[i]); ix.AddRange(new[] { 0, 1 + (i + 1) % NA, 1 + i }); } Obj("Lake", "Water", Flat("lake", v, null, null, ix), WA.Lake).transform.position = new Vector3(L.Lake.x, L.LakeY, L.Lake.y);
            for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) { var o = V(i + .5f - Half, j + .5f - Half) - L.Lake; int k = j * M + i; if (data.waterMap[k] == 3 && o.magnitude > rim[(int)Mathf.Repeat(Mathf.Atan2(o.y, o.x) / (Mathf.PI * 2) * NA + .5f, NA)] + .3f) data.waterMap[k] = 0; }
            v = new(); ix = new(); var uv = new List<Vector2>(); var co = new List<Color>(); float len = 0; const int st = 2; int nR = lay.river.Count; var near = new Dictionary<int, float>();
            float Side(Vector2 p, Vector2 u, float y) { float r = .6f; while (r < 5.2f && data.Height(p.x + u.x * r, p.y + u.y * r) < y + .05f) r += .1f; return r < 5.2f ? r + .35f : L.RiverHalf + .3f; }
            for (int k = 0; k < nR; k += st)
            {
                var p = lay.river[k]; if (Vector2.Distance(p, L.Lake) < L.LakeR - 3) continue; var d = (lay.river[Mathf.Min(nR - 1, k + 5)] - lay.river[Mathf.Max(0, k - 5)]).normalized; var s = new Vector2(-d.y, d.x); float y = Mathf.Max(lay.riverY[k], -.01f) + .012f, g = Mathf.Clamp01((lay.riverY[Mathf.Max(0, k - 8)] - lay.riverY[Mathf.Min(nR - 1, k + 8)]) / 8 * 7 - .12f), wl = Side(p, -s, y), wr = Side(p, s, y); int o = v.Count;
                foreach (float q in new[] { -wl, 0, wr }) { var w = p + s * q; v.Add(new Vector3(w.x, y, w.y)); uv.Add(V(q, len)); co.Add(new Color(g, 0, 0, 1)); } if (o > 0) for (int q = 0; q < 2; q++) ix.AddRange(new[] { o - 3 + q, o - 2 + q, o + 1 + q, o - 3 + q, o + 1 + q, o + q }); len += st * .5f;
                // 遊びの側の水の地図も、見える水面と同じ幅・同じ高さにする（一番近い断面を使う）
                for (int j = -6; j <= 6; j++) for (int i = -6; i <= 6; i++) { float x = Mathf.Floor(p.x) + i + .5f, z = Mathf.Floor(p.y) + j + .5f; var e = V(x, z) - p; float al = Mathf.Abs(Vector2.Dot(e, d)), ac = Vector2.Dot(e, s); if (al > 1.1f || ac < -wl || ac > wr) continue; int c = Mathf.FloorToInt(z + Half) * M + Mathf.FloorToInt(x + Half); if (data.waterMap[c] == 3 || data.waterMap[c] == 1 && lay.riverY[k] < .02f || near.TryGetValue(c, out float was) && was <= al) continue; near[c] = al; data.waterMap[c] = 2; data.waterY[c] = E(y); }
            }
            Obj("River", "Water", Flat("river", v, uv, co, ix), WA.River);
        }

        // ---- 木・岩・草
        struct Inst { public float x, y, z, yaw, s; }
        static System.Random rng; static float R(float a = 0, float b = 1) => a + (float)rng.NextDouble() * (b - a);
        static readonly string[] Moss = { "moss1", "moss2", "moss3", "moss4", "moss5", "moss6" };
        static void Vegetation()
        {
            rng = new System.Random(L.Seed); var K = new Dictionary<string, List<Inst>>(); void Add(string n, float x, float y, float z, float yaw, float s) { if (!K.TryGetValue(n, out var l)) K[n] = l = new(); l.Add(new Inst { x = x, y = y, z = z, yaw = yaw, s = s }); }
            const float sp = 3.7f; int n = (int)(1024 / sp);
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                float x = (i + R(.08f, .92f)) * sp - Half, z = (j + R(.08f, .92f)) * sp - Half, f = F(forest, x, z), a = R(), b = R(), yaw = R(0, 360), s0 = R(), c1 = R(), c2 = R(), c3 = R(); if (a > Mathf.Pow(f, .8f) * .92f + (f > .02f && f < .3f ? .03f : 0)) continue; float h = lay.H(x, z), sl = lay.Slope(x, z); if (h < 1.7f || sl > .95f) continue;
                float wet = Mathf.Max(L.S(16, 5, F(rivD, x, z)), L.S(66, 40, Vector2.Distance(V(x, z), L.Lake))), dry = L.S(60, 24, lay.D(x, z)) * .5f + L.S(34, 58, h) * .75f + L.S(.4f, .8f, sl) * .3f + L.Fbm(x, z, 60, 2, 400) * .5f, edge = L.S(.62f, .22f, f);
                string k = b < .025f ? "dead" : c1 < wet * .5f + edge * .30f + .03f ? "birch" : c2 < dry ? "pine" : c3 < .56f ? "spruceA" : "spruceB"; float s = k == "dead" ? .75f + s0 * .45f : k == "spruceB" && s0 < .38f ? .32f + s0 : .76f + s0 * .46f; Add(k, x, Low(x, z, .3f) - .05f, z, yaw, s * (1 - edge * .12f));
            }
            for (int t = 0; t < 26000; t++) // 岩: 磯・急な斜面・川べり・森の中
            {
                float x = R(-500, 500), z = R(-500, 500), a = R(), yaw = R(0, 360), s0 = R(), s1 = R(), s2 = R(), h = lay.H(x, z); if (h < -2.5f || F(roadD, x, z) < 1.8f || F(padD, x, z) < 1.8f || F(rivD, x, z) < -1.2f) continue; float sl = lay.Slope(x, z), co = L.S(4.5f, .8f, h) * L.S(-2.6f, -.4f, h) * (1 - L.Beach(V(x, z)) * .70f);
                if (a > co * .15f + L.S(.5f, .95f, sl) * .085f + F(forest, x, z) * .012f + L.S(3, .2f, F(rivD, x, z)) * .22f + L.S(40, 60, h) * .02f + .0015f) continue; bool big = sl > .62f && h > 3 || co > .5f && s0 > .8f; string k = big && s0 > .45f ? "cliff" : s0 < .18f ? "boulder" : Moss[(int)(s1 * 5.99f)]; float s = k == "cliff" ? .75f + s0 * .9f : k == "boulder" ? .4f + s1 * .9f : .28f + s2 * s2 * 1.05f; Add(k, x, Low(x, z, (k == "cliff" ? 2.4f : 1.1f) * s) - (k == "cliff" ? .42f : .16f) * s - .04f, z, yaw, s);
            }
            for (int t = 0; t < 7200; t++) { float x = R(-480, 480), z = R(-480, 480), a = R(), yaw = R(0, 360), b = R(); if (F(forest, x, z) < .3f || a > .30f || lay.Slope(x, z) > .45f || F(roadD, x, z) < 1.5f) continue; if (b < .55f) Add("stump", x, Low(x, z, .5f) - .13f, z, yaw, .7f + b); else Add("log", x, Low(x, z, .3f) - .03f, z, LogYaw(x, z, yaw), .7f + b * .5f); }
            var wreck = lay.places.First(q => q.b == "wreck").p; for (int k = 0; k < 9; k++) { float cx = -170 + k * 21 + R(-6, 6), cz = -330; while (lay.H(cx, cz) > .7f && cz > -470) cz -= .5f; for (int i = 0; i < 8; i++) { float x = cx + R(-4.5f, 4.5f), z = cz + R(-3.5f, 3), s = R(.22f, .95f), y = R(0, 360); if (Vector2.Distance(V(x, z), wreck) < 16) continue; Add(i % 4 == 0 ? "boulder" : Moss[i % 6], x, Low(x, z, s) - .2f * s, z, y, i % 4 == 0 ? s * .8f : s); } } // 浜の岩の群れ
            for (int t = 0; t < 420; t++)
            {   // 流木: 波が残した線の近くに多く、向きはばらばら
                float x = R(-190, 10), z = R(-440, -335), h = lay.H(x, z), a = R(), b = R(), s = R(), y = R(0, 360); if (h < .3f || h > 2.7f || F(roadD, x, z) < 2 || F(padD, x, z) < 1.5f || L.Beach(V(x, z)) < .25f || Vector2.Distance(V(x, z), wreck) < 7 || placed.Any(q => Vector2.Distance(q, V(x, z)) < 3.4f) || a > .10f + .42f * L.S(.5f, .05f, Mathf.Abs(h - 1.05f))) continue; string k = b < .20f ? "drift0" : b < .38f ? "drift1" : b < .50f ? "drift2" : b < .84f ? "drift3" : b < .90f ? "drift4" : "log"; Add(k, x, Low(x, z, k == "drift3" ? .4f : .9f) - (k == "drift3" ? .01f : k == "log" ? .15f : .05f), z, y, k == "log" ? .45f + s * .4f : .6f + s * .75f);
            }
            for (int t = 0; t < 90; t++) { float x = 57 + R(-9, 9), z = R(474, 494), s = R(.8f, 1.9f), up = R(0, 1.1f); if (lay.Slope(x, z) > .7f) { R(); continue; } Add(t % 3 == 0 ? "cliff" : t % 3 == 1 ? "boulder" : Moss[t % 6], x, Low(x, z, 1.0f * s) - .16f * s - .05f - up * .12f, z, R(0, 360), s); } // 検問の先は崩れた岩でふさぐ
            data.cellSize = 64; data.cellCount = 16; var list = new List<ScatterData.Kind>(); ScatterData.Part P(string file, string part, Material m) => new() { mesh = WA.Get(file)[part], mat = m };
            foreach (var (k, leaf, rad, hh) in new[] { ("spruceA", WA.Leaf, 2.8f, 16f), ("spruceB", WA.Leaf, 2.4f, 11.8f), ("pine", WA.PineM, 3.4f, 15.4f), ("birch", WA.BirchM, 4f, 11.5f), ("dead", null, 1.4f, 10f) })
            { var near = new List<ScatterData.Part> { P(k + "_LOD0", "bark", WA.Bark) }; var mid = new List<ScatterData.Part> { P(k + "_LOD1", "bark", WA.Bark) }; if (leaf) { near.Add(P(k + "_LOD0", "leaf", leaf)); mid.Add(P(k + "_LOD1", "leaf", leaf)); } list.Add(Kind(k, near, mid, k == "dead" ? 26 : k == "birch" ? 15 : 18, k == "dead" ? 140 : WorldScatter.TreeFar, rad, hh, K)); if (k == "birch") list[^1].shade = new[] { P("birch_shade", "bark", WA.Bark), P("birch_shade", "leaf", leaf) }; }
            foreach (var k in Moss.Concat(new[] { "boulder", "cliff", "stump", "log" })) { bool wood = k is "stump" or "log"; var m = wood ? WA.Prop : WA.Rock; var b = WA.Get("p_" + k + "_LOD0")["prop"].bounds; list.Add(Kind(k, new() { P("p_" + k + "_LOD0", "prop", m) }, new() { P("p_" + k + "_LOD1", "prop", m) }, k == "cliff" ? 22 : wood ? 6 : 13, k == "cliff" ? 260 : k == "boulder" ? 170 : wood ? 48 : 110, Mathf.Max(b.extents.x, b.extents.z), b.size.y, K)); }
            foreach (var (k, r, hh, e1) in new[] { ("drift0", 1.8f, .5f, 100f), ("drift1", 1.7f, 1f, 100f), ("drift2", 1.6f, 1.2f, 110f), ("drift3", .9f, .4f, 45f), ("drift4", 2.6f, .6f, 130f) }) { var q = new List<ScatterData.Part> { P(k, "bark", WA.Bark) }; list.Add(Kind(k, q, q, e1 - 4, e1, r, hh, K)); }
            data.kinds = list.ToArray(); ScatterData.Kind Gr(string f, Material m) => new() { name = f, near = new[] { P(f, "leaf", m) }, mid = new ScatterData.Part[0], data = new float[0], cells = new int[1] }; ScatterData.Kind Pb(string f, string part, Material m) => new() { name = f, near = new[] { P(f, part, m) }, mid = new ScatterData.Part[0], data = new float[0], cells = new int[1] }; data.grass = new[] { Gr("grassTall", WA.GrassM), Gr("grassMid", WA.GrassM), Gr("grassLow", WA.GrassM), Gr("fern", WA.FernM), Gr("shrub", WA.ShrubM), Gr("reed", WA.GrassM), Gr("kelp", WA.Kelp), Pb("p_pebbleS_LOD0", "prop", WA.Pebble), Pb("p_pebbleM_LOD0", "prop", WA.Pebble), Pb("p_pebbleL_LOD0", "prop", WA.Pebble), Pb("twigs", "bark", WA.Bark), Pb("twigs2", "bark", WA.Bark), Gr("grassTall2", WA.GrassM), Gr("grassMid2", WA.GrassM), Pb("kelpFar", "leaf", WA.Kelp), Pb("p_pebbleSf_LOD0", "prop", WA.Pebble) };
            GrassMap(); Impostors(K); Colliders(K); Splashes(K); Debug.Log("[world] 数 " + string.Join(" ", K.Select(q => q.Key + ":" + q.Value.Count)));
        }
        static float Low(float x, float z, float r) => Mathf.Min(lay.H(x, z), Mathf.Min(lay.H(x + r, z), lay.H(x - r, z)), Mathf.Min(lay.H(x, z + r), lay.H(x, z - r)));
        static float LogYaw(float x, float z, float yaw) { var g = V(lay.H(x + 1, z) - lay.H(x - 1, z), lay.H(x, z + 1) - lay.H(x, z - 1)); return g.magnitude < .06f ? yaw : -Mathf.Atan2(g.x, -g.y) * Mathf.Rad2Deg; } // 等高線に沿わせる
        static int CellOf(Inst i) => Mathf.Clamp((int)((i.z + Half) / 64), 0, 15) * 16 + Mathf.Clamp((int)((i.x + Half) / 64), 0, 15);
        static ScatterData.Kind Kind(string n, List<ScatterData.Part> near, List<ScatterData.Part> mid, float e0, float e1, float r, float h, Dictionary<string, List<Inst>> K)
        {
            var o = (K.TryGetValue(n, out var l) ? l : new()).OrderBy(CellOf).ToList(); var cells = new int[257]; foreach (var i in o) cells[CellOf(i) + 1]++; for (int i = 0; i < 256; i++) cells[i + 1] += cells[i]; return new ScatterData.Kind { name = n, near = near.ToArray(), mid = mid.ToArray(), nearEnd = e0, midEnd = e1, radius = r, height = h, shadow = true, data = o.SelectMany(i => new[] { i.x, i.y, i.z, i.yaw, i.s }).ToArray(), cells = cells };
        }
        static void GrassMap()
        {
            data.grassMap = new byte[M * M]; for (int j = 0; j < M; j++) for (int i = 0; i < M; i++)
            {
                float x = i + .5f - Half, z = j + .5f - Half, h = lay.H(x, z), f = forest[j, i], n = L.Fbm(x, z, 13, 3, 500), rv = rivD[j, i], be = L.Beach(V(x, z)), lk = Vector2.Distance(V(x, z), L.Lake); if (be > .3f && h > .25f && h < 2.6f && padD[j, i] > .8f && roadD[j, i] > .8f)
                {   // 打ち上げられた海藻の帯と小石
                    float wr = L.S(.34f, .10f, Mathf.Abs(h - 1.02f - L.Fbm(x, z, 9, 3, 300) * .25f)); if (wr > .15f && L.Fbm(x, z, 6, 2, 540) > -.35f) { data.grassMap[j * M + i] = (byte)(4 << 5 | (int)(6 + wr * 13)); continue; }
                    if (h < 2.1f && L.Fbm(x, z, 8, 2, 550) > -.25f) { data.grassMap[j * M + i] = (byte)(5 << 5 | (int)(6 + 12 * Mathf.Clamp01(.5f + L.Fbm(x, z, 5, 2, 560)))); continue; }
                }
                if (h < .9f || lay.Slope(x, z) > .85f) continue; float d = f > .25f ? .50f + n * .6f : .78f + n * .9f; int t = f > .25f ? 1 : h > 40 ? 3 : 0; if (h < 2.8f) d *= L.S(1.1f, 2.8f, h - be * .5f) * (1 - be * .5f);
                float wt = lk < 56 ? h - L.LakeY : 99; if (wt < .75f && wt > -.25f || rv > -.3f && rv < 1.6f && h < 20) { t = 2; d = .35f + n * 1.1f; } else if (wt < -.2f || rv < 0) continue; if (roadD[j, i] < .3f) continue; d *= L.S(.2f, 1.9f, roadD[j, i] + n * .6f) * L.S(.4f, 2.0f, padD[j, i]); data.grassMap[j * M + i] = (byte)(t << 5 | Mathf.RoundToInt(Mathf.Clamp01(d) * 31));
            }
        }
        [Serializable] class TreeInfo { public float[] spruceA, spruceB, pine, birch; }
        [Serializable] class TreeJson { public TreeInfo impostor; }
        static void Impostors(Dictionary<string, List<Inst>> K)
        {
            var info = JsonUtility.FromJson<TreeJson>(File.ReadAllText(WA.Art + "Meshes/trees.json")).impostor; const int q = 8; const float cs = 1024f / q; var all = new[] { ("spruceA", 0, info.spruceA), ("spruceB", 1, info.spruceB), ("pine", 2, info.pine), ("birch", 3, info.birch) };
            for (int c = 0; c <= q * q; c++)
            {
                var v = new List<Vector3>(); var a = new List<Vector2>(); var b = new List<Vector2>(); var d = new List<Vector2>(); var ix = new List<int>(); void Put(Inst i, int row, float[] sz) { int o = v.Count; for (int k = 0; k < 4; k++) { v.Add(new Vector3(i.x, i.y, i.z)); a.Add(V(k is 1 or 2 ? .5f : -.5f, k > 1 ? 1 : 0)); b.Add(V(row, i.yaw * Mathf.Deg2Rad)); d.Add(V(sz[0], sz[1]) * i.s); } ix.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 }); }
                if (c == q * q) { for (int t = 0; t < 2600; t++) { float x = R(-420, 420), z = R(514, 760), y = Hill(x, z), u = R(), yw = R(0, 360), s = R(.8f, 1.2f); if (L.Fbm(x, z, 60, 2, 600) > -.1f && y > 6) Put(new Inst { x = x, y = y - .3f, z = z, yaw = yw, s = s }, u < .7f ? 0 : 2, u < .7f ? info.spruceA : info.pine); } }
                else foreach (var (n, row, sz) in all) if (K.TryGetValue(n, out var l)) foreach (var i in l) if (Mathf.Clamp((int)((i.x + Half) / cs), 0, q - 1) == c % q && Mathf.Clamp((int)((i.z + Half) / cs), 0, q - 1) == c / q) Put(i, row, sz);
                if (v.Count == 0) continue; var m = new UMesh { indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetUVs(0, a); m.SetUVs(1, b); m.SetUVs(2, d); m.SetTriangles(ix, 0); var bo = m.bounds; bo.Encapsulate(bo.max + Vector3.up * 19); bo.Expand(new Vector3(9, 0, 9)); m.bounds = bo; m = WA.Save(m, "far_" + c); m.bounds = bo; GameObjectUtility.SetStaticEditorFlags(Obj("far_" + c, "FarTrees", m, WA.Imp), StaticEditorFlags.OccludeeStatic);
            }
        }
        static void Colliders(Dictionary<string, List<Inst>> K)
        {
            var cells = new Dictionary<int, GameObject>(); foreach (var (n, r) in new[] { ("spruceA", .24f), ("spruceB", .19f), ("pine", .26f), ("birch", .15f), ("dead", .18f) }) if (K.TryGetValue(n, out var l)) foreach (var i in l) { int c = CellOf(i); if (!cells.TryGetValue(c, out var g)) { g = cells[c] = new GameObject("c" + c); g.transform.SetParent(Kid("TreeColliders")); } var cc = g.AddComponent<CapsuleCollider>(); cc.radius = r * i.s; cc.height = 5; cc.center = new Vector3(i.x, i.y + 2.3f, i.z); }
            foreach (var kv in K) { if (!kv.Key.StartsWith("moss") && kv.Key is not ("boulder" or "cliff" or "log" or "stump")) continue; var m = WA.Get("p_" + kv.Key + "_LOD1")["prop"]; foreach (var i in kv.Value) { if (m.bounds.size.y * i.s < .3f) continue; var g = new GameObject(kv.Key); g.transform.SetParent(Kid("RockColliders")); g.transform.SetPositionAndRotation(new Vector3(i.x, i.y, i.z), Quaternion.Euler(0, i.yaw, 0)); g.transform.localScale = Vector3.one * i.s; var mc = g.AddComponent<MeshCollider>(); mc.convex = true; mc.sharedMesh = m; } }
        }

        /// <summary>岩の当たり判定を、近くで見える形そのものにする。包む凸形だとくぼみが埋まり、置いた物が宙に浮く。配置を決める間は中が詰まった凸形を使い、最後に替える。</summary>
        static void FitRocks() { foreach (var c in Kid("RockColliders").GetComponentsInChildren<MeshCollider>()) { c.sharedMesh = null; c.convex = false; c.sharedMesh = WA.Get("p_" + c.name + "_LOD0")["prop"]; } }

        /// <summary>扉ごとに、壁と家具に当たらず開ける角度を両側で測り、屋内の側と番号を書き込む。</summary>
        static void FitDoors()
        {
            var ds = UnityEngine.Object.FindObjectsByType<Door>(FindObjectsSortMode.None).OrderBy(d => Door.IdOf(d.transform.position)).ToList(); var cs = ds.Select(d => d.Leaf.GetComponent<BoxCollider>()).ToList(); foreach (var c in cs) c.enabled = false; Physics.SyncTransforms(); var hit = new Collider[8];
            float Free(Door d, BoxCollider c, int side)
            {   // 戸板の先 7 割が何にも触れない最大の角度。+z 側へは負の角度
                float w = c.size.x * c.transform.localScale.x, h = c.size.y * c.transform.localScale.y; for (int a = 20; a <= 100; a += 4) { var q = d.transform.rotation * Quaternion.Euler(0, -side * a, 0); int n = Physics.OverlapBoxNonAlloc(d.transform.position + q * new Vector3(w * .65f, h * .5f, 0), new Vector3(w * .34f, h * .5f - .06f, .03f), hit, q, ~0, QueryTriggerInteraction.Ignore); if (n > 0) return a - 6; } return 100;
            }
            for (int i = 0; i < ds.Count; i++)
            {
                var d = ds[i]; bool In(float z) { var p = d.transform.TransformPoint(new Vector3(cs[i].size.x * .5f, 1, z)); return data.Roof(p.x, p.z) > 1.6f && Physics.Raycast(p, Vector3.up, 6); }
                float f = Free(d, cs[i], 1), b = Free(d, cs[i], -1); bool p = In(1.0f), m = In(-1.0f); if (d.name == "door_ext") { p = d.transform.InverseTransformPoint(d.transform.parent.position).z > 0; m = !p; } // 外の扉は、建物の中心がある側が屋内
                d.Fit(f, b, p == m ? 0 : p ? 1 : -1, Door.IdOf(d.transform.position)); EditorUtility.SetDirty(d);
            }
            foreach (var c in cs) c.enabled = true; Physics.SyncTransforms(); Debug.Log("[world] 扉 " + ds.Count + " 枚 番号の重複 " + (ds.Count - ds.Select(d => d.Id).Distinct().Count()));
        }

        // ---- 北の陸続きの遠景と、世界の外へ出ない壁
        static float Hill(float x, float z) { float h = 30 + 34 * (1 - Mathf.Abs(L.Fbm(x, z, 150, 4, 610))) + L.Fbm(x, z, 40, 3, 620) * 9 + (z - 511) * .05f - L.S(230, 430, Mathf.Abs(x - 50)) * 90; return Mathf.Lerp(lay.H(Mathf.Clamp(x, -511, 511), 511), h, L.S(511, 560, z)); }
        static void Backdrop()
        {
            const int nz = 26; var xs = new List<float>(); for (float x = -480; x < 512; x += x > 18 && x < 96 ? 1 : 12) xs.Add(x); xs.Add(511); int nx = xs.Count - 1; var v = new List<Vector3>(); var ix = new List<int>(); for (int j = 0; j <= nz; j++) foreach (float x in xs) { float t = (j - 1) / (float)(nz - 1), z = j == 0 ? 509.5f : 511.2f + t * t * 330 + t * 20; v.Add(new Vector3(x, j == 0 ? lay.H(x, 509.5f) - .6f : Hill(x, z) - (j == 1 ? .04f : 0), z)); } // 陸の縁の内側から始めて、すき間を作らない
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { int k = j * (nx + 1) + i; ix.AddRange(new[] { k, k + nx + 1, k + nx + 2, k, k + nx + 2, k + 1 }); }
            var tmp = new UMesh { vertices = v.ToArray(), triangles = ix.ToArray() }; tmp.RecalculateNormals(); var m = WA.Save(WA.Pack("backdrop", v.ToArray(), tmp.normals, v.Select(p => V(p.x, p.z) / 9).ToArray(), Enumerable.Repeat(V(14, 0), v.Count).ToArray(), Enumerable.Repeat(new Color(.7f, .7f, .7f, 1), v.Count).ToArray(), ix.ToArray()), "backdrop"); UnityEngine.Object.DestroyImmediate(tmp); Obj("Backdrop", "FarTrees", m, WA.Prop2());
            void Wall(Vector3 c, Vector3 s) { var b = Kid("Bounds").gameObject.AddComponent<BoxCollider>(); b.center = c; b.size = s; } Wall(new(0, 60, 503), new(1024, 220, 2)); Wall(new(0, 60, -505), new(1024, 220, 2)); Wall(new(505, 60, 0), new(2, 220, 1024)); Wall(new(-505, 60, 0), new(2, 220, 1024));
        }

        // ---- 屋外の目印
        static bool Blocked(float x, float z, float r) => Physics.CheckSphere(new Vector3(x, data.Height(x, z) + r + .25f, z), r);
        static void Markers()
        {
            rng = new System.Random(77); WorldMarker Mk(string ty, string k, float x, float z, string s, int tier, float yaw = 0, float y = float.NaN) => WA.Marker(Kid("Markers"), ty, k, new Vector3(x, float.IsNaN(y) ? data.Height(x, z) : y, z), yaw, s, tier, false);
            foreach (var (n, p, r, tier) in lay.sites) Mk("site", n, p.x, p.y, n, tier).radius = r;
            // 開始地点: 波打ちぎわ。船（左右どちらか寄り）・海・遠くの家が1枚に入る向きを選び、足もとの先に漂着物を置く
            var wr = lay.places.First(q => q.b == "wreck").p; var st = new List<Vector2>(); var homes = lay.places.Where(q => q.b.StartsWith("cottage") || q.b is "boathouse" or "store" or "rack").Select(q => q.p).ToList(); var cand = new List<(float s, float x, float z, float yaw)>();
            float Ang(Vector2 v) => Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg;
            for (int i = 0; i < 6000; i++)
            {
                float x = R(-165, -40), z = R(-430, -345), h = data.Height(x, z); var p = V(x, z); float d = Vector2.Distance(p, wr); if (h < .35f || h > 1.9f || d < 22 || d > 58 || Blocked(x, z, .8f) || placed.Any(q => Vector2.Distance(q, p) < 1.2f)) continue;
                float aw = Ang(wr - p), best = -1, by = 0; foreach (float off in new[] { -20f, -14f, -8f, 8f, 14f, 20f })
                {   // 横の画角はおよそ ±40 度（iPad は ±30 度）。船は中心から少し外す
                    float yaw = aw + off, house = 0, sea = 0; var fw = V(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)); foreach (var q in homes) { float da = Mathf.Abs(Mathf.DeltaAngle(Ang(q - p), yaw)), dd = Vector2.Distance(q, p); if (da < 27 && dd < 150) house += L.S(150, 60, dd); }
                    for (int k = -4; k <= 4; k++) { float r = (yaw + k * 7) * Mathf.Deg2Rad; if (lay.H(x + Mathf.Sin(r) * 70, z + Mathf.Cos(r) * 70) < -.1f) sea++; }
                    float sc = Mathf.Min(house, 2) * 1.2f + Mathf.Min(sea, 4) * .5f + L.S(55, 30, d) * .8f; if (house < .15f || sea < 2) sc -= 3; if (sc > best) { best = sc; by = yaw; }
                }
                if (best > 0) cand.Add((best, x, z, by));
            }
            foreach (var q in cand.OrderByDescending(q => q.s)) { if (st.Count >= 8) break; if (st.Any(o => Vector2.Distance(o, V(q.x, q.z)) < 5.2f)) continue; st.Add(V(q.x, q.z)); Mk("start", "beach", q.x, q.z, "beach", 0, q.yaw); Debug.Log($"[world] 開始 {st.Count}: ({q.x:0},{q.z:0}) 向き {Mathf.Repeat(q.yaw, 360):0} 点 {q.s:0.0}"); }
            for (int i = 0; i < st.Count; i++)
            {   // 目の前 4〜7m の左右に漂着物を1組ずつ。真正面は歩けるように空ける
                var m = GameObject.FindObjectsByType<WorldMarker>(FindObjectsSortMode.None).First(q => q.type == MarkerType.PlayerStart && Vector2.Distance(V(q.transform.position.x, q.transform.position.z), st[i]) < .1f); var f = m.transform.forward; var rt = m.transform.right; string[][] set = { new[] { "crate", "carton" }, new[] { "drum", "jerrycan" }, new[] { "tyre", "crate" }, new[] { "jerrycan", "milcrate" } };
                var mid = V((m.transform.position + f * 6).x, (m.transform.position + f * 6).z); int near = placed.Count(o => Vector2.Distance(o, mid) < 6);
                for (int k = near; k < 2; k++) { float side = (i + k) % 2 == 0 ? 1 : -1; for (int t = 0; t < 8; t++) { var q = m.transform.position + f * R(4.2f, 7.5f) + rt * side * R(1.7f, 3.4f); if (data.Height(q.x, q.z) < .15f || Blocked(q.x, q.z, .9f) || placed.Any(o => Vector2.Distance(o, V(q.x, q.z)) < 1.4f) || lay.places.Any(o => o.b == "boat" && Vector2.Distance(o.p, V(q.x, q.z)) < 4.8f)) continue; Prop(set[i % 4][k], q.x, q.z, R(0, 360)); break; } }
            }
            var kinds = new Dictionary<string, (string k, int n)[]> { ["beach"] = new[] { ("passenger", 3) }, ["village"] = new[] { ("resident", 9), ("fisher", 4) }, ["sawmill"] = new[] { ("logger", 5) }, ["clinic"] = new[] { ("patient", 5), ("medic", 2) }, ["cabin"] = new[] { ("ranger", 1) }, ["camp"] = new[] { ("soldier", 9) }, ["lighthouse"] = new[] { ("resident", 2) }, ["checkpoint"] = new[] { ("soldier", 3) } };
            foreach (var s in lay.sites) if (kinds.TryGetValue(s.name, out var ks)) foreach (var (k, n) in ks) for (int i = 0, q = 0; i < 900 && q < n; i++) { float a = R(0, 6.28f), r = Mathf.Sqrt(R()) * (s.name == "beach" ? 130 : s.r), x = s.p.x + Mathf.Cos(a) * r, z = s.p.y + Mathf.Sin(a) * r; if (data.Height(x, z) < .8f || lay.Slope(x, z) > .5f || Blocked(x, z, .9f) || st.Any(p0 => Vector2.Distance(p0, V(x, z)) < 64)) continue; Mk("infected", k, x, z, s.name, s.tier, R(0, 360)); q++; }
            for (int i = 0, q = 0; i < 600 && q < 16; i++) { var r = lay.roads[rng.Next(lay.roads.Count)]; var p = r.p[rng.Next(r.p.Count)] + V(R(-14, 14), R(-14, 14)); if (lay.sites.Any(s => Vector2.Distance(s.p, p) < s.r) || st.Any(q0 => Vector2.Distance(q0, p) < 64) || data.Height(p.x, p.y) < 1 || lay.Slope(p.x, p.y) > .5f || Blocked(p.x, p.y, .9f)) continue; Mk("infected", "wanderer", p.x, p.y, "wild", 1, R(0, 360)); q++; }
            for (int i = 0, q = 0; i < 900 && q < 22; i++) { float x = R(-300, 330), z = R(-330, 440); if (F(forest, x, z) < .35f || lay.Slope(x, z) > .5f || Blocked(x, z, .5f)) continue; Mk("loot", q % 3 == 0 ? "mushroom" : q % 3 == 1 ? "berry" : "wood", x, z, "wild", 1, R(0, 360)); q++; }
            for (int k = 40; k < lay.river.Count - 60; k += 110) Mk("water", "river", lay.river[k].x, lay.river[k].y, "river", 1, 0, lay.riverY[k]); for (int i = 0; i < 4; i++) { float a = i * 1.57f + .4f; var p = L.Lake + V(Mathf.Cos(a), Mathf.Sin(a)) * (L.LakeR - 2); Mk("water", "lake", p.x, p.y, "tarn", 2, 0, L.LakeY); }
        }

        // ---- 経路
        static void Nav()
        {
            Physics.SyncTransforms(); var src = new List<NavMeshBuildSource>(); var mk = UnityEngine.Object.FindObjectsByType<Door>(FindObjectsSortMode.None).Select(d => new NavMeshBuildMarkup { root = d.transform, ignoreFromBuild = true }).ToList();
            foreach (var t in root.GetComponentsInChildren<Transform>()) if (t.name is "col_prop" or "col_roof" or "col_ceil" or "col_lintel" or "col_glass" or "RockColliders" or "TreeColliders" or "Props" or "Bounds") mk.Add(new NavMeshBuildMarkup { root = t, overrideArea = true, area = 1 });
            var b = new Bounds(new Vector3(0, 40, 0), new Vector3(1000, 200, 1000)); NavMeshBuilder.CollectSources(b, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, mk, src); void Ban(Vector3 c, Vector3 s) => src.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox, transform = Matrix4x4.Translate(c), size = s, area = 1 }); Ban(new(0, -30.55f, 0), new(1100, 60, 1100)); Ban(new(L.Lake.x, L.LakeY - 5.7f, L.Lake.y), new(80, 10, 80)); // 深い水には入らない
            var s = NavMesh.GetSettingsByID(0); s.agentRadius = .30f; s.agentHeight = 1.8f; s.agentClimb = .42f; s.agentSlope = 44; s.overrideVoxelSize = true; s.voxelSize = .1f; s.overrideTileSize = true; s.tileSize = 256; s.minRegionArea = 3; var d = SaveA(NavMeshBuilder.BuildNavMeshData(s, src, b, Vector3.zero, Quaternion.identity), "NavMesh.asset"); var g = new GameObject("NavMesh"); g.transform.SetParent(root); g.SetActive(false); var sf = g.AddComponent<Unity.AI.Navigation.NavMeshSurface>(); sf.agentTypeID = 0; sf.navMeshData = d; g.SetActive(true); Debug.Log($"[world] 経路の元 {src.Count}");
        }
    }
}
