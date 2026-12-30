using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>半島の設計図。形・道・川・場所をここで決める。すべて VARGSUND のために考えた架空の土地。</summary>
    public sealed class WorldLayout
    {
        public const int Seed = 7411, N = 1025; public const float Half = 512, Min = -24, Range = 150, SeaY = 0, LakeY = 33; public static readonly Vector2 Lake = new(190, 215); public const float LakeR = 34;
        public sealed class Road { public string name; public Vector2[] pts; public float half, grade; public int layer; public List<Vector2> p; public float[] y; }
        public sealed class Place { public string b, site, variant; public Vector2 p; public float yaw, y, sink, roll; public int tier; public Vector2 ext; public bool pad = true; public float fixedY = float.NaN; }
        public readonly float[,] h = new float[N, N]; public readonly float[,] land = new float[N, N];
        public readonly List<Road> roads = new(); public readonly List<Place> places = new(); public List<Vector2> river; public float[] riverY; public const float RiverHalf = 2.6f; public Vector2 bridge; public float bridgeYaw, deckY;
        public (string name, Vector2 p, float r, int tier)[] sites = { ("beach", new(-70, -385), 75, 0), ("village", new(2, -45), 95, 1), ("sawmill", new(112, 38), 50, 1), ("clinic", new(-32, 206), 42, 2), ("cabin", new(232, -92), 28, 2), ("camp", new(96, 387), 48, 3), ("lighthouse", new(-345, 192), 45, 2), ("bridge", new(5, 48), 18, 1), ("checkpoint", new(55, 466), 28, 3) };

        static float Vn(float x, float z, int s) { int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z); float u = x - i, v = z - j; u = u * u * u * (u * (u * 6 - 15) + 10); v = v * v * v * (v * (v * 6 - 15) + 10); float R(int a, int b) { uint q = (uint)(a * 374761393 + b * 668265263 + s * 1274126177); q = (q ^ (q >> 13)) * 1274126177; return ((q ^ (q >> 16)) & 0xffffff) / 8388607.5f - 1; } return Mathf.Lerp(Mathf.Lerp(R(i, j), R(i + 1, j), u), Mathf.Lerp(R(i, j + 1), R(i + 1, j + 1), u), v); }
        public static float Fbm(float x, float z, float size, int oct, int s) { float a = 0, w = 1, t = 0; for (int i = 0; i < oct; i++) { a += Vn(x / size + i * 17.3f, z / size - i * 9.1f, Seed + s + i) * w; t += w; w *= .5f; size *= .5f; } return a / t; }
        public static float S(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Seg(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)); }
        static float Smax(float a, float b, float k) { float t = Mathf.Clamp01(.5f + .5f * (a - b) / k); return Mathf.Lerp(b, a, t) + k * t * (1 - t); }
        static Vector2 V(float x, float z) => new(x, z);

        float Land(Vector2 p)
        {
            var q = p + new Vector2(Fbm(p.x, p.y, 150, 3, 1), Fbm(p.x, p.y, 150, 3, 5)) * 34 + new Vector2(Fbm(p.x, p.y, 34, 2, 9), Fbm(p.x, p.y, 34, 2, 12)) * 7; float d = 225 - Seg(q, V(55, 620), V(30, -80)); d = Smax(d, 135 - Seg(q, V(20, -90), V(-70, -270)), 50); d = Smax(d, 60 - Seg(q, V(-90, 135), V(-330, 185)), 40); d = Smax(d, 62 - Vector2.Distance(q, V(-350, 192)), 30); d = Smax(d, 150 - Vector2.Distance(q, V(235, 50)), 50);
            d = -Smax(-d, 58 - Seg(p + new Vector2(0, Fbm(p.x, p.y, 40, 2, 30) * 6), V(-340, -5), V(-98, 2)), 24); d = -Smax(-d, 62 - Vector2.Distance(q, V(335, -140)), 30); return d;
        }
        public static float Beach(Vector2 p) => Mathf.Clamp01(Mathf.Exp(-(p - V(-85, -400)).sqrMagnitude / (130 * 130)) * 1.5f + Mathf.Exp(-(p - V(-55, -25)).sqrMagnitude / (62 * 62)) * 1.3f);
        static float G(Vector2 p, float x, float z, float r) => Mathf.Exp(-(p - V(x, z)).sqrMagnitude / (r * r));
        float Base(Vector2 p, float d)
        {
            float b = Beach(p); if (d < 0) return Mathf.Max(-15, -Mathf.Pow(-d, .92f) * Mathf.Lerp(.34f, .075f, b)); float a = Mathf.Lerp(3.6f * (1 - Mathf.Exp(-d / 5)) + d * .055f, d * .048f + S(20, 60, d) * 1.2f, b), hill = 66 * G(p, 238, -98, 92) + 34 * G(p, 225, 330, 120) + 26 * G(p, -105, 330, 95) + 22 * G(p, 220, 190, 90) + 16 * G(p, 110, -190, 80) + 9 * G(p, -110, -190, 60) + 12 * G(p, -352, 192, 40);
            float ridge = 1 - Mathf.Abs(Fbm(p.x, p.y, 95, 3, 40)); a += hill * S(8, 90, d) * (.86f + .22f * ridge) + Fbm(p.x, p.y, 120, 3, 50) * 6.5f * S(15, 110, d) + Fbm(p.x, p.y, 26, 3, 60) * 1.5f * S(6, 50, d); a += S(440, 492, p.y + Fbm(p.x, p.y, 40, 3, 70) * 12) * 40 * (1 - .97f * Mathf.Exp(-Mathf.Pow((p.x - 56) / 13, 4))); return Mathf.Max(a, .12f + d * .02f);
        }
        public float H(float x, float z) { float u = Mathf.Clamp(x + Half, 0, 1023.999f), v = Mathf.Clamp(z + Half, 0, 1023.999f); int i = (int)u, j = (int)v; u -= i; v -= j; return Mathf.Lerp(Mathf.Lerp(h[j, i], h[j, i + 1], u), Mathf.Lerp(h[j + 1, i], h[j + 1, i + 1], u), v); }
        public float D(float x, float z) => land[Mathf.Clamp(Mathf.RoundToInt(z + Half), 0, 1024), Mathf.Clamp(Mathf.RoundToInt(x + Half), 0, 1024)];
        public float Slope(float x, float z) => new Vector2(H(x + 1, z) - H(x - 1, z), H(x, z + 1) - H(x, z - 1)).magnitude * .5f;

        static List<Vector2> Spline(Vector2[] c, float step = .5f)
        {
            var r = new List<Vector2>(); for (int i = 0; i < c.Length - 1; i++) { Vector2 a = c[Mathf.Max(i - 1, 0)], b = c[i], d = c[i + 1], e = c[Mathf.Min(i + 2, c.Length - 1)]; int n = Mathf.CeilToInt(Vector2.Distance(b, d) / .1f); for (int k = 0; k < n; k++) { float t = (float)k / n; r.Add(.5f * (2 * b + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t * t * t)); } } r.Add(c[^1]);
            var o = new List<Vector2> { r[0] }; float acc = 0; for (int i = 1; i < r.Count; i++) { acc += Vector2.Distance(r[i], r[i - 1]); if (acc >= step) { o.Add(r[i]); acc = 0; } } return o;
        }
        static void Smooth(float[] y, int w, int times, Func<int, bool> pin = null) { for (int t = 0; t < times; t++) { var s = new double[y.Length + 1]; for (int i = 0; i < y.Length; i++) s[i + 1] = s[i] + y[i]; var o = new float[y.Length]; for (int i = 0; i < y.Length; i++) { int q = Mathf.Min(w, Mathf.Min(i, y.Length - 1 - i)); o[i] = pin != null && pin(i) ? y[i] : (float)((s[i + q + 1] - s[i - q]) / (2 * q + 1)); } o.CopyTo(y, 0); } }
        static float Face(Vector2 a, Vector2 t) => Mathf.Atan2(a.x - t.x, a.y - t.y) * Mathf.Rad2Deg; // 正面（-z）を t へ向ける

        public void Build()
        {
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { var p = V(i - Half, j - Half); float d = land[j, i] = Land(p); h[j, i] = Base(p, d); }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float d = Vector2.Distance(V(i - Half, j - Half), Lake) + Fbm(i, j, 22, 2, 80) * 5; if (d < LakeR) h[j, i] = LakeY - .15f - 3.2f * S(LakeR, LakeR * .35f, d); else if (d < 75) h[j, i] = Mathf.Lerp(LakeY + .1f + (d - LakeR) * .07f, Mathf.Max(h[j, i], LakeY + .8f), S(LakeR + 2, 70, d)); }
            // 川
            river = Spline(new[] { V(168, 196), V(148, 176), V(133, 150), V(110, 132), V(92, 104), V(64, 88), V(42, 62), V(18, 52), V(-10, 40), V(-34, 30), V(-58, 22), V(-86, 14) }); riverY = river.Select(p => H(p.x, p.y) - .9f).ToArray(); Smooth(riverY, 30, 3); riverY[0] = LakeY - .02f; for (int i = 1; i < riverY.Length; i++) riverY[i] = Mathf.Min(riverY[i - 1] - .0006f, Mathf.Max(riverY[i], -.06f)); Smooth(riverY, 14, 2); for (int i = 1; i < riverY.Length; i++) riverY[i] = Mathf.Min(riverY[i], riverY[i - 1]);
            // 池の出口: 池の縁を出るまでは池と同じ高さにし、そこから急な瀬で下る
            for (int i = 0; i < riverY.Length; i++) riverY[i] = Vector2.Distance(river[i], Lake) < LakeR + 3.5f ? LakeY - .02f : i == 0 ? riverY[i] : Mathf.Min(riverY[i - 1], Mathf.Max(riverY[i], riverY[i - 1] - .22f));
            void R(string n, float w, int layer, float g, params Vector2[] c) => roads.Add(new Road { name = n, half = w, layer = layer, grade = g, pts = c, p = Spline(c) });
            R("main", 2.7f, 7, .13f, V(-58, -372), V(-50, -335), V(-24, -285), V(8, -235), V(26, -180), V(24, -130), V(12, -80), V(8, -35), V(5, 10), V(5, 48), V(10, 92), V(14, 140), V(4, 190), V(12, 250), V(38, 305), V(50, 350), V(52, 400), V(56, 450), V(57, 511));
            R("light", 1.9f, 4, .15f, V(9, 86), V(-25, 98), V(-70, 116), V(-125, 136), V(-190, 150), V(-255, 168), V(-300, 182), V(-331, 189)); R("mill", 2.2f, 4, .13f, V(7, -22), V(34, -12), V(62, 6), V(86, 18), V(112, 20), V(133, 24)); R("camp", 2.2f, 4, .12f, V(51, 384), V(66, 385), V(88, 387), V(112, 387)); R("clinic", 2.2f, 7, .10f, V(6, 184), V(-6, 192), V(-14, 200), V(-17, 214)); R("harbor", 2.2f, 4, .10f, V(8, -30), V(-8, -26), V(-22, -16), V(-34, -6));
            R("ridge", .9f, 5, .42f, V(133, 24), V(160, 14), V(184, -8), V(196, -34), V(188, -54), V(204, -70), V(222, -82), V(227, -98)); R("south", .9f, 5, .40f, V(226, -100), V(206, -122), V(176, -138), V(148, -168), V(112, -196), V(82, -236), V(40, -276), V(-4, -312), V(-46, -342)); R("tarn", .9f, 5, .36f, V(112, 20), V(140, 58), V(158, 96), V(196, 138), V(240, 176), V(246, 222), V(214, 262), V(160, 272), V(98, 276), V(46, 300), V(34, 300));
            // 橋は本道と川の交点
            var m = roads[0]; float best = 1e9f; int bi = 0, ri = 0; for (int i = 0; i < m.p.Count; i++) for (int k = 0; k < river.Count; k += 2) { float d = Vector2.Distance(m.p[i], river[k]); if (d < best) { best = d; bi = i; ri = k; } } bridge = m.p[bi]; var bd = (m.p[bi + 10] - m.p[bi - 10]).normalized; bridgeYaw = -Mathf.Atan2(bd.y, bd.x) * Mathf.Rad2Deg; deckY = Mathf.Max(riverY[ri] + 1.55f, H(bridge.x, bridge.y) - .3f);
            Places(); Profiles(); foreach (var pl in places.Where(p => p.pad)) PadY(pl); foreach (var pl in places.Where(p => p.pad)) Pad(pl, 9); Profiles(); foreach (var r in roads) Carve(r); foreach (var pl in places.Where(p => p.pad)) Pad(pl, 3.5f); River(); Refine(); Shoreline(); foreach (var pl in places.Where(p => !p.pad)) pl.y = float.IsNaN(pl.fixedY) ? H(pl.p.x, pl.p.y) - pl.sink : pl.fixedY;
        }
        void Profiles()
        {
            foreach (var r in roads)
            {
                r.y = r.p.Select(p => H(p.x, p.y)).ToArray(); bool main = r.name == "main"; bool Pin(int i) => main && Vector2.Distance(r.p[i], bridge) < 9.5f; if (main) for (int i = 0; i < r.y.Length; i++) if (Pin(i)) r.y[i] = deckY; int w = r.half > 1.5f ? 44 : 14; Smooth(r.y, w, 3, Pin);
                for (int it = 0; it < 3; it++) { float g = r.grade * .5f; for (int i = 1; i < r.y.Length; i++) if (!Pin(i)) r.y[i] = Mathf.Clamp(r.y[i], r.y[i - 1] - g, r.y[i - 1] + g); for (int i = r.y.Length - 2; i >= 0; i--) if (!Pin(i)) r.y[i] = Mathf.Clamp(r.y[i], r.y[i + 1] - g, r.y[i + 1] + g); } Smooth(r.y, w / 3, 2, Pin);
            }
            foreach (var r in roads.Skip(1)) for (int e = 0; e < 2; e++) { int k = e == 0 ? 0 : r.y.Length - 1; foreach (var o in roads) { if (o == r) continue; int bi = -1; float bd = o.half + 1.2f; for (int i = 0; i < o.p.Count; i++) { float d = Vector2.Distance(o.p[i], r.p[k]); if (d < bd) { bd = d; bi = i; } } if (bi < 0) continue; float df = o.y[bi] - r.y[k]; int L = Mathf.Min(70, r.y.Length); for (int i = 0; i < L; i++) r.y[e == 0 ? i : k - i] += df * (1 - S(6, L, i)); break; } }
        }
        void Carve(Road r)
        {
            float bl = r.half > 1.5f ? 7.5f : 3.2f, R = r.half + bl; var bd = new Dictionary<int, (float d, float y)>();
            for (int k = 0; k < r.p.Count; k++) { var p = r.p[k]; int x0 = Mathf.FloorToInt(p.x + Half - R), z0 = Mathf.FloorToInt(p.y + Half - R), n = Mathf.CeilToInt(R * 2) + 1; for (int j = z0; j <= z0 + n; j++) for (int i = x0; i <= x0 + n; i++) { if (i < 0 || j < 0 || i >= N || j >= N) continue; float d = Vector2.Distance(p, V(i - Half, j - Half)); if (d > R) continue; int key = j * N + i; if (!bd.TryGetValue(key, out var q) || d < q.d) bd[key] = (d, r.y[k]); } }
            foreach (var kv in bd) { int j = kv.Key / N, i = kv.Key % N; h[j, i] = Mathf.Lerp(kv.Value.y, h[j, i], S(r.half + .7f, R, kv.Value.d)); }
        }
        void River()
        {
            var bd = new Dictionary<int, (float d, float y)>(); for (int k = 0; k < river.Count; k++) { var p = river[k]; for (int j = -13; j <= 13; j++) for (int i = -13; i <= 13; i++) { int x = Mathf.RoundToInt(p.x + Half) + i, z = Mathf.RoundToInt(p.y + Half) + j; float d = Vector2.Distance(p, V(x - Half, z - Half)); int key = z * N + x; if (!bd.TryGetValue(key, out var q) || d < q.d) bd[key] = (d, riverY[k]); } }
            foreach (var kv in bd) { int j = kv.Key / N, i = kv.Key % N; var p = V(i - Half, j - Half); if (Vector2.Distance(p, Lake) < LakeR - 6) continue; float d = kv.Value.d + Fbm(p.x, p.y, 7, 2, 90) * .5f, y = kv.Value.y, bank = Mathf.Lerp(2.9f, 8, S(4, 13, Vector2.Distance(p, bridge) > 24 ? 99 : MainDist(p))); if (d < RiverHalf) h[j, i] = Mathf.Min(h[j, i], y - .18f - .62f * (1 - d * d / (RiverHalf * RiverHalf))); else { float t = S(RiverHalf, RiverHalf + bank, d), v = Mathf.Lerp(y + .06f, h[j, i], t); h[j, i] = land[j, i] < 4 ? Mathf.Min(h[j, i], Mathf.Max(v, h[j, i] < 0 ? h[j, i] : v)) : Mathf.Max(v, y + .05f + (d - RiverHalf) * .06f); } }
        }
        /// <summary>池の岸を、水面より必ず高くする。川の出口だけを開けておく。</summary>
        void Shoreline()
        {
            int x0 = Mathf.FloorToInt(Lake.x + Half - LakeR - 15), z0 = Mathf.FloorToInt(Lake.y + Half - LakeR - 15), n = Mathf.CeilToInt(LakeR * 2) + 30; for (int j = z0; j <= z0 + n; j++) for (int i = x0; i <= x0 + n; i++)
            {
                var p = V(i - Half, j - Half); float d = Vector2.Distance(p, Lake); if (d < LakeR - 1 || d > LakeR + 14) continue; float dr = 99; for (int k = 0; k < river.Count; k++) dr = Mathf.Min(dr, Vector2.Distance(river[k], p)); if (dr < RiverHalf + .1f) continue; float top = LakeY + .02f + .10f * Mathf.Max(0, d - LakeR + 1) + .18f * S(0, 2, dr - RiverHalf), w = 1 - S(LakeR + 5, LakeR + 14, d); h[j, i] = Mathf.Max(h[j, i], Mathf.Lerp(h[j, i], Mathf.Min(top, LakeY + .7f), w * S(0, .8f, dr - RiverHalf)));
            }
        }
        float MainDist(Vector2 p) { float b = 99; var r = roads[0]; for (int i = 0; i < r.p.Count; i += 2) b = Mathf.Min(b, Vector2.Distance(r.p[i], p)); return b; }
        /// <summary>敷地と川を入れた後の道のりをもう一度ならし、段差を消す。橋の下だけは触らない。</summary>
        void Refine()
        {
            for (int t = 0; t < 2; t++) foreach (var r in roads)
            {
                bool Skip(int i) => Vector2.Distance(r.p[i], bridge) < 7.2f; r.y = r.p.Select((p, i) => Skip(i) ? deckY : H(p.x, p.y)).ToArray(); Smooth(r.y, r.half > 1.5f ? 12 : 8, 2, Skip); float R = r.half + 3.2f; var bd = new Dictionary<int, (float d, float y)>();
                for (int k = 0; k < r.p.Count; k++) { if (Skip(k)) continue; var p = r.p[k]; for (int j = Mathf.FloorToInt(p.y + Half - R); j <= p.y + Half + R + 1; j++) for (int i = Mathf.FloorToInt(p.x + Half - R); i <= p.x + Half + R + 1; i++) { if (i < 0 || j < 0 || i >= N || j >= N) continue; float d = Vector2.Distance(p, V(i - Half, j - Half)); if (d > R) continue; int key = j * N + i; if (!bd.TryGetValue(key, out var q) || d < q.d) bd[key] = (d, r.y[k]); } }
                foreach (var kv in bd) { int j = kv.Key / N, i = kv.Key % N; h[j, i] = Mathf.Lerp(kv.Value.y, h[j, i], S(r.half + .6f, R, kv.Value.d)); }
            }
        }
        public float RoadDist(Vector2 p, out Road road, float max = 40) { float b = max; road = null; foreach (var r in roads) for (int i = 0; i < r.p.Count; i += 2) { float d = Vector2.Distance(r.p[i], p); if (d < b) { b = d; road = r; } } return b; }
        void PadY(Place q)
        {
            if (!float.IsNaN(q.fixedY)) { q.y = q.fixedY; return; } float s = 0, mx = -99; int n = 0; var rot = Quaternion.Euler(0, q.yaw, 0); for (int a = -2; a <= 2; a++) for (int b = -2; b <= 2; b++) { var o = rot * new Vector3(a * q.ext.x * .5f, 0, b * q.ext.y * .5f); float y = H(q.p.x + o.x, q.p.y + o.z); s += y; mx = Mathf.Max(mx, y); n++; } q.y = s / n; float bd = 26, ry = 0; bool f = false; foreach (var r in roads) for (int i = 0; i < r.p.Count; i++) { float d = Vector2.Distance(r.p[i], q.p); if (d < bd) { bd = d; ry = r.y[i]; f = true; } } if (f) q.y = Mathf.Lerp(ry + .12f, q.y, S(9, 26, bd) * .8f); q.y = Mathf.Max(q.y, .9f);
        }
        void Pad(Place q, float blend)
        {
            float R = q.ext.magnitude + blend + 2; var inv = Quaternion.Euler(0, -q.yaw, 0); for (int j = Mathf.FloorToInt(q.p.y + Half - R); j <= q.p.y + Half + R; j++) for (int i = Mathf.FloorToInt(q.p.x + Half - R); i <= q.p.x + Half + R; i++) { if (i < 0 || j < 0 || i >= N || j >= N) continue; var o = inv * new Vector3(i - Half - q.p.x, 0, j - Half - q.p.y); float dx = Mathf.Max(0, Mathf.Abs(o.x) - q.ext.x), dz = Mathf.Max(0, Mathf.Abs(o.z) - q.ext.y), d = Mathf.Sqrt(dx * dx + dz * dz); h[j, i] = Mathf.Lerp(q.y, h[j, i], S(.8f, blend, d)); }
        }
        Vector2 Shore(Vector2 a, Vector2 dir, float y) { for (int i = 0; i < 300; i++) { if (H(a.x, a.y) < y) return a; a += dir * .5f; } return a; }
        Place A(string b, string site, int tier, Vector2 p, float yaw, string v = "", bool pad = true, float sink = 0)
        {
            var m = WorldAssets.MetaOf(b); var e = V(Mathf.Max(-m.lo[0], m.hi[0]) + .6f, Mathf.Max(-m.lo[1], m.hi[1]) + .6f); if (b.StartsWith("cottage") || b == "outhouse") e = V(Mathf.Abs(m.hi[0]), Mathf.Abs(m.hi[1]) + 1.2f); var q = new Place { b = b, site = site, tier = tier, p = p, yaw = yaw, variant = v, pad = pad, sink = sink, ext = e }; places.Add(q); return q;
        }
        void Places()
        {
            // 難破した海岸
            var w = A("wreck", "beach", 0, Shore(V(-112, -330), V(-.15f, -1).normalized, .55f), 74, "", false, .75f); w.roll = 7; foreach (var (x, a) in new[] { (-60f, 20f), (-150f, 110f) }) A("boat", "beach", 0, Shore(V(x, -330), V(0, -1), 1.2f), a, "", false, .05f); A("signpost", "beach", 0, V(-52.5f, -350), 20, "", false); for (int i = 0; i < 9; i++) { float x = -146 + i * 13.5f; A(i % 2 == 0 ? "flotsam" : "flotsam_b", "beach", 0, Shore(V(x, -330), V(0, -1), .5f + (i * 37 % 10) * .07f) + V(0, 1), i * 67, "", false, .03f); } A("boat", "beach", 0, Shore(V(-84, -330), V(0, -1), .5f), 250, "", false, .06f); A("rack", "beach", 0, V(-34, -340), 35); A("boathouse", "beach", 0, Shore(V(-22, -300), V(-.1f, -1).normalized, 2.0f), 0);
            // 漁村
            Vector2 P(float x, float z) => V(x, z); void Home(string b, float x, float z, string v, float lx, float lz) => A(b, "village", 1, P(x, z), Face(P(x, z), P(lx, lz)), v); Home("cottage_a", -6, -104, "red", 18, -100); Home("cottage_b2", 33, -92, "white", 14, -90); Home("cottage_a2", 30, -58, "ochre", 10, -58); Home("cottage_b", -12, -66, "ochre", 10, -64); Home("cottage_a3", 29, 22, "blue", 6, 22); Home("cottage_a2", -14, 74, "white", 8, 76); Home("cottage_b", 34, 112, "red", 12, 114);
            A("outhouse", "village", 1, P(-20, -108), 120); A("outhouse", "village", 1, P(46, -62), 250); A("outhouse", "village", 1, P(-27, 82), 100); A("woodpile", "village", 1, P(42, -82), 15); A("woodpile", "village", 1, P(-22, -76), 80); var st = A("store", "village", 1, P(-30, -30), Face(P(-30, -30), P(-24, -12))); var pier = Shore(P(-30, 4), V(-1, -.05f).normalized, .75f) + V(3.5f, 0); A("pier", "village", 1, pier, -92, "", false).fixedY = 1.15f; places.Add(new Place { b = "", site = "village", p = pier + V(4.5f, 0), ext = V(4.5f, 2.6f), yaw = 0, fixedY = 1.13f });
            foreach (var (x, a) in new[] { (-84f, 0f), (-66f, 0f) }) { var s = Shore(P(x, -100), V(0, 1), 1.35f); A("boathouse", "village", 1, s - V(0, 1.5f), 180, x < -70 ? "" : "b"); } A("rack", "village", 1, P(-66, -92), 72); A("rack", "village", 1, P(-55, -98), 72); A("boat", "village", 1, P(-48, -46), 130, "", false, .05f); A("signpost", "village", 1, P(10.2f, 82), 0, "", false);
            // 製材所
            A("sawmill", "sawmill", 1, P(112, 36), 0); foreach (var (x, z, a) in new[] { (88f, 32f, 5f), (83f, 40f, -4f), (136f, 40f, 88f), (131f, 48f, 95f) }) A("woodpile", "sawmill", 1, P(x, z), a); A("outhouse", "sawmill", 1, P(140, 12), 60); A("cottage_a3", "sawmill", 1, P(70, -8), Face(P(70, -8), P(66, 6)), "green");
            A("pump", "village", 1, P(20.5f, -76), 100); A("pump", "village", 1, P(-5, 60), 60); A("pump", "clinic", 2, P(-23f, 229), -60); A("noticeboard", "checkpoint", 3, P(50.2f, 456), 8);
            A("clinic", "clinic", 2, P(-32, 208), -86); A("signpost", "clinic", 2, P(9, 178), -10, "", false);
            A("cabin", "cabin", 2, P(234, -92), Face(P(234, -92), P(226, -99))); A("outhouse", "cabin", 2, P(245, -86), 40); A("woodpile", "cabin", 2, P(240, -101), 60);
            // 検疫隊の野営地
            foreach (var (x, z, a) in new[] { (78f, 373f, 180f), (90f, 372f, 180f), (102f, 373f, 180f), (84f, 401f, 0f), (97f, 402f, 0f) }) A("tent", "camp", 3, P(x, z), a); A("watchtower", "camp", 3, P(119, 404), 180); A("watchtower", "camp", 3, P(43, 372), 90); A("gate", "camp", 3, P(50.6f, 356), 6, "", false);
            for (float x = 69; x < 126; x += 3) { A("fence", "camp", 3, P(x + 1.5f, 363), 0, "", false); A("fence", "camp", 3, P(x + 1.5f, 412), 0, "", false); } for (float z = 363; z < 411; z += 3) { A("fence", "camp", 3, P(126, z + 1.5f), 90, "", false); if (Mathf.Abs(z + 1.5f - 385) > 4) A("fence", "camp", 3, P(69, z + 1.5f), 90, "", false); }
            A("lighthouse", "lighthouse", 2, P(-352, 194), Face(P(-352, 194), P(-331, 189))); A("cottage_b2", "lighthouse", 2, P(-322, 206), Face(P(-322, 206), P(-324, 187)), "white"); A("outhouse", "lighthouse", 2, P(-308, 204), 0); A("woodpile", "lighthouse", 2, P(-334, 212), 90); A("bridge", "bridge", 1, bridge, bridgeYaw, "", false).fixedY = deckY + .02f;
            foreach (var (x, z, a, v) in new[] { (18.5f, -44f, 8f, ""), (-40f, -12f, 70f, "ochre"), (1.5f, 132f, 172f, "white"), (90f, 13f, 60f, ""), (55f, 318f, 24f, "ochre"), (-9f, 189f, 96f, "white"), (59.4f, 452f, 12f, "") }) A("van", "road", 1, V(x, z), a, v, false, .03f);
            // 灯台の道の途中と、池のほとりの休み場所
            A("rack", "coast", 1, P(-205, 164), 10); A("boathouse", "coast", 1, Shore(P(-140, 128), V(-.1f, -1).normalized, 1.6f) + V(0, 1), 0); A("cabin", "tarn", 2, P(236, 238), Face(P(236, 238), P(212, 226)), "tarn"); A("boat", "tarn", 2, P(221, 226), 70, "", false, .05f);
        }
    }
}
