using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 地図の上の道具。定規は2点の距離と方角、分度器つきの方位磁石は方角を読み、どちらも線を残せる。
    /// 自分の位置は教えない。見える建物への方角を2つ測り、線を引いて交わった所が、今いる場所になる。
    /// </summary>
    public sealed partial class MapScreen
    {
        public enum Tool { Circle, Cross, Ruler, Compass }
        enum Grip { None, Centre, Arm, Map }
        static readonly Tool[] all = { Tool.Circle, Tool.Cross, Tool.Ruler, Tool.Compass };
        static readonly Color line = new Color(0.12f, 0.20f, 0.42f, 0.9f);
        Tool tool; Vector2? from; Vector2 to, dial; float arm; Grip grip; Vector2 gripStart = Vector2.one * -9999; readonly List<UnityEngine.UI.Text> numbers = new List<UnityEngine.UI.Text>();
        public Tool Using => tool;
        public Vector2 Dial => dial;
        public float Arm => arm;
        List<MapLine> Lines => Run.Game.Life.Lines;
        bool HasCompass => Run.Game.Life.Pack.CountOf("compass") > 0;
        float CellStep => Mathf.Min(52, (H - 44) / 5);
        float Radius => Tablet ? 112 : Mathf.Min(70, H * 0.21f);
        static string Art(Tool t) => t switch { Tool.Circle => "frame/mark_o", Tool.Cross => "frame/mark_x", Tool.Ruler => "icon/ruler", _ => "icon/compass" };

        /// <summary>方角 0〜359 度。北が 0、右回り。</summary>
        public static float Bearing(Vector2 a, Vector2 b) => Mathf.Repeat(Mathf.Atan2(b.x - a.x, b.y - a.y) * Mathf.Rad2Deg, 360);
        public static string Degrees(float d) => (Mathf.RoundToInt(d) % 360).ToString("000") + "°";

        Tool Next() { int i = ((int)tool + 1) % all.Length; if (all[i] == Tool.Compass && !HasCompass) i = 0; return all[i]; }
        void Pick(Tool t)
        {
            if (t == Tool.Compass && !HasCompass) { note = "map.need_compass"; noteLeft = 3; Dirty = true; return; }
            tool = t; open = null; from = null; grip = Grip.None; noteLeft = 0; if (t == Tool.Compass) dial = PadMode ? aim : Clip(ToWorld(new Vector2(W / 2, H / 2))); Dirty = true;
        }
        static Vector2 Clip(Vector2 w) => new Vector2(Mathf.Clamp(w.x, -Half, Half), Mathf.Clamp(w.y, -Half, Half));

        /// <summary>印の近くなら、その真ん中に合わせる。目印から正しく引けるように。</summary>
        Vector2 Snap(Vector2 w) { float best = 16 / Scale; var o = Clip(w); foreach (var m in Marks) { float d = Vector2.Distance(new Vector2(m.X, m.Z), w); if (d < best) { best = d; o = new Vector2(m.X, m.Z); } } return o; }

        /// <summary>押した時。印は付け外し、定規は線を消す（コントローラーでは始まりと終わりを決める）、分度器はそこへ置く。</summary>
        void Act(Vector2 w)
        {
            if (typing != null) return; if (tool is Tool.Circle or Tool.Cross) { Mark(w); return; } open = null; if (!Inside(w)) return; Dirty = true;
            if (tool == Tool.Compass) { dial = Snap(w); return; }
            if (PadMode && from is Vector2 a) { Put(a, Snap(w)); from = null; return; }
            for (int i = Lines.Count - 1; i >= 0; i--) { var l = Lines[i]; if (Away(new Vector2(l.X1, l.Z1), new Vector2(l.X2, l.Z2), w) * Scale < 14) { Lines.RemoveAt(i); Run.Game.Save(); return; } }
            if (PadMode) { from = Snap(w); to = from.Value; }
        }
        static float Away(Vector2 a, Vector2 b, Vector2 p) { var d = b - a; return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / Mathf.Max(0.01f, d.sqrMagnitude))); }

        void Put(Vector2 a, Vector2 b)
        {
            if (Vector2.Distance(a, b) * Scale < 12) return; Dirty = true; if (Lines.Count >= MapLine.Most) { note = "map.full_lines"; noteLeft = 3; return; }
            Lines.Add(new MapLine { X1 = a.x, Z1 = a.y, X2 = b.x, Z2 = b.y }); Run.Game.Save();
        }

        /// <summary>1本指でなぞる。定規は線を引き、分度器は真ん中で動かし、輪の上で回す。どちらでもなければ地図を動かす。</summary>
        bool Work(Vector2 start, Vector2 step)
        {
            if (tool is Tool.Circle or Tool.Cross) return false; var now = Touch + step;
            if (gripStart != start)
            {
                gripStart = start; grip = Grip.Map; if (tool == Tool.Ruler) { if (Inside(ToWorld(start))) { from = Snap(ToWorld(start)); grip = Grip.Arm; } }
                else { float d = (start - ToPaper(dial.x, dial.y)).magnitude; grip = d < Radius * 0.62f ? Grip.Centre : d < Radius * 1.1f + 18 || OnPlate(start) ? Grip.Arm : Grip.Map; }
            }
            if (grip == Grip.Map) return false; Dirty = true;
            if (tool == Tool.Ruler) { to = Snap(ToWorld(now)); return true; }
            if (grip == Grip.Centre) dial = Clip(dial + new Vector2(step.x, -step.y) / Scale); else { var c = ToPaper(dial.x, dial.y); arm = Mathf.Repeat(Mathf.Atan2(now.x - c.x, c.y - now.y) * Mathf.Rad2Deg, 360); arm = Mathf.Round(arm) % 360; }
            return true;
        }
        /// <summary>台の上か。台は矢の向きへ長い。</summary>
        bool OnPlate(Vector2 p) { var v = p - ToPaper(dial.x, dial.y); float t = arm * Mathf.Deg2Rad, x = v.x * Mathf.Cos(t) + v.y * Mathf.Sin(t), y = v.x * Mathf.Sin(t) - v.y * Mathf.Cos(t); return Mathf.Abs(x) < Radius * 1.2f && y > -Radius * 1.4f && y < Radius * 2.1f; }
        protected override void Released()
        {
            base.Released(); gripStart = Vector2.one * -9999; if (tool == Tool.Ruler && from is Vector2 a && grip == Grip.Arm && !pinching) Put(a, to); if (tool == Tool.Compass && grip == Grip.Centre) dial = Snap(dial); if (!PadMode) from = null; grip = Grip.None; Dirty = true;
        }
        float turning;
        /// <summary>コントローラーで腕を回す。押し続けると速くなる。</summary>
        void Turn(int way, float dt) { if (way == 0) { turning = 0; return; } float was = turning; turning += dt; float speed = turning < 0.35f ? 0 : turning < 1.2f ? 20 : 70; float a = was == 0 ? 1 : speed * dt; armFine = was == 0 ? arm + way : armFine + way * a; arm = Mathf.Repeat(Mathf.Round(armFine), 360); Dirty = true; }
        float armFine;
        /// <summary>試験用。</summary>
        public void TurnBy(int degrees) { arm = Mathf.Repeat(arm + degrees, 360); Dirty = true; }

        /// <summary>分度器の真ん中から、腕の向きへ、紙の端まで線を引く。</summary>
        void DrawArm()
        {
            var d = new Vector2(Mathf.Sin(arm * Mathf.Deg2Rad), Mathf.Cos(arm * Mathf.Deg2Rad)); float far = 1e9f; if (Mathf.Abs(d.x) > 1e-4f) far = Mathf.Min(far, ((d.x > 0 ? Half : -Half) - dial.x) / d.x); if (Mathf.Abs(d.y) > 1e-4f) far = Mathf.Min(far, ((d.y > 0 ? Half : -Half) - dial.y) / d.y); Put(dial, dial + d * Mathf.Max(0, far));
        }

        // ---- 見た目

        void DrawLines()
        {
            foreach (var l in Lines) { Vector2 a = ToPaper(l.X1, l.Z1), b = ToPaper(l.X2, l.Z2); names.Line(a, b, Tablet ? 2 : 1.6f, line); names.Pic("frame/circle", line, a.x - 2.5f, a.y - 2.5f, 5, 5); }
        }

        void DrawWork()
        {
            bool ruling = false; if (tool == Tool.Ruler && from is Vector2 s)
            {
                var e = PadMode ? Snap(aim) : to; Vector2 a = ToPaper(s.x, s.y), b = ToPaper(e.x, e.y); if ((b - a).magnitude >= 4)
                {
                    ruling = true; things.Rule(true, a, b, Tablet ? 44 : 32); readings.Line(a, b, 1.6f, pencil); readings.Pic("frame/circle", pencil, a.x - 3, a.y - 3, 6, 6); readings.Pic("frame/circle", pencil, b.x - 3, b.y - 3, 6, 6);
                    Plate(Mathf.RoundToInt(Vector2.Distance(s, e)) + " m    " + Degrees(Bearing(s, e)), T("map.back") + " " + Degrees(Bearing(e, s)), b, Tablet ? 52 : 40);
                }
            }
            if (!ruling) things.Rule(false, default, default, 1); var c = ToPaper(dial.x, dial.y); things.Compass(tool == Tool.Compass, c, Radius, arm); if (tool != Tool.Compass) return; Plate(Degrees(arm), T("map.back") + " " + Degrees(arm + 180), c, Radius * 1.45f, true);
        }

        /// <summary>隠す。同じフレームに一度でも出した字は、消した後にも描き直されるので、見えない所へ退かしておく。</summary>
        static void Off(UnityEngine.UI.Text t) { t.enabled = false; t.rectTransform.anchoredPosition = new Vector2(-2000, 2000); }

        /// <summary>道具の字の下になる地名と番号を隠す。道具をどければ戻る。</summary>
        void Hide(Rect r)
        {
            void One(UnityEngine.UI.Text t) { if (!t.enabled) return; var p = t.rectTransform.anchoredPosition; if (Mathf.Abs(p.x - r.center.x) < (t.preferredWidth + r.width) / 2 + 2 && Mathf.Abs(-p.y - r.center.y) < (t.fontSize + r.height) / 2) Off(t); }
            foreach (var t in written) One(t); foreach (var t in numbers) One(t);
        }

        /// <summary>読み取った値の札。at から away だけ離し、画面の内側へ収める。</summary>
        void Plate(string main, string more, Vector2 at, float away, bool beside = false)
        {
            float w = Mathf.Max(UiKit.Wide(main, 15, true), UiKit.Wide(more, 11, false)) + 24, h = 46; var r = beside ? new Rect(at.x + away < W - w - 52 ? at.x + away : at.x - away - w, Mathf.Clamp(at.y - h / 2, 0, H - h), w, h) : new Rect(Mathf.Clamp(at.x - w / 2, 52, W - w - 52), at.y - away - h, w, h); if (r.y < 0) r.y = Mathf.Min(at.y + away, H - h); if (r.y < 0) r.y = 0;
            Hide(r); readings.Pic("frame/round_10", Tone.Glass(0.84f), r.x, r.y, w, h); readings.Word(main, 15, true, Tone.White, r.x + 12, r.y + 5, w - 24, 20, TextAnchor.MiddleCenter); readings.Word(more, 11, false, Tone.Soft, r.x + 12, r.y + 25, w - 24, 16, TextAnchor.MiddleCenter);
        }

        /// <summary>100m の格子の番号。横は 1〜10、縦は A〜J。広げても、見えている端に出し続ける。</summary>
        void DrawGrid(Vector2 c, float full)
        {
            float rim = full * (EdgePixels - 9) / 2 / 2048, half = full / 2; bool wide = full > W - 104; float y = Mathf.Max(c.y - half + rim, 8), x = Mathf.Max(c.x - half + rim, wide ? 60 : 8); foreach (var t in numbers) Off(t);      // 枠の余白の中央
            for (int i = 0; i < 10; i++)
            {
                float gx = ToPaper(-450 + i * 100, 0).x, gy = ToPaper(0, 450 - i * 100).y; if (gx > (wide ? 74 : 0) + 8 && gx < W - (wide ? 58 : 8) && Clear(gx, y)) Number(i, gx, y); if (gy > 26 && gy < H - 10 && Clear(x, gy)) Number(10 + i, x, gy);
            }
            void Number(int n, float px, float py) { numbers[n].enabled = true; Set(numbers[n], new Vector2(px, py)); }
            bool Clear(float px, float py) { foreach (var t in written) { var p = t.rectTransform.anchoredPosition; if (Mathf.Abs(p.x - px) < t.preferredWidth / 2 + 11 && Mathf.Abs(-p.y - py) < 15) return false; } return true; }
        }
    }
}
