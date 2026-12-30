using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>操作の説明。1枚目は今の配置・割り当てをそのまま使った図、2枚目は生き延びるコツ。</summary>
    public sealed class GuideScreen : UiPanel
    {
        static Texture2D front; bool tips; Act? picked; RawImage picture; UiPool over; float head; UiScroll list, sideL, sideR;
        public bool Tips => tips;
        /// <summary>つないでいる時は、触って開いてもコントローラーの図を出す。</summary>
        bool Controller => Hud.ForcedDevice is Device d ? d == Device.Gamepad : Gamepad.current != null;
        bool shown;
        protected override void Opened() { tips = false; picked = null; shown = Controller; }
        protected override string First => "tab.controls";
        protected override void Tick(float dt) { if (shown != Controller) { shown = Controller; Dirty = true; } }

        protected override void Layout()
        {
            head = Tablet ? 48 : 44; if (front == null) front = Resources.Load<Texture2D>("controller_front");
            { float st = head + (Tablet ? 40 : 6), sw = Tablet ? 220 : Small ? 132 : 158; sideL = Scroller(new Rect(0, st, sw, H - st)); sideR = Scroller(new Rect(W - sw - 10, st, sw, H - st)); } picture = UiKit.Box("Controller", Page).gameObject.AddComponent<RawImage>(); picture.texture = front; picture.raycastTarget = false; over = Layer("Over"); float w = Mathf.Min(W - 20, 760); list = Scroller(new Rect((W - w) / 2, head + (Tablet ? 32 : 6), w, H - head - (Tablet ? 32 : 6)));
        }

        protected override void Draw()
        {
            Title(T("guide.title"), head); float x = UiKit.Wide(T("guide.title"), Tablet ? 17 : 15, true) + 24;
            foreach (var (id, word, on) in new[] { ("tab.controls", "guide.controls", !tips), ("tab.tips", "guide.tips", tips) })
            {
                bool which = id == "tab.tips"; float w = Mathf.Max(80, UiKit.Wide(T(word), 13, true) + 28); Ink.Pic("frame/round_10", Tone.Light(on ? 0.92f : 0.1f), x, head / 2 - 22, w, 44); Ink.Word(T(word), 13, on, on ? Tone.Ink : Tone.White, x + 4, head / 2 - 22, w - 8, 44, TextAnchor.MiddleCenter);
                Taps.Add(new Tap { Id = id, R = new Rect(x, head / 2 - 22, w, 44), Do = () => { tips = which; list.Offset = 0; Dirty = true; } }); x += w + 4;
            }
            over.Begin(); picture.enabled = !tips && shown; if (tips) DrawTips(); else if (shown) DrawPad(); else DrawTouch(); over.End(); if (!tips) list.Total = 0; if (tips || shown) sideL.Total = sideR.Total = 0;
        }

        // ---- 触る時：今の配置をそのまま縮めた図。名前は印で引く。押すと、図の中のボタンが光る

        void DrawTouch()
        {
            var c = Run.Controls ?? new ControlSettings(); c = SettingsScreen.Copy(c); Vector2 size = Screen.SafePoints; TouchPlan.Prepare(c, Tablet, size); var lay = Tablet ? c.Tablet : c.Phone; float top = head + (Tablet ? 40 : 6), h = H - top, col = Tablet ? 220 : Small ? 132 : 158, room = W - col * 2 - (Tablet ? 84 : 48);
            float fw = Mathf.Min(room, (h - 64) * size.x / size.y), fh = fw * size.y / size.x, k = fw / size.x; var f = new Rect((W - fw) / 2, top + (h - fh) / 2, fw, fh);
            Ink.Pic("frame/round_14", Tone.Light(0.06f), f.x - 6, f.y - 6, fw + 12, fh + 12); Ink.Pic("frame/ring_14", Tone.Light(0.6f), f.x - 6, f.y - 6, fw + 12, fh + 12);
            Ink.Word(T("guide.push"), Tablet ? 13 : 11, false, Tone.Soft, f.x, f.yMax + 8, fw, 18, TextAnchor.MiddleCenter); var all = new List<TouchPiece>(lay.Pieces); bool right = all.Find(p => p.Act == Act.None).X > 0.5f; var look = new TouchPiece { Act = Act.Confirm, X = right ? 0.40f : 0.60f, Y = 0.70f, Size = 72 }; all.Add(look);      // 空いた所をなぞる、を1つの部品として扱う
            foreach (var p in all)
            {
                float d = Mathf.Max(p.Size * k, 17), z = d * 0.62f; var at = new Vector2(f.x + p.X * fw, f.y + (1 - p.Y) * fh); bool on = picked == p.Act;
                if (p != look) { Ink.Pic("frame/circle", on ? Color.white : Tone.Light(0.14f), at.x - d / 2, at.y - d / 2, d, d); Ink.Pic("frame/circle_line2", Tone.Light(on ? 1 : 0.6f), at.x - d / 2, at.y - d / 2, d, d); } else if (on) Ink.Pic("frame/circle_line2", Color.white, at.x - d / 2, at.y - d / 2, d, d);
                Ink.Pic(IconOf(p.Act), on && p != look ? Tone.Ink : Tone.White, at.x - z / 2, at.y - z / 2, z, z);
            }
            // 左寄りの半分を左の列、右寄りを右の列へ。列の中は上から順
            int main = all.FindIndex(p => p.Act == Act.Attack); all.RemoveAll(p => p.Act == Act.Attack && all.IndexOf(p) != main);      // 左の撃つボタンは図に出し、名前は1つにまとめる
            all.Sort((a, b) => a.X.CompareTo(b.X)); int half = (all.Count + 1) / 2; var l = all.GetRange(0, half); var r = all.GetRange(half, all.Count - half); Column(l, sideL); Column(r, sideR);
            void Column(List<TouchPiece> list, UiScroll s)
            {
                list.Sort((a, b) => b.Y.CompareTo(a.Y)); float row = Tablet ? 60 : 44, x = 0, y = Mathf.Max(0, (h - row * list.Count) / 2); var p0 = s.Pool; s.Total = y > 0 ? 0 : row * list.Count;
                foreach (var p in list)
                {
                    var act = p.Act; bool on = picked == act; if (on) p0.Pic("frame/round_10", Tone.Light(0.14f), x, y + 1, col, row - 2);
                    p0.Pic(IconOf(act), Tone.White, x + 8, y + row / 2 - 10, 20, 20); p0.Word(NameOf(act), Tablet ? 15 : 12, on, Tone.White, x + 36, y, col - 40, row);
                    Taps.Add(new Tap { Id = "act." + act, R = new Rect(x, y + row / 2 - 22, col, 44), Scroll = s, Do = () => { picked = picked == act ? null : act; Dirty = true; } }); y += row;
                }
            }
        }
        static string IconOf(Act a) => a == Act.None ? "icon/move" : a == Act.Confirm ? "icon/look" : Hud.IconOf(a);
        static string NameOf(Act a) => T(a == Act.Confirm ? "guide.look" : "act." + a);
        protected override void Moved(Tap to) { picked = to.Id.StartsWith("act.") && System.Enum.TryParse<Act>(to.Id.Substring(4), out var a) ? a : null; }

        // ---- コントローラー：正面の図から線を引き、今の割り当ての名前を添える。空いているボタンは出さない

        static readonly (PadButton? b, string glyph, Vector2[] line)[] lefts =
        {
            (PadButton.Options, null, new[] { new Vector2(287, 124), new Vector2(287, 2) }), (PadButton.LeftTrigger, null, new[] { new Vector2(160, 36) }), (PadButton.LeftShoulder, null, new[] { new Vector2(130, 70) }), (null, "sl", new[] { new Vector2(124, 146) }), (PadButton.LeftStick, null, new[] { new Vector2(142, 168) }),
            (PadButton.DpadUp, null, new[] { new Vector2(224, 204) }), (PadButton.DpadLeft, null, new[] { new Vector2(198, 229) }), (PadButton.DpadDown, null, new[] { new Vector2(224, 254), new Vector2(224, 296) }), (PadButton.DpadRight, null, new[] { new Vector2(250, 229), new Vector2(250, 312) }),
        };
        static readonly (PadButton? b, string glyph, Vector2[] line)[] rights =
        {
            (PadButton.Menu, null, new[] { new Vector2(353, 124), new Vector2(353, 2) }), (PadButton.RightTrigger, null, new[] { new Vector2(480, 36) }), (PadButton.RightShoulder, null, new[] { new Vector2(510, 70) }), (null, "sr", new[] { new Vector2(516, 146) }), (PadButton.RightStick, null, new[] { new Vector2(498, 168) }),
            (PadButton.North, null, new[] { new Vector2(416, 203) }), (PadButton.East, null, new[] { new Vector2(442, 229) }), (PadButton.South, null, new[] { new Vector2(416, 255), new Vector2(416, 296) }), (PadButton.West, null, new[] { new Vector2(390, 229), new Vector2(390, 312) }),
        };

        void DrawPad()
        {
            var map = (Run.Controls ?? new ControlSettings()).Pad; float top = head + (Tablet ? 24 : 4), h = Mathf.Min(H - top, 620), col = Tablet ? 260 : Small ? 150 : 184, aw = Mathf.Min(W - col * 2 - (Tablet ? 80 : 8), 620), k = aw / 588, y0 = top + (h - 392 * k) / 2 + (Tablet ? 0 : 6), x0 = (W - aw) / 2; if (Tablet) { top += (H - top - h) / 2; y0 = top + (h - 392 * k) / 2; }
            Place(picture.rectTransform, new Rect(x0, y0, aw, 392 * k)); Vector2 P(Vector2 p) => new Vector2(x0 + (p.x - 26) * k, y0 + (p.y - 18) * k);
            Side(lefts, false); Side(rights, true);
            void Side((PadButton? b, string glyph, Vector2[] line)[] all, bool right)
            {
                int n = 0; foreach (var e in all) if (e.b == null || map[e.b.Value] != Act.None) n++; float row = h / n, y = top + row / 2;
                foreach (var e in all)
                {
                    if (e.b is PadButton b && map[b] == Act.None) continue; string word = e.b == null ? T(right ? "guide.look" : "act.None") : T("act." + map[e.b.Value]); float gx = right ? W - col + 4 : col - 32, tw = col - 42;
                    over.Pic(e.b == null ? "pad/" + e.glyph : Hud.Glyph(e.b.Value), Color.white, gx, y - 14, 28, 28); over.Word(word, Tablet ? 15 : 12, false, Tone.White, right ? gx + 36 : 0, y - 14, tw, 28, right ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
                    float edge = right ? gx - 6 : gx + 34, knee = right ? gx - 22 : gx + 50; var a = P(e.line[0]); over.Pic("frame/circle", Color.white, a.x - 2.5f, a.y - 2.5f, 5, 5); for (int i = 1; i < e.line.Length; i++) { var q = P(e.line[i]); over.Line(a, q, 1, Tone.Light(0.6f)); a = q; }
                    var m = new Vector2(knee, a.y); over.Line(a, m, 1, Tone.Light(0.6f)); over.Line(m, new Vector2(edge, y), 1, Tone.Light(0.6f)); y += row;
                }
            }
        }

        // ---- 生き延びるコツ

        static readonly (string icon, string word)[] facts = { ("punch", "fact.behind"), ("crouch", "fact.crouch"), ("door", "fact.door"), ("blood", "fact.blood"), ("fill", "fact.water"), ("torch", "fact.night"), ("rest", "fact.sleep") };
        void DrawTips()
        {
            var p = list.Pool; float w = list.View.width, row = Tablet ? 64 : 42, y = 6; int size = Tablet ? 16 : Small ? 12 : 14;
            for (int i = 0; i < facts.Length; i++) { if (i > 0) p.Pic((Sprite)null, Tone.Light(0.18f), 0, y, w, 1); p.Pic("icon/" + facts[i].icon, Tone.White, 6, y + row / 2 - 12, 24, 24); p.Word(T(facts[i].word), size, false, Tone.White, 46, y, w - 50, row); y += row; }
            list.Total = y + 6;
        }
    }
}
