#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.UI;

/// <summary>
/// 画面の撮影。端末（ScreenSpaceOverlay）と同じく、景色を描き終えた絵の上に、後処理を通さずに重ねる。
/// 景色の絵を奥に敷き、画面だけを映すカメラで線形のまま重ねて撮る。原点で撮るので、座標の丸めも出ない。
/// </summary>
public static class UiShot
{
    /// <summary>景色の代わりに敷く一様な色（濃さを測る時だけ使う）。</summary>
    public static Color? Flat;

    /// <summary>今出ている画面を、重なりの順のまま全部写す。画面から画面へ移る途中の確認に使う。</summary>
    public static void TakeAll(string name, UiScreen s, Camera world)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return; int w = (int)s.Pixels.x, h = (int)s.Pixels.y; RenderTexture Make() => new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var scene = Make(); var old = world.targetTexture; world.targetTexture = scene; world.Render(); world.targetTexture = old;
        var final = Make(); var cam = new GameObject("Shot").AddComponent<Camera>(); cam.enabled = false; cam.transform.position = Vector3.down * 50; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.cullingMask = 1 << 5; cam.allowHDR = cam.allowMSAA = false; cam.targetTexture = final; cam.nearClipPlane = 0.1f; cam.farClipPlane = 30;
        var behind = new GameObject("Behind", typeof(RectTransform)) { layer = 5 }.AddComponent<Canvas>(); behind.renderMode = RenderMode.ScreenSpaceCamera; behind.worldCamera = cam; behind.planeDistance = 20; behind.sortingOrder = -100; var picture = UiKit.Box("Scene", behind.transform).gameObject.AddComponent<RawImage>(); picture.texture = scene; picture.Stretch();
        var all = new System.Collections.Generic.List<Canvas>(); foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay) all.Add(c); foreach (var c in all) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1 + 10f / (2 + Mathf.Max(0, c.sortingOrder)); }
        Canvas.ForceUpdateCanvases(); cam.Render(); RenderTexture.active = final; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = null; Directory.CreateDirectory("Preview/ui"); File.WriteAllBytes("Preview/ui/" + name + ".png", t.EncodeToPNG()); Object.Destroy(t);
        foreach (var c in all) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; } cam.targetTexture = null; Object.DestroyImmediate(behind.gameObject); Object.DestroyImmediate(cam.gameObject); scene.Release(); final.Release();
    }

    public static void Take(string name, UiScreen s, Camera world, Canvas canvas, System.Action<Camera> check = null)
    {
        int w = (int)s.Pixels.x, h = (int)s.Pixels.y; bool draw = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        RenderTexture Make() => new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var scene = Make(); if (draw) { var old = world.targetTexture; world.targetTexture = scene; world.Render(); world.targetTexture = old; }
        var final = Make(); var cam = new GameObject("Shot").AddComponent<Camera>(); cam.enabled = false; cam.transform.position = Vector3.down * 50; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.cullingMask = 1 << 5; cam.allowHDR = false; cam.allowMSAA = false; cam.targetTexture = final; cam.nearClipPlane = 0.1f; cam.farClipPlane = 30;
        var behind = new GameObject("Behind", typeof(RectTransform)) { layer = 5 }.AddComponent<Canvas>(); behind.renderMode = RenderMode.ScreenSpaceCamera; behind.worldCamera = cam; behind.planeDistance = 20; behind.sortingOrder = -100; var picture = UiKit.Box("Scene", behind.transform).gameObject.AddComponent<RawImage>(); picture.texture = scene; picture.Stretch(); if (Flat is Color flat) { picture.texture = null; picture.color = flat; }
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1; Canvas.ForceUpdateCanvases(); check?.Invoke(cam);
        if (draw)
        {
            cam.Render(); RenderTexture.active = final; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); RenderTexture.active = null;
            Directory.CreateDirectory("Preview/ui"); File.WriteAllBytes("Preview/ui/" + name + ".png", t.EncodeToPNG()); Object.Destroy(t);
        }
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; cam.targetTexture = null; Object.DestroyImmediate(behind.gameObject); Object.DestroyImmediate(cam.gameObject); scene.Release(); final.Release();
    }
}
#endif
