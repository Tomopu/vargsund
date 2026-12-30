using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vargsund.UI
{
    /// <summary>つまみのある画面の土台。指で引く・押す、コントローラーの左右で動かす。値は 0〜1。</summary>
    public abstract class SlidePanel : UiPanel
    {
        sealed class Knob { public Tap Tap; public Func<float> Get; public Action<float> Set; }
        readonly Dictionary<string, Knob> slides = new Dictionary<string, Knob>();
        static readonly Vector2 nowhere = Vector2.one * -9999;
        Knob held; Vector2 from = nowhere; float travel;

        /// <summary>つまみから手を離した。ここで端末に残す。</summary>
        protected virtual void Settled() { }
        /// <summary>並べ直しの最初に呼ぶ。</summary>
        protected void ClearSlides() => slides.Clear();

        protected void Slide(UiPool p, string id, Rect r, Func<float> get, Action<float> set, UiScroll within = null)
        {
            float a = r.x + 12, b = r.xMax - 12, m = r.center.y, at = Mathf.Lerp(a, b, Mathf.Clamp01(get()));
            p.Pic((Sprite)null, Tone.Light(0.24f), a, m - 2, b - a, 4); p.Pic((Sprite)null, Tone.White, a, m - 2, at - a, 4); p.Pic("frame/circle", Color.white, at - 10, m - 10, 20, 20);
            var s = new Knob { Get = get, Set = set }; s.Tap = new Tap { Id = id, R = r, Scroll = within, Do = () => { if (PadMode) return; To(s, Touch.x); Settled(); } }; Taps.Add(s.Tap); slides[id] = s;
        }

        void To(Knob s, float px) { var r = Seen(s.Tap); s.Set(Mathf.Clamp01((px - r.x - 12) / (r.width - 24))); Dirty = true; }

        protected override bool Drag(Vector2 start, Vector2 step)
        {
            if (from != start)      // つまみを動かすか、列を送るかは、なぞり始めの向きで決める
            {
                from = start; travel = 0; held = null;
                if (Mathf.Abs(step.x) >= Mathf.Abs(step.y)) foreach (var s in slides.Values) if (Seen(s.Tap).Contains(start) && (s.Tap.Scroll == null || s.Tap.Scroll.View.Contains(start))) held = s;
            }
            if (held == null) return false; travel += step.x;
            if (slides.TryGetValue(held.Tap.Id, out var now)) held = now; To(held, start.x + travel); return true;      // 並べ直すと作り直されるので、名前で引き直す
        }
        protected override void Released() { from = nowhere; if (held == null) return; held = null; Settled(); }

        protected override bool Steer(Vector2 way)
        {
            if (way.x == 0 || Focus == null || !slides.TryGetValue(Focus.Id, out var s)) return false;
            s.Set(Mathf.Clamp01(s.Get() + way.x * 0.05f)); Settled(); Dirty = true; return true;
        }
    }
}
