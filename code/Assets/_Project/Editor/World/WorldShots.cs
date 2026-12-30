using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vargsund.World.EditorTools
{
    /// <summary>決まった位置から撮影して Preview/world に保存する。</summary>
    public static class WorldShots
    {
        public const string Dir = "Preview/world/";
        public static Camera Cam()
        {
            QualitySettings.lodBias = 2; // 端末の段階 3 と同じ切り替え距離で撮る
            var g = new GameObject("shot"); var c = g.AddComponent<Camera>(); c.nearClipPlane = .05f; c.farClipPlane = 1600; c.fieldOfView = 58; c.allowHDR = true; c.allowMSAA = true; var u = g.AddComponent<UniversalAdditionalCameraData>(); u.renderPostProcessing = true; u.antialiasing = AntialiasingMode.None; return c;
        }
        public static void Shoot(Camera c, string name, Vector3 pos, Vector3 look, float fov = 58, int w = 1600, int h = 740)
        {
            c.transform.position = pos; c.transform.rotation = Quaternion.LookRotation(look - pos); c.fieldOfView = fov; var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4); c.targetTexture = rt;
            for (int i = 0; i < 2; i++) c.Render(); // 1回目は LOD と描画部品の準備
            var old = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = old; var px = t.GetPixels32(); int dark = 0; foreach (var q in px) if (q.r < 10 && q.g < 10 && q.b < 10) dark++; float ink = dark * 100f / px.Length; c.targetTexture = null; RenderTexture.ReleaseTemporary(rt); Directory.CreateDirectory(Path.GetDirectoryName(Dir + name)); File.WriteAllBytes(Dir + name + ".png", t.EncodeToPNG()); Object.DestroyImmediate(t); Debug.Log($"[shot] {name} 黒つぶれ {ink:0.0}%");
        }
        public static WorldEnvironment Env(ScatterData d, Texture2D h, Texture2D r)
        {
            var g = new GameObject("Environment"); g.SetActive(false); var e = g.AddComponent<WorldEnvironment>(); e.data = d; e.noise = WorldAssets.T2("noise"); e.heightTex = h; e.roofTex = r; var s = new GameObject("Sun"); s.transform.SetParent(g.transform); var l = s.AddComponent<Light>(); l.type = LightType.Directional; l.shadows = LightShadows.Soft; l.shadowBias = .6f; l.shadowNormalBias = .5f; e.sun = l; RenderSettings.sun = l; RenderSettings.skybox = WorldAssets.Sky; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = Cube();
            var v = new GameObject("Volume"); v.transform.SetParent(g.transform); var vo = v.AddComponent<Volume>(); vo.isGlobal = true; vo.priority = 1; vo.sharedProfile = Profile(); e.volume = vo; g.SetActive(true); return e;
        }
        static Cubemap Cube()
        {
            string p = WorldAssets.Gen + "SkyCube.asset"; var c = AssetDatabase.LoadAssetAtPath<Cubemap>(p); if (c) return c; c = new Cubemap(16, TextureFormat.RGBAHalf, true); for (int f = 0; f < 6; f++) for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) { float u = (x + .5f) / 8 - 1, v = 1 - (y + .5f) / 8; float dy = f == 2 ? 1 : f == 3 ? -1 : v; float t = dy / Mathf.Sqrt(u * u + v * v + 1); var k = t > 0 ? Color.Lerp(new Color(.46f, .5f, .54f), new Color(.52f, .57f, .62f), t) : Color.Lerp(new Color(.3f, .3f, .29f), new Color(.12f, .115f, .10f), -t * 2); c.SetPixel((CubemapFace)f, x, y, k); } c.Apply(true); AssetDatabase.CreateAsset(c, p); return c;
        }
        static VolumeProfile Profile()
        {
            string p = "Assets/_Project/Settings/World_Volume.asset"; var v = AssetDatabase.LoadAssetAtPath<VolumeProfile>(p); if (!v) { v = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(v, p); }
            T Add<T>() where T : VolumeComponent { if (!v.TryGet<T>(out var c)) { c = v.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, v); } c.SetAllOverridesTo(false); return c; }
            var tm = Add<Tonemapping>(); tm.mode.Override(TonemappingMode.ACES); var ca = Add<ColorAdjustments>(); ca.postExposure.Override(.55f); ca.contrast.Override(4); ca.saturation.Override(-8); var sm = Add<ShadowsMidtonesHighlights>(); sm.shadows.Override(new Vector4(.94f, .99f, 1.06f, .02f)); sm.highlights.Override(new Vector4(1.02f, 1, .97f, 0)); var bl = Add<Bloom>(); bl.threshold.Override(1.05f); bl.intensity.Override(.22f); bl.scatter.Override(.6f); bl.highQualityFiltering.Override(false); bl.downscale.Override(BloomDownscaleMode.Quarter); var vg = Add<Vignette>(); vg.intensity.Override(.20f); vg.smoothness.Override(.5f); EditorUtility.SetDirty(v); AssetDatabase.SaveAssets(); return v;
        }
    }
}
