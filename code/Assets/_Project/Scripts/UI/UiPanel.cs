using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>押せる所。位置はページの左上から下向きの pt。Scroll があれば、その中の送る前の位置。</summary>
    public sealed class Tap { public string Id; public Rect R; public Action Do; public bool On = true; public UiScroll Scroll; }

    /// <summary>縦に送れる区画。</summary>
    public sealed class UiScroll
    {
        public Rect View; public float Offset, Speed, Total; public UiPool Pool; RectTransform content; Image bar; readonly float barX;
        public float Most => Mathf.Max(0, Total - View.height);
        public RectTransform Content { get; }
        /// <summary>明るい紙の上に置く時、送りの印を暗い色にする。</summary>
        public void Dark() => bar.color = new Color(0.12f, 0.11f, 0.1f, 0.4f);

        public UiScroll(Transform page, Rect view, float pixelsPerPoint, float edge)
        {
            barX = Mathf.Min(view.xMax + 6, edge - 3);             View = view; var port = UiKit.Box("Scroll", page); UiPanel.Place(port, view); port.Split();
            var mask = port.gameObject.AddComponent<RectMask2D>(); mask.softness = new Vector2Int(0, Mathf.RoundToInt(8 * pixelsPerPoint)); mask.padding = new Vector4(-6, 0, -6, 0);
            content = UiKit.Box("Content", port); UiPanel.Place(content, default); Pool = new UiPool(content);
            Content = content;
            bar = UiKit.Box("Bar", page).gameObject.AddComponent<Image>(); bar.raycastTarget = false; bar.color = Tone.Light(0.5f);
        }

        public void To(float v)
        {
            Offset = Mathf.Clamp(v, 0, Most); content.anchoredPosition = new Vector2(0, Offset); bool on = Most > 0.5f; if (bar.enabled != on) bar.enabled = on;
            if (on) UiPanel.Place(bar.rectTransform, new Rect(barX, View.y + Offset / Total * View.height, 3, View.height / Total * View.height));
        }
    }

    /// <summary>
    /// 全面に開く画面の土台。暗い幕、押す・送る・コントローラーで選ぶ、閉じるを受け持つ。
    /// 中身は Draw で並べる。世界は止めない。
    /// </summary>
    public abstract class UiPanel : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        public Canvas Canvas { get; private set; }
        public UiScreen Screen { get; private set; }
        public Vector2 PageOrigin { get; private set; }
        public readonly List<Tap> Taps = new List<Tap>();
        public readonly UiPointer Pointer = new UiPointer();
        public Tap Focus { get; private set; }

        protected Hud Hud; protected WorldRun Run; protected UiPool Ink; protected RectTransform Page; protected readonly List<UiScroll> Scrolls = new List<UiScroll>();
        protected bool Tablet, Small, PadMode; protected float W, H; protected bool Dirty;
        UiPool air; bool built; int openedAt, finger = -1; float age; readonly List<int> stale = new List<int>(); Vector2 from, last; Tap under; UiScroll moving; bool dragged; float repeat; ControlFrame? forced;

        public static T Attach<T>(Hud hud) where T : UiPanel
        {
            var o = new GameObject(typeof(T).Name, typeof(RectTransform)) { layer = 5 }; var p = o.AddComponent<T>(); p.Hud = hud; p.Run = hud.Run;
            p.Canvas = o.AddComponent<Canvas>(); p.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; p.Canvas.sortingOrder = 20; p.Canvas.enabled = false; return p;
        }

        protected virtual bool CanOpen => true;
        /// <summary>戻るボタンと×で閉じられるか。記録の画面は、次へ進むまで閉じない。</summary>
        protected virtual bool CanClose => true;
        protected abstract void Layout();
        protected abstract void Draw();
        protected virtual void Tick(float dt) { }
        protected virtual bool Drag(Vector2 start, Vector2 step) => false;
        /// <summary>指が離れた。</summary>
        protected virtual void Released() { }
        /// <summary>2本の指で広げている間と、その直後は true。押したことにしない。</summary>
        protected virtual bool Pinching => false;
        protected ControlFrame PadNow => Hud.PadFrame(openedAt);
        protected Vector2 ToPage(Vector2 pixel) => At(pixel);
        /// <summary>最後に触れた所（ページの pt）。</summary>
        protected Vector2 Touch => last;
        /// <summary>コントローラーの戻るボタンに添える言葉。</summary>
        protected virtual string CloseWord => "pack.close";
        protected virtual void Back() { if (CanClose) Close(); }
        protected static string T(string key) => UiWords.Get(key);

        public void Open()
        {
            if (IsOpen || !CanOpen) return;
            if (Audible) Hud.Click(true); IsOpen = true; Canvas.enabled = true; Dirty = true; finger = -1; openedAt = Time.frameCount; age = 0; stale.Clear(); foreach (var f in Pointer.Read()) if (!f.Ended) stale.Add(f.Id); Focus = null; foreach (var k in Scrolls) k.Offset = k.Speed = 0; PadMode = (Hud.ForcedDevice ?? Run.ActiveDevice) == Device.Gamepad; Hud.Hold(); Opened();
            var s = Hud.ForcedScreen ?? UiScreen.Now; if (!built || !s.Same(Screen)) Build(s); Redraw(); DrawAir();      // 前に開いた時の中身を1フレームも見せない
        }
        protected virtual void Opened() { }
        /// <summary>開いてから、新しく触れた指を受け付けるまでの秒。開くボタンの二度押しで、中の物を押さないため。</summary>
        protected virtual float Settle => 0;

        /// <summary>開く前に1度組み立てて描いておく。最初の1回も、押してすぐ出すため。覆いの下で呼び、描き終えたら Rest で隠す。</summary>
        public void Prepare()
        {
            if (IsOpen || !CanOpen) return; Canvas.enabled = true; var s = Hud.ForcedScreen ?? UiScreen.Now; if (!built || !s.Same(Screen)) Build(s); Rehearse();
        }
        public void Rest() { if (!IsOpen) Canvas.enabled = false; }
        /// <summary>準備のための1回分の描画。中身が空の画面は、見本を入れて描く。</summary>
        protected virtual void Rehearse() { Opened(); Redraw(); DrawAir(); Dirty = true; }
        /// <summary>閉じた後に1度だけ呼ぶ。開始画面から開いた時、元の画面へ戻すのに使う。</summary>
        public System.Action Then;
        /// <summary>開け閉めの音を鳴らすか。</summary>
        protected virtual bool Audible => true;
        public void Rebuild() => built = false;
        public void Close() { if (!IsOpen) return; if (Audible) Hud.Click(false); IsOpen = false; Canvas.enabled = false; finger = -1; Closed(); var next = Then; Then = null; next?.Invoke(); Hud.Hold(); }
        protected virtual void Closed() { }

        void LateUpdate() => Refresh(Mathf.Min(Time.unscaledDeltaTime, 0.05f));

        public void Refresh(float dt)
        {
            if (!IsOpen) return; var s = Hud.ForcedScreen ?? UiScreen.Now; if (!built || !s.Same(Screen)) Build(s);
            Tick(dt); if (!IsOpen) return; if (Dirty) Redraw();
            Fingers(dt); if (!IsOpen) return; Pad(dt); if (!IsOpen) return;
            foreach (var k in Scrolls) if (k != moving && Mathf.Abs(k.Speed) > 5) { k.To(k.Offset + k.Speed * dt); k.Speed *= Mathf.Exp(-4.5f * dt); }
            if (Dirty) Redraw(); DrawAir();
        }

        void Build(UiScreen s)
        {
            Screen = s; built = true; Dirty = true; Canvas.scaleFactor = s.PixelsPerPoint; Scrolls.Clear(); moving = null; finger = -1;
            if (Page != null) { Page.gameObject.SetActive(false); Destroy(Page.gameObject); }
            float k = s.PixelsPerPoint; Vector2 all = s.Pixels / k, safe = s.SafePoints; float sl = s.Safe.x / k, sb = s.Safe.y / k, st = all.y - sb - safe.y;
            Tablet = s.Tablet; Small = !Tablet && safe.x < 700; float e = s.Edge, L = sl + e, B = sb + e, top = st + e;
            W = s.Room.width; H = s.Room.height; PageOrigin = new Vector2(L, all.y - top);
            Page = UiKit.Box("Page", transform).Pivot(0, 1).At(L, all.y - top, W, H);
            Backdrop(new Rect(-L, -top, all.x, all.y));
            Ink = Layer("Ink"); Layout(); air = Layer("Air");
        }

        /// <summary>後ろに敷く幕。all は画面の端までの範囲。</summary>
        protected virtual void Backdrop(Rect all) { var veil = UiKit.Box("Veil", Page).gameObject.AddComponent<Image>(); veil.raycastTarget = false; veil.color = Tone.Veil; Place(veil.rectTransform, all); }

        protected UiPool Layer(string n) { var r = UiKit.Box(n, Page); Place(r, new Rect(0, 0, W, H)); r.Split(); return new UiPool(r); }
        protected UiScroll Scroller(Rect view) { var s = new UiScroll(Page, view, Screen.PixelsPerPoint, W); Scrolls.Add(s); return s; }
        public static void Place(RectTransform r, Rect a) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(a.x, -a.y); r.sizeDelta = a.size; }

        void Redraw()
        {
            Dirty = false; string keep = Focus?.Id; Taps.Clear(); Ink.Begin(); foreach (var k in Scrolls) k.Pool.Begin(); Draw(); Ink.End(); foreach (var k in Scrolls) { k.Pool.End(); k.To(k.Offset); }
            Focus = keep == null ? null : Taps.Find(t => t.Id == keep); if (PadMode && Focus == null) Focus = Taps.Find(t => t.Id == First) ?? Taps.Find(t => t.On && t.Id != "close");
        }
        /// <summary>コントローラーで最初に選んでおく所。</summary>
        protected virtual string First => null;

        // ---- 部品

        protected void Title(string text, float height)
        {
            Ink.Word(text, Tablet ? 17 : 15, true, Tone.White, 0, 0, W * 0.5f, height); if (!CanClose) return;
            if (PadMode) { float w = Ink.Word(T(CloseWord), 13, false, Tone.White, W - 120, 0, 120, height, TextAnchor.MiddleRight); Ink.Pic("pad/br", Color.white, W - w - 32, height / 2 - 13, 26, 26); }
            else { var r = new Rect(W - 44, height / 2 - 22, 44, 44); Ink.Pic("icon/close", Tone.White, r.xMax - 24, r.center.y - 12, 24, 24); Taps.Add(new Tap { Id = "close", R = r, Do = Back }); }
        }

        /// <summary>押せる札。戻り値は幅。</summary>
        protected float Button(UiPool p, string id, float x, float y, string icon, string word, bool main, bool on, Action act, UiScroll within = null)
        {
            float w = (icon == null ? 32 : 56) + UiKit.Wide(word, 13, main); p.Pic(on ? "frame/round_10" : "frame/ring_10", Tone.Light(!on ? 0.2f : main ? 0.92f : 0.1f), x, y, w, 44); var c = !on ? Tone.Light(0.38f) : main ? Tone.Ink : Tone.White;
            if (icon != null) p.Pic("icon/" + icon, c, x + 14, y + 11, 22, 22); p.Word(word, 13, main, c, icon == null ? x + 4 : x + 42, y, icon == null ? w - 8 : w - 46, 44, icon == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            Taps.Add(new Tap { Id = id, R = new Rect(x, y, w, 44), Do = act, On = on, Scroll = within }); return w;
        }

        protected static void Bar(UiPool p, float x, float y, float w, float v, Color tone, float thick = 4)
        { p.Pic((Sprite)null, Tone.Light(0.22f), x, y, w, thick); if (v > 0.005f) p.Pic((Sprite)null, tone, x, y, w * Mathf.Clamp01(v), thick); }

        /// <summary>幅に収まるように折る。英語は語の切れ目で、日本語は「、。」が行の頭に来ないように。</summary>
        protected static void Fold(string s, int size, float wide, List<string> to, int narrow = 0)
        {
            to.Clear(); while (s.Length > 0)
            {
                int n = s.Length; if (UiKit.Wide(s, size, false) > wide)
                {
                    int lo = 1, hi = s.Length; while (lo < hi) { int m = (lo + hi + 1) / 2; if (UiKit.Wide(s.Substring(0, m), size, false) <= wide) lo = m; else hi = m - 1; } n = lo;
                    int gap = s.LastIndexOf(' ', Mathf.Min(n, s.Length - 1)); if (gap > 0) n = gap; else while (n > 1 && "、。）」ーっゃゅょ".IndexOf(s[n]) >= 0) n--;
                }
                to.Add(s.Substring(0, n)); s = s.Substring(n).TrimStart();
            }
            // 最後の行に2、3字だけ残さない。少し狭く折り直す
            if (to.Count < 2 || to[to.Count - 1].Length > 3 || narrow > 3) return; string whole = string.Concat(to); if (whole.Length >= 14 && whole.IndexOf(' ') < 0) Fold(whole, size, wide - size * 1.5f, to, narrow + 1);
        }

        // ---- 指とコントローラー

        public Rect Seen(Tap t) => t.Scroll == null ? t.R : new Rect(t.R.x + t.Scroll.View.x, t.R.y + t.Scroll.View.y - t.Scroll.Offset, t.R.width, t.R.height);
        Tap Find(Vector2 p) { foreach (var t in Taps) if (Seen(t).Contains(p) && (t.Scroll == null || t.Scroll.View.Contains(p))) return t; return null; }
        Vector2 At(Vector2 pixel) { Vector2 p = pixel / Screen.PixelsPerPoint; return new Vector2(p.x - PageOrigin.x, PageOrigin.y - p.y); }

        void Fingers(float dt)
        {
            bool alive = false; age += dt; if (stale.Count > 0) stale.RemoveAll(id => !Pointer.Read().Exists(f => f.Id == id));
            foreach (var f in Pointer.Read())
            {
                if (f.Began && age < Settle && !stale.Contains(f.Id)) stale.Add(f.Id);
                if (stale.Contains(f.Id)) { if (f.Ended) stale.Remove(f.Id); continue; }      // 開いた時から触れている指は、離すまで数えない
                if (PadMode && f.Began) { PadMode = false; Focus = null; Redraw(); }
                var p = At(f.At);
                if (finger < 0 && f.Began) { finger = f.Id; from = last = p; under = Find(p); dragged = false; moving = Scrolls.Find(s => s.View.Contains(p)); if (moving != null) moving.Speed = 0; alive = true; continue; }
                if (f.Id != finger) continue; alive = true; Vector2 step = p - last;
                if (!dragged && (p - from).magnitude > 8) { dragged = true; step = p - from; }
                if (dragged && step != Vector2.zero && !Drag(from, step) && moving != null) { moving.To(moving.Offset - step.y); moving.Speed = Mathf.Lerp(moving.Speed, -step.y / Mathf.Max(dt, 0.001f), 0.5f); }
                last = p; if (!f.Ended) continue; if (Pinching) dragged = true;
                // 押している間に並べ直されても効くよう、同じ所かは名前で比べる
                finger = -1; moving = null; var hit = under; under = null; var over = Find(p); if (!dragged && hit != null && over != null && over.On && over.Id == hit.Id) over.Do?.Invoke(); Released(); return;
            }
            if (finger >= 0 && !alive) { finger = -1; moving = null; under = null; }
        }

        /// <summary>試験用。コントローラーの1フレーム分を渡す。</summary>
        public void Press(Act a) => forced = new ControlFrame { Held = a, Pressed = a };

        void Pad(float dt)
        {
            var button = forced is ControlFrame z ? Hud.ButtonOf(z.Pressed) : Hud.PadPressed(openedAt); var f = forced ?? Hud.PadFrame(openedAt); forced = null; if (PadBusy) return; const Act ways = Act.Up | Act.Down | Act.Left | Act.Right; var move = f.Held & ways; var hit = f.Pressed;
            if (hit == Act.None && button == null && move == Act.None) { repeat = 0; return; }
            if (!PadMode) { PadMode = true; Redraw(); return; }
            if (button is PadButton q && Pressed(q)) return;
            if ((hit & Act.Back) != 0) { Back(); return; }
            if ((hit & Act.Confirm) != 0) { if (Focus != null && Focus.On) Focus.Do?.Invoke(); return; }
            if (move == Act.None) return;
            bool now = (hit & move) != 0; if (now) repeat = 0.35f; else if ((repeat -= dt) <= 0) { now = true; repeat = 0.11f; } if (!now) return;
            var way = (move & Act.Up) != 0 ? Vector2.down : (move & Act.Down) != 0 ? Vector2.up : (move & Act.Left) != 0 ? Vector2.left : Vector2.right; if (Steer(way)) return;
            if (Focus == null) { Redraw(); return; } var a = Seen(Focus); Tap best = null; float least = 1e9f;
            foreach (var t in Taps)
            {
                if (t == Focus || !t.On || t.Id == "close") continue; Vector2 d = Seen(t).center - a.center; float along = Vector2.Dot(d, way), off = way.x == 0 ? Mathf.Max(0, Mathf.Abs(d.x) - (a.width + t.R.width) / 2) : Mathf.Max(0, Mathf.Abs(d.y) - (a.height + t.R.height) / 2);
                if (along < 6) continue; float n = along + off * (way.x == 0 ? 0.5f : 3); if (n < least) { least = n; best = t; }
            }
            if (best == null) { if (way.x == 0) foreach (var s in Scrolls) if (s == Focus.Scroll) s.To(s.Offset + way.y * 60); return; }
            Focus = best; Dirty = true; Moved(best); if (best.Scroll == null) return; var k = best.Scroll; if (k.Offset > best.R.y - 8) k.To(best.R.y - 8); else if (k.Offset < best.R.yMax + 8 - k.View.height) k.To(best.R.yMax + 8 - k.View.height);
        }
        /// <summary>方向の操作を画面が自分で使う時は true を返す。</summary>
        protected virtual bool Steer(Vector2 way) => false;
        protected virtual void Moved(Tap to) { }
        /// <summary>画面に固有のボタン。使ったら true を返す。</summary>
        protected virtual bool Pressed(PadButton b) => false;
        /// <summary>true の間は、選ぶ・決める・戻るを止める。割り当てのボタンを待つ時に使う。</summary>
        protected virtual bool PadBusy => false;

        /// <summary>次の画面へ移り、閉じたらここへ戻る。この画面の戻り先は、戻った時に引き継ぐ。</summary>
        protected void Go(UiPanel to, Action open, Action again)
        { var after = Then; to.Then = () => { again(); Then = after; }; open(); if (!to.IsOpen) { to.Then = null; return; } Then = null; Close(); }

        void DrawAir()
        {
            air.Begin(); if (PadMode && Focus != null) { var r = Seen(Focus); if (Focus.Scroll == null || r.yMax > Focus.Scroll.View.y && r.y < Focus.Scroll.View.yMax) { float x0 = Mathf.Max(0, r.x - 3), y0 = Mathf.Max(0, r.y - 3), x1 = Mathf.Min(W, r.xMax + 3), y1 = Mathf.Min(H, r.yMax + 3); air.Pic("frame/ring_10", Color.white, x0, y0, x1 - x0, y1 - y0); } } air.End();
        }
    }
}
