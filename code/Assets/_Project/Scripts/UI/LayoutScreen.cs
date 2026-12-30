using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// タッチのボタンの配置。押す所を指で直接動かし、大きさと濃さを変える。
    /// 画面の外へは出ず、重なっている間は保存できない。iPhone と iPad は別々に残る。
    /// </summary>
    public sealed class LayoutScreen : SlidePanel
    {
        TouchLayout edit; int chosen; bool changed, asking; UiPool card; Rect box; Vector2 origin, size;
        int grabbed = -1; bool put; Vector2 grabFrom = Vector2.one * -9999, raw; bool cardDrag;
        readonly HashSet<TouchPiece> bad = new HashSet<TouchPiece>();
        static readonly TouchPiece nothing = new TouchPiece();
        public TouchLayout Edit => edit;
        public bool CanSave => bad.Count == 0;
        public bool Asking => asking;
        TouchPiece Now => edit.Pieces[chosen];

        protected override void Opened() { edit = null; asking = changed = put = false; grabbed = -1; box = default; }
        protected override string First => edit != null ? IdOf(chosen) : "piece.0";
        /// <summary>同じ操作のボタンが2つある時、2つめには印を付けて呼び分ける。</summary>
        string IdOf(int i) { var a = edit.Pieces[i].Act; return "piece." + (int)a + (edit.Pieces.FindIndex(p => p.Act == a) == i ? "" : ".2"); }
        protected override void Backdrop(Rect all) { var p = Layer("Back"); p.Begin(); p.Pic((Sprite)null, Tone.Glass(0.5f), all.x, all.y, all.width, all.height); p.End(); }

        protected override void Layout()
        {
            float k = Screen.PixelsPerPoint; size = Screen.SafePoints; origin = new Vector2(Screen.Safe.x / k - PageOrigin.x, PageOrigin.y - Screen.Safe.y / k); card = Layer("Card"); box = default;
        }
        /// <summary>今の機種の配置を写す。開いた時と、機種の大きさが替わった時だけ。</summary>
        void Fetch() { if (edit != null && edited == Tablet) return; var c = SettingsScreen.Copy(Run.Controls); TouchPlan.Prepare(c, Tablet, size); edited = Tablet; Load(Tablet ? c.Tablet : c.Phone); changed = false; }
        bool edited;

        void Load(TouchLayout l) { edit = l; TouchPlan.Fit(edit, Tablet, size); chosen = Mathf.Max(0, edit.Pieces.FindIndex(p => p.Act == Act.Attack)); }

        /// <summary>安全領域の割合から、ページの位置へ。</summary>
        Vector2 At(TouchPiece p) => new Vector2(origin.x + p.X * size.x, origin.y - p.Y * size.y);
        static Rect Around(Vector2 c, float d) => new Rect(c.x - d / 2, c.y - d / 2, d, d);
        bool LeftHanded => edit.Pieces.Find(p => p.Act == Act.None).X > 0.5f;

        /// <summary>ハートと弧の置き場所。Hud と同じく、上の角のうちボタンの無い側。</summary>
        Vector2 Heart { get { var h = TouchPlan.Heart(edit, Tablet, size); return new Vector2(origin.x + h.x, origin.y - h.y); } }

        /// <summary>手の武器の札。動かせないので、重なりだけ調べる。</summary>
        Rect Held { get { var r = TouchPlan.HeldAt(Tablet, size); return new Rect(origin.x + r.x, origin.y - r.yMax, r.width, r.height); } }
        static readonly TouchPiece heldPlate = new TouchPiece();

        void Judge()
        {
            bad.Clear(); foreach (var (a, b) in edit.Overlaps(size.x, size.y)) { bad.Add(a); bad.Add(b); }
            var h = Heart; foreach (var p in edit.Pieces) if ((At(p) - h).magnitude < p.Size / 2 + 34) { bad.Add(p); bad.Add(nothing); }      // nothing はハートの印
            var w = Held; foreach (var p in edit.Pieces) { var c = At(p); var d = new Vector2(Mathf.Max(0, Mathf.Abs(c.x - w.center.x) - w.width / 2), Mathf.Max(0, Mathf.Abs(c.y - w.center.y) - w.height / 2)); if (d.magnitude < p.Size / 2) { bad.Add(p); bad.Add(heldPlate); } }
        }

        protected override void Back() { if (changed && !asking) { asking = true; Dirty = true; return; } if (asking) { asking = false; Dirty = true; return; } Close(); }

        void Save()
        {
            Judge(); if (!CanSave) return; var c = SettingsScreen.Copy(Run.Controls); if (Tablet) c.Tablet = edit.Copy(); else c.Phone = edit.Copy(); Run.ApplyControls(c); changed = false; Close();
        }

        protected override void Draw()
        {
            Fetch(); ClearSlides(); Judge(); var h = Heart; bool heartBad = bad.Contains(nothing);
            Ink.Pic("frame/circle", Tone.Glass(0.6f), h.x - 34, h.y - 34, 68, 68); Ink.Pic("frame/circle_line", heartBad ? Tone.Red : Tone.Light(0.34f), h.x - 34, h.y - 34, 68, 68); Ink.Pic("icon/health", Tone.Light(0.5f), h.x - 15, h.y - 15, 30, 30);
            var w = Held; Ink.Pic("frame/round_12", Tone.Glass(0.6f), w.x, w.y, w.width, w.height); Ink.Pic("frame/ring_12", bad.Contains(heldPlate) ? Tone.Red : Tone.Light(0.34f), w.x, w.y, w.width, w.height); Ink.Pic("icon/sl_hand", Tone.Light(0.5f), w.center.x - 14, w.center.y - 14, 28, 28);
            for (int i = 0; i < edit.Pieces.Count; i++) if (i != chosen) Piece(i); Piece(chosen);
            if (grabbed < 0) DrawCard(); else { card.Begin(); card.End(); }
            // 押せる所は、手前にある物から調べる
            Reach(chosen); for (int i = edit.Pieces.Count - 1; i >= 0; i--) if (i != chosen) Reach(i);
        }

        /// <summary>札に隠れている物は押せない。札は引っぱってよけられる。</summary>
        void Reach(int i) { var p = edit.Pieces[i]; if (grabbed < 0 && box.Overlaps(Around(At(p), p.Size))) return; Taps.Add(new Tap { Id = IdOf(i), R = Around(At(p), p.Size), On = !asking, Do = () => { chosen = i; Dirty = true; } }); }

        void Piece(int i)
        {
            var p = edit.Pieces[i]; var c = At(p); float d = p.Size; bool wrong = bad.Contains(p), on = i == chosen, stick = p.Act == Act.None; Color Fade(Color k) { k.a *= p.Opacity; return k; }
            void Pic(string art, Color k, float w) => Ink.Pic(art, Fade(k), c.x - w / 2, c.y - w / 2, w, w);
            Pic("frame/circle", wrong ? Tone.Fix(new Color(0.6f, 0.16f, 0.12f, 0.6f)) : Tone.Glass(stick ? 0.4f : 0.6f), d);
            if (stick) { Pic("frame/circle", Tone.Light(0.22f), d * 0.42f); Pic("frame/circle_line2", Tone.Light(0.9f), d * 0.42f); } else Pic(Hud.IconOf(p.Act), Tone.White, d * (p.Act == Act.Attack ? 0.45f : 0.48f));
            // 輪郭は濃さを下げても見えるようにして、薄くしたボタンを見失わせない
            Ink.Pic("frame/circle_line", wrong ? Tone.Red : Tone.Light(0.5f), c.x - d / 2, c.y - d / 2, d, d); if (!on) return;
            float o = d; Ink.Pic("frame/circle_line2", wrong ? Tone.Red : Color.white, c.x - o / 2, c.y - o / 2, o, o);
        }

        void DrawCard()
        {
            var p = Now; string[] words = asking ? new[] { "lay.keep", "lay.discard" } : new[] { "lay.lefty", "lay.reset", "lay.save" }; float sum = 0; for (int i = 0; i < words.Length; i++) sum += (asking || i == 2 ? 32 : 56) + UiKit.Wide(T(words[i]), 13, true) + 8;
            float w = Mathf.Max(Tablet ? 360 : 320, sum + 16), h = asking ? 108 : 192; Settle(w, h); card.Begin(); card.Pic("frame/round_12", Tone.Glass(0.88f), box.x, box.y, w, h); card.Pic("frame/ring_12", Tone.Light(0.2f), box.x, box.y, w, h); float x = box.x + 12, y = box.y + 4;
            if (asking)
            {
                card.Word(T("lay.drop"), 15, true, Tone.White, x, y, w - 24, 44); y += 48; float a = Button(card, "keep", x, y, null, T("lay.keep"), true, true, () => { asking = false; Dirty = true; }); Button(card, "discard", x + a + 8, y, null, T("lay.discard"), false, true, Close);
            }
            else
            {
                float lead = 0; if (p.Act != Act.None) { card.Pic(Hud.IconOf(p.Act), Tone.White, x, y + 11, 22, 22); lead = 30; }
                float tw = card.Word(T("act." + p.Act), 15, true, Tone.White, x + lead, y, w * 0.5f, 44); if (bad.Count > 0) { float ex = x + lead + tw + 14; card.Pic("icon/warn", Tone.Red, ex, y + 13, 18, 18); card.Word(T("lay.overlap"), 13, true, Tone.Red, ex + 24, y, box.xMax - 48 - ex - 24, 44); }
                var close = new Rect(box.xMax - 48, y, 44, 44); card.Pic("icon/close", Tone.White, close.center.x - 11, close.center.y - 11, 22, 22); Taps.Add(new Tap { Id = "close", R = close, Do = Back }); y += 44;
                float least = p.Act == Act.None ? TouchLayout.SmallestStick : TouchLayout.SmallestButton, lw = 64;
                Row("size", "lay.size", () => Mathf.InverseLerp(least, TouchLayout.Largest, p.Size), v => { p.Size = Mathf.Round(Mathf.Lerp(least, TouchLayout.Largest, v)); TouchPlan.Fit(edit, Tablet, size); changed = true; }, Mathf.RoundToInt(p.Size) + " pt");
                Row("opacity", "lay.opacity", () => Mathf.InverseLerp(0.25f, 1, p.Opacity), v => { p.Opacity = Mathf.Round(Mathf.Lerp(0.25f, 1, v) * 20) / 20; changed = true; }, Mathf.RoundToInt(p.Opacity * 100) + "%"); y += 4;
                void Row(string id, string word, System.Func<float> get, System.Action<float> set, string shown)
                { card.Word(T(word), 13, false, Tone.White, x, y, lw, 44); Slide(card, id, new Rect(x + lw, y, w - 24 - lw - 56, 44), get, set); card.Word(shown, 13, false, Tone.Soft, box.xMax - 64, y, 52, 44, TextAnchor.MiddleRight); y += 44; }
                x += Button(card, "lefty", x, y, "mirror", T("lay.lefty"), LeftHanded, true, () => { edit = edit.Mirrored(); Changed(); }) + 8;
                x += Button(card, "reset", x, y, "undo", T("lay.reset"), false, true, () => { var act = Now.Act; Load(TouchPlan.Default(Tablet, size, UserSettings.LeftFire)); chosen = edit.Pieces.FindIndex(q => q.Act == act); Changed(); }) + 8;
                Button(card, "save", x, y, null, T("lay.save"), true, CanSave, Save);
            }
            card.End(); Taps.Add(new Tap { Id = "card", R = box, On = false });      // 札の下のボタンを誤って選ばせない
        }

        void Changed() { changed = true; Dirty = true; }

        /// <summary>札は、どのボタンにも重ならない所へ置く。今の場所で重ならなければ動かさない。</summary>
        void Settle(float w, float h)
        {
            float Cover(Rect r) { float n = 0; void Add(Rect o, float k) { float a = Mathf.Min(r.xMax, o.xMax + 6) - Mathf.Max(r.x, o.x - 6), b = Mathf.Min(r.yMax, o.yMax + 6) - Mathf.Max(r.y, o.y - 6); if (a > 0 && b > 0) n += a * b * k; } for (int i = 0; i < edit.Pieces.Count; i++) Add(Around(At(edit.Pieces[i]), edit.Pieces[i].Size), i == chosen ? 20 : 1); Add(Around(Heart, 68), 0.5f); Add(Held, 0.5f); return n; }
            if (box.width == w && box.height == h && (put || Cover(box) == 0)) { box.x = Mathf.Clamp(box.x, 0, W - w); box.y = Mathf.Clamp(box.y, 0, H - h); return; }
            float best = 1e9f; Rect at = default; var middle = new Vector2(W / 2, H * 0.42f);
            for (float x = 0; x <= W - w; x += 8) for (float y = 0; y <= H - h; y += 8) { var r = new Rect(x, y, w, h); float n = Cover(r) * 10 + (r.center - middle).magnitude; if (n < best) { best = n; at = r; } }
            box = at;
        }

        protected override bool Drag(Vector2 start, Vector2 step)
        {
            if (grabFrom != start)
            {
                grabFrom = start; grabbed = -1; cardDrag = asking || box.Contains(start);
                if (!cardDrag)
                {
                    float near = 1e9f; for (int i = 0; i < edit.Pieces.Count; i++) { var p = edit.Pieces[i]; float d = (At(p) - start).magnitude - (i == chosen ? 8 : 0); if (d < p.Size / 2 && d < near) { near = d; grabbed = i; } }
                    if (grabbed >= 0) { chosen = grabbed; raw = new Vector2(Now.X, Now.Y); }
                }
            }
            if (cardDrag) { if (!base.Drag(start, step) && !asking) { box.position += step; put = true; Dirty = true; } return true; } if (grabbed < 0) return true;
            raw += new Vector2(step.x / size.x, -step.y / size.y); Now.X = raw.x; Now.Y = raw.y; TouchPlan.Fit(edit, Tablet, size); Changed(); return true;
        }
        protected override void Released() { base.Released(); grabFrom = Vector2.one * -9999; if (grabbed < 0) return; grabbed = -1; put = false; Dirty = true; }
        protected override void Rehearse() { base.Rehearse(); edit = null; }
        protected override void Moved(Tap to) { if (to.Id.StartsWith("piece.")) to.Do(); }
    }
}
