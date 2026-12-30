using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>持ち物の画面の見た目。ゲージの色は種類ごとに固定し、残り量では変えない。</summary>
    public sealed partial class PackScreen
    {
        static readonly Slot[,] sides = { { Slot.Head, Slot.Back, Slot.Bag, Slot.Coat, Slot.Hand }, { Slot.Vest, Slot.Hip, Slot.Gloves, Slot.Trousers, Slot.Shoes } };
        // 体の上の点。左右 0〜1、上下 0〜1。前を向いた時と、背中を向いた時
        static readonly Dictionary<Slot, Vector2> front = new Dictionary<Slot, Vector2>
        {
            [Slot.Head] = new Vector2(.44f, .12f), [Slot.Coat] = new Vector2(.33f, .40f), [Slot.Gloves] = new Vector2(.745f, .57f), [Slot.Hand] = new Vector2(.325f, .58f), [Slot.Trousers] = new Vector2(.60f, .70f),
            [Slot.Bag] = new Vector2(.37f, .262f), [Slot.Back] = new Vector2(.38f, .235f), [Slot.Vest] = new Vector2(.60f, .40f), [Slot.Hip] = new Vector2(.60f, .53f), [Slot.Shoes] = new Vector2(.62f, .945f)
        };
        static readonly Dictionary<Slot, Vector2> rear = new Dictionary<Slot, Vector2> { [Slot.Bag] = new Vector2(.50f, .36f), [Slot.Back] = new Vector2(.44f, .30f) };

        void Draw()
        {
            dirty = false; var was = Chosen; float button = was != null && was.Kind == Kind.Button ? was.R.x : -1;
            Spots.Clear(); grids.Clear(); DrawFrame(); Fill(cols[1], DrawPack); Fill(cols[2], Stash != null ? DrawStash : DrawNear); DrawWear(was != null && was.Kind == Kind.Slot ? was.Slot : Slot.None);
            Chosen = null;
            if (was != null) Chosen = Spots.Find(s => s.Kind == was.Kind && (was.Kind == Kind.Slot ? s.Slot == was.Slot : was.Kind == Kind.Header ? s.Fold == was.Fold : was.Item != null && s.Item == was.Item))
                                      ?? (was.Item == null ? null : Spots.Find(s => s.Item == was.Item));      // 着けた・外した物は、移った先を選び直す
            if (padMode && Chosen == null && button < 0) Chosen = Spots.Find(s => s.Kind == Kind.Near) ?? Spots.Find(s => s.Kind == Kind.Item) ?? Spots.Find(s => s.Kind == Kind.Slot);
            DrawFoot();
        }

        void DrawFrame()
        {
            frame.Begin(); int z = tablet ? 17 : 15; float a = cols[1].View.x, b = cols[2].View.x; int now = padMode ? Chosen?.Col ?? 2 : -1;
            Color Of(int k) => now < 0 || now == k ? Tone.White : Tone.Light(0.6f);
            frame.Word(T("pack.wearing"), z, true, Of(0), 0, 0, leftW * 0.6f, headH);
            if (!padMode && Stash == null) { var r = new Rect(leftW - 44, headH / 2 - 22, 44, 44); frame.Pic("icon/health", Tone.White, r.center.x - 11, r.center.y - 11, 22, 22); Spots.Add(new Spot { Kind = Kind.Close, Col = 0, R = r, Do = () => { Close(); hud.Body.Open(); } }); }
            float w = frame.Word(T("pack.items"), z, true, Of(1), a, 0, colW * 0.6f, headH);
            float to = a + colW; if (hud.Bench != null && Stash == null)
            {
                to -= 44; var r = new Rect(to, headH / 2 - 22, 44, 44); frame.Pic("icon/make", Tone.White, r.xMax - 24, r.center.y - 11, 22, 22);
                if (padMode) { to -= 8; frame.Pic("pad/sl", Color.white, to, headH / 2 - 13, 26, 26); to -= 4; } else Spots.Add(new Spot { Kind = Kind.Close, Col = 1, R = r, Do = ToCraft });
            }
            string free = string.Format(T("pack.free"), Pack.Room - Pack.Used); int fz = tablet ? 13 : 11; if (UiKit.Wide(free, fz, false) <= to - a - w - 8) frame.Word(free, fz, false, Tone.Soft, a + w + 8, 0, to - a - w - 8, headH, TextAnchor.MiddleRight);
            if (Stash == null) frame.Word(T("pack.nearby"), z, true, Of(2), b, 0, colW - 48, headH);
            else { float q = frame.Word(stashName ?? T("stash.title"), z, true, Of(2), b, 0, farW * 0.5f, headH) + 12; frame.Word(string.Format(T("pack.free"), Stash.Room - Stash.Used), fz, false, Tone.Soft, b + q, 0, farW - q - 52, headH); }
            if (padMode) { if (Stash == null) { frame.Pic("pad/lt", Color.white, leftW - 116, headH / 2 - 14, 28, 28); frame.Pic("icon/health", Tone.White, leftW - 84, headH / 2 - 11, 22, 22); } frame.Pic("pad/lb", Color.white, leftW - 28, headH / 2 - 14, 28, 28); frame.Pic("pad/rb", Color.white, W - 28, headH / 2 - 14, 28, 28); }
            else { var r = new Rect(W - 44, headH / 2 - 22, 44, 44); frame.Pic("icon/close", Tone.White, r.xMax - 24, r.center.y - 12, 24, 24); Spots.Add(new Spot { Kind = Kind.Close, Col = 2, R = r, Do = Close }); }
            frame.End();
        }

        // ---- 左：今の格好

        void DrawWear(Slot chosen)
        {
            wear.Begin(); float z = tablet ? 84 : 44, bottom = tablet ? 56 : 0, bh = listH - bottom - 4, gp = (bh - 5 * z) / 4;
            float fh = bh * (tablet ? 1.02f : 1.06f), fw = fh * 0.56f, fx = (leftW - fw) / 2, fy = listY + (bh - fh) / 2 - (tablet ? 0 : 2);
            bool room = (leftW - 2 * z - fw * 0.62f) / 2 > 44; if (!tablet && !room) { fh -= 24; fw = fh * 0.56f; fx = (leftW - fw) / 2; } Place(person.rectTransform, new Rect(fx, fy, fw, fh)); var points = figure.FacingBack ? rear : front; string face = tablet ? "14" : "10";
            for (int side = 0; side < 2; side++) for (int i = 0; i < 5; i++)
            {
                var k = sides[side, i]; var s = Pack[k]; float x = side == 0 ? 0 : leftW - z, y = listY + i * (z + gp);
                // 引っぱっている間は、着けられる枠だけを明るくする
                bool may = held == null || Inventory.Suits(held.Item.Type, k), on = held == null ? chosen == k : goalSlot == k; float dim = may ? 1 : 0.34f;
                wear.Pic("frame/round_" + face, Tone.Light((on ? 0.2f : held != null && may ? 0.16f : 0.08f) * dim), x, y, z, z);
                if (s != null)
                {
                    float p = (z - (tablet ? 16 : 10)) * (Long(s.Type) ? 1.12f : 1); wear.Pic(UiArt.Item(s.Id), Tone.Light(dim), x + (z - p) / 2, y + (z - p) / 2 - 3, p, p);
                    Bar(wear, x + 6, y + z - 7, z - 12, s.Condition, Tone.Light(0.95f * dim), dim);
                }
                else
                {
                    float p = tablet ? 36 : room ? 26 : 19; wear.Pic(k == Slot.Bag ? "icon/bag" : "icon/sl_" + k.ToString().ToLowerInvariant(), Tone.Light(0.42f * dim), x + (z - p) / 2, y + (z - p) / 2 - (room ? 0 : 6), p, p);
                    if (!room) wear.Word(Words.Get("slot." + k), 11, false, Tone.Light(0.7f * dim), x + 1, y + z - 17, z - 2, 14, TextAnchor.MiddleCenter);
                }
                if (on) wear.Pic("frame/ring_" + face, Color.white, x, y, z, z);
                bool line = on && !narrow && figure.Posed && points.ContainsKey(k);
                if (room)
                {
                    float tw = tablet ? 88 : 60, ty = y + z / 2 - (line ? tablet ? 19 : 17 : 8);
                    wear.Word(Words.Get("slot." + k), tablet ? 13 : 11, on, Tone.Light((on ? 1 : 0.7f) * dim), side == 0 ? x + z + 6 : x - 6 - tw, ty, tw, 16, side == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, true);
                }
                if (line)
                {
                    float way = side == 0 ? 1 : -1, ey = y + z / 2, ex = side == 0 ? x + z + 4 : x - 4, nx = room ? ex + way * (tablet ? 72 : k == Slot.Bag ? 56 : 42) : ex; var tip = new Vector2(fx + points[k].x * fw, fy + points[k].y * fh);
                    if (room) wear.Line(new Vector2(ex, ey), new Vector2(nx, ey), 1.5f, Tone.White);
                    wear.Line(new Vector2(nx, ey), tip, 1.5f, Tone.White); wear.Pic("frame/leader_dot", Color.white, tip.x - 3.5f, tip.y - 3.5f, 7, 7);
                }
                Spots.Add(new Spot { Kind = Kind.Slot, Col = 0, R = new Rect(x, y, z, z), Slot = k, Item = s });
            }

            // 体の値：iPad は言葉の長さに合わせて幅を配る
            var b = run.Game.Life.Body; float gy = listY + listH - bottom + 4, q = tablet ? 22 : 18, at = 0; int size = leftW > 540 ? 13 : 11;
            var row = new (string icon, float v, Color tone, string word)[]
            {
                ("health", b.Health / 100, Tone.Health, Words.Get("stat.health")), ("water", b.Water / 100, Tone.Water, Words.Get("stat.water")), ("food", b.Food / 100, Tone.Food, Words.Get("stat.food")),
                ("temp", Mathf.InverseLerp(33, Survivor.NormalTemperature, b.Temperature), Tone.White, Words.Get("stat.temperature")), ("warm", Pack.Insulation, Tone.White, T("pack.warmth")), ("wet", b.Wetness, Tone.Wet, T("pack.wet"))
            };
            if (!tablet && Stash != null) { wear.End(); return; }      // 物入れの時は幅が無いので、装備の枠だけにする
            if (!tablet)
            {
                // iPhone は縦が足りないので、題の右の空きに並べる。小さい iPhone は人物の足もと、装備の枠の間
                float from = room ? Wide(T("pack.wearing"), true) * 15 / 13 + 16 : z + 8, to = room ? leftW - (padMode ? 124 : 48) : leftW - z - 8, step = (to - from) / 6, iw = Mathf.Min(room ? 24 : 20, step - 3), iq = Mathf.Min(17, iw), top = room ? headH / 2 - 13 : listY + listH - 26;
                for (int n = 0; n < 6; n++) { float gx = from + step * n + (step - iw) / 2; wear.Pic("icon/" + row[n].icon, row[n].tone, gx + (iw - iq) / 2, top, iq, iq); Bar(wear, gx, top + iq + 4, iw, row[n].v, row[n].tone, 1); }
                wear.End(); return;
            }
            float need = 0; foreach (var g in row) need += q + 4 + Wide(g.word, false) * size / 13; float space = tablet ? Mathf.Max(6, (leftW - need) / 5) : 8, even = (leftW - 40) / 6;
            foreach (var g in row)
            {
                float w = tablet ? q + 4 + Wide(g.word, false) * size / 13 : even; wear.Pic("icon/" + g.icon, g.tone, tablet ? at : at + (w - q) / 2, gy, q, q);
                if (tablet) wear.Word(g.word, size, false, Tone.White, at + q + 4, gy, w - q - 4, q);
                Bar(wear, at, gy + q + (tablet ? 8 : 4), w, g.v, g.tone, 1); at += w + space;
            }
            wear.End();
        }

        static void Bar(UiPool p, float x, float y, float w, float v, Color tone, float dim)
        { p.Pic((Sprite)null, Tone.Light(0.22f * dim), x, y, w, 3); if (v > 0.005f) p.Pic((Sprite)null, tone, x, y, w * Mathf.Clamp01(v), 3); }

        // ---- 中央と右の列

        void Fill(Column k, Func<Column, float> body) { k.Pool.Begin(); k.Total = Mathf.Max(0, body(k) - 4); k.Pool.End(); k.To(k.Scroll); Slide(k); }

        void Slide(Column k)
        {
            k.Content.anchoredPosition = new Vector2(0, k.Scroll); bool on = k.Most > 0.5f; if (k.Bar.enabled != on) k.Bar.enabled = on;
            if (on) Place(k.Bar.rectTransform, new Rect(k.View.xMax + 6, k.View.y + k.Scroll / k.Total * k.View.height, 3, k.View.height / k.Total * k.View.height));
        }

        float DrawPack(Column k)
        {
            float y = 0; var p = Pack; bool full = tablet || Words.Current == Language.Japanese;      // 英語の iPhone では服の名前が入らないので、場所の名前にする
            void Box(Container b, ItemStack worn, Slot slot)
            {
                var (w, h) = p.GridOf(b); if (w == 0) return; int used = 0; foreach (var i in p.Items) if (i.In == b) used += i.Type.Size;
                string name = worn == null ? T("pack.pockets") : full ? worn.Type.Name : Words.Get("slot." + slot); bool on = worn != null && Chosen != null && Chosen.Kind == Kind.Slot && Chosen.Slot == slot;
                if (!Header(k, ref y, b.ToString(), worn == null ? UiArt.Get("icon/sl_trousers") : UiArt.Item(worn.Id), name, used + (tablet ? " / " : "/") + w * h, on)) return;
                Cells(k, y, w, h, b);
                foreach (var i in p.Items) if (i.In == b) { var r = new Rect(i.X * c, y + i.Y * c, i.Wide * c, i.Tall * c); Tile(k.Pool, i, r, i.Turned); Spots.Add(new Spot { Kind = Kind.Item, Col = 1, R = r, Item = i }); }
                y += h * c + 4;
            }
            Box(Container.Pockets, null, Slot.None); Box(Container.Coat, p.Coat, Slot.Coat); Box(Container.Vest, p.Vest, Slot.Vest); Box(Container.Trousers, p.Trousers, Slot.Trousers); Box(Container.Bag, p.Bag, Slot.Bag);
            return y;
        }

        float DrawNear(Column k)
        {
            float y = 0;
            void Group(string id, string icon, string name, bool dropped, int least)
            {
                int rows = Mathf.Max(least, PackModel.Lay(near, dropped, laid)), used = 0; if (rows == 0) return; foreach (var l in laid) used += l.Near.Item.Type.Size;
                if (!Header(k, ref y, id, UiArt.Get(icon), name, used > 0 ? used.ToString() : "", false)) return;
                Cells(k, y, 4, rows, null);
                foreach (var l in laid) { var r = new Rect(l.X * c, y + l.Y * c, l.W * c, l.H * c); Tile(k.Pool, l.Near.Item, r, l.Turned); Spots.Add(new Spot { Kind = Kind.Near, Col = 2, R = r, Item = l.Near.Item, Near = l.Near }); }
                y += rows * c + 4;
            }
            Group("near", "icon/crate", T("pack.found"), false, 0); Group("ground", "icon/drop", T("pack.ground"), true, 2);
            return y;
        }

        float DrawStash(Column k)
        {
            float y = 10; Cells(k, y, Stash.W, Stash.H, null, true);
            foreach (var i in Stash.Items) { var r = new Rect(i.X * c, y + i.Y * c, i.Wide * c, i.Tall * c); Tile(k.Pool, i, r, i.Turned); Spots.Add(new Spot { Kind = Kind.Far, Col = 2, R = r, Item = i }); }
            return y + Stash.H * c + 12;
        }

        /// <summary>入れ物の見出し。押すと畳む。戻り値は、開いているか。</summary>
        bool Header(Column k, ref float y, string id, Sprite pic, string name, string count, bool on)
        {
            bool open = !folded.Contains(id); float z = tablet ? 36 : 24, x = z + 4; if (on) k.Pool.Pic("frame/round_8", Tone.Light(0.14f), 0, y, colW, 44);
            k.Pool.Pic(pic, Color.white, 0, y + 22 - z / 2, z, z); float cw = count == "" ? 0 : k.Pool.Word(count, 11, false, Tone.Soft, colW - 64, y, 44, 44, TextAnchor.MiddleRight) + 4;
            k.Pool.Word(name, tablet ? 13 : 12, on, Tone.White, x, y, colW - 20 - cw - x, 44); k.Pool.Pic(open ? "icon/up" : "icon/down", Tone.Soft, colW - 16, y + 15, 14, 14);
            Spots.Add(new Spot { Kind = Kind.Header, Col = k.Index, R = new Rect(0, y, colW, 44), Fold = id, Do = () => { if (!folded.Remove(id)) folded.Add(id); dirty = true; } });
            y += open ? 44 : 48; return open;
        }

        void Cells(Column k, float y, int w, int h, Container? box, bool far = false)
        {
            grids.Add(new Grid { Col = k.Index, Box = box, Far = far, R = new Rect(0, y, w * c, h * c), W = w, H = h }); k.Pool.Pic("frame/round_6", Tone.Light(0.05f), 0, y, w * c, h * c);
            for (int j = 0; j <= h; j++) for (int i = 0; i <= w; i++) k.Pool.Pic("frame/cross", Tone.Light(0.34f), i * c - 4, y + j * c - 4, 8, 8);
        }

        /// <summary>長い銃。種類が増えても、形で見分ける。</summary>
        static bool Long(ItemType t) => t != null && t.Kind == ItemKind.Gun && t.W >= 4;
        static float Tilt(string id, bool turned) => (id == "hatchet" || id == "bat" ? 42 : id == "splint" ? 52 : 0) + (turned ? -90 : 0);
        float PictureSize(ItemStack i) { var t = i.Type; int m = Mathf.Max(t.W, t.H); float tall = UiArt.Tall(UiArt.Item(t.Id)); if (tall != 1) return Mathf.Min(c * t.W - 10, (c * t.H - 8) / tall); return Long(t) ? c * (m - 0.3f) : m == 1 ? c - 8 : t.W == t.H ? c * m - 10 : Mathf.Min(c * m - 10, c * 1.85f); }

        void Tile(UiPool pool, ItemStack i, Rect r, bool turned)
        {
            bool gone = held?.Item == i, on = Chosen != null && Chosen.Item == i && Chosen.Kind != Kind.Slot; float x = r.x + 2, y = r.y + 2, w = r.width - 4, h = r.height - 4, z = PictureSize(i);
            pool.Pic("frame/round_8", Tone.Light(gone ? 0.03f : on ? 0.2f : 0.11f), x, y, w, h); pool.Pic(UiArt.Item(i.Id), Tone.Light(gone ? 0.22f : 1), r.center.x - z / 2, r.center.y - z / 2, z, z, Tilt(i.Id, turned));
            if (i.Type.Stack > 1 && !gone) pool.Word(i.Count.ToString(), 11, false, Color.white, r.xMax - 30, r.yMax - 18, 25, 14, TextAnchor.MiddleRight, true);
            if (gone || on || spill.Contains(i)) pool.Pic("frame/ring_8", gone ? Tone.Light(0.34f) : on ? Color.white : Tone.Amber, x, y, w, h);
        }

        // ---- 下の行

        void DrawFoot()
        {
            foot.Begin(); var s = held ?? Chosen; var i = s?.Item; float x = 0, y = footY, right = W;
            if (tablet)
            {
                foot.Pic("frame/round_12", Tone.Light(0.05f), 0, y, W, footH); x = 24; right = W - 24; y += 12;
                if (i != null) { x = 132; foot.Pic(UiArt.Item(i.Id), Color.white, 20, footY + 12, 92, 92); foot.Word(T("desc." + i.Id), 13, false, Tone.Soft, x, y + 44, W - 156, 24); }
            }
            if (i == null)
            {
                if (padMode) right = PadHints(s, right, y);
                if (Message != null) Warn(x, y, right); else if (s != null && s.Kind == Kind.Slot) foot.Word(string.Format(T("pack.empty"), Words.Get("slot." + s.Slot)), 13, false, Tone.Soft, x, y, right - x - 8, 44);
                foot.End(); return;
            }
            if (held == null || carry) right = padMode ? PadHints(s, right, y) : Buttons(s, right, y);
            else if (i.Type.W != i.Type.H && goalSlot == Slot.None) { float w = 52 + Wide(T("pack.turn"), false); right -= w; Button(right, y, w, "rotate", T("pack.turn"), false, true, TurnHeld); right -= 8; }
            x += foot.Word(i.Type.Name, tablet ? 15 : 13, true, Tone.White, x, y, right - x - 8, 44) + (small ? 8 : 16);
            float left = right - x - 8;
            if (Message != null) Warn(x, y, right);
            else if (held != null)
            {
                string tip = goalOk ? carry ? "" : T(goalDrop ? "pack.drop_here" : "pack.release") : goal != null ? T("pack.nofit") : ""; float tw = tip == "" ? 0 : foot.Word(tip, 11, false, goalOk ? Tone.Soft : Tone.Red, x, y, left, 44, TextAnchor.MiddleRight) + 12;
                if (i.Type.Wears != Slot.None && held.Kind != Kind.Slot) Compare(i, x, y, right - tw);
            }
            else if (left < 60) { }
            else if (i.Type.Wears != Slot.None && s.Kind != Kind.Slot) Compare(i, x, y, right);
            else if (i.Type.Kind == ItemKind.Drink && i.Type.SealedUses == 0) foot.Word(string.Format(T("pack.sips"), i.Loaded), 11, false, Tone.Soft, x, y, left, 44);
            else if (s.Kind == Kind.Slot) foot.Word((i.Type.Insulation > 0 ? string.Format(T("pack.warm"), PackModel.Warmth(i)) + "   " : "") + string.Format(T("pack.wear"), Mathf.RoundToInt(100 * (1 - i.Condition))), 11, false, Tone.Soft, x, y, left, 44);
            else if (!tablet && !small && !padMode && Wide(T("desc." + i.Id), false) * 11 / 13 < left) foot.Word(T("desc." + i.Id), 11, false, Tone.Soft, x, y, left, 44);
            foot.End();
        }

        void Warn(float x, float y, float right)
        {
            foot.Pic("icon/warn", Tone.Amber, x, y + 13, 18, 18); x += 22; x += foot.Word(Message, 13, true, Tone.Amber, x, y, right - x - 8, 44) + 12;
            foreach (var s in spill) { if (x + 32 > right - 8) break; foot.Pic(UiArt.Item(s.Id), Color.white, x, y + 6, 32, 32); x += 36; }
        }

        /// <summary>着替えた時の、暖かさとマス数の変わり方。</summary>
        void Compare(ItemStack a, float x, float y, float right)
        {
            var now = Pack[a.Type.Wears];
            void One(string word, int before, int after, string unit)
            {
                if (before == 0 && after == 0 || x + 112 > right) return;
                x += foot.Word(word, 11, false, Tone.Soft, x, y, 60, 44) + 6; x += foot.Word(before + unit, 13, false, Tone.White, x, y, 44, 44) + 4; foot.Pic("icon/next", Tone.Soft, x, y + 16, 12, 12); x += 16;
                x += foot.Word(after + unit, 13, true, after < before ? Tone.Amber : Tone.White, x, y, 44, 44) + (small ? 8 : 18);
            }
            One(T("pack.warmth"), PackModel.Warmth(now), PackModel.Warmth(a), "%"); One(T("pack.slots"), PackModel.Room(now), PackModel.Room(a), "");
        }

        void Button(float x, float y, float w, string icon, string word, bool main, bool on, Action act)
        {
            foot.Pic(on ? "frame/round_10" : "frame/ring_10", Tone.Light(!on ? 0.2f : main ? 0.92f : 0.1f), x, y, w, 44); var c = !on ? Tone.Light(0.38f) : main ? Tone.Ink : Tone.White;
            if (icon != null) foot.Pic("icon/" + icon, c, word == null ? x + (w - 22) / 2 : x + 12, y + 11, 22, 22);
            if (word != null) foot.Word(word, 13, main, c, icon == null ? x + 4 : x + 40, y, icon == null ? w - 8 : w - 46, 44, icon == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            Spots.Add(new Spot { Kind = Kind.Button, Col = 3, R = new Rect(x, y, w, 44), Do = act, On = on });
        }

        static float Wide(string s, bool strong) => UiKit.Wide(s, 13, strong);

        /// <summary>選んだ物にできること。右から並べ、主な操作だけを白くする。</summary>
        float Buttons(Spot s, float right, float y)
        {
            void Put(string icon, string word, bool main, bool on, Action act, bool tell = false) { float w = word == null ? 44 : (icon == null ? 28 : 52) + Wide(word, main); right -= w; Button(right, y, w, icon, word, main, on, act); if (tell) Spots[Spots.Count - 1].On = true; right -= 8; }
            var i = s.Item; var t = i.Type; if (ExamineScreen.Can(i.Id)) Put("look", null, false, true, () => hud.Examine.Show(i.Id));
            if (Stash != null)
            {
                if (s.Kind != Kind.Slot && t.W != t.H) Put("rotate", null, false, CanTurn(i), () => TurnInPlace(i));
                if (s.Kind == Kind.Far) { if (Wearable(t)) Put(null, T(WearWord(t)), false, true, () => PutOn(s)); Put("take", T("stash.take"), true, true, () => FetchIt(i)); }
                else { if (s.Kind == Kind.Slot) Put(null, T(OffWord(t)), false, true, () => TakeOffIt(s.Slot)); Put("stash", T("stash.put"), true, true, () => StoreIt(s)); }
                return right;
            }
            if (s.Kind == Kind.Item)
            {
                if (t.W != t.H) Put("rotate", null, false, CanTurn(i), () => TurnInPlace(i)); Put("drop", null, false, true, () => DropIt(i));
                if (Wearable(t)) Put(null, T(WearWord(t)), true, true, () => PutOn(s));
                foreach (var a in run.Actions(i)) { var act = a; Put(Hud.ActIcon(a.Icon).Substring(5), T(a.Key), UseWord(t) == null && !Wearable(t), a.Enabled, () => ActOn(i, act), true); }
                if (!Wearable(t) && UseWord(t) != null) Put(UseIcon(t), T(UseWord(t)), true, ItemUse.Possible(i, Pack, run.Game.Life.Body) && !run.Game.Using.Busy, () => UseIt(i));
            }
            else if (s.Kind == Kind.Near) { if (Wearable(t)) Put(null, T(WearWord(t)), false, true, () => PutOn(s)); Put("take", small && Wearable(t) ? null : T("pack.take"), true, true, () => TakeIt(s.Near)); }
            else if (s.Kind == Kind.Slot) { Put("drop", null, false, true, () => DropIt(i)); Put(null, T(OffWord(t)), true, true, () => TakeOffIt(s.Slot)); }
            return right;
        }

        float PadHints(Spot s, float right, float y)
        {
            void Hint(string pad, string word) { float w = Wide(word, false); right -= w; foot.Word(word, 13, false, Tone.White, right, y, w, 44); right -= 30; foot.Pic("pad/" + pad, Color.white, right, y + 9, 26, 26); right -= small ? 8 : 16; }
            if (carry)
            {
                Hint("br", T("pack.stop")); if (held.Item.Type.W != held.Item.Type.H) Hint("bl", T("pack.turn")); Hint("bd", T("pack.place")); if (!small) { float w = Wide(T("pack.boxes"), false); right -= w; foot.Word(T("pack.boxes"), 13, false, Tone.White, right, y, w, 44); right -= 58; foot.Pic("pad/lb", Color.white, right, y + 9, 26, 26); foot.Pic("pad/rb", Color.white, right + 28, y + 9, 26, 26); right -= 16; } return right;
            }
            Hint("br", T("pack.close")); var t = s?.Item?.Type; if (t == null) return right; if (ExamineScreen.Can(t.Id)) Hint("pr", T("pack.exam"));
            if (Stash != null)
            {
                Hint("bl", T("pack.carry")); if (s.Kind == Kind.Far) { if (Wearable(t)) Hint("rt", T(WearWord(t))); Hint("bd", T("stash.take")); } else if (s.Kind == Kind.Slot) { Hint("rt", T("stash.put")); Hint("bd", T(OffWord(t))); } else Hint("bd", T("stash.put"));
                return right;
            }
            if (s.Kind == Kind.Near) { if (Wearable(t)) Hint("rt", T(WearWord(t))); Hint("bl", T("pack.carry")); Hint("bd", T("pack.take")); return right; }
            Hint("bu", T("pack.drop")); Hint("bl", T("pack.carry"));
            if (s.Kind == Kind.Slot) { Hint("bd", T(OffWord(t))); return right; }
            foreach (var a in run.Actions(s.Item)) Hint(UseWord(t) == null && !Wearable(t) ? "bd" : "rt", T(a.Key));
            if (Wearable(t)) Hint("bd", T(WearWord(t))); else if (UseWord(t) != null && ItemUse.Possible(s.Item, Pack, run.Game.Life.Body)) Hint("bd", T(UseWord(t)));
            return right;
        }

        static bool Wearable(ItemType t) => t.Wears != Slot.None || t.Kind == ItemKind.Melee || t.Kind == ItemKind.Gun;
        static string WearWord(ItemType t) => t.Wears != Slot.None ? "pack.put_on" : "pack.hold";
        static string OffWord(ItemType t) => t.Wears != Slot.None ? "pack.takeoff" : "pack.stow";
        static string UseWord(ItemType t) => t.Kind == ItemKind.Food ? "pack.eat" : t.Kind == ItemKind.Drink ? "pack.drink" : t.Kind == ItemKind.Medicine ? "pack.use" : null;
        static string UseIcon(ItemType t) => t.Kind == ItemKind.Food ? "food" : t.Kind == ItemKind.Drink ? "water" : "treat";

        // ---- 手前：引っぱっている絵、置き先、列の端の明かり、コントローラーの枠

        void Air()
        {
            air.Begin();
            if (held != null)
            {
                var i = held.Item; float z = tablet ? 96 : 56, lift = tablet ? 66 : 44; int w = heldTurned ? i.Type.H : i.Type.W, h = heldTurned ? i.Type.W : i.Type.H;
                if (goal is Grid g)
                {
                    var k = cols[g.Col]; float x0 = k.View.x + goalX * c, y0 = g.R.y + k.View.y - k.Scroll + goalY * c, a = Mathf.Max(y0, listY), b = Mathf.Min(y0 + h * c, listY + listH); var red = Tone.Red; red.a = 0.22f; red = Tone.Fix(red);
                    if (b - a > 8) { air.Pic("frame/round_8", goalOk ? Tone.Light(0.12f) : red, x0, a, w * c, b - a); air.Pic("frame/ring_8", goalOk ? Color.white : Tone.Red, x0, a, w * c, b - a); }
                }
                if (goalDrop) air.Pic("frame/ring_10", Color.white, cols[2].View.x - 4, listY, colW + 8, listH);
                if (edgeFor > 0 && Over(at) is Column e) { bool down = at.y > listY + listH / 2; air.Pic("frame/fade_down", Tone.Light(0.3f), e.View.x, down ? listY + listH - 56 : listY, e.View.width, 56, down ? 0 : 180); air.Pic(down ? "icon/down" : "icon/up", Color.white, e.View.x + 10, down ? listY + listH - 28 : listY + 6, 22, 22); }
                // 絵は指の上へ離して出す。置き先の枠と、今着ている服を隠さない
                bool grid = goal != null && Mathf.Max(w, h) > 1; float gw = grid ? w * c : z, gh = grid ? h * c : z, q = grid ? PictureSize(i) : z - 8, x = Mathf.Clamp(at.x - gw / 2, -8, W - gw + 8), top = carry ? at.y - gh / 2 - 6 : at.y - lift - gh;
                air.Pic("frame/round_10", Tone.Fix(new Color(0.52f, 0.56f, 0.58f, 0.4f)), x, top, gw, gh); air.Pic("frame/ring_10", Tone.Light(0.6f), x, top, gw, gh); air.Pic(UiArt.Item(i.Id), Color.white, x + gw / 2 - q / 2, top + gh / 2 - q / 2, q, q, grid ? Tilt(i.Id, heldTurned) : 0);
            }
            if (padMode && !carry && Chosen != null) { var r = Seen(Chosen); if (r.yMax > listY && r.y < listY + listH) air.Pic("frame/ring_10", Color.white, r.x - 3, r.y - 3, r.width + 6, r.height + 6); }
            air.End();
        }
    }
}
