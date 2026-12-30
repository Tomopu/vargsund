using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vargsund.World
{
    /// <summary>端末の余力に合わせて、解像度の倍率・影・草の量・木の切り替え距離を動かす。最初は端末の性能で決め、あとは実測で上下する。</summary>
    public sealed class AdaptiveQuality : MonoBehaviour
    {
        public WorldScatter scatter; public int targetFps = 60;
        [Range(0, 4)] public int level = 2;
        [Tooltip("false にすると level のまま固定（設定画面用）")] public bool automatic = true;
        public float FrameMs { get; private set; }

        struct Tier { public float scale, shadow, grass, grassDist, lod; public int shadowRes, cascades, msaa; }
        static readonly Tier[] T =
        {
            new() { scale = .60f, shadow = 32, grass = .35f, grassDist = 20, lod = .70f, shadowRes = 1024, cascades = 1, msaa = 2 },
            new() { scale = .70f, shadow = 45, grass = .55f, grassDist = 26, lod = .80f, shadowRes = 1024, cascades = 2, msaa = 2 },
            new() { scale = .80f, shadow = 60, grass = .80f, grassDist = 31, lod = .92f, shadowRes = 2048, cascades = 2, msaa = 4 },
            new() { scale = .90f, shadow = 70, grass = 1.0f, grassDist = 34, lod = 1.0f, shadowRes = 2048, cascades = 2, msaa = 4 },
            new() { scale = 1.0f, shadow = 70, grass = 1.15f, grassDist = 40, lod = 1.1f, shadowRes = 2048, cascades = 2, msaa = 4 },
        };
        readonly FrameTiming[] ft = new FrameTiming[1]; UniversalRenderPipelineAsset rp; RenderPipelineAsset before; float acc, hold, good, scale, bias; int count;

        void OnEnable()
        {
            var cur = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!cur) { enabled = false; return; }
            before = QualitySettings.renderPipeline; bias = QualitySettings.lodBias; rp = Instantiate(cur); QualitySettings.renderPipeline = rp; // 元の設定ファイルは書き換えない
            Application.targetFrameRate = targetFps; if (automatic) level = Guess(); Set(level);
        }
        void OnDisable() { if (rp) { QualitySettings.renderPipeline = before; QualitySettings.lodBias = bias; Destroy(rp); } }
        static int Guess() { int mem = SystemInfo.systemMemorySize; return mem < 3500 ? 0 : mem < 5000 ? 1 : mem < 7000 ? 2 : 3; }

        public void Set(int v)
        {
            level = Mathf.Clamp(v, 0, T.Length - 1); var t = T[level]; scale = t.scale; rp.renderScale = scale; QualitySettings.lodBias = t.lod * 2; /* 品質設定ごとに 0.3〜2 倍とばらつく（iPhone は 0.7）ので、ここで必ず決める */ rp.shadowDistance = t.shadow; rp.shadowCascadeCount = t.cascades; rp.mainLightShadowmapResolution = t.shadowRes; rp.msaaSampleCount = t.msaa;
            if (scatter) { scatter.grassDensity = t.grass; scatter.grassDistance = t.grassDist; scatter.lodScale = t.lod; scatter.shadowDistance = t.shadow * .65f; }
            Shader.SetGlobalFloat("_VSkySteps", level < 2 ? 4 : level == 2 ? 5 : 7); // 雲を調べる回数
            hold = 6; good = acc = 0; count = 0;
        }

        void Update()
        {
            FrameTimingManager.CaptureFrameTimings(); float ms = FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0 ? Mathf.Max((float)ft[0].gpuFrameTime, (float)ft[0].cpuMainThreadFrameTime) : Time.unscaledDeltaTime * 1000; if (ms > 250) return; acc += ms; count++;
            if (hold > 0) { hold -= Time.unscaledDeltaTime; if (hold <= 0) { acc = 0; count = 0; } return; }
            if (count < 90) return; FrameMs = acc / count; acc = 0; count = 0; if (!automatic) return; float budget = 1000f / targetFps;
            if (FrameMs > budget * 1.05f) { good = 0; if (scale > T[level].scale * .86f) { scale -= .05f; rp.renderScale = scale; } else if (level > 0) Set(level - 1); }
            else if (FrameMs < budget * .72f) { if (++good < 6) return; good = 0; if (scale < T[level].scale - .01f) { scale = Mathf.Min(T[level].scale, scale + .05f); rp.renderScale = scale; } else if (level < T.Length - 1) Set(level + 1); }
            else good = 0;
        }
    }
}
