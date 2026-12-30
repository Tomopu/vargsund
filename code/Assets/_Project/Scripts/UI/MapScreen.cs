using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 紙の地図。自分の位置は出さず、目印を見て読み取る。押すと印が付き、印を押すと消える。世界は止めない。
    /// 指2本か＋−で大きさ、1本で動かす。定規と分度器は MapScreen.Tools.cs。コントローラーは左スティックで照準、トリガーで大きさ。
    /// </summary>
    public sealed partial class MapScreen : UiPanel
    {
        /// <summary>紙の端から地図の枠まで（2048 の絵の画素）。焼く道具と共有する。</summary>
        public const int EdgePixels = 112; public const float Printed = (2048f - EdgePixels * 2) / 2048; const float Half = 512, Largest = 4; static Texture2D sheet;
        static readonly Color pencil = new Color(0.60f, 0.10f, 0.06f, 1), ink = new Color(0.15f, 0.12f, 0.09f, 1);
        static readonly (string id, float x, float z, int side)[] places =        // side：点の右 1、左 -1、下 0
        { ("beach", -96, -380, 0), ("village", -95, -80, 0), ("sawmill", 122, 32, 1), ("bridge", 5, 48, -1), ("clinic", -44, 206, -1), ("cabin", 236, -90, 1), ("lighthouse", -345, 180, 0), ("camp", 118, 390, 1), ("checkpoint", 58, 466, 1) };

        RectTransform tools_; RawImage paper; UiPool names, readings, tools; MapTools things; readonly List<Text> written = new List<Text>(); Vector2 view; float zoom = 1, side; Vector2 aim; string note; float noteLeft;
        bool pinching; float spread, zoomed; Vector2 held;      // つまみ始めの、指の間・大きさ・真ん中の下の場所
        /// <summary>試験用。左スティック（xy）と大きさ（z）を渡す。</summary>
        public Vector3? FakePad;
        public float Zoom => zoom;
        public Vector2 View => view;
        public int Kind => tool == Tool.Cross ? 1 : 0;
        public Vector2 Aim => aim;
        public string Note => noteLeft > 0 ? T(note) : null;
        List<MapMark> Marks => Run.Game.Life.Marks;
        protected override bool CanOpen => Run.Game.Life != null;
        protected override bool Pinching => pinching;
        protected override string First => "none";
        protected override void Opened() { view = aim = Vector2.zero; zoom = 1; noteLeft = 0; pinching = false; tool = Tool.Circle; from = null; dial = Vector2.zero; arm = 0; grip = Grip.None; open = null; typing = null; }
        protected override void Closed() => CloseMark();
        protected override void Backdrop(Rect all) { var p = Layer("Back"); p.Begin(); p.Pic((Sprite)null, Tone.Glass(0.66f), all.x, all.y, all.width, all.height); p.End(); }

        protected override void Layout()
        {
            if (sheet == null) sheet = Resources.Load<Texture2D>("map_sheet"); var port = UiKit.Box("Port", Page); Place(port, new Rect(0, 0, W, H)); port.Split(); port.gameObject.AddComponent<RectMask2D>();      // 広げた紙も、画面の余白の内側だけに見せる
            paper = UiKit.Box("Sheet", port).gameObject.AddComponent<RawImage>(); paper.texture = sheet; paper.raycastTarget = false; written.Clear();
            var layer = UiKit.Box("Names", port); Place(layer, new Rect(0, 0, W, H)); layer.Split(); foreach (var p in places) { var t = Write(layer, Tablet ? 16 : 12); t.rectTransform.localRotation = Quaternion.Euler(0, 0, (p.x * 7 + p.z * 3) % 17 / 17 * 1.6f); written.Add(t); } written.Add(Write(layer, Tablet ? 15 : 11)); written.Add(Write(layer, Tablet ? 14 : 11));
            numbers.Clear(); for (int i = 0; i < 20; i++) { var t = Write(layer, Tablet ? 14 : 11); t.text = i < 10 ? (i + 1).ToString() : ((char)('A' + i - 10)).ToString(); numbers.Add(t); }
            var over = UiKit.Box("Marks", port); Place(over, new Rect(0, 0, W, H)); names = new UiPool(over); things = new MapTools(port); var read = UiKit.Box("Readings", port); Place(read, new Rect(0, 0, W, H)); readings = new UiPool(read); memoLayer = UiKit.Box("Memos", port); Place(memoLayer, new Rect(0, 0, W, H)); memoLayer.SetSiblingIndex(over.GetSiblingIndex() + 1); memos.Clear(); cardText = null; tools = Layer("Tools"); tools_ = UiKit.Box("Card", Page); Place(tools_, new Rect(0, 0, W, H)); side = Mathf.Min(W, H);
        }
        static Text Write(Transform to, int size) { var t = UiKit.Label("name", to, size, true, ink, TextAnchor.MiddleCenter); InkHand.Map.Apply(t, UiKit.Size(size)); t.lineSpacing = 1; return t; }

        // ---- 世界の m とページの pt

        float Scale => side * zoom * Printed / (Half * 2);
        public Vector2 ToPaper(float x, float z) => new Vector2(W / 2 + (x - view.x) * Scale, H / 2 - (z - view.y) * Scale);
        public Vector2 ToWorld(Vector2 p) => new Vector2((p.x - W / 2) / Scale + view.x, (H / 2 - p.y) / Scale + view.y);
        static bool Inside(Vector2 w) => Mathf.Abs(w.x) <= Half && Mathf.Abs(w.y) <= Half;

        /// <summary>紙の端より外は見せない。画面より小さい向きは、真ん中に置く。</summary>
        void Settle() { float full = Half / Printed, x = Mathf.Max(0, full - W / 2 / Scale), z = Mathf.Max(0, full - H / 2 / Scale); view = new Vector2(Mathf.Clamp(view.x, -x, x), Mathf.Clamp(view.y, -z, z)); Dirty = true; }
        /// <summary>at（ページの pt）の下の場所を動かさずに、大きさを変える。</summary>
        void ZoomTo(float to, Vector2 at) { var keep = ToWorld(at); zoom = Mathf.Clamp(to, 1, Largest); view += keep - ToWorld(at); Settle(); }

        protected override void Tick(float dt)
        {
            if (Run.Game.Life == null) { Close(); return; } if (noteLeft > 0 && (noteLeft -= dt) <= 0) Dirty = true;
            var f = Pointer.Read(); int n = 0; Vector2 a = default, b = default; foreach (var x in f) { if (x.Ended) continue; if (n == 0) a = ToPage(x.At); else if (n == 1) b = ToPage(x.At); n++; }
            if (n >= 2) { float s = Mathf.Max(20, Vector2.Distance(a, b)); var m = (a + b) / 2; if (spread <= 0) { spread = s; zoomed = zoom; held = ToWorld(m); } pinching = true; zoom = Mathf.Clamp(zoomed * s / spread, 1, Largest); view += held - ToWorld(m); Settle(); } else { spread = 0; if (f.Count == 0) pinching = false; }
            TickMemo(); if (typing == null) Stick(dt); things.Tick(dt);
        }

        void Stick(float dt)
        {
            if (!PadMode && FakePad == null) return; Vector3 v; if (FakePad is Vector3 fake) v = fake; else { var p = PadNow; var g = Gamepad.current; v = new Vector3(p.MoveX, p.MoveY, g == null ? 0 : g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue()); if (g != null && tool == Tool.Compass) Turn((g.rightShoulder.isPressed ? 1 : 0) - (g.leftShoulder.isPressed ? 1 : 0), dt); }
            if (Mathf.Abs(v.z) > 0.1f) ZoomTo(zoom * Mathf.Exp(v.z * dt * 1.6f), ToPaper(aim.x, aim.y)); if (Mathf.Abs(v.x) + Mathf.Abs(v.y) < 0.02f) return;
            aim += new Vector2(v.x, v.y) * dt * 260 / Scale; aim = new Vector2(Mathf.Clamp(aim.x, -Half, Half), Mathf.Clamp(aim.y, -Half, Half)); var at = ToPaper(aim.x, aim.y); float edge = 64;      // 照準が端に寄ったら、紙の方を送る
            if (at.x < edge) view.x += (at.x - edge) / Scale; if (at.x > W - edge) view.x += (at.x - W + edge) / Scale; if (at.y < edge) view.y -= (at.y - edge) / Scale; if (at.y > H - edge) view.y -= (at.y - H + edge) / Scale; Settle();
        }

        protected override bool Drag(Vector2 start, Vector2 step) { if (typing != null) return true; if (pinching) { from = null; grip = Grip.None; return true; } if (Work(start, step)) return true; view -= new Vector2(step.x, -step.y) / Scale; Settle(); return true; }
        protected override bool Steer(Vector2 way) => true;
        protected override bool Pressed(PadButton b)
        {
            if (typing != null) return true; if (open != null) { if (b == PadButton.South) WriteMemo(); else if (b == PadButton.North) EraseMark(); else if (b == PadButton.East) CloseMark(); return true; }
            if (b == PadButton.South) { Act(aim); return true; } if (b == PadButton.West) { Pick(Next()); return true; } if (b == PadButton.North && tool == Tool.Compass) { DrawArm(); return true; } if (b == PadButton.East && from != null) { from = null; Dirty = true; return true; } return b is PadButton.LeftTrigger or PadButton.RightTrigger or PadButton.LeftShoulder or PadButton.RightShoulder; }

        /// <summary>印の上なら札を開き、何も無い所なら付ける。札が出ている時は、よそを押すと閉じるだけ。その場で記録に残す。</summary>
        void Mark(Vector2 w)
        {
            var near = Near(w); if (near != null) { open = near; Dirty = true; return; } if (open != null) { CloseMark(); return; }
            if (!Inside(w)) return; if (Marks.Count >= MapMark.Most) { note = "map.full"; noteLeft = 3; Dirty = true; return; } else Marks.Add(new MapMark { X = w.x, Z = w.y, Kind = Kind });
            Run.Game.Save(); Dirty = true;
        }

        protected override void Draw()
        {
            if (Run.Game.Life == null) return; foreach (var t in written) t.enabled = true; float full = side * zoom; var c = ToPaper(0, 0); Place(paper.rectTransform, new Rect(c.x - full / 2, c.y - full / 2, full, full));
            for (int i = 0; i < places.Length; i++)
            {
                var p = places[i]; var t = written[i]; t.text = T("map." + p.id); var at = ToPaper(p.x, p.z); float w = t.preferredWidth, off = 9 + 5 * zoom; float mx = at.x + p.side * (off + w / 2), room = full * Printed / 2 - w / 2 - 6; Set(t, new Vector2(Mathf.Clamp(mx, c.x - room, c.x + room), at.y + (p.side == 0 ? off + 6 : 0)));      // 紙の縁の線より外へは出さない
            }
            float px = side * zoom / 2048; var corner = new Vector2(c.x + full / 2, c.y + full / 2); var north = written[places.Length]; north.text = T("map.north"); Set(north, corner + new Vector2(-(EdgePixels + 110) * px, -(EdgePixels + 286) * px - 8)); var scale = written[places.Length + 1]; scale.text = T("map.scale"); Set(scale, corner + new Vector2(-(EdgePixels + 60 + (2048 - EdgePixels * 2) * 100f / 1024) * px, -(EdgePixels + 76) * px - 8));
            DrawGrid(c, full); names.Begin(); DrawLines(); foreach (var m in Marks) { var at = ToPaper(m.X, m.Z); float z = 20 + 4 * zoom; if (at.x > -z && at.x < W + z && at.y > -z && at.y < H + z) names.Pic(m.Kind == 0 ? "frame/mark_o" : "frame/mark_x", pencil, at.x - z / 2, at.y - z / 2, z, z); }
            if (PadMode) { var at = ToPaper(aim.x, aim.y); names.Pic((Sprite)null, ink, at.x - 1, at.y - 16, 2, 11); names.Pic((Sprite)null, ink, at.x - 1, at.y + 5, 2, 11); names.Pic((Sprite)null, ink, at.x - 16, at.y - 1, 11, 2); names.Pic((Sprite)null, ink, at.x + 5, at.y - 1, 11, 2); names.Pic(Art(tool), pencil, at.x + 12, at.y + 10, 18, 18); }
            names.End(); readings.Begin(); DrawWork(); readings.End(); DrawTools(); DrawMemos();
        }
        static void Set(Text t, Vector2 at) { var r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = Vector2.one * 0.5f; r.anchoredPosition = new Vector2(at.x, -at.y); r.sizeDelta = new Vector2(t.preferredWidth + 4, 24); }

        void DrawTools()
        {
            tools.Begin();
            if (PadMode)
            {
                float x = 0, y = H - 40; void Hint(string a, string b, string word) { float w = UiKit.Wide(word, 13, false), lead = b == null ? 46 : 76; tools.Pic("frame/round_10", Tone.Glass(0.78f), x, y, lead + w + 12, 40); tools.Pic("pad/" + a, Color.white, x + 12, y + 7, 26, 26); if (b != null) tools.Pic("pad/" + b, Color.white, x + 42, y + 7, 26, 26); tools.Word(word, 13, false, Tone.White, x + lead, y, w, 40); y -= 46; }
                if (open != null) Hint("br", null, T("pack.close")); else {
                Hint("br", null, T(from != null ? "map.undo" : "pack.close")); Hint("lt", "rt", T("map.zoom")); if (tool == Tool.Compass) { Hint("bu", null, T("map.draw")); Hint("lb", "rb", T("map.turn")); } Hint("bl", null, T("map.kind")); Hint("bd", null, T(tool == Tool.Ruler ? from != null ? "map.end" : "map.start" : tool == Tool.Compass ? "map.place" : "map.put")); }
            }
            else
            {
                Rect Cell(int i) => new Rect(0, i * CellStep, 44, 44); void One(int i, string id, string art, string word, bool on, System.Action act, bool ready = true)
                { var r = Cell(i); tools.Pic("frame/round_10", on ? Tone.Light(0.92f) : Tone.Glass(0.78f), r.x, r.y, 44, 44); if (art != null) tools.Pic(art, on ? pencil : ready ? Tone.White : Tone.Light(0.35f), r.x + 9, r.y + 9, 26, 26); else tools.Word(word, 20, false, Tone.White, r.x, r.y, 44, 44, TextAnchor.MiddleCenter); Taps.Add(new Tap { Id = id, R = r, Do = act }); }
                foreach (Tool t in all) { var to = t; One((int)t, "tool." + (int)t, Art(t), null, tool == t, () => Pick(to), t != Tool.Compass || HasCompass); } One(4, "zoom.in", null, "＋", false, () => ZoomTo(zoom * 1.5f, new Vector2(W / 2, H / 2))); One(5, "zoom.out", null, "−", false, () => ZoomTo(zoom / 1.5f, new Vector2(W / 2, H / 2)));
                if (tool == Tool.Compass) { string word = T("map.draw"); float bw = 32 + UiKit.Wide(word, 13, true); tools.Pic("frame/round_10", Tone.Light(0.92f), W - bw, 52, bw, 44); tools.Word(word, 13, true, Tone.Ink, W - bw + 4, 52, bw - 8, 44, TextAnchor.MiddleCenter); Taps.Add(new Tap { Id = "draw", R = new Rect(W - bw, 52, bw, 44), Do = DrawArm }); }
                var x = new Rect(W - 44, 0, 44, 44); tools.Pic("frame/round_10", Tone.Glass(0.78f), x.x, x.y, 44, 44); tools.Pic("icon/close", Tone.White, x.x + 10, x.y + 10, 24, 24); Taps.Add(new Tap { Id = "close", R = x, Do = Close });
            }
            string say = Note ?? (PadMode ? null : T(tool == Tool.Ruler ? "map.tip_ruler" : tool == Tool.Compass ? "map.tip_compass" : "map.tip")); string count = tool is Tool.Ruler or Tool.Compass ? Lines.Count + " / " + MapLine.Most : Marks.Count + " / " + MapMark.Most; float cw = UiKit.Wide(count, 11, false); bool over = side * zoom > W - cw * 2 - 48; if (over) tools.Pic("frame/round_10", Tone.Glass(0.78f), W - cw - 24, H - 32, cw + 24, 32); tools.Word(count, 11, false, over ? Tone.White : Tone.Soft, W - cw - (over ? 12 : 0), H - (over ? 26 : 20), cw, 20, TextAnchor.MiddleRight);
            if (say != null) { int size = noteLeft > 0 ? 13 : 11; float w = UiKit.Wide(say, size, noteLeft > 0), room = (W - side) / 2; if (zoom > 1.05f || w + 8 > room) { if (noteLeft > 0) { tools.Pic("frame/round_10", Tone.Glass(0.84f), W / 2 - w / 2 - 14, H - 44, w + 28, 36); tools.Word(say, size, true, Tone.Amber, W / 2 - w / 2, H - 44, w + 4, 36); foreach (var t in written) { var at = t.rectTransform.anchoredPosition; if (Mathf.Abs(at.x - W / 2) < (w + 28 + t.preferredWidth) / 2 && -at.y > H - 56 && -at.y < H + 4) Off(t); } } } else tools.Word(say, size, noteLeft > 0, noteLeft > 0 ? Tone.Amber : Tone.Soft, 0, H - 24, w + 4, 24); }
            if (cardText != null) cardText.enabled = false; DrawCard(); tools.End(); Taps.Add(new Tap { Id = "card.map", R = new Rect(-PageOrigin.x, -200, W + PageOrigin.x * 2 + 200, H + 400), On = !PadMode, Do = () => { if (!PadMode) Act(ToWorld(Touch)); } });
        }
    }
}
