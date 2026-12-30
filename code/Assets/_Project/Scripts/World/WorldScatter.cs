using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vargsund.World
{
    /// <summary>木・岩・草を同じ形ごとにまとめて描く。近い順に 細かい形 → 粗い形 → 板（遠景）と切り替える。</summary>
    [ExecuteAlways]
    public sealed class WorldScatter : MonoBehaviour
    {
        public const float TreeFar = 67;
        public ScatterData data;
        [Range(0, 1.5f)] public float grassDensity = 1;
        [Range(.5f, 1.5f)] public float lodScale = 1;
        public float grassDistance = 34, shadowDistance = 45;
        public int DrawCalls { get; private set; }
        public int Triangles { get; private set; }
        public int ShadowTriangles { get; private set; }

        const int Batch = 500; const float GrassCell = 6, Fade = 3;
        CharacterController focus; float lookAt; static readonly int FocusId = Shader.PropertyToID("_VFocus");
        static readonly int FadeId = Shader.PropertyToID("_Fade"), FarId = Shader.PropertyToID("_VTreeFar");
        readonly Plane[] planes = new Plane[6]; readonly Matrix4x4[] buf = new Matrix4x4[Batch];
        sealed class Lists { public readonly List<Matrix4x4> near = new(), mid = new(), shadow = new(); public readonly MaterialPropertyBlock pn = new(), pm = new(); }
        sealed class GCell { public List<Matrix4x4>[] m; public float y0, y1; }
        Lists[] lists, grassLists; CullingGroup group; bool[] seen; Camera groupCam, target; Vector3 seenAt;
        readonly Dictionary<long, GCell> grassCells = new(); readonly List<long> drop = new();

        // カメラが描く直前に積む。後から作ったカメラ、動かした直後、Camera.Render() のどれでも同じ絵になる
        // たき火などのまわりで草を生やさない円（x, z, 半径）
        static readonly List<Vector3> holes = new(); static readonly List<Vector3> dirty = new();
        public static void Clear(Vector3 p, float r) { var h = new Vector3(p.x, p.z, r); holes.Add(h); dirty.Add(h); }
        public static void Restore(Vector3 p) { int i = holes.FindIndex(h => Mathf.Abs(h.x - p.x) < .01f && Mathf.Abs(h.y - p.z) < .01f); if (i >= 0) { dirty.Add(holes[i]); holes.RemoveAt(i); } }
        static bool InHole(float x, float z) { for (int i = 0; i < holes.Count; i++) { float a = x - holes[i].x, b = z - holes[i].y; if (a * a + b * b < holes[i].z * holes[i].z) return true; } return false; }
        void OnEnable() { lists = null; grassCells.Clear(); RenderPipelineManager.beginCameraRendering += Before; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= Before; group?.Dispose(); group = null; seen = null; }
        void Before(ScriptableRenderContext _, Camera cam) { if (cam.cameraType == CameraType.Game && (cam.cullingMask & 1 << gameObject.layer) != 0) Draw(cam); }

        /// <summary>1台のカメラの分を積む。</summary>
        void Draw(Camera cam)
        {
            if (!data) return; target = cam;
            if (Application.isPlaying) { if (!focus && Time.unscaledTime > lookAt) { lookAt = Time.unscaledTime + 1; focus = FindFirstObjectByType<CharacterController>(); } bool see = focus && focus.enabled && (focus.transform.position - cam.transform.position).sqrMagnitude < 64; var f = see ? focus.bounds.center + Vector3.up * .25f : default; Shader.SetGlobalVector(FocusId, new Vector4(f.x, f.y, f.z, see ? 1 : 0)); } else Shader.SetGlobalVector(FocusId, default);
            if (lists == null) { lists = Make(data.kinds.Length); grassLists = Make(data.grass.Length); }
            DrawCalls = Triangles = ShadowTriangles = 0; var c = cam.transform.position; GeometryUtility.CalculateFrustumPlanes(cam, planes); if (Application.isPlaying) Occlusion(cam);
            float zoom = Mathf.Clamp(Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / .577f, .3f, 1.2f), ls = lodScale / zoom, cs = data.cellSize; int n = data.cellCount;
            foreach (var l in lists) { l.near.Clear(); l.mid.Clear(); l.shadow.Clear(); }
            for (int cz = 0; cz < n; cz++) for (int cx = 0; cx < n; cx++)
            {
                int ci = cz * n + cx; float dx = Mathf.Max(0, Mathf.Abs(data.origin.x + (cx + .5f) * cs - c.x) - cs * .5f), dz = Mathf.Max(0, Mathf.Abs(data.origin.y + (cz + .5f) * cs - c.z) - cs * .5f), cd = Mathf.Sqrt(dx * dx + dz * dz);
                bool visible = seen == null || seen[ci]; if (!visible && cd > shadowDistance) continue;
                for (int k = 0; k < data.kinds.Length; k++)
                {
                    var K = data.kinds[k]; int a = K.cells[ci], b = K.cells[ci + 1]; float e0 = K.nearEnd * ls, e1 = K.midEnd * ls; if (a == b || cd > e1) continue; var L = lists[k];
                    for (int i = a; i < b; i++)
                    {
                        int o = i * 5; float x = K.data[o], y = K.data[o + 1], z = K.data[o + 2], s = K.data[o + 4], d = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.z) * (z - c.z)); if (d > e1) continue;
                        bool view = visible && Inside(x, y + K.height * s * .5f, z, Mathf.Max(K.radius, K.height * .5f) * s), sh = K.shadow && d < (K.height < 2 ? Mathf.Min(shadowDistance, 20) : shadowDistance) && Inside(x, y + K.height * s * .5f, z, (K.radius + K.height * 1.4f) * s); /* 小物の影は近くだけ。影が画面に届かない物は積まない */ if (!view && !sh) continue;
                        var m = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, K.data[o + 3], 0), new Vector3(s, s, s)); if (view) { if (d < e0) L.near.Add(m); if (d > e0 - Fade) L.mid.Add(m); } if (sh) L.shadow.Add(m);
                    }
                }
            }
            for (int k = 0; k < lists.Length; k++)
            {
                var K = data.kinds[k]; var L = lists[k]; float e0 = K.nearEnd * ls; L.pn.SetVector(FadeId, new Vector4(e0 - Fade, e0, 1)); L.pm.SetVector(FadeId, new Vector4(e0 - Fade, e0, -1));
                Emit(K.near, L.near, L.pn, ShadowCastingMode.Off, c); Emit(K.mid, L.mid, L.pm, ShadowCastingMode.Off, c); Emit(K.shade is { Length: > 0 } ? K.shade : K.mid, L.shadow, null, ShadowCastingMode.ShadowsOnly, c);
            }
            Shader.SetGlobalVector(FarId, new Vector4(TreeFar * ls - 6, TreeFar * ls)); Grass(c);
        }
        static Lists[] Make(int n) { var a = new Lists[n]; for (int i = 0; i < n; i++) a[i] = new Lists(); return a; }

        void Emit(ScatterData.Part[] parts, List<Matrix4x4> ms, MaterialPropertyBlock pb, ShadowCastingMode sm, Vector3 c)
        {
            if (ms.Count == 0) return;
            foreach (var p in parts)
            {
                var rp = new RenderParams(p.mat) { camera = target, matProps = pb, shadowCastingMode = sm, receiveShadows = true, worldBounds = new Bounds(c, Vector3.one * 400), layer = gameObject.layer }; int tri = (int)p.mesh.GetIndexCount(p.sub) / 3;
                for (int i = 0; i < ms.Count; i += Batch) { int q = Mathf.Min(Batch, ms.Count - i); ms.CopyTo(i, buf, 0, q); Graphics.RenderMeshInstanced(rp, p.mesh, p.sub, buf, q); DrawCalls++; if (sm == ShadowCastingMode.ShadowsOnly) ShadowTriangles += q * tri; else Triangles += q * tri; }
            }
        }
        bool Inside(float x, float y, float z, float r) { for (int i = 0; i < 6; i++) { var p = planes[i]; if (p.normal.x * x + p.normal.y * y + p.normal.z * z + p.distance < -r) return false; } return true; }

        void Occlusion(Camera cam)
        {
            int n = data.cellCount;
            if (group == null) { var sp = new BoundingSphere[n * n]; for (int i = 0; i < n * n; i++) { float x = data.origin.x + (i % n + .5f) * data.cellSize, z = data.origin.y + (i / n + .5f) * data.cellSize; sp[i] = new BoundingSphere(new Vector3(x, data.Height(x, z) + 6, z), data.cellSize * .75f + 6); } group = new CullingGroup(); group.SetBoundingSpheres(sp); group.SetBoundingSphereCount(n * n); seen = new bool[n * n]; groupCam = null; }
            // 遮蔽の結果は前の画面のもの。カメラが替わった時と大きく動いた時は使わない
            bool jump = groupCam != cam || (cam.transform.position - seenAt).sqrMagnitude > 9; seenAt = cam.transform.position; if (groupCam != cam) { group.targetCamera = cam; groupCam = cam; } if (jump) { for (int i = 0; i < seen.Length; i++) seen[i] = true; return; }
            for (int i = 0; i < seen.Length; i++) seen[i] = group.IsVisible(i);
        }

        // --- 草: カメラの近くの区画だけ、位置から決まる乱数でその場で作る
        void Grass(Vector3 c)
        {
            if (dirty.Count > 0) { foreach (var h in dirty) for (int j = Mathf.FloorToInt((h.y - h.z) / GrassCell); j <= Mathf.FloorToInt((h.y + h.z) / GrassCell); j++) for (int i = Mathf.FloorToInt((h.x - h.z) / GrassCell); i <= Mathf.FloorToInt((h.x + h.z) / GrassCell); i++) grassCells.Remove(((long)i << 32) ^ (uint)j); dirty.Clear(); } // かかる区画だけ作り直す
            foreach (var l in grassLists) l.near.Clear(); float R = grassDistance; if (grassDensity <= .01f || data.grass.Length == 0) return; int r = Mathf.CeilToInt(R / GrassCell), cx = Mathf.FloorToInt(c.x / GrassCell), cz = Mathf.FloorToInt(c.z / GrassCell), made = 0;
            for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++)
            {
                int gx = cx + i, gz = cz + j; float mx = (gx + .5f) * GrassCell, mz = (gz + .5f) * GrassCell, d = Mathf.Sqrt((mx - c.x) * (mx - c.x) + (mz - c.z) * (mz - c.z)); if (d > R + 4) continue; long key = ((long)gx << 32) ^ (uint)gz;
                if (!grassCells.TryGetValue(key, out var g)) { if (Application.isPlaying && made > 6 && d > 14) continue; g = MakeCell(gx, gz); grassCells[key] = g; made++; }
                if (g.m == null || !Inside(mx, (g.y0 + g.y1) * .5f, mz, GrassCell * .75f + (g.y1 - g.y0) * .5f + .8f)) continue; float keep = grassDensity * Mathf.Lerp(1, .38f, Mathf.InverseLerp(9, R, d));
                for (int k = 0; k < g.m.Length; k++) { if (g.m[k] == null) continue; int q = Mathf.Min(g.m[k].Count, Mathf.CeilToInt(g.m[k].Count * keep)); int to = d > 11 && k is 6 or 7 && d > 11 && grassLists.Length > 15 ? k + 8 : k; if (d < R - 4.3f) { for (int t = 0; t < q; t++) grassLists[to].near.Add(g.m[k][t]); } else for (int t = 0; t < q; t++) { var m = g.m[k][t]; float ex = m.m03 - c.x, ez = m.m23 - c.z; if (ex * ex + ez * ez < (R + .6f) * (R + .6f)) grassLists[to].near.Add(m); } } // 端の区画では、もう透明になった草を積まない
            }
            for (int k = 0; k < grassLists.Length; k++) { grassLists[k].pn.SetVector(FadeId, new Vector4(R * .72f, R, 1)); Emit(data.grass[k].near, grassLists[k].near, grassLists[k].pn, ShadowCastingMode.Off, c); }
            if (grassCells.Count > 700) { drop.Clear(); foreach (var kv in grassCells) { int gx = (int)(kv.Key >> 32), gz = (int)(uint)kv.Key; if (Mathf.Abs(gx - cx) > r + 4 || Mathf.Abs(gz - cz) > r + 4) drop.Add(kv.Key); } foreach (var k in drop) grassCells.Remove(k); }
        }
        // 束の半径ぶんのどこかが道や床にかかるなら生やさない
        bool Bare(float x, float z) => (data.Grass(x, z) & 31) == 0 || (data.Grass(x + .55f, z) & 31) == 0 || (data.Grass(x - .55f, z) & 31) == 0 || (data.Grass(x, z + .55f) & 31) == 0 || (data.Grass(x, z - .55f) & 31) == 0;
        // 高さと幅を別々に変え、同じ束が並んで見えないようにする
        static Vector3 Size(float a, float b, float x) { float w = .66f + a * .70f, t = Mathf.Repeat(b * 7.3f + x * .61f, 1); return new Vector3(Mathf.Repeat(b * 31.7f + x, 1) > .5f ? w : -w, w * Mathf.Lerp(.52f, 1.34f, t), w); } // 半分は左右を裏返す
        static float Hash(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xffffff) / 16777216f; }
        GCell MakeCell(int gx, int gz)
        {
            var g = new GCell { y0 = 1e9f, y1 = -1e9f }; uint s = (uint)(gx * 73856093 ^ gz * 19349663) | 1; for (int i = 0; i < 4; i++) Hash(ref s); int max = (int)(GrassCell * GrassCell * 2.6f);
            for (int i = 0; i < max; i++)
            {
                float x = (gx + Hash(ref s)) * GrassCell, z = (gz + Hash(ref s)) * GrassCell, h = Hash(ref s), h2 = Hash(ref s), yaw = Hash(ref s) * 360, sc = Hash(ref s); byte b = data.Grass(x + (sc - .5f) * 2.2f, z + (h2 - .5f) * 2.2f); int den = b & 31; bool fill = h * 31 >= den; if (fill && b >> 5 is 2 or 4 or 5 && fill) continue; if (den < 5 || Bare(x, z) || holes.Count > 0 && InHole(x, z) || fill && h * 31 > den * 1.7f + 5) continue; // すき間は低い草で埋め、境目をぼかす
                int k = fill ? 2 : (b >> 5) switch { 0 => h2 < .26f ? 0 : h2 < .50f ? 12 : h2 < .70f ? 1 : h2 < .9f ? 13 : 2, 1 => h2 < .13f ? 3 : h2 < .27f ? 4 : h2 < .32f ? 10 : h2 < .35f ? 11 : h2 < .47f ? 1 : h2 < .58f ? 13 : 2, 2 => 5, 3 => 2, 4 => 6, 5 => h2 < .56f ? 7 : h2 < .88f ? 8 : 9, _ => 1 }; if (k >= data.grass.Length) continue; g.m ??= new List<Matrix4x4>[data.grass.Length]; g.m[k] ??= new List<Matrix4x4>(); float y = data.Height(x, z); g.y0 = Mathf.Min(g.y0, y); g.y1 = Mathf.Max(g.y1, y);
                var up = Vector3.Lerp(Vector3.up, data.Normal(x, z), .7f); g.m[k].Add(Matrix4x4.TRS(new Vector3(x, y - .05f, z), Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, yaw, 0), Size(sc, h2, x)));
            }
            return g;
        }
    }
}
