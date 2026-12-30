using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 品物を手に取って見る。なぞると回り、2本の指で広げると大きくなる。コントローラーはスティックで回し、左右の引き金で大きさを変える。
    /// 形はその品物の分だけを読み込み、閉じたら手放す。動いた時だけ描く。
    /// </summary>
    public sealed class ExamineScreen : UiPanel
    {
        const int Layer3D = 10; const float Largest = 4.5f; static readonly Vector3 Stage = new Vector3(0, 960, 0);
        Transform root, hand; Camera cam; RawImage view; RenderTexture picture; static Material over; string id; float zoom = 1, spread, zoomed; Vector2 shift, middle, spin; bool pinching, stale, fresh; float yaw, pitch; int again; Rect whole; int closedAt = -1;
        static readonly Dictionary<string, bool> known = new Dictionary<string, bool>();
        public string Now => id; public float Zoom => zoom; public Quaternion Pose => hand != null ? hand.localRotation : Quaternion.identity; public RenderTexture Picture => picture;
        /// <summary>閉じたのと同じフレームのボタンを、下の持ち物が拾わないように。</summary>
        public bool Busy => IsOpen || closedAt == Time.frameCount;

        static string Path(string id) => Catalog.Get(id)?.Kind switch { ItemKind.Gun => "Guns/", ItemKind.Sight => "Sights/", _ => "Examine/" } + id;
        /// <summary>大きく見られる形がある品物か。</summary>
        public static bool Can(string id) { if (id == null) return false; if (!known.TryGetValue(id, out bool on)) known[id] = on = Resources.Load<GameObject>(Path(id)) != null; return on; }

        public void Show(string item) { if (!Can(item)) return; id = item; Open(); }
        protected override bool CanOpen => id != null;
        protected override string First => "none";
        protected override bool Pinching => pinching;
        protected override void Backdrop(Rect all) { whole = all; Canvas.sortingOrder = 30; var p = Layer("Back"); p.Begin(); p.Pic((Sprite)null, Tone.Glass(0.94f), all.x, all.y, all.width, all.height); p.End(); }

        protected override void Layout()
        {
            view = UiKit.Box("View", Page).gameObject.AddComponent<RawImage>(); view.raycastTarget = false; Place(view.rectTransform, whole); view.transform.SetSiblingIndex(1);
            float k = Mathf.Min(Screen.PixelsPerPoint, 1200 / whole.height); int w = Mathf.RoundToInt(whole.width * k), h = Mathf.RoundToInt(whole.height * k); if (picture == null || picture.width != w || picture.height != h) { if (picture != null) picture.Release(); picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "Examine" }; }
            if (over == null) over = new Material(Resources.Load<Shader>("UiOver")) { hideFlags = HideFlags.DontSave }; view.material = over; view.texture = picture; if (cam != null) cam.targetTexture = picture; stale = true;
        }

        protected override void Opened() { zoom = 1; shift = spin = Vector2.zero; spread = 0; pinching = false; fresh = true; }
        protected override void Rehearse() { }
        protected override void Closed()
        {
            closedAt = Time.frameCount; if (hand != null) { hand.gameObject.SetActive(false); Destroy(hand.gameObject); hand = null; } if (root != null) root.gameObject.SetActive(false); if (picture != null) picture.Release(); id = null; Resources.UnloadUnusedAssets();
        }
        void OnDestroy() { if (root != null) Destroy(root.gameObject); if (picture != null) picture.Release(); }

        void Load()
        {
            if (root == null)
            {
                root = new GameObject("Examine").transform; root.position = Stage; cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(root, false); cam.transform.localPosition = new Vector3(0, 0, 4); cam.transform.localRotation = Quaternion.Euler(0, 180, 0);
                cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; cam.cullingMask = 1 << Layer3D; cam.fieldOfView = 2 * Mathf.Atan(0.66f / 4) * Mathf.Rad2Deg; cam.nearClipPlane = 1; cam.farClipPlane = 8; cam.allowHDR = false; cam.useOcclusionCulling = false; cam.targetTexture = picture;
                Lamp(new Vector3(1.7f, 2.2f, 2.8f), 6.2f, new Color(1, 0.97f, 0.92f)); Lamp(new Vector3(-2.4f, 0.6f, 2.4f), 3.2f, new Color(0.90f, 0.95f, 1)); Lamp(new Vector3(-1.8f, 1.8f, -1.6f), 7, new Color(0.84f, 0.92f, 1)); Lamp(new Vector3(0.4f, -2.2f, 1.6f), 2, Color.white);
            }
            if (hand != null) Destroy(hand.gameObject); hand = new GameObject("Hand").transform; hand.SetParent(root, false); var o = Instantiate(Resources.Load<GameObject>(Path(id)), hand, false); foreach (var b in o.GetComponentsInChildren<Behaviour>(true)) b.enabled = false;
            foreach (var g in o.GetComponentsInChildren<LODGroup>(true)) g.enabled = false; bool first = true; Bounds all = default; foreach (var r in o.GetComponentsInChildren<Renderer>(true)) { if (r.name == "far") { r.enabled = false; continue; } r.gameObject.layer = Layer3D; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (first) all = r.bounds; else all.Encapsulate(r.bounds); first = false; }
            // 一番長い所を 1 にそろえ、真ん中を回す中心にする。銃と照準器は真横を向ける
            float big = Mathf.Max(all.size.x, all.size.y, all.size.z, 0.001f); o.transform.localPosition -= hand.InverseTransformPoint(all.center); var mid = new GameObject("Mid").transform; mid.SetParent(hand, false); o.transform.SetParent(mid, true); bool side = Catalog.Get(id).Kind is ItemKind.Gun or ItemKind.Sight; float wide = side ? all.size.z : Mathf.Max(all.size.x, all.size.z);
            float tall = side ? all.size.y : Flat(id) ? all.size.z : all.size.y; mid.localScale = Vector3.one * (side ? Mathf.Min((Catalog.Get(id).Kind == ItemKind.Sight ? 0.58f : 0.68f) / Mathf.Max(all.size.y, 0.001f), 1.75f / Mathf.Max(wide, 0.001f)) : Mathf.Min(0.90f / Mathf.Max(tall, 0.001f), 1.25f / Mathf.Max(all.size.x, 0.001f))); mid.localRotation = side ? Quaternion.Euler(0, -90, 0) : Quaternion.identity; yaw = side ? 12 : 0; pitch = side ? 6 : Flat(id) ? 68 : 12; Pose3D(); Shine(side); again = 4;
        }
        /// <summary>平たい品物は、上の面をこちらへ向けて見せる。</summary>
        static bool Flat(string id) => id is "crackers" or "chocolate" or "fever_pill" or "water_tablet" or "matches";
        /// <summary>横は品物の軸で、縦は手前へ起こす向きに回す。回しても、ラベルの文字は傾かない。</summary>
        void Pose3D() { hand.localRotation = Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(yaw, Vector3.up); stale = true; }
        void Lamp(Vector3 at, float power, Color c) { lamps.Add((null, power)); var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = at; l.type = LightType.Point; l.range = 9; l.intensity = power; l.color = c; l.cullingMask = 1 << Layer3D; l.shadows = LightShadows.None; lamps[lamps.Count - 1] = (l, power); }

        readonly List<(Light lamp, float power)> lamps = new List<(Light, float)>();
        /// <summary>手前の光・左の補助光・奥の輪郭の光・下の光の強さ。黒い樹脂と鉄は、手前の光が強いと灰色に見えるので、銃と照準器だけ弱める。</summary>
        void Shine(bool dark) { var k = dark ? new[] { 0.34f, 0.22f, 0.85f, 0.25f } : new[] { 1f, 1f, 1f, 1f }; for (int i = 0; i < lamps.Count; i++) lamps[i].lamp.intensity = lamps[i].power * k[i]; }

        /// <summary>外の太陽と空の光を切り、いつも同じ光で写す。昼と夜で品物の色が変わらない。写したら元へ戻す。</summary>
        void Photograph()
        {
            var sun = RenderSettings.sun; bool shone = sun != null && sun.enabled; var mode = RenderSettings.ambientMode; var probe = RenderSettings.ambientProbe; float bounce = RenderSettings.reflectionIntensity; Color sky = RenderSettings.ambientSkyColor, hor = RenderSettings.ambientEquatorColor, low = RenderSettings.ambientGroundColor;
            var soft = new UnityEngine.Rendering.SphericalHarmonicsL2(); soft.AddAmbientLight(new Color(0.055f, 0.06f, 0.066f));
            try { if (shone) sun.enabled = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom; RenderSettings.ambientProbe = soft; root.gameObject.SetActive(true); cam.Render(); }
            finally { root.gameObject.SetActive(false); RenderSettings.ambientMode = mode; RenderSettings.ambientProbe = probe; RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = hor; RenderSettings.ambientGroundColor = low; RenderSettings.reflectionIntensity = bounce; if (shone) sun.enabled = true; }
        }

        /// <summary>回す。大きく見ている時ほど、ゆっくり回る。</summary>
        public void Turn(Vector2 by) { if (hand == null || by == Vector2.zero) return; float k = 1 / Mathf.Sqrt(zoom); yaw = Mathf.Repeat(yaw - by.x * k, 360); pitch = Mathf.Repeat(pitch - by.y * k + 180, 360) - 180; Pose3D(); }
        public void ZoomTo(float v) { v = Mathf.Clamp(v, 1, Largest); if (v == zoom) return; zoom = v; Settle(); }
        void Settle() { float room = (zoom - 1) * 0.5f; shift = new Vector2(Mathf.Clamp(shift.x, -room, room), Mathf.Clamp(shift.y, -room, room)); stale = true; }

        protected override bool Drag(Vector2 start, Vector2 step) { if (pinching) return true; spin = step * 0.42f; Turn(new Vector2(spin.x, spin.y)); spin *= 60; return true; }

        protected override void Tick(float dt)
        {
            if (Run.Game.Life == null || !Hud.Pack.IsOpen) { Close(); return; }
            if (fresh) { fresh = false; Load(); }
            var f = Pointer.Read(); int n = 0; Vector2 a = default, b = default; foreach (var x in f) { if (x.Ended) continue; if (n == 0) a = ToPage(x.At); else if (n == 1) b = ToPage(x.At); n++; }
            if (n >= 2) { float s = Mathf.Max(20, Vector2.Distance(a, b)); var m = (a + b) / 2; if (spread <= 0) { spread = s; zoomed = zoom; middle = m; } pinching = true; spin = Vector2.zero; zoom = Mathf.Clamp(zoomed * s / spread, 1, Largest); shift += new Vector2(m.x - middle.x, middle.y - m.y) / H; middle = m; Settle(); }
            else { spread = 0; if (f.Count == 0) pinching = false; if (n == 0 && spin.sqrMagnitude > 1) { Turn(spin * dt); spin *= Mathf.Exp(-5 * dt); } }
            if (PadMode) { var p = PadNow; var g = Gamepad.current; Turn(new Vector2(p.MoveX, -p.MoveY) * 170 * dt); if (g != null) { var r = g.rightStick.ReadValue(); shift -= r * dt * 0.8f; if (r.sqrMagnitude > 0.02f) Settle(); float z = g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue(); if (Mathf.Abs(z) > 0.1f) ZoomTo(zoom * Mathf.Exp(z * dt * 1.6f)); } }
            if (again > 0) { again--; stale = true; }      // 読み込んだばかりの絵は、数フレームは描き直す
            if (!stale || hand == null || picture == null) return; stale = false;
            // 物は大きくせず、画角を狭めて近くに見せる。文字の細かさがそのまま出る
            cam.fieldOfView = 2 * Mathf.Atan(0.66f / 4 / zoom) * Mathf.Rad2Deg; cam.transform.localPosition = new Vector3(shift.x * 1.32f / zoom, -shift.y * 1.32f / zoom, 4);
            Photograph();
        }

        protected override void Draw()
        {
            if (id == null) return; var t = Catalog.Get(id); int big = Tablet ? 17 : 15, mid = Tablet ? 14 : 13;
            // 大きくした時も字が品物に紛れないよう、どれも下敷きを付ける。下敷きも画面の端の余白には入れない
            Ink.Pic("frame/round_10", Tone.Glass(0.72f), 0, 0, UiKit.Wide(t.Name, big, true) + 26, 44); Ink.Word(t.Name, big, true, Tone.White, 12, 0, W * 0.6f, 44);
            if (!PadMode) { var r = new Rect(W - 44, 0, 44, 44); Ink.Pic("frame/round_10", Tone.Glass(0.72f), r.x, r.y, 44, 44); Ink.Pic("icon/close", Tone.White, r.center.x - 12, r.center.y - 12, 24, 24); Taps.Add(new Tap { Id = "close", R = r, Do = Back }); }
            string says = T("desc." + id); float w = UiKit.Wide(says, mid, false), y = H - 28; float hints = PadMode ? UiKit.Wide(T("exam.turn"), 12, false) + UiKit.Wide(T("exam.zoom"), 12, false) + UiKit.Wide(T("pack.close"), 12, false) + 3 * 28 + 2 * 16 : UiKit.Wide(T("exam.hint"), 12, false); w = Mathf.Min(Mathf.Max(w, hints), W - 26);
            Ink.Pic("frame/round_10", Tone.Glass(0.72f), 0, H - 60, w + 26, 60); Ink.Word(says, mid, false, Tone.White, 12, H - 54, w + 2, 24);
            if (!PadMode) { Ink.Word(T("exam.hint"), 12, false, Tone.Soft, 12, y, w + 2, 22); return; }
            float x = 12; void Hint(string pad, string word) { Ink.Pic("pad/" + pad, Color.white, x, y, 22, 22); x += 28; x += Ink.Word(word, 12, false, Tone.Soft, x, y, 120, 22) + 16; } Hint("sl", T("exam.turn")); Hint("rt", T("exam.zoom")); Hint("br", T("pack.close"));
        }
        protected override bool Steer(Vector2 way) => true;
    }
}
