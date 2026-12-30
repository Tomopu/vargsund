using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>開発版だけで動く記録。5秒ごとに、速さ・熱・電池・場所を perf.csv へ書く。</summary>
    public sealed class PerfLog : MonoBehaviour
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int VargsundThermal();
#else
        static int VargsundThermal() => -1;
#endif
        const float Every = 5;
        public WorldRun Run;
        readonly float[] ms = new float[2048]; readonly FrameTiming[] timing = new FrameTiming[1]; readonly StringBuilder line = new StringBuilder(256);
        int n; float clock, gpu, cpu; int timed; string path; ProfilerRecorder draws, triangles, memory; AdaptiveQuality quality;

        void OnEnable()
        {
            path = Path.Combine(Application.persistentDataPath, "perf.csv");
            File.WriteAllText(path, $"# {SystemInfo.deviceModel} {SystemInfo.operatingSystem} {Screen.width}x{Screen.height} {Application.version}\n秒,fps,平均ms,遅い1%ms,最悪ms,CPUms,GPUms,熱,電池,描画命令,三角形,メモリMB,画質,解像度倍率,感染者,x,z,一時停止\n");
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"); memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
        }
        void OnDisable() { draws.Dispose(); triangles.Dispose(); memory.Dispose(); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; if (n < ms.Length) ms[n++] = dt * 1000; clock += dt;
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, timing) > 0) { cpu += (float)timing[0].cpuFrameTime; gpu += (float)timing[0].gpuFrameTime; timed++; }
            if (clock < Every || n == 0) return;
            float sum = 0; for (int i = 0; i < n; i++) sum += ms[i]; System.Array.Sort(ms, 0, n);
            if (quality == null) quality = FindFirstObjectByType<AdaptiveQuality>();
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset; var p = Run != null && Run.Game != null ? Run.Game.Player.transform.position : Vector3.zero;
            line.Clear(); line.Append(Time.realtimeSinceStartup.ToString("F0")).Append(',').Append((n * 1000 / sum).ToString("F1")).Append(',').Append((sum / n).ToString("F2")).Append(',').Append(ms[Mathf.Clamp((int)(n * 0.99f), 0, n - 1)].ToString("F1")).Append(',').Append(ms[n - 1].ToString("F1"))
                .Append(',').Append((cpu / Mathf.Max(1, timed)).ToString("F2")).Append(',').Append((gpu / Mathf.Max(1, timed)).ToString("F2")).Append(',').Append(VargsundThermal()).Append(',').Append(SystemInfo.batteryLevel.ToString("F2")).Append(',').Append(draws.LastValue).Append(',').Append(triangles.LastValue).Append(',').Append(memory.LastValue / 1048576)
                .Append(',').Append(quality != null ? quality.level : -1).Append(',').Append(rp != null ? rp.renderScale.ToString("F2") : "").Append(',').Append(Run != null && Run.Infected != null ? Run.Infected.Count : 0).Append(',').Append(p.x.ToString("F0")).Append(',').Append(p.z.ToString("F0")).Append(',').Append(Run != null && Run.Game != null && Run.Game.Paused ? 1 : 0).Append('\n');
            File.AppendAllText(path, line.ToString());
            n = timed = 0; clock = cpu = gpu = 0;
        }
    }
}
