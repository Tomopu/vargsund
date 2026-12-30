using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WA = Vargsund.World.EditorTools.WorldAssets;

namespace Vargsund.World.EditorTools
{
    /// <summary>実機で見つかった不具合の全数検査。水面の縁の浮き、裏の見える岩、体が通れない屋内。結果は Preview/world/checks/defects.txt。</summary>
    public static class WorldDefects
    {
        static readonly StringBuilder log = new(); static int bad; static ScatterData data; static void P(string s) { log.AppendLine(s); Debug.Log("[defect] " + s); } static void T(bool ok, string s) { if (!ok) bad++; P((ok ? "合格 " : "不合格 ") + s); }
        public static void Run()
        {
            EditorSceneManager.OpenScene(WorldBuilder.Scene); data = Object.FindFirstObjectByType<WorldScatter>().data; Physics.SyncTransforms(); log.Clear(); bad = 0; Water(); Rocks(); Rooms(); Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/defects.txt", log.ToString()); EditorApplication.Exit(0);
        }
        // ---- 1. 水面: 形の縁（1 枚の面だけが使う辺）が、地面より上に出ていないか
        static void Water()
        {
            shore.Clear(); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name is "Sea" or "Surf_bay" or "Surf_south"))
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices.Select(p => r.transform.TransformPoint(p)).ToArray(); var ix = m.triangles; var n = new Dictionary<(Vector2Int, Vector2Int), (int c, Vector3 a, Vector3 b)>(); Vector2Int K(Vector3 p) => Vector2Int.RoundToInt(new Vector2(p.x, p.z) * 50); for (int i = 0; i < ix.Length; i += 3) for (int k = 0; k < 3; k++) { var a = v[ix[i + k]]; var b = v[ix[i + (k + 1) % 3]]; var ka = K(a); var kb = K(b); if (ka == kb) continue; var q = ka.x < kb.x || ka.x == kb.x && ka.y < kb.y ? (ka, kb) : (kb, ka); n[q] = (n.TryGetValue(q, out var o) ? o.c + 1 : 1, a, b); }
                var set = shore[r.name] = new(); foreach (var e in n.Values.Where(e => e.c == 1)) { int c = Mathf.Min(6000, Mathf.CeilToInt(Vector3.Distance(e.a, e.b) / .3f)); for (int i = 0; i <= c; i++) { var p = Vector3.Lerp(e.a, e.b, i / (float)Mathf.Max(1, c)); set.Add(Vector2Int.FloorToInt(new Vector2(p.x, p.z) * 2)); } }
            }
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.sharedMaterial && r.sharedMaterial.shader.name == "Vargsund/Water"))
            {
                var m = r.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices.Select(p => r.transform.TransformPoint(p)).ToArray(); var ix = m.triangles; var key = new Dictionary<(Vector3Int, Vector3Int), int>(); var at = new Dictionary<(Vector3Int, Vector3Int), (Vector3, Vector3)>(); Vector3Int K(Vector3 p) => Vector3Int.RoundToInt(p * 100); float area = 0;
                for (int i = 0; i < ix.Length; i += 3) { area += Vector3.Cross(v[ix[i + 1]] - v[ix[i]], v[ix[i + 2]] - v[ix[i]]).magnitude * .5f; for (int k = 0; k < 3; k++) { var a = v[ix[i + k]]; var b = v[ix[i + (k + 1) % 3]]; var ka = K(a); var kb = K(b); if (ka == kb) continue; var q = ka.x < kb.x || ka.x == kb.x && (ka.z < kb.z || ka.z == kb.z && ka.y < kb.y) ? (ka, kb) : (kb, ka); key[q] = key.GetValueOrDefault(q) + 1; at[q] = (a, b); } }
                int n = 0, air = 0; float worst = 0; Vector3 wp = default; var spots = new List<Vector3>(); foreach (var kv in key.Where(e => e.Value == 1)) { var (a, b) = at[kv.Key]; int c = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / .25f)); for (int i = 0; i <= c; i++) { var p = Vector3.Lerp(a, b, i / (float)c); if (Mathf.Abs(p.x) > 505 || Mathf.Abs(p.z) > 505) continue; n++; float gap = p.y - data.Height(p.x, p.z); if (gap <= .02f || Joined(r, p)) continue; /* ほかの水面へ 15cm 以内の段差でつながる */ air++; if (spots.All(s => (s - p).sqrMagnitude > 16)) spots.Add(p); if (gap > worst) { worst = gap; wp = p; } } }
                T(air == 0, $"水面 {r.name}: 広さ {area:0}m² 縁 {n} 点中、浮いている {air} 点、最大 {worst:0.00}m {wp} {(spots.Count > 0 ? "場所 " + string.Join(" ", spots.Take(14).Select(s => $"({s.x:0},{s.z:0})")) : "")}");
            }
            // 遊びの側の水の地図: 水があることになっているのに、見える水面が無い所と、その逆
            var cols = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.sharedMaterial && r.sharedMaterial.shader.name == "Vargsund/Water").Select(r => { var g = new GameObject("w"); g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; return c; }).ToList(); Physics.SyncTransforms(); int a1 = 0, a2 = 0, a3 = 0; string e1 = "", e2 = "", e3 = "";
            for (float z = -500; z < 500; z += 1) for (float x = -500; x < 500; x += 1) { float g = data.Height(x + .5f, z + .5f); int w = data.Water(x + .5f, z + .5f, out float wy); bool map = w != 0 && wy > g + .08f; float top = -99; var ray = new Ray(new Vector3(x + .5f, 120, z + .5f), Vector3.down); foreach (var c in cols) if (c.Raycast(ray, out var h, 200)) top = Mathf.Max(top, h.point.y); bool see = top > g + .08f; if (map && !see) { a1++; if (a1 % 40 == 1 && e1.Length < 200) e1 += $"({x:0},{z:0}) "; } if (see && !map) { a2++; if (a2 % 40 == 1 && e2.Length < 200) e2 += $"({x:0},{z:0}) "; } if (map && see && Mathf.Abs(wy - top) > .25f) { a3++; if (a3 % 20 == 1 && e3.Length < 200) e3 += $"({x:0},{z:0}) "; } }
            foreach (var c in cols) Object.DestroyImmediate(c.gameObject); foreach (var c in sheets.Values) Object.DestroyImmediate(c.gameObject); sheets.Clear(); T(a1 == 0, $"水の地図にだけ水がある {a1}m² {e1}"); T(a2 == 0, $"見えるだけで地図に無い水 {a2}m² {e2}"); T(a3 == 0, $"水面の高さが 25cm 以上ちがう {a3}m² {e3}");
        }
        static readonly Dictionary<string, HashSet<Vector2Int>> shore = new(); /* 海の水面ごとの、縁の点（0.5m の升） */ static readonly Dictionary<MeshRenderer, MeshCollider> sheets = new();
        static bool Joined(MeshRenderer self, Vector3 p)
        {
            if (sheets.Count == 0) { foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.sharedMaterial && r.sharedMaterial.shader.name == "Vargsund/Water")) { var g = new GameObject("sheet"); g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = r.GetComponent<MeshFilter>().sharedMesh; sheets[r] = c; } Physics.SyncTransforms(); }
            // 海どうし: 相手の水面の縁が同じ高さですぐ隣にあれば、つながっている（沖の三角形は大きすぎて光線では当たらない）
            if (Mathf.Abs(p.y) < .06f) { var c = Vector2Int.FloorToInt(new Vector2(p.x, p.z) * 2); foreach (var kv in shore) if (kv.Key != self.name) for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) if (kv.Value.Contains(c + new Vector2Int(i, j))) return true; }
            foreach (var kv in sheets) if (kv.Key != self) foreach (var o in new[] { Vector3.zero, new(.3f, 0, 0), new(-.3f, 0, 0), new(0, 0, .3f), new(0, 0, -.3f) }) if (kv.Value.Raycast(new Ray(p + o + Vector3.up * 2, Vector3.down), out var h, 4) && Mathf.Abs(h.point.y - p.y) < .15f) return true; return false;
        }
        // ---- 2. 岩: 形ごとの穴と、置いた 1 個ずつを目の高さから見た時の裏
        static readonly string[] Solid = { "moss1", "moss2", "moss3", "moss4", "moss5", "moss6", "boulder", "cliff", "stump", "log" };
        static bool Back(MeshCollider c, Mesh m, Vector3[] v, int[] ix, RaycastHit h, Vector3 dir) { int t = h.triangleIndex * 3; var n = Vector3.Cross(v[ix[t + 1]] - v[ix[t]], v[ix[t + 2]] - v[ix[t]]); return Vector3.Dot(c.transform.TransformDirection(n), dir) > 0; }
        static void Rocks()
        {
            bool old = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; var terrain = Object.FindFirstObjectByType<TerrainCollider>(); var sky = new Dictionary<string, MeshCollider>();
            foreach (var n in Solid)
            {
                foreach (var lod in new[] { "0", "1" })
                {
                    var m = WA.Get("p_" + n + "_LOD" + lod)["prop"]; var g = new GameObject("t_" + n); g.transform.position = new Vector3(0, 900, 0); var c = g.AddComponent<MeshCollider>(); c.sharedMesh = m; Physics.SyncTransforms(); var v = m.vertices; var ix = m.triangles; var b = m.bounds; int hit = 0, back = 0; string per = ""; float R = b.extents.magnitude * 1.2f; var key = new Dictionary<(Vector3Int, Vector3Int), int>(); for (int i = 0; i < ix.Length; i += 3) for (int k = 0; k < 3; k++) { var p = Vector3Int.RoundToInt(v[ix[i + k]] * 2000); var q = Vector3Int.RoundToInt(v[ix[i + (k + 1) % 3]] * 2000); if (p == q) continue; var e = p.x < q.x || p.x == q.x && (p.y < q.y || p.y == q.y && p.z < q.z) ? (p, q) : (q, p); key[e] = key.GetValueOrDefault(e) + 1; }
                    for (int d = 0; d < 10; d++)
                    {   // 8 方向（少し見下ろす）と、真上、真下
                        var dir = d < 8 ? Quaternion.Euler(12, d * 45, 0) * Vector3.forward : d == 8 ? Vector3.down : Vector3.up; var q = Quaternion.LookRotation(dir, d < 8 ? Vector3.up : Vector3.forward); int h0 = 0, b0 = 0; for (int i = -20; i <= 20; i++) for (int j = -20; j <= 20; j++) { var o = g.transform.position + b.center - dir * R * 2 + q * new Vector3(i, j, 0) * (R / 20); if (!c.Raycast(new Ray(o, dir), out var h, R * 4)) continue; h0++; if (Back(c, m, v, ix, h, dir)) b0++; } if (d < 9) { hit += h0; back += b0; } per += $"{(h0 == 0 ? 0 : b0 * 100 / h0)}/";
                    }
                    int open = key.Count(e => e.Value == 1); T(back * 100 < hit * 1.5f, $"形 {n} LOD{lod}: 開いた辺 {open}/{key.Count}、裏が見える割合 横と上 {back * 100f / Mathf.Max(1, hit):0.0}%（8方向/上/下 {per}） 大きさ {b.size}"); if (lod == "0") { c.name = n; sky[n] = c; } else Object.DestroyImmediate(g);
                }
            }
            // 置いてある 1 個ずつを、3m と 8m 離れた目の高さから見る
            foreach (var K in data.kinds.Where(k => Solid.Contains(k.name)))
            {
                var c = sky[K.name]; var m = c.sharedMesh; var v = m.vertices; var ix = m.triangles; int all = 0, badN = 0, fly = 0; var w = new List<(float r, Vector3 p, float s)>(); var fl = new List<(float g, Vector3 p)>(); int cnt = K.data.Length / 5;
                for (int i = 0; i < cnt; i++)
                {
                    var p = new Vector3(K.data[i * 5], K.data[i * 5 + 1], K.data[i * 5 + 2]); float yaw = K.data[i * 5 + 3], s = K.data[i * 5 + 4]; all++; c.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); c.transform.localScale = Vector3.one * s; Physics.SyncTransforms(); var b = c.bounds; int h0 = 0, b0 = 0;
                    for (int d = 0; d < 8; d++) foreach (float far in new[] { 2.2f, 7f }) { var u = Quaternion.Euler(0, d * 45, 0) * Vector3.forward; var e = b.center + u * (Mathf.Max(b.extents.x, b.extents.z) + far); e.y = data.Height(e.x, e.z) + 1.65f; if (e.y < b.min.y - 6) continue; for (int q = 0; q < 25; q++) { var t = b.center + Vector3.Scale(b.extents, new Vector3((q % 5 - 2) * .42f, (q / 5 - 2) * .46f, (q % 5 - 2) * .42f * (q % 2 == 0 ? 1 : -1))); var dir = (t - e).normalized; if (!c.Raycast(new Ray(e, dir), out var h, 60)) continue; if (terrain.Raycast(new Ray(e, dir), out var g, h.distance)) continue; h0++; if (Back(c, m, v, ix, h, dir)) b0++; } }
                    if (h0 > 6 && b0 > h0 * .03f) { badN++; w.Add((b0 / (float)h0, p, s)); }
                    // 底が地面から離れていないか: 外側の下の縁 12 点
                    float gap = 9; for (int d = 0; d < 12; d++) { var u = Quaternion.Euler(0, d * 30, 0) * Vector3.forward; var o = b.center + u * Mathf.Min(b.extents.x, b.extents.z) * .55f; if (c.Raycast(new Ray(new Vector3(o.x, b.min.y - 2, o.z), Vector3.up), out var h, 30)) gap = Mathf.Min(gap, h.point.y - data.Height(o.x, o.z)); } if (gap < 9 && gap > .05f) { fly++; fl.Add((gap, p)); }
                }
                T(badN == 0, $"置いた岩 {K.name}: {all} 個中、裏が見える {badN} 個 {string.Join(" ", w.OrderByDescending(q => q.r * q.s).Take(8).Select(q => $"({q.p.x:0},{q.p.z:0})×{q.s:0.0}:{q.r * 100:0}%"))}"); T(fly == 0, $"    全部の縁が地面から浮いた物 {fly} 個 {string.Join(" ", fl.OrderByDescending(q => q.g).Take(8).Select(q => $"({q.p.x:0},{q.p.z:0}):{q.g:0.00}m"))}");
            }
            foreach (var c in sky.Values) Object.DestroyImmediate(c.gameObject); Physics.queriesHitBackfaces = old;
        }
        // ---- 3. 屋内: 0.05m の升で床を調べ、壁や家具までの余裕が一番広い道をたどる
        static readonly string[] Inside = { "cottage_a", "cottage_a2", "cottage_a3", "cottage_b", "cottage_b2", "boathouse", "store", "clinic", "sawmill", "cabin", "lighthouse", "tent", "outhouse" };
        const float G = .05f;
        static void Rooms()
        {
            foreach (var d in Object.FindObjectsByType<Door>(FindObjectsSortMode.None)) foreach (var c in d.GetComponentsInChildren<Collider>()) c.enabled = false; Physics.SyncTransforms(); var seen = new Dictionary<string, string>(); int total = 0; foreach (var t in GameObject.Find("Places").transform.Cast<Transform>().OrderBy(t => t.name)) { string kind = Inside.FirstOrDefault(n => t.name.StartsWith(n + "_")); if (kind == null || t.name.StartsWith("outhouse")) continue; total++; House(t, kind); } P($"調べた棟 {total}");
        }
        static readonly HashSet<string> drawn = new();
        /// <summary>間取りの図。緑 = 幅 1m の道で行ける、黄 = 体は通るが狭い、赤 = 空いているのに行けない、灰 = 壁や家具、薄い灰 = 外。</summary>
        static void Plan(Transform t, string kind, int w, int h, bool[] free, bool[] inn, float[] best, float[] d)
        {
            if (!drawn.Add(kind)) return; const int S = 3; var px = new Color32[w * S * h * S]; for (int j = 0; j < h * S; j++) for (int i = 0; i < w * S; i++) { int k = j / S * w + i / S; px[j * w * S + i] = !free[k] ? new Color32(48, 48, 52, 255) : !inn[k] ? new Color32(150, 150, 150, 255) : best[k] >= .45f ? new Color32(90, 190, 110, 255) : best[k] >= .25f ? new Color32(235, 200, 70, 255) : d[k] < .25f ? new Color32(205, 205, 190, 255) : new Color32(220, 70, 60, 255); } var tx = new Texture2D(w * S, h * S, TextureFormat.RGB24, false); tx.SetPixels32(px); Directory.CreateDirectory("Preview/world/rooms"); File.WriteAllBytes($"Preview/world/rooms/{kind}.png", tx.EncodeToPNG()); Object.DestroyImmediate(tx);
        }
        static void House(Transform t, string kind)
        {
            var meta = WA.MetaOf(kind); var floor = meta.boxes.Where(b => b.k == "floor").ToArray(); float x0 = meta.lo[0] - 1.6f, z0 = meta.lo[1] - 1.6f, x1 = meta.hi[0] + 1.6f, z1 = meta.hi[1] + 1.6f; int w = Mathf.CeilToInt((x1 - x0) / G), h = Mathf.CeilToInt((z1 - z0) / G); var free = new bool[w * h]; var inn = new bool[w * h]; var fy = new float[w * h]; Vector3 At(int i, int j) => t.TransformPoint(new Vector3(x0 + (i + .5f) * G, 0, z0 + (j + .5f) * G)); float baseY = t.position.y, step = baseY + floor.Select(b => b.c[2] + b.s[2] * .5f).Where(v => v < .6f).DefaultIfEmpty(0).Max() + .2f; var hits = new Collider[12]; int mask = ~0;
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            {
                var p = At(i, j); if (!Physics.Raycast(new Vector3(p.x, baseY + 1.9f, p.z), Vector3.down, out var q, 3.4f, mask, QueryTriggerInteraction.Ignore)) continue; float y = fy[j * w + i] = q.point.y; if (y > step) continue; // 家具の上
                free[j * w + i] = !Physics.CheckCapsule(new Vector3(p.x, y + .37f, p.z), new Vector3(p.x, y + 1.70f, p.z), .02f, mask, QueryTriggerInteraction.Ignore); inn[j * w + i] = free[j * w + i] && Physics.Raycast(new Vector3(p.x, y + 1.2f, p.z), Vector3.up, 6, mask, QueryTriggerInteraction.Ignore) && x0 + i * G > meta.lo[0] + .3f && x0 + i * G < meta.hi[0] - .3f && z0 + j * G > meta.lo[1] + .3f && z0 + j * G < meta.hi[1] - .3f && y < baseY + .7f && y > baseY - .1f;
            }
            // 障害物までの距離（2 回なめる近似。斜めは √2）
            var d = new float[w * h]; for (int i = 0; i < d.Length; i++) d[i] = free[i] ? 9 : 0; float D2 = G * 1.41421f; void Go(int i, int j, int a, int b, float c) { int x = i + a, y = j + b; if (x < 0 || y < 0 || x >= w || y >= h) return; d[j * w + i] = Mathf.Min(d[j * w + i], d[y * w + x] + c); } for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { Go(i, j, -1, 0, G); Go(i, j, 0, -1, G); Go(i, j, -1, -1, D2); Go(i, j, 1, -1, D2); } for (int j = h - 1; j >= 0; j--) for (int i = w - 1; i >= 0; i--) { Go(i, j, 1, 0, G); Go(i, j, 0, 1, G); Go(i, j, 1, 1, D2); Go(i, j, -1, 1, D2); }
            // 外から、余裕が一番大きい順に広げる
            var best = new float[w * h]; var from = new int[w * h]; for (int i = 0; i < from.Length; i++) from[i] = -1; var heap = new SortedSet<(float, int)>(); for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) { int k = j * w + i; if (free[k] && !inn[k] && (i < 6 || j < 6 || i >= w - 6 || j >= h - 6)) { best[k] = d[k]; heap.Add((-d[k], k)); } }
            while (heap.Count > 0) { var top = heap.Min; heap.Remove(top); int k = top.Item2, i = k % w, j = k / w; if (-top.Item1 < best[k]) continue; for (int q = 0; q < 4; q++) { int x = i + (q == 0 ? 1 : q == 1 ? -1 : 0), y = j + (q == 2 ? 1 : q == 3 ? -1 : 0); if (x < 0 || y < 0 || x >= w || y >= h) continue; int n = y * w + x; if (!free[n] || Mathf.Abs(fy[n] - fy[k]) > .34f) continue; float b = Mathf.Min(best[k], d[n]); if (b > best[n]) { best[n] = b; from[n] = k; heap.Add((-b, n)); } } }
            // 部屋 = 余裕 0.45m 以上が続く所の山。そこへの道の一番狭い所を見る
            int area = 0, walk = 0, wide = 0; for (int k = 0; k < inn.Length; k++) if (inn[k]) { area++; if (best[k] >= .25f) walk++; if (best[k] >= .45f) wide++; }
            string Who(Vector3 p) { for (float r = .1f; r < 1.2f; r += .05f) { int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * .45f, p + Vector3.up * 1.7f, r, hits, mask, QueryTriggerInteraction.Ignore); if (n > 0) { var o = hits[0].transform; var l = o.InverseTransformPoint(p); return o.name; } } return "?"; }
            var done = new bool[w * h]; var tight = new List<(float wd, Vector3 at, string who, int cells)>(); var shut = 0;
            for (int k = 0; k < inn.Length; k++) { if (!inn[k] || done[k] || d[k] < .45f || best[k] >= .45f) continue; /* 中は広いのに、着くまでの道が狭い所だけを数える */ var st = new Stack<int>(); st.Push(k); done[k] = true; int cells = 0; int far = k; while (st.Count > 0) { int a = st.Pop(); cells++; if (d[a] > d[far]) far = a; int i = a % w, j = a / w; for (int q = 0; q < 4; q++) { int x = i + (q == 0 ? 1 : q == 1 ? -1 : 0), y = j + (q == 2 ? 1 : q == 3 ? -1 : 0); if (x < 0 || y < 0 || x >= w || y >= h) continue; int n = y * w + x; if (inn[n] && !done[n] && d[n] >= .45f && best[n] < .45f) { done[n] = true; st.Push(n); } } } if (cells < 40) continue; if (best[far] < .02f) { shut++; tight.Add((0, At(far % w, far / w), "行けない", cells)); continue; } int c = far; while (from[c] >= 0 && d[c] > best[far] + .001f) c = from[c]; var pw = At(c % w, c / w); pw.y = fy[c]; tight.Add((best[far] * 2, pw, Who(pw), cells)); }
            // 拾える物と扉: 手の届く 0.95m 以内に、幅 1m の道で立てる所があるか
            int marks = 0, far0 = 0; string fs = ""; foreach (var m in t.GetComponentsInChildren<WorldMarker>().Where(m => m.type is MarkerType.Loot or MarkerType.Note or MarkerType.Shelter or MarkerType.Infected)) { marks++; var l = t.InverseTransformPoint(m.transform.position); bool ok = false; for (int b = -19; b <= 19 && !ok; b++) for (int a = -19; a <= 19 && !ok; a++) { int i = Mathf.FloorToInt((l.x - x0) / G) + a, j = Mathf.FloorToInt((l.z - z0) / G) + b; ok = (a * a + b * b) * G * G < .95f * .95f && i >= 0 && j >= 0 && i < w && j < h && best[j * w + i] >= .42f; } if (!ok && l.y < 3) { far0++; fs += $" {m.name}({l.x:0.0},{l.z:0.0})"; } } T(far0 == 0, $"{t.name}: 目印 {marks} のうち、幅1mの道で手が届かない {far0}{fs}");
            var ds = t.GetComponentsInChildren<Door>().Select(q => q.Leaf.GetComponent<BoxCollider>().size.x * q.Leaf.localScale.x).ToArray(); if (ds.Length > 0) T(ds.Min() >= .999f, $"{t.name}: 戸口 {ds.Length}、一番狭い {ds.Min():0.00}m");
            if (kind == "cabin" && drawn.Add("cabinline")) { var o = ""; float dx = meta.doors[0].p[0] - .55f; int i = Mathf.FloorToInt((dx - x0) / G); for (int j = Mathf.FloorToInt((-4.8f - z0) / G); j < Mathf.FloorToInt((-1.5f - z0) / G); j += 2) { int k = j * w + i; o += $" {z0 + j * G:0.0}:{(free[k] ? "" : "×")}{fy[k] - baseY:0.00}/{d[k]:0.00}/{best[k]:0.00}"; } P("    山小屋の戸口の線" + o); }
            Plan(t, kind, w, h, free, inn, best, d);
            // カメラ: 立てる所から、肩越し 2m 後ろへ半径 0.2m の玉を飛ばす
            int cam = 0, jam = 0, hard = 0; var jl = new List<(float, Vector3, int)>(); for (int j = 0; j < h; j += 6) for (int i = 0; i < w; i += 6) { int k = j * w + i; if (!inn[k] || best[k] < .30f || d[k] < .30f) continue; var p = At(i, j); p.y = fy[k] + 1.55f; for (int a = 0; a < 8; a++) { var q = t.rotation * Quaternion.Euler(8, a * 45, 0); cam++; var s = p; var side = q * Vector3.right * .42f; if (Physics.SphereCast(p, .15f, side.normalized, out var hs, .42f, mask, QueryTriggerInteraction.Ignore)) side = side.normalized * hs.distance; s += side; float l = Physics.SphereCast(s, .18f, q * Vector3.back, out var hb, 2f, mask, QueryTriggerInteraction.Ignore) ? hb.distance : 2; if (l < 1.2f) jam++; if (l < .5f) { hard++; jl.Add((l, t.InverseTransformPoint(p), a * 45)); } } }
            float mn = tight.Count == 0 ? 1 : tight.Min(q => q.wd); T(tight.Count == 0, $"{t.name}: 床 {area * G * G:0.0}m² 体が入れる {walk * 100 / Mathf.Max(1, area)}% 幅1mの道で行ける {wide * 100 / Mathf.Max(1, area)}% 狭い所 {tight.Count}（一番狭い {mn:0.00}m） カメラが1.2m未満 {jam * 100 / Mathf.Max(1, cam)}% 0.5m未満 {hard * 100 / Mathf.Max(1, cam)}%");
            foreach (var q in tight.OrderByDescending(q => q.cells).Take(6)) { var l = t.InverseTransformPoint(q.at); P($"    幅 {q.wd:0.00}m 棟の中 ({l.x:0.00}, {l.z:0.00}) {q.who} 先の広さ {q.cells * G * G:0.0}m²"); } if (jl.Count > 0) P("    カメラ 0.5m 未満: " + string.Join(" ", jl.GroupBy(q => (Mathf.Round(q.Item2.x), Mathf.Round(q.Item2.z))).OrderByDescending(g => g.Count()).Take(6).Select(g => $"({g.Key.Item1:0},{g.Key.Item2:0})×{g.Count()}")));
        }
    }
}
