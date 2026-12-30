using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Vargsund.World;
using Vargsund.World.EditorTools;

namespace Vargsund.UI.EditorTools
{
    /// <summary>
    /// 紙の地図を、実際の地形から焼く。場面を作り直したら、これも流す。文字は入れない（画面が日英で重ねる）。
    /// Tools/retry_unity.sh map_bake -quit -executeMethod Vargsund.UI.EditorTools.MapBaker.Run
    /// </summary>
    public static class MapBaker
    {
        const string Paper = "Assets/_Project/Art/UI/Map/paper.png", Output = "Assets/_Project/Art/UI/Resources/map_sheet.png", Data = "Assets/_Project/Art/World/Generated/Scatter.asset";
        const int N = 2048, Edge = MapScreen.EdgePixels; const float Half = 512, Step = 2 * Half / (N - Edge * 2);       // 1画素の長さ（m）
        static readonly Color ink = new Color(.20f, .165f, .13f), brown = new Color(.50f, .345f, .205f), sea = new Color(.50f, .575f, .56f), deep = new Color(.27f, .37f, .40f), leaf = new Color(.555f, .60f, .40f), road = new Color(.60f, .235f, .14f);

        [MenuItem("Vargsund/地図を焼く")]
        public static void Run()
        {
            var data = AssetDatabase.LoadAssetAtPath<ScatterData>(Data); if (data == null) throw new FileNotFoundException(Data); var lay = new WorldLayout(); lay.Build(); var sheet = new Texture2D(2, 2); sheet.LoadImage(File.ReadAllBytes(Paper)); var c = sheet.GetPixels(); if (sheet.width != N) throw new System.Exception("紙の大きさ");
            float X(int i) => (i + .5f - Edge) * Step - Half; bool In(int i, int j) => i >= Edge && j >= Edge && i < N - Edge && j < N - Edge;

            // 森：1m ごとの印をならして、なめらかな範囲にする
            const int M = 1024; var wood = new float[M * M]; for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) { float x = i + .5f - Half, z = j + .5f - Half; wood[j * M + i] = data.Grass(x, z) >> 5 == 1 && data.Water(x, z, out _) == 0 ? 1 : 0; } Blur(wood, M, 7); Blur(wood, M, 7);
            var tall = new float[N * N]; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float x = X(i), z = X(j); tall[j * N + i] = data.Height(Mathf.Clamp(x, -Half, Half), Mathf.Clamp(z, -Half, Half)); } Blur(tall, N, 5);      // 小さな凹凸は等高線にしない
            var pond = new float[N * N]; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) if (data.Water(X(i), X(j), out _) == 3) pond[j * N + i] = 1; Blur(pond, N, 4); Blur(pond, N, 3); var near = Lines(lay);
            var rough = new float[N * N]; var shore = Shore(tall, near, data, lay, rough);      // 水ぎわからの画素数。陸が正
            // 色の版と線の版を別々に作り、少しずらして重ねる。線は手の震え・太さのむら・かすれを持つ
            float P(float x, float y, float size, int seed) => Mathf.PerlinNoise(x / size + seed * 17.3f + 100, y / size + seed * 9.1f + 100); float[] line = new float[N * N], earth = new float[N * N], red = new float[N * N], blue = new float[N * N]; var tint = new Color[N * N];
            float Tall(float x, float y) { x = Mathf.Clamp(x, 0, N - 1.01f); y = Mathf.Clamp(y, 0, N - 1.01f); int i = (int)x, j = (int)y, k = j * N + i; x -= i; y -= j; return Mathf.Lerp(Mathf.Lerp(tall[k], tall[k + 1], x), Mathf.Lerp(tall[k + N], tall[k + N + 1], x), y); }
            float Wood(float i, float j) { float x = X((int)i), z = X((int)j); return wood[Mathf.Clamp((int)(z + Half), 0, M - 1) * M + Mathf.Clamp((int)(x + Half), 0, M - 1)]; }
            for (int j = 4; j < N - 4; j++) for (int i = 4; i < N - 4; i++)
            {
                if (!In(i, j)) continue; int k = j * N + i; var o = new Color(1, 1, 1, 0);
                // 色の版。海は右下へ、森は左上へ、刷りのずれがある。ローラーのむらで濃さも揺れる
                int ks = Mathf.Clamp(j + 3, 0, N - 1) * N + Mathf.Clamp(i - 3, 0, N - 1); float roll = .74f + .42f * P(i, j, 210, 1) + .16f * (P(i, j, 9, 2) - .5f);
                float wet = Mathf.Clamp01(.5f - (shore[ks] + 1.4f * (P(i, j, 26, 3) - .5f)) / 1.6f);
                float grove = Mathf.SmoothStep(0, 1, (Wood(i + 4, j - 3) + .10f * (P(i, j, 17, 4) - .5f) - .33f) / .11f); void Tint(Color to, float a) { a = Mathf.Clamp01(a); o = o.a <= 0 ? new Color(to.r, to.g, to.b, a) : new Color(Mathf.Lerp(o.r, to.r, a), Mathf.Lerp(o.g, to.g, a), Mathf.Lerp(o.b, to.b, a), Mathf.Max(o.a, a)); }
                if (grove > 0) Tint(leaf, grove * .46f * roll * (1 - wet)); if (wet > 0) Tint(sea, wet * .60f * roll); if (pond[ks] > .3f) Tint(sea, Mathf.Clamp01((pond[ks] - .42f) / .12f) * .70f * roll); tint[k] = o;

                // 線の版。筆の運びで、位置が 1m 足らず揺れる
                float ti = i + (P(i, j, 95, 5) - .5f) * 3.4f + (P(i, j, 19, 6) - .5f) * 2.3f, tj = j + (P(i, j, 95, 7) - .5f) * 3.4f + (P(i, j, 19, 8) - .5f) * 2.3f, h = Tall(ti, tj), g = Mathf.Max(1e-4f, new Vector2(Tall(ti + 1, tj) - Tall(ti - 1, tj), Tall(ti, tj + 1) - Tall(ti, tj - 1)).magnitude / 2);
                float body = .55f + .95f * P(i, j, 38, 9), press = .60f + .55f * P(i, j, 64, 10), dry = Mathf.SmoothStep(0, 1, (P(i, j, 7, 11) * .45f + P(i, j, 80, 12) * .55f - .24f) / .16f); float Iso(float v, float w, float soft = .5f) => Mathf.Clamp01(w / 2 + soft - Mathf.Abs(h - v) / g);
                float d0 = Bent(shore, ti, tj), coast = Mathf.Clamp01(1.5f * body + .75f - Mathf.Abs(d0)) * (.80f + .2f * dry); float again = P(i, j, 130, 13) > .56f ? Mathf.Clamp01(.9f - Mathf.Abs(d0 - 4.4f - 2 * P(i, j, 50, 14))) * .42f * dry : 0; line[k] = Mathf.Max(coast * press * 1.05f, again);      // ところどころ、線を引き直した跡が残る
                if (d0 < -4) { int n = 0; foreach (float d in new[] { -1.3f, -3.4f, -7.5f }) { float gap = P(i, j, 30, 15 + n); blue[k] = Mathf.Max(blue[k], Iso(d, 1.25f * body) * (.46f - n * .09f) * press * (gap > .36f ? 1 : 0)); n++; } }
                float lake = pond[Mathf.Clamp(Mathf.RoundToInt(tj), 0, N - 1) * N + Mathf.Clamp(Mathf.RoundToInt(ti), 0, N - 1)]; if (h > .5f && d0 > 3.5f && lake < .45f) { float n = Mathf.Round(h / 5); if (n > 0) { bool thick = (int)n % 5 == 0; earth[k] = Iso(n * 5, (thick ? 2.6f : 1.35f) * body) * (thick ? .86f : .60f) * press * (thick ? .75f + .25f * dry : dry); } }
                if (lake > .2f && lake < .8f) line[k] = Mathf.Max(line[k], Mathf.Clamp01(1.15f - Mathf.Abs(lake - .46f) / (.085f * body + .02f)) * .82f * press);
                var e = near[Mathf.Clamp(Mathf.RoundToInt(tj), 0, N - 1) * N + Mathf.Clamp(Mathf.RoundToInt(ti), 0, N - 1)]; if (e.river < 4 && h > 0 && lake < .4f) blue[k] = Mathf.Max(blue[k], Mathf.Clamp01(1.4f + 1.1f * body - e.river) * .92f * press);
                if (e.track < 7)
                {
                    if (e.kind == 5) { if (Mathf.Repeat(e.along + 5 * P(i, j, 40, 19), 17) < 8 + 4 * body) line[k] = Mathf.Max(line[k], Mathf.Clamp01(.9f + .9f * body - e.track) * .86f * press * (.7f + .3f * dry)); }
                    else { float w = e.kind == 7 ? 3.1f : 2.0f, edge = Mathf.Clamp01(1.25f - Mathf.Abs(e.track - w - .5f) / (.55f + .35f * body)); line[k] = Mathf.Max(line[k] * Mathf.Clamp01(e.track - w + .5f), edge * .84f * press * (.65f + .35f * dry)); earth[k] *= Mathf.Clamp01(e.track - w); }
                }
                // 赤の版は、線の版から右上へずれて入る
                int kr = Mathf.Clamp(j - 2, 0, N - 1) * N + Mathf.Clamp(i - 1, 0, N - 1); var r = near[kr]; if (r.kind == 7 && r.track < 5) red[k] = Mathf.Clamp01(3.3f - r.track) * (.66f + .34f * dry) * (.8f + .25f * P(i, j, 45, 20));
                float roof = 0; for (int b = 0; b < 4; b++) roof += data.Roof(X(i) + (ti - i) * Step * .5f + (b % 2 - .5f) * .5f, X(j) + (tj - j) * Step * .5f + (b / 2 - .5f) * .5f) > 1.2f ? .25f : 0; if (roof > 0) line[k] = Mathf.Max(line[k], roof * (.78f + .20f * P(i, j, 11, 21)));
            }
            Trees(line, (i, j) => Wood(i, j) > .62f && pond[j * N + i] < .05f && near[j * N + i].track > 13 && near[j * N + i].river > 9 && data.Roof(X(i), X(j)) < .5f && tall[j * N + i] > 1.5f && shore[j * N + i] > 9);

            // にじみ：線の版を少しぼかした物を、薄く重ねる
            float[] Soak(float[] a) { var t = (float[])a.Clone(); Blur(t, N, 1); Blur(t, N, 1); return t; } Rocks(line, tint, shore, rough, near, lay); var lineSoak = Soak(line); var redSoak = Soak(red);
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int k = j * N + i; var p = c[k]; var o = p; float grain = Grain(i, j), kept = 1 - Rubbed(i, j) * .85f; void On(Color to, float a) => o = Color.Lerp(o, Color.Lerp(to, to * (p.r + .2f), .55f), Mathf.Clamp01(a * kept)); var t = tint[k]; if (t.a > 0) On(t, t.a * (.86f + .28f * grain));
                float bite = Mathf.Clamp01(.52f + 1.05f * grain);      // 紙の目の山にだけインクが乗る
                On(brown, earth[k] * bite); On(deep, blue[k] * bite); On(road, Mathf.Max(red[k] * bite, redSoak[k] * .30f)); On(ink, Mathf.Max(line[k] * bite, lineSoak[k] * .34f)); c[k] = new Color(o.r, o.g, o.b, p.a);
            }
            Frame(c, lay); var done = new Texture2D(N, N, TextureFormat.RGBA32, false); done.SetPixels(c); File.WriteAllBytes(Output, done.EncodeToPNG()); AssetDatabase.ImportAsset(Output); Debug.Log($"[UI] 地図を焼いた 1画素={Step:F2}m 道={lay.roads.Count} 場所={lay.sites.Length}");
        }
        static float Bent(float[] a, float x, float y) { x = Mathf.Clamp(x, 0, N - 1.01f); y = Mathf.Clamp(y, 0, N - 1.01f); int i = (int)x, j = (int)y, k = j * N + i; x -= i; y -= j; return Mathf.Lerp(Mathf.Lerp(a[k], a[k + 1], x), Mathf.Lerp(a[k + N], a[k + N + 1], x), y); }

        /// <summary>それぞれの画素から、いちばん近い印までの距離（画素）。</summary>
        static float[] Far(System.Func<int, bool> on)
        {
            const float none = 1e12f; var a = new float[N * N]; for (int i = 0; i < a.Length; i++) a[i] = on(i) ? 0 : none; var f = new float[N]; var v = new int[N]; var z = new float[N + 1];
            for (int pass = 0; pass < 2; pass++) for (int r = 0; r < N; r++)
            {
                int At(int q) => pass == 0 ? r * N + q : q * N + r; for (int q = 0; q < N; q++) f[q] = a[At(q)]; int k = -1;
                for (int q = 0; q < N; q++) { if (f[q] >= none) continue; float s = -none; while (k >= 0) { s = ((f[q] + (float)q * q) - (f[v[k]] + (float)v[k] * v[k])) / (2f * (q - v[k])); if (s > z[k]) break; k--; } if (k < 0) s = -none; v[++k] = q; z[k] = s; z[k + 1] = none; }
                if (k < 0) continue; int c = 0; for (int q = 0; q < N; q++) { while (z[c + 1] < q) c++; float d = q - v[c]; a[At(q)] = d * d + f[v[c]]; }
            }
            for (int i = 0; i < a.Length; i++) a[i] = Mathf.Sqrt(a[i]); return a;
        }

        /// <summary>
        /// 地図の海岸線。実際の水ぎわに、入り江・出っ張り・ぎざぎざを大小まぜて足す。急な岩場は大きく、なだらかな砂浜は控えめ。
        /// 建物・道・川・橋・桟橋の近くでは出入りを 0 にするので、目印と水ぎわの位置関係は変わらない。rough には岩場らしさ 0〜1 を返す。
        /// </summary>
        static float[] Shore(float[] tall, Hit[] near, ScatterData data, WorldLayout lay, float[] rough)
        {
            float[] toSea = Far(i => tall[i] <= 0), toLand = Far(i => tall[i] > 0), d = new float[N * N]; for (int i = 0; i < d.Length; i++) d[i] = tall[i] > 0 ? toSea[i] - .5f : .5f - toLand[i]; Blur(d, N, 1);
            var keep = new bool[N * N]; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { var e = near[j * N + i]; float x = (i + .5f - Edge) * Step - Half, z = (j + .5f - Edge) * Step - Half; if (e.track < 6 || e.river < 6 || Mathf.Abs(x) < Half && Mathf.Abs(z) < Half && data.Roof(x, z) > .4f) keep[j * N + i] = true; }
            foreach (var p in lay.places) { int i = Mathf.RoundToInt((p.p.x + Half) / Step + Edge), j = Mathf.RoundToInt((p.p.y + Half) / Step + Edge); if (i >= 0 && j >= 0 && i < N && j < N) keep[j * N + i] = true; } var safe = Far(i => keep[i]);
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int a = Mathf.Clamp(i, 6, N - 7), b = Mathf.Clamp(j, 6, N - 7); float g = new Vector2(tall[b * N + a + 6] - tall[b * N + a - 6], tall[(b + 6) * N + a] - tall[(b - 6) * N + a]).magnitude / (12 * Step); rough[j * N + i] = Mathf.SmoothStep(0, 1, (g - .10f) / .28f); } Blur(rough, N, 22);
            float P(float x, float y, float size, int seed) => Mathf.PerlinNoise(x / size + seed * 13.7f + 500, y / size + seed * 7.9f + 500); float Ridge(float x, float y, float size, int seed) => 1 - 2 * Mathf.Abs(2 * P(x, y, size, seed) - 1);      // 尖った出っ張りと、丸い入り江になる
            int drowned = 0; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int k = j * N + i; if (Mathf.Abs(d[k]) > 40) continue; float free = Mathf.SmoothStep(0, 1, (safe[k] - 6) / 18f); if (free <= 0) continue; float r = Mathf.Clamp01(rough[k] * .75f + .55f * (P(i, j, 170, 1) - .35f)), wx = i + 14 * (P(i, j, 40, 2) - .5f), wy = j + 14 * (P(i, j, 40, 3) - .5f);
                float n = (P(i, j, 88, 4) - .5f) * 2 * Mathf.Lerp(9, 13, r) + Ridge(wx, wy, 46, 5) * Mathf.Lerp(2.2f, 8.5f, r) + Ridge(wx, wy, 19, 6) * Mathf.Lerp(.9f, 5.5f, r) + (P(wx, wy, 8, 7) - .5f) * 2 * Mathf.Lerp(.7f, 3.2f, r); float was = d[k]; d[k] += Mathf.Clamp(n, -15, 15) * free;
                if (was > 0 && d[k] <= 1 && keep[k]) drowned++;
            }
            Debug.Log($"[UI] 海岸線を作った 海に入った目印の画素={drowned}"); return d;
        }

        /// <summary>沖の小さな岩と、浅瀬の点。岩場の沖に多く、砂浜の沖は点だけ。</summary>
        static void Rocks(float[] line, Color[] tint, float[] shore, float[] rough, Hit[] near, WorldLayout lay)
        {
            var dice = new System.Random(11); float R() => (float)dice.NextDouble(); int rocks = 0, dots = 0;
            bool Open(int i, int j) { if (i < Edge + 14 || j < Edge + 14 || i > N - Edge - 14 || j > N - Edge - 14) return false; float x = (i - Edge) * Step - Half, z = (j - Edge) * Step - Half; foreach (var p in lay.places) if ((p.p - new Vector2(x, z)).sqrMagnitude < 26 * 26) return false; return near[j * N + i].river > 6; }
            void Rock(int cx, int cy, float r)
            {
                float turn = R() * 6.28f, a = .10f + R() * .22f, b = .08f + R() * .14f, long_ = .48f + R() * .45f, s1 = R() * 6, s2 = R() * 6, s3 = R() * 6; int q = Mathf.CeilToInt(r * 1.6f) + 2; for (int j = -q; j <= q; j++) for (int i = -q; i <= q; i++)
                { int k = (cy + j) * N + cx + i; float x = i * Mathf.Cos(turn) + j * Mathf.Sin(turn), y = (j * Mathf.Cos(turn) - i * Mathf.Sin(turn)) / long_, t = Mathf.Atan2(y, x), m = new Vector2(x, y).magnitude - r * (1 + a * Mathf.Sin(t * 2 + s1) + b * Mathf.Sin(t * 3 + s2) + .10f * Mathf.Sin(t * 7 + s3)); if (m < .3f) { tint[k] = new Color(1, 1, 1, 0); if (r > 3) line[k] = 0; } line[k] = Mathf.Max(line[k], r > 3 ? Mathf.Clamp01(1.25f - Mathf.Abs(m)) * .86f : Mathf.Clamp01(.6f - m) * .8f); }
                rocks++;
            }
            for (int y = Edge; y < N - Edge; y += 15) for (int x = Edge; x < N - Edge; x += 15)
            {
                int i = x + (int)(R() * 15), j = y + (int)(R() * 15); float far = -shore[Mathf.Clamp(j, 0, N - 1) * N + Mathf.Clamp(i, 0, N - 1)], luck = R(), size = R(); if (far < 8 || far > 74 || !Open(i, j)) continue; float hard = rough[j * N + i], patch = Mathf.PerlinNoise(i / 105f + 40, j / 105f + 70);
                if (patch > .47f && luck < (.10f + .34f * hard) * (1 - far / 95)) { Rock(i, j, 1.6f + 4.6f * size * size + 1.5f * hard); if (R() < .6f) { int ii = i + (int)((R() - .5f) * 30), jj = j + (int)((R() - .5f) * 30); if (Open(ii, jj) && shore[jj * N + ii] < -7) Rock(ii, jj, 1.3f + 1.6f * R()); } }
                else if (patch < .45f && far < 46 && luck < .55f) for (int n = 0; n < 3; n++) { int ii = i + (int)((R() - .5f) * 16), jj = j + (int)((R() - .5f) * 16); if (!Open(ii, jj) || shore[jj * N + ii] > -7) continue; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int k = (jj + b) * N + ii + a; line[k] = Mathf.Max(line[k], a == 0 && b == 0 ? .55f : a == 0 || b == 0 ? .26f : .08f); } dots++; }
            }
            Debug.Log($"[UI] 沖の岩={rocks} 浅瀬の点={dots}");
        }

        /// <summary>紙の目 0〜1。</summary>
        static float Grain(int i, int j) => Mathf.Clamp01(.5f + (Mathf.PerlinNoise(i * .47f + 31, j * .47f + 7) - .5f) * .75f + (Mathf.PerlinNoise(i * .16f + 3, j * .05f + 71) - .5f) * .45f + (Mathf.PerlinNoise(i * .045f + 9, j * .15f + 5) - .5f) * .35f);
        /// <summary>折り目で擦れて、刷りが落ちた所 0〜1。折り目は縦に3本、横に1本。</summary>
        static float Rubbed(int i, int j)
        {
            float a = 0, rough = Mathf.PerlinNoise(i * .06f + 200, j * .06f + 50), wide = 2.5f + 6 * Mathf.PerlinNoise(i * .012f + 40, j * .012f + 90); for (int k = 1; k < 4; k++) a = Mathf.Max(a, Mathf.Exp(-Mathf.Pow((i - N * k / 4f) / wide, 2))); a = Mathf.Max(a, Mathf.Exp(-Mathf.Pow((j - N / 2f) / wide, 2)));
            for (int k = 1; k < 4; k++) { float d = new Vector2(i - N * k / 4f, j - N / 2f).magnitude; a = Mathf.Max(a, Mathf.Exp(-Mathf.Pow(d / 17, 2))); } return a * Mathf.Clamp01(rough * 1.9f - .25f);
        }

        /// <summary>森の中に、手で打った木の印を散らす。</summary>
        static void Trees(float[] line, System.Func<int, int, bool> fits)
        {
            var dice = new System.Random(5); float R() => (float)dice.NextDouble(); const int gap = 34; for (int y = Edge + 12; y < N - Edge - 12; y += gap) for (int x = Edge + 12; x < N - Edge - 12; x += gap)
            {
                if (R() < .28f) continue; int cx = x + (int)((R() - .5f) * gap * .8f), cy = y + (int)((R() - .5f) * gap * .8f); if (cx < Edge + 12 || cy < Edge + 12 || cx > N - Edge - 12 || cy > N - Edge - 12 || !fits(cx, cy)) continue; float w = 3.6f + R() * 1.6f, h = 8 + R() * 3, a = .34f + R() * .22f;
                for (int j = -2; j <= 12; j++) for (int i = -7; i <= 7; i++) { float t = j / h, half = w * (1 - t); float d = t < 0 || t > 1 ? 9 : Mathf.Min(Mathf.Abs(Mathf.Abs(i) - half), t < .12f && Mathf.Abs(i) < half ? 0 : 9); if (j < 0 && i == 0) d = 0; float v = Mathf.Clamp01(1.1f - d) * a; int k = (cy + j) * N + cx + i; line[k] = Mathf.Max(line[k], v); }
            }
        }
        static Color Mixed(Color a, Color b, float t) { var o = Color.Lerp(a, b, t); o.a = a.a; return o; }

        struct Hit { public float river, track, along; public int kind; }
        /// <summary>画素ごとの、川と道までの近さ（画素）。</summary>
        static Hit[] Lines(WorldLayout lay)
        {
            var o = new Hit[N * N]; for (int i = 0; i < o.Length; i++) o[i].river = o[i].track = 99; Vector2 P(Vector2 p) => new Vector2((p.x + Half) / Step + Edge - .5f, (p.y + Half) / Step + Edge - .5f);
            void Draw(IReadOnlyList<Vector2> line, bool river, int kind)
            {
                float along = 0; for (int k = 0; k + 1 < line.Count; k++)
                {
                    Vector2 a = P(line[k]), b = P(line[k + 1]), d = b - a; float len = d.magnitude; if (len < 1e-3f) continue;
                    for (int j = Mathf.FloorToInt(Mathf.Min(a.y, b.y)) - 7; j <= Mathf.Max(a.y, b.y) + 7; j++) for (int i = Mathf.FloorToInt(Mathf.Min(a.x, b.x)) - 7; i <= Mathf.Max(a.x, b.x) + 7; i++)
                    {
                        if (i < 0 || j < 0 || i >= N || j >= N) continue; var q = new Vector2(i, j); float t = Mathf.Clamp01(Vector2.Dot(q - a, d) / (len * len)), m = Vector2.Distance(q, a + d * t); ref var e = ref o[j * N + i];
                        if (river) e.river = Mathf.Min(e.river, m); else if (m < e.track) { e.track = m; e.kind = kind; e.along = along + t * len; }
                    }
                    along += len;
                }
            }
            Draw(lay.river, true, 0); foreach (var r in lay.roads) if (r.layer == 5) Draw(r.p, false, 5); foreach (var r in lay.roads) if (r.layer == 4) Draw(r.p, false, 4); foreach (var r in lay.roads) if (r.layer == 7) Draw(r.p, false, 7); return o;
        }

        /// <summary>縁の線、100m の格子、橋、方位の矢印、200m の物差し。</summary>
        static void Frame(Color[] c, WorldLayout lay)
        {
            void Dot(float x, float y, Color k, float a) { int i = Mathf.RoundToInt(x), j = Mathf.RoundToInt(y); if (i >= 0 && j >= 0 && i < N && j < N) c[j * N + i] = Mixed(c[j * N + i], k, a * Mathf.Clamp01(.62f + .7f * Grain(i, j))); }
            void Line(Vector2 a, Vector2 b, float w, Color k, float al)
            { var d = b - a; float len = d.magnitude; for (int j = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - w - 1); j <= Mathf.Max(a.y, b.y) + w + 1; j++) for (int i = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - w - 1); i <= Mathf.Max(a.x, b.x) + w + 1; i++) { var q = new Vector2(i, j); float m = Vector2.Distance(q, a + d * Mathf.Clamp01(Vector2.Dot(q - a, d) / (len * len))); Dot(i, j, k, Mathf.Clamp01(w / 2 + .5f - m) * al); } }
            float lo = Edge, hi = N - Edge; System.Func<float, float, float> press = (x, y) => .62f + .5f * Mathf.PerlinNoise(x / 55 + 300, y / 55 + 12);
            // 枠と格子も手引き。まっすぐだが、太さと濃さが揺れ、ところどころかすれる
            void Rule(Vector2 a, Vector2 b, float w, float al)
            {
                var d = (b - a).normalized; var side = new Vector2(-d.y, d.x); float len = (b - a).magnitude; for (float t = 0; t <= len; t += 1) { var q = a + d * t; float bend = (Mathf.PerlinNoise(q.x / 150 + 7, q.y / 150 + 3) - .5f) * 1.8f, body = w * (.7f + .7f * Mathf.PerlinNoise(q.x / 31 + 60, q.y / 31 + 8)), kept = 1 - Rubbed((int)q.x, (int)q.y) * .85f; for (int o = -3; o <= 3; o++) { var z = q + side * (bend + o); float m = Mathf.Abs(o); int gi = (int)z.x, gj = (int)z.y; Dot(z.x, z.y, ink, Mathf.Clamp01(body / 2 + .5f - m) * al * press(z.x, z.y) * Mathf.Clamp01(.55f + .9f * Grain(gi, gj)) * kept); } }
            }
            // 100m ごとの格子。世界の 0 を通る
            for (int m = -500; m <= 500; m += 100) { float p = (m + Half) / Step + Edge - .5f; bool main = m == 0; Rule(new Vector2(p, lo - 9), new Vector2(p, hi + 9), main ? 1.4f : 1.1f, .44f); Rule(new Vector2(lo - 9, p), new Vector2(hi + 9, p), main ? 1.4f : 1.1f, .44f); }
            foreach (var (o, w) in new[] { (0f, 2.6f), (-9f, 1.3f) }) { Rule(new Vector2(lo + o, lo + o), new Vector2(hi - o, lo + o), w, .92f); Rule(new Vector2(lo + o, hi - o), new Vector2(hi - o, hi - o), w, .92f); Rule(new Vector2(lo + o, lo + o), new Vector2(lo + o, hi - o), w, .92f); Rule(new Vector2(hi - o, lo + o), new Vector2(hi - o, hi - o), w, .92f); }
            Vector2 P(Vector2 p) => new Vector2((p.x + Half) / Step + Edge - .5f, (p.y + Half) / Step + Edge - .5f); var dir = (Vector2)(Quaternion.Euler(0, 0, -lay.bridgeYaw) * Vector3.right); var side = new Vector2(-dir.y, dir.x); foreach (int s in new[] { -1, 1 }) { var m = P(lay.bridge) + side * 7 * s; Line(m - dir * 11, m + dir * 11, 2.4f, ink, .95f); Line(m - dir * 11, m - dir * 16 + side * 5 * s, 2.4f, ink, .95f); Line(m + dir * 11, m + dir * 16 + side * 5 * s, 2.4f, ink, .95f); }
            var n = new Vector2(hi - 110, lo + 190); Line(n - Vector2.up * 78, n + Vector2.up * 78, 3, ink, .85f); for (int y = 0; y < 52; y++) for (int x = -(y * 17 / 52); x <= 0; x++) Dot(n.x + x, n.y + 84 - y, ink, .85f); Line(n + new Vector2(0, 84), n + new Vector2(17, 32), 2.2f, ink, .85f); Line(n + new Vector2(17, 32), n + new Vector2(0, 32), 2.2f, ink, .85f); Line(n - new Vector2(26, 0), n + new Vector2(26, 0), 2.2f, ink, .85f);
            float m200 = 200 / Step; var r = new Vector2(hi - 60 - m200, lo + 58); int whole = Mathf.RoundToInt(m200); for (int x = 0; x < whole; x++) for (int y = 0; y < 9; y++) if (x * 4 / whole % 2 == 0 || y == 0 || y == 8) Dot(Mathf.Round(r.x) + x, Mathf.Round(r.y) + y, ink, .85f); for (int y = -4; y < 13; y++) for (int w = 0; w < 2; w++) { Dot(r.x + w, r.y + y, ink, .85f); Dot(r.x + m200 + w, r.y + y, ink, .85f); }
        }

        static void Blur(float[] a, int n, int r)
        {
            var t = new float[n]; for (int pass = 0; pass < 2; pass++) for (int j = 0; j < n; j++)
            { int At(int i) => pass == 0 ? j * n + i : i * n + j; float s = 0; for (int i = -r; i <= r; i++) s += a[At(Mathf.Clamp(i, 0, n - 1))]; for (int i = 0; i < n; i++) { t[i] = s / (r * 2 + 1); s += a[At(Mathf.Min(n - 1, i + r + 1))] - a[At(Mathf.Max(0, i - r))]; } for (int i = 0; i < n; i++) a[At(i)] = t[i]; }
        }
    }
}
