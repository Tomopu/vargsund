using System.Collections.Generic;
using UnityEngine;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>
    /// 海の音。鳴り続ける薄い土台と、1回ずつの波に分ける。近い水ぎわほど波がはっきりし、離れると低い響きだけが残る。
    /// 入り江では小さい波、開けた海岸では大きなうねりになる。どちらかは、水ぎわから沖がどれだけ見通せるかで決まる。
    /// </summary>
    public sealed class SeaSound : MonoBehaviour
    {
        // 水ぎわからの距離（m）ごとの、近い波・低い響き・高い音を残す上限（Hz）
        static readonly float[] far = { 0, 8, 15, 30, 50, 80, 120, 180, 260 }, near = { 1, 0.92f, 0.78f, 0.50f, 0.28f, 0.12f, 0.04f, 0, 0 }, low = { 0.55f, 0.60f, 0.65f, 0.70f, 0.68f, 0.58f, 0.42f, 0.22f, 0 }, cut = { 22000, 16000, 11000, 6500, 3800, 2200, 1400, 1000, 800 };
        static readonly string[] sizes = { "sea_wave_small", "sea_wave_mid", "sea_wave_big" };
        const int Rays = 24; const float Reach = 260;

        sealed class Voice { public AudioSource source; public AudioLowPassFilter filter; public float loud; }
        readonly List<Voice> voices = new List<Voice>(); readonly List<Vector3> shores = new List<Vector3>(); readonly Dictionary<string, Queue<int>> last = new Dictionary<string, Queue<int>>();
        float look, wait = 1.5f, openAim;

        /// <summary>一番近い水ぎわまでの距離。遠ければ 999。</summary>
        public float Distance { get; private set; } = 999;
        /// <summary>0 は入り江、1 は開けた海岸。</summary>
        public float Open { get; private set; }
        public int Waves { get; private set; }
        public float LowVolume { get; private set; }
        public float WashVolume { get; private set; }
        public float WindVolume { get; private set; }

        public static float At(float[] table, float d) { for (int i = 1; i < far.Length; i++) if (d <= far[i]) return Mathf.Lerp(table[i - 1], table[i], (d - far[i - 1]) / (far[i] - far[i - 1])); return table[^1]; }
        public static float Near(float d) => At(near, d);
        static bool Sea(ScatterData m, float x, float z) => m.Water(x, z, out _) == (int)WaterKind.Sea;

        /// <summary>沖の見通し。入り江の奥は 0、外海に面した所は 1。</summary>
        public static float Openness(ScatterData m, Vector3 shore, Vector3 toSea)
        {
            Vector3 p = shore + toSea * 14; float clear = 0; const int n = 24;
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n, x = Mathf.Cos(a), z = Mathf.Sin(a); int s = 1; while (s < 26 && Sea(m, p.x + x * s * 10, p.z + z * s * 10)) s++; if (s >= 26) clear++; }
            return Mathf.InverseLerp(0.20f, 0.42f, clear / n);
        }

        void Look(ScatterData m, Vector3 p)
        {
            shores.Clear(); float best = 999; Vector3 way = default, at = default;
            for (int i = 0; i < Rays; i++)
            {
                float a = i * Mathf.PI * 2 / Rays; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (float r = 0; r < Mathf.Min(Reach, best + 40); r += r < 40 ? 3 : 8) if (Sea(m, p.x + d.x * r, p.z + d.z * r)) { shores.Add(p + d * r); if (r < best) { best = r; way = d; at = p + d * r; } break; }
            }
            Distance = best; if (best < 900) openAim = Openness(m, at, way); float keep = best + 25; shores.RemoveAll(s => (s - p).magnitude > keep);
        }

        /// <summary>毎フレーム呼ぶ。indoor は屋内での弱まり、wind は 0〜1。</summary>
        public void Tick(SoundBank bank, float dt, Vector3 p, bool night, float wind, float indoor)
        {
            var m = WorldEnvironment.Instance != null ? WorldEnvironment.Instance.data : null; if (m == null) return;
            if ((look -= dt) <= 0) { bool first = Distance > 900; look = 0.8f; Look(m, p); if (first) Open = openAim; }
            Open = Mathf.MoveTowards(Open, openAim, dt * 0.12f); float storm = Mathf.InverseLerp(0.45f, 0.85f, wind), n = Near(Distance);
            LowVolume = At(low, Distance) * Mathf.Lerp(night ? 0.65f : 0.7f, Mathf.Lerp(1, 1.2f, storm), Open) * indoor; WashVolume = Mathf.Pow(n, 1.5f) * indoor; WindVolume = n * Mathf.Lerp(night ? 0.10f : 0.15f, 0.35f, Open) * Mathf.Lerp(1, 2.8f, storm) * indoor;
            foreach (var v in voices) if (v.source.isPlaying) { v.source.volume = Mathf.MoveTowards(v.source.volume, Mathf.Clamp01(v.loud * n * indoor), dt * 0.8f); v.filter.cutoffFrequency = At(cut, Distance); }
            if ((wait -= dt) > 0 || shores.Count == 0 || n < 0.02f) return;
            wait = Random.Range(night ? 8f : 7f, Mathf.Lerp(night ? 14f : 12f, Mathf.Lerp(13, 10, storm), Open));
            float small = Mathf.Lerp(night ? 0.82f : 0.68f, Mathf.Lerp(0.12f, 0.05f, storm), Open), big = Mathf.Lerp(0, Mathf.Lerp(0.38f, 0.53f, storm), Open), roll = Random.value; string id = sizes[roll < small ? 0 : roll > 1 - big ? 2 : 1];
            var sound = bank != null ? bank.Get(id) : null; if (sound == null || sound.clips.Length == 0) return; var free = Free(); if (free == null) return;
            free.loud = sound.volume * Mathf.Pow(10, Random.Range(-3f, 1.5f) / 20) * Mathf.Lerp(night ? 0.75f : 1, Mathf.Lerp(1, 1.15f, storm), Open);
            free.source.transform.position = shores[Random.Range(0, shores.Count)] + Vector3.up * 0.3f; free.source.clip = sound.clips[Draw(id, sound.clips.Length)]; free.source.pitch = Random.Range(0.94f, 1.06f); free.source.volume = Mathf.Clamp01(free.loud * n * indoor); free.filter.cutoffFrequency = At(cut, Distance); free.source.Play(); Waves++;
        }

        /// <summary>直前の3個は選ばない。</summary>
        int Draw(string id, int count) { if (!last.TryGetValue(id, out var q)) last[id] = q = new Queue<int>(); int i; do i = Random.Range(0, count); while (count > 3 && q.Contains(i)); q.Enqueue(i); if (q.Count > 3) q.Dequeue(); return i; }

        /// <summary>長い波は次の波と重なる。同時に3つまで。</summary>
        Voice Free()
        {
            foreach (var v in voices) if (!v.source.isPlaying) return v; if (voices.Count >= 3) return null;
            var o = new GameObject("Wave"); o.transform.SetParent(transform, false); var a = o.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0.9f; a.spread = 70; a.dopplerLevel = 0; a.maxDistance = 400; a.rolloffMode = AudioRolloffMode.Custom; a.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1));     // 弱まりは表で決める。二重に弱めない
            var made = new Voice { source = a, filter = o.AddComponent<AudioLowPassFilter>() }; voices.Add(made); return made;
        }
    }
}
