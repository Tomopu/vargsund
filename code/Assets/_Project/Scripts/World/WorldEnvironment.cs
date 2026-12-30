using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vargsund.World
{
    public enum Weather { Clear, Overcast, Rain, Fog, Storm }
    public enum WaterKind { None, Sea, River, Lake }

    /// <summary>ある地点の気温・風・雨など。体温の計算に使う。</summary>
    public struct EnvironmentSample
    {
        /// <summary>気温（℃）。屋内は少し高い。</summary>
        public float temperature;
        /// <summary>風速（m/s）。屋内はほぼ 0。</summary>
        public float wind;
        public Vector3 windDirection;
        /// <summary>その地点に当たる雨 0..1。</summary>
        public float rain;
        public bool indoor;
        /// <summary>その場所の水の種類、水深（m）、足元から水面まで（m）。</summary>
        public WaterKind water; public float waterDepth, submerged;
        /// <summary>明るさ 0..1。</summary>
        public float light;
    }

    /// <summary>時刻と天気から、光・霧・空・雨を決めて全素材へ渡す。</summary>
    [ExecuteAlways]
    public sealed class WorldEnvironment : MonoBehaviour
    {
        public static WorldEnvironment Instance { get; private set; }
        public ScatterData data; public Light sun; public Texture2D noise, heightTex, roofTex; public MeshRenderer rain; public Volume volume;
        [Range(0, 24)] public float hour = 10.5f; public int day = 1; public Weather weather = Weather.Overcast;
        [Tooltip("ゲーム内の1日が現実の何分か")] public float dayMinutes = 90; public bool run = true;
        [Tooltip("天気が変わりきるまでの秒")] public float blendSeconds = 45;

        struct Look { public float cloud, sun, fog, wet, rain, wind, temp, gray; }
        static Look Of(Weather w) => w switch
        {
            Weather.Clear => new Look { cloud = .40f, sun = 1.25f, fog = .0024f, wet = .10f, rain = 0, wind = .30f, temp = 1, gray = .25f },
            Weather.Rain => new Look { cloud = 1.0f, sun = .16f, fog = .0066f, wet = 1, rain = .75f, wind = .55f, temp = -2, gray = .95f },
            Weather.Fog => new Look { cloud = 1.0f, sun = .12f, fog = .0165f, wet = .55f, rain = 0, wind = .10f, temp = -1, gray = .9f },
            Weather.Storm => new Look { cloud = 1.0f, sun = .08f, fog = .0088f, wet = 1, rain = 1, wind = 1, temp = -3, gray = 1 },
            _ => new Look { cloud = .80f, sun = .42f, fog = .0044f, wet = .40f, rain = 0, wind = .38f, temp = 0, gray = .8f },
        };
        Look now; bool init; float clock, boost; ColorAdjustments grade;
        public float RainAmount => now.rain; public float Wetness => now.wet; public float WindSpeed => now.wind * 14;
        public Vector3 WindDirection => Quaternion.Euler(0, 62 + Mathf.Sin(clock * .013f) * 25, 0) * Vector3.forward;
        /// <summary>0 = 夜、1 = 昼。</summary>
        public float Daylight { get; private set; }
        public event Action<int> DayChanged;
        /// <summary>嵐の稲妻が光った時。引数は落ちた所までの距離（m）。雷鳴はこの距離 ÷ 340 秒あとに鳴らす。</summary>
        public event Action<float> Lightning;
        float nextFlash = 6, flashAge = 9, flashFar = 2000; Vector3 flashDir = Vector3.forward; static readonly int FL = Shader.PropertyToID("_VFlash");
        /// <summary>稲妻を1回光らせる。嵐の間は自動で起こる。</summary>
        public void Strike(float metres, float yaw) { flashFar = metres; flashAge = 0; float el = Mathf.Lerp(.34f, .10f, Mathf.InverseLerp(600, 5000, metres)); flashDir = (Quaternion.Euler(0, yaw, 0) * Vector3.forward + Vector3.up * el).normalized; Lightning?.Invoke(metres); }
        float Flash(float dt)
        {
            if (Application.isPlaying && dt > 0) { flashAge += dt; if (weather == Weather.Storm && now.wind > .85f && (nextFlash -= dt) <= 0) { nextFlash = UnityEngine.Random.Range(9f, 32f); Strike(Mathf.Lerp(700, 5200, Mathf.Sqrt(UnityEngine.Random.value)), UnityEngine.Random.Range(0f, 360f)); } }
            if (flashAge > 1.1f) return 0; float a = flashAge; float p = Mathf.Exp(-a * 13) + .8f * Mathf.Exp(-Mathf.Abs(a - .16f) * 22) + .55f * Mathf.Exp(-Mathf.Abs(a - .33f) * 16) * (a > .2f ? 1 : 0); return p * Mathf.Lerp(1.25f, .35f, Mathf.InverseLerp(600, 5200, flashFar));
        }
        /// <summary>撮影用: 目が暗さに慣れた時の露出。</summary>
        [NonSerialized] public float boostOverride;

        void OnEnable() { Instance = this; init = false; Apply(0); }
        void OnDisable() { if (Instance == this) Instance = null; }
        void Update()
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0;
            if (dt > 0 && run) { hour += dt / (dayMinutes * 60) * 24; if (hour >= 24) { hour -= 24; day++; DayChanged?.Invoke(day); } }
            Apply(dt);
        }
        /// <summary>時刻と天気をすぐに反映する（再開・撮影用）。</summary>
        public void Snap(float h, Weather w) { hour = h; weather = w; init = false; Apply(0); }

        static readonly int F = Shader.PropertyToID("_VFog"), S = Shader.PropertyToID("_VSky"), H = Shader.PropertyToID("_VHorizon"), G = Shader.PropertyToID("_VGround"), SG = Shader.PropertyToID("_VSunGlow"), W = Shader.PropertyToID("_VWind"), WE = Shader.PropertyToID("_VWet"), C1 = Shader.PropertyToID("_VCloud"), C2 = Shader.PropertyToID("_VCloudDark"), SP = Shader.PropertyToID("_VSkyP");
        static Color Lin(float r, float g, float b) => new(r, g, b, 1);
        void Apply(float dt)
        {
            clock += dt; var t = Of(weather);
            if (!init) { now = t; init = true; }
            else if (dt > 0)
            {
                float k = 1 - Mathf.Exp(-dt * 3 / Mathf.Max(1, blendSeconds)); now.cloud = Mathf.Lerp(now.cloud, t.cloud, k); now.sun = Mathf.Lerp(now.sun, t.sun, k); now.fog = Mathf.Lerp(now.fog, t.fog, k); now.wet = Mathf.Lerp(now.wet, t.wet, t.wet > now.wet ? k : k * .3f);
                now.rain = Mathf.Lerp(now.rain, t.rain, k); now.wind = Mathf.Lerp(now.wind, t.wind, k); now.temp = Mathf.Lerp(now.temp, t.temp, k); now.gray = Mathf.Lerp(now.gray, t.gray, k);
            }
            // 高緯度の冬の終わり: 日の出 7 時、日の入り 18 時、太陽は低い
            float a = (hour - 12.5f) / 5.5f, el = Mathf.Cos(Mathf.Clamp(a, -2.1f, 2.1f) * Mathf.PI * .5f) * 27, dayK = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-7, 9, el)), low = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(18, 1, el)) * dayK, az = 180 + a * 68, swap = Mathf.Clamp01(Mathf.Abs((el + 4) / 3));
            bool moon = el < -4; Daylight = dayK; if (moon) { az = 200; el = 38; } var sunCol = Color.Lerp(Lin(1, .95f, .86f), Lin(1, .56f, .27f), low);
            if (sun) { sun.transform.rotation = Quaternion.Euler(Mathf.Max(el, 4), az - 180, 0); sun.color = (moon ? Lin(.50f, .66f, 1) : sunCol).gamma; sun.intensity = (moon ? Mathf.Lerp(.34f, .14f, now.gray) : now.sun * 1.7f * Mathf.Lerp(.35f, 1, dayK)) * swap; sun.shadowStrength = Mathf.Lerp(.95f, .7f, now.gray); }
            // 夜も輪郭が読める下限を残す
            Color nSky = Lin(.038f, .053f, .076f), nHor = Lin(.044f, .057f, .076f), nGr = Lin(.021f, .026f, .031f), dSky = Color.Lerp(Lin(.30f, .42f, .60f), Lin(.47f, .52f, .57f), now.gray), dHor = Color.Lerp(Lin(.50f, .57f, .64f), Lin(.44f, .48f, .52f), now.gray), dGr = Lin(.15f, .145f, .125f);
            float dim = Mathf.Lerp(1, .74f, now.rain) * Mathf.Lerp(1, 1.1f, Mathf.InverseLerp(.008f, .016f, now.fog)); dHor = Color.Lerp(dHor, Lin(.62f, .47f, .38f), low * (1 - now.gray * .75f) * .8f);
            Color sky = Color.Lerp(nSky, dSky * dim, dayK), hor = Color.Lerp(nHor, dHor * dim, dayK), gr = Color.Lerp(nGr, dGr * dim, dayK), fog = Color.Lerp(Lin(.027f, .037f, .052f), hor * .92f, dayK); float dens = now.fog * Mathf.Lerp(1.15f, 1, dayK); var wd = WindDirection;
            float fl = Flash(dt), fk = fl * Mathf.Lerp(.16f, .30f, dayK); if (fl > 0) { var fc = Lin(.62f, .72f, 1) * fk; sky += fc; hor += fc * .8f; gr += fc * .25f; fog += fc * .55f; } Shader.SetGlobalVector(FL, new Vector4(flashDir.x, flashDir.y, flashDir.z, fl));
            Shader.SetGlobalVector(F, new Vector4(fog.r, fog.g, fog.b, dens)); Shader.SetGlobalVector(S, sky); Shader.SetGlobalVector(H, hor); Shader.SetGlobalVector(G, gr); Shader.SetGlobalVector(SG, sunCol * (moon ? 0 : .28f * (1 - now.gray * .8f) * dayK)); Shader.SetGlobalVector(W, new Vector4(wd.x, now.wind, wd.z, clock)); Shader.SetGlobalVector(WE, new Vector4(now.wet, now.rain, 0, 0));
            Shader.SetGlobalVector(C1, Color.Lerp(Lin(.052f, .066f, .090f), Color.Lerp(Lin(.92f, .93f, .95f), Lin(.62f, .66f, .70f), now.gray) * dim, dayK)); Shader.SetGlobalVector(C2, Color.Lerp(Lin(.018f, .025f, .038f), Color.Lerp(Lin(.42f, .48f, .56f), Lin(.27f, .305f, .345f), now.gray) * dim, dayK)); Shader.SetGlobalVector(SP, new Vector4(now.cloud, 1 - dayK, now.gray > .6f ? .15f : 1, Mathf.InverseLerp(.62f, 1, now.wind) * now.rain));
            if (noise) Shader.SetGlobalTexture("_VNoise", noise); if (heightTex) Shader.SetGlobalTexture("_VHeightTex", heightTex); if (roofTex) Shader.SetGlobalTexture("_VRoofTex", roofTex);
            if (data) { Shader.SetGlobalVector("_VMap", new Vector4(data.origin.x, data.origin.y, 1 / data.worldSize, data.roofMax)); Shader.SetGlobalVector("_VHeightRange", new Vector4(data.heightMin, data.heightRange, 0, 0)); }
            // 人物など URP 標準の素材にも同じ光と霧を渡す
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = sky.gamma; RenderSettings.ambientEquatorColor = hor.gamma; RenderSettings.ambientGroundColor = gr.gamma; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = fog.gamma; RenderSettings.fogDensity = dens; RenderSettings.reflectionIntensity = Mathf.Lerp(.08f, .8f, dayK);
            if (rain) { bool on = now.rain > .02f; if (rain.enabled != on) rain.enabled = on; }
            if (volume && !grade) { var pr = Application.isPlaying ? volume.profile : volume.sharedProfile; if (pr) pr.TryGet(out grade); }
            if (grade) grade.postExposure.value = Mathf.Lerp(1.6f + now.gray * .45f, .95f, dayK) + (Application.isPlaying ? IndoorBoost(dt) : boostOverride);
        }
        /// <summary>屋内で目が慣れた分の明るさ（段）。</summary>
        public const float IndoorExposure = 1.15f;
        float IndoorBoost(float dt) { var cam = Camera.main; if (!cam || !data) return 0; boost = Mathf.MoveTowards(boost, Sample(cam.transform.position).indoor ? IndoorExposure : 0, dt * .9f); return boost; }

        /// <summary>足元の位置を渡すと、その場の環境を返す。割り当てを作らないので毎フレーム呼んでよい。</summary>
        public EnvironmentSample Sample(Vector3 p)
        {
            var e = new EnvironmentSample { windDirection = WindDirection }; if (!data) return e; float g = data.Height(p.x, p.z), roof = data.Roof(p.x, p.z); e.indoor = roof > 1.2f && p.y < g + roof - .15f; int w = data.Water(p.x, p.z, out float wy);
            if (w != 0 && wy > g) { e.water = (WaterKind)w; e.waterDepth = wy - g; e.submerged = Mathf.Max(0, wy - p.y); }
            float outT = 2.5f + Mathf.Sin((hour - 9) / 24 * Mathf.PI * 2) * 3.5f + now.temp - Mathf.Max(0, p.y - 5) * .035f, gust = .75f + .25f * Mathf.Sin(clock * .9f); bool forest = data.Grass(p.x, p.z) >> 5 == 1; float expose = Mathf.InverseLerp(0, 60, p.y) * .5f + (forest ? .45f : 1);
            e.temperature = e.indoor ? outT + 4 : outT; e.wind = e.indoor ? .2f : WindSpeed * gust * expose; e.rain = e.indoor ? 0 : now.rain * (forest ? .6f : 1); e.light = Mathf.Lerp(.06f, 1, Daylight) * (e.indoor ? .3f : 1); return e;
        }
    }
}
