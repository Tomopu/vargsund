using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 体の状態。開いた時は、6つの部位と体の異変を一目で見せるだけで、何も選んでいない。
    /// 部位か異変を選ぶ → 使う物を選ぶ → 「使う」で、初めて手当てが始まる。始めても閉じず、結果をここで見せる。
    /// 病名は出さず、薬には「どんな時に効くか」の手がかりだけを添える。
    /// </summary>
    public sealed class BodyScreen : UiPanel
    {
        // 部位の絵の置き場所（台紙は幅260・高さ616）。画面の左側が、本人の右
        static readonly (Region r, string art, Rect at, bool flip)[] parts =
        {
            (Region.Torso, "torso", new Rect(.2385f, .1299f, .5231f, .3864f), false), (Region.Head, "head", new Rect(.3615f, .0032f, .2769f, .1494f), false),
            (Region.RightArm, "larm", new Rect(.0385f, .1851f, .2385f, .461f), true), (Region.LeftArm, "larm", new Rect(.7231f, .1851f, .2385f, .461f), false),
            (Region.RightLeg, "lleg", new Rect(.2538f, .4578f, .2462f, .539f), true), (Region.LeftLeg, "lleg", new Rect(.5f, .4578f, .2462f, .539f), false),
        };
        static readonly float[] depth = { .17f, .34f, .56f, .82f };

        /// <summary>使う物を選んでから「使う」が効くまで。速い二度押しで始めないため。</summary>
        public const float Steady = 0.35f;
        Region? chosen; Symptom feel; bool whole; string picked, told; float since, toldFor; bool reveal; ItemUse heard;
        UiScroll list; Rect figure; float sideW, listX, head, look; int seen; readonly List<ItemStack> care = new List<ItemStack>(); readonly List<string> lines = new List<string>();
        public Region? Chosen => chosen;
        public Symptom Feel => feel;
        public string Picked => picked;
        /// <summary>手当てが終わった時の知らせ。</summary>
        public string Told => toldFor > 0 ? told : null;
        const float Fade = 8;
        bool Detail => chosen != null || feel != Symptom.None || whole;
        Survivor Body => Run.Game.Life.Body;
        Inventory Pack => Run.Game.Life.Pack;
        protected override bool CanOpen => Run.Game.Life != null;
        protected override float Settle => 0.3f;
        protected override void Opened() { Clear(); toldFor = 0; seen = 0; look = 0; if (heard != null) heard.Ended -= OnEnded; heard = null; if (IsOpen) { heard = Run.Game.Using; heard.Ended += OnEnded; } }
        protected override void Closed() { if (heard != null) heard.Ended -= OnEnded; heard = null; }
        void OnDestroy() => Closed();
        void OnEnded(ItemStack item, bool done) { var n = Body.Notes; told = done && n.Count > 0 ? n[n.Count - 1].Text : T("body.stopped"); toldFor = 4; Dirty = true; }

        void Clear() { chosen = null; feel = Symptom.None; whole = false; picked = null; }
        void Look(Region? r, Symptom s = Symptom.None, bool all = false) { Clear(); chosen = r; feel = s; whole = all; if (!Tablet) list.To(0); Dirty = true; }
        /// <summary>コントローラーの戻るは、まず全身へ。×はいつでも閉じる。</summary>
        protected override string CloseWord => Detail ? "body.back" : base.CloseWord;
        protected override void Back() { if (PadMode && Detail) Look(null); else base.Back(); }

        /// <summary>重さ 0〜3。赤（2〜3）は手当ての要る傷だけ。手当てが済めば黄へ下がり、効いたことが分かる。</summary>
        public static int Level(RegionState r) => r.Broken && !r.Splinted || r.Open > 0 && r.Harm > 0.7f ? 3 : r.Open > 0 ? 2 : r.Troubled ? 1 : 0;

        /// <summary>いちばん手当ての要る部位。コントローラーで最初に指しておく所。血が出ている所を先にする。</summary>
        Region? Worst()
        {
            Region? best = null; float top = 0;
            for (int i = 0; i < 6; i++) { var r = Body.Regions[i]; float n = Level(r) == 0 ? 0 : Level(r) + r.Harm * 0.5f + (r.Open > 0 ? 3 : 0); if (n > top) { top = n; best = (Region)i; } }
            return best;
        }

        /// <summary>傷に使う物か。飲む薬と注射は部位を選ばない。</summary>
        static bool ForWound(Medicine m) => m is Medicine.CleanBandage or Medicine.DirtyRag or Medicine.Disinfectant or Medicine.Splint;

        /// <summary>部位を選ばずに使った時に手当てされる所。Survivor と同じく、当てはまる中でいちばん傷んだ所。</summary>
        public static Region? Target(Survivor b, Medicine m)
        {
            Region? best = null;
            for (int i = 0; i < 6; i++)
            {
                var r = b.Regions[i];
                bool fits = m switch { Medicine.CleanBandage or Medicine.DirtyRag => r.Open > 0, Medicine.Disinfectant => r.Open > 0 || r.Dirty > 0, Medicine.Splint => r.Broken && !r.Splinted, _ => false };
                if (fits && (best == null || r.Harm > b.Regions[(int)best.Value].Harm)) best = (Region)i;
            }
            return best;
        }

        protected override void Layout()
        {
            head = Tablet ? 48 : 44; float top = head + 8, h = H - top, listW = Tablet ? Mathf.Min(440, W * 0.36f) : Small ? 256 : 296; listX = W - listW - 10; sideW = Tablet ? Mathf.Min(200, W * 0.16f) : Small ? 96 : 112;
            float room = listX - (Tablet ? 48 : 20), fh = Mathf.Min(h - (Tablet ? 40 : 4), Tablet ? 760 : 400), fw = fh * 260 / 616;
            figure = new Rect((room - fw) / 2, top + (h - fh) / 2, fw, fh); list = Scroller(new Rect(listX, top - Fade, listW, h + Fade));      // 端の薄れる幅の分だけ、中身を下げて置く
        }

        protected override void Tick(float dt)
        {
            if (Run.Game.Life == null) { Close(); return; }
            since += dt; if (toldFor > 0 && (toldFor -= dt) <= 0) Dirty = true;
            look -= dt; if (look > 0) return; look = Run.Game.Using.Busy ? 0.05f : 0.3f; var b = Body; int n = 7; void Mix(float v) => n = unchecked(n * 131 + Mathf.RoundToInt(v));
            Mix(b.Health); Mix(b.Blood); Mix(b.Food); Mix(b.Water); Mix(b.Stamina); Mix(b.Temperature * 10); Mix((int)b.Symptoms); Mix(b.Notes.Count); Mix(b.SecondsAlive / 10); Mix(Run.Game.Using.Busy ? 1 + Run.Game.Using.Progress * 100 : 0);
            foreach (var r in b.Regions) { Mix(r.Harm * 20); Mix(r.Open); Mix(r.Dirty); Mix((r.Broken ? 1 : 0) + (r.Splinted ? 2 : 0)); }
            foreach (var i in Pack.Items) Mix(i.Count);
            if (n != seen) { seen = n; Dirty = true; }
        }

        /// <summary>左のトリガーで、持ち物と体の状態を行き来する。</summary>
        protected override bool Pressed(PadButton b) { if (b != PadButton.LeftTrigger) return false; Close(); Hud.Pack.Open(); return true; }
        protected override string First => Detail ? Taps.Find(t => t.Id.StartsWith("item."))?.Id ?? "all" : "part." + (Worst() ?? Region.Head);

        protected override void Draw()
        {
            Title(T("body.title"), head); var b = Body; if (PadMode) { float tx = UiKit.Wide(T("body.title"), Tablet ? 17 : 15, true) + 20; Ink.Pic("pad/lt", Color.white, tx, head / 2 - 14, 28, 28); Ink.Pic("icon/bag", Tone.White, tx + 32, head / 2 - 11, 22, 22); }
            float gap = Tablet ? 48 : 20, right = listX - gap - sideW, step = Tablet ? 120 : Mathf.Min(84, figure.height / 3.4f), y0 = figure.y + figure.height / 2 - step * 1.5f + 8;
            Gauge(0, y0, "health", "stat.health", b.Health, Tone.Health); Gauge(0, y0 + step, "blood", "stat.blood", b.Blood, Tone.Blood); Gauge(0, y0 + step * 2, "stamina", "stat.stamina", b.Stamina, Tone.White);
            Gauge(right, y0, "food", "stat.food", b.Food, Tone.Food); Gauge(right, y0 + step, "water", "stat.water", b.Water, Tone.Water); Gauge(right, y0 + step * 2, "temp", "stat.temperature", Mathf.InverseLerp(33, Survivor.NormalTemperature, b.Temperature) * 100, Tone.White);
            foreach (var p in parts) Part(p.r, p.art, p.at, p.flip);
            foreach (var p in parts) Marks(p.r);
            DrawNow(); DrawList(b);
        }

        /// <summary>値。色は種類ごとに固定し、低い時は言葉で添える。</summary>
        void Gauge(float x, float y, string icon, string word, float v, Color tone)
        {
            float q = Tablet ? 24 : 18; int size = Tablet ? 15 : Small ? 12 : 13; Ink.Pic("icon/" + icon, tone, x, y, q, q); Ink.Word(T(word), size, false, Tone.White, x + q + 4, y - 1, sideW - q - 4, q + 2);
            Bar(Ink, x, y + q + 8, sideW, v / 100, tone); Ink.Word(T(v < 20 ? "body.critical" : v < 45 ? "body.low" : v < 70 ? "body.fair" : "body.good"), Tablet ? 13 : 11, false, Tone.Soft, x, y + q + 16, sideW, 16);
        }

        Rect Where(Rect at) => new Rect(figure.x + at.x * figure.width, figure.y + at.y * figure.height, at.width * figure.width, at.height * figure.height);

        void Part(Region r, string art, Rect at, bool flip)
        {
            int l = Level(Body[r]); var tone = l > 1 ? Tone.Red : l == 1 ? Tone.Amber : Color.white; var a = Where(at);
            void Pic(string kind, Color c, float alpha) { c.a = alpha; var i = Ink.Pic("body/" + art + "_" + kind, Tone.Fix(c), a.x, a.y, a.width, a.height); if (flip) i.rectTransform.localScale = new Vector3(-1, 1, 1); }
            Pic("fill", tone, depth[l]); Pic("line", tone, l > 0 ? 1 : 0.74f); if (chosen == r) Pic("select", Color.white, 1);
            // 細い腕でも押しやすいよう、44pt より狭い所は広げる
            float grow = Mathf.Max(0, 44 - a.width) / 2; var hit = new Rect(a.x - grow, a.y, a.width + grow * 2, Mathf.Max(44, a.height));
            if (r == Region.Torso) hit = new Rect(a.x + a.width * 0.12f, a.y + 4, a.width * 0.76f, a.height - 12);
            Taps.Add(new Tap { Id = r.ToString(), R = hit, Do = () => Look(r) });
        }

        /// <summary>傷の印。血と骨と汚れは赤、手当て済みは白。</summary>
        void Marks(Region r)
        {
            var s = Body[r]; var a = Where(System.Array.Find(parts, p => p.r == r).at); bool arm = r == Region.LeftArm || r == Region.RightArm, leftSide = r == Region.RightArm || r == Region.RightLeg, torso = r == Region.Torso; float z = Tablet ? 32 : 22; int n = 0;
            float x = torso ? a.center.x : leftSide ? a.x - z * 0.6f : a.xMax + z * 0.6f, y = a.y + a.height * (arm ? 0.29f : 0.5f);
            void Put(string icon, bool bad)
            {
                float px = x - z / 2 + (torso ? n * (z + 4) : 0), py = y - z / 2 + (torso ? 0 : n * (z + 4)); var c = bad ? Tone.Red : Color.white; n++;
                Ink.Pic("frame/circle", new Color(0.07f, 0.09f, 0.1f, 1), px, py, z, z); Ink.Pic("frame/circle_line2", c, px, py, z, z); Ink.Pic("icon/" + icon, c, px + z * 0.17f, py + z * 0.17f, z * 0.66f, z * 0.66f);
            }
            if (s.Open > 0) Put("blood", true); if (s.Broken) Put(s.Splinted ? "splint" : "bone", !s.Splinted); if (s.Dirty > 0) Put("taint", true);
        }

        /// <summary>手当ての進み具合と、終わった時の知らせ。一覧が動かないよう、上の決まった所に出す。</summary>
        void DrawNow()
        {
            float x = listX, w = W - 56 - x; var u = Run.Game.Using; int size = Small ? 12 : 13;
            if (u.Busy)
            {
                float bw = 24 + UiKit.Wide(T("body.stop"), 13, false); Ink.Pic(UiArt.Item(u.Item.Id), Color.white, x, head / 2 - 14, 28, 28); Ink.Word(u.Item.Type.Name, size, false, Tone.White, x + 36, head / 2 - 16, w - bw - 44, 20); Bar(Ink, x + 36, head / 2 + 8, w - bw - 44, u.Progress, Color.white);
                Ink.Pic("frame/ring_10", Tone.Light(0.5f), W - 56 - bw, head / 2 - 16, bw, 32); Ink.Word(T("body.stop"), 13, false, Tone.White, W - 56 - bw, head / 2 - 16, bw, 32, TextAnchor.MiddleCenter);
                Taps.Add(new Tap { Id = "stop", R = new Rect(W - 56 - bw, head / 2 - 22, bw, 44), Do = () => { Run.Game.Using.Cancel(); Dirty = true; } });
            }
            else if (Told != null) { Ink.Pic("icon/check", Tone.White, x, head / 2 - 10, 20, 20); Ink.Word(told, size, false, Tone.White, x + 28, head / 2 - 12, w - 28, 24); }
        }

        static string State(RegionState s) => s.Open > 0 ? "bleeding" : s.Broken && !s.Splinted ? "broken" : s.Dirty > 0 ? "dirty" : s.Broken ? "splinted" : Level(s) > 0 ? "hurt" : "unhurt";
        static Color Shade(RegionState s) { int l = Level(s); return l > 1 ? Tone.Red : l == 1 ? Tone.Amber : Tone.Soft; }

        // 画面の左が本人の右。体の図と同じ並び
        static readonly Region[] tiles = { Region.RightArm, Region.Head, Region.LeftArm, Region.RightLeg, Region.Torso, Region.LeftLeg };

        void DrawList(Survivor b)
        {
            float y = Fade; if (!Detail || Tablet) y = Everything(b); if (Detail) y = Treatments(b, Tablet ? y + 24 : Fade); list.Total = y;
        }

        /// <summary>全身の6部位と、感じていること。1画面に収め、送らなくても見えるようにする。</summary>
        float Everything(Survivor b)
        {
            var p = list.Pool; float w = list.View.width, y = Fade, gap = 8, h = Tablet ? 56 : 44, cw = (w - gap * 2) / 3; int size = Tablet ? 15 : Small ? 12 : 13;
            void Face(float x, float wide, bool on) => p.Pic(on ? "frame/ring_10" : "frame/round_10", on ? Tone.White : Tone.Light(0.08f), x, y, wide, h);
            for (int i = 0; i < 6; i++)
            {
                var r = tiles[i]; var s = b[r]; float x = i % 3 * (cw + gap); Face(x, cw, chosen == r);
                p.Word(Capital(Words.Of(r)), size, true, Tone.White, x + 8, y + h / 2 - 19, cw - 12, 20); p.Word(T("part." + State(s)), Tablet ? 13 : 11, false, Shade(s), x + 8, y + h / 2 + 1, cw - 12, 16);
                Taps.Add(new Tap { Id = "part." + r, R = new Rect(x, y, cw, h), Scroll = list, Do = () => Look(r) }); if (i % 3 == 2) y += h + gap;
            }
            y += 4; p.Word(T("body.feeling"), size, true, Tone.White, 0, y, w, 24); y += 28; int n = 0; float half = (w - gap) / 2;
            foreach (var s in symptoms)
            {
                if ((b.Symptoms & s) == 0) continue; float x = n % 2 * (half + gap); Face(x, half, feel == s); p.Pic("icon/" + Icon(s), Tone.Amber, x + 8, y + h / 2 - 10, 20, 20);
                string word = Words.Get("symptom." + s); float room = half - 36; if (UiKit.Wide(word, size, false) <= room) p.Word(word, size, false, Tone.White, x + 32, y, room, h); else { Fold(word, 11, room, lines); for (int i = 0; i < lines.Count; i++) p.Word(lines[i], 11, false, Tone.White, x + 32, y + h / 2 - lines.Count * 7.5f + i * 15, room + 2, 15); }
                Taps.Add(new Tap { Id = "feel." + s, R = new Rect(x, y, half, h), Scroll = list, Do = () => { if (s == Symptom.Limp) Look(Leg(b)); else Look(null, s); } }); if (++n % 2 == 0) y += h + gap;
            }
            if (n % 2 == 1) y += h + gap; if (n == 0) { p.Word(T("body.steady"), size, false, Tone.Soft, 0, y - 4, w, 24); y += 28; }

            Face(0, w, whole); p.Pic("icon/treat", Tone.White, 8, y + h / 2 - 10, 20, 20); p.Word(T("body.whole"), size, false, Tone.White, 36, y, w - 72, h); p.Pic("icon/next", Tone.Soft, w - 28, y + h / 2 - 9, 18, 18); Taps.Add(new Tap { Id = "whole", R = new Rect(0, y, w, h), Scroll = list, Do = () => Look(null, Symptom.None, true) }); y += h + 12;

            if (b.Notes.Count > 0 && !(Tablet && Detail))
            {
                p.Word(T("body.notes"), size, true, Tone.White, 0, y, w, 28); y += 28; float minute = Run.Game.DayMinutes * 60 / 1440, tw = Tablet ? 88 : 72;
                for (int i = b.Notes.Count - 1; i >= 0; i--)
                {
                    var k = b.Notes[i]; int ago = Mathf.Max(0, Mathf.RoundToInt((b.SecondsAlive - k.At) / minute));
                    p.Word(ago < 1 ? T("body.now") : ago < 60 ? string.Format(T("body.minutes"), ago) : string.Format(T("body.hours"), ago / 60), 11, false, Tone.Soft, 0, y, tw - 6, 22); p.Word(k.Text, size, false, Tone.White, tw, y, w - tw, 22); y += 22;
                }
            }
            return y;
        }

        static Region Leg(Survivor b) => b[Region.RightLeg].Broken && (!b[Region.LeftLeg].Broken || b[Region.RightLeg].Harm > b[Region.LeftLeg].Harm) ? Region.RightLeg : Region.LeftLeg;

        /// <summary>選んだ部位か異変の手がかりと、使える物。物を選ぶと「使う」が出る。</summary>
        float Treatments(Survivor b, float y)
        {
            var p = list.Pool; float w = list.View.width; int size = Tablet ? 15 : 13, fine = Tablet ? 13 : 11; bool busy = Run.Game.Using.Busy; float tall = Tablet ? 20 : 16;
            float Block(string text, float x, float top, float wide, Color c) { Fold(text, fine, wide, lines); for (int i = 0; i < lines.Count; i++) p.Word(lines[i], fine, false, c, x, top + i * tall, wide + 4, tall); return lines.Count * tall; }

            float hx = 0; if (!Tablet) { p.Pic("icon/next", Tone.White, 0, y + 13, 18, 18, 180); hx = 28; Taps.Add(new Tap { Id = "all", R = new Rect(0, y, w, 44), Scroll = list, Do = () => Look(null) }); }
            if (chosen is Region r)
            {
                var s = b[r]; float x = hx + p.Word(Capital(Words.Of(r)), Tablet ? 17 : 15, true, Tone.White, hx, y, w - hx, 44) + 12; p.Word(T("body." + State(s)), size, false, Shade(s), x, y, w - x, 44); y += 44;
                bool leg = r is Region.LeftLeg or Region.RightLeg; if (s.Open > 0) y += Block(T("clue.bleeding"), 0, y, w, Tone.White); if (s.Broken) y += Block(T(s.Splinted ? "clue.splinted" : leg ? "clue.broken_leg" : "clue.broken"), 0, y, w, Tone.White);
                if (s.Dirty > 0) y += Block(T("clue.dirty"), 0, y, w, Tone.White); if (Level(s) > 0 && s.Open == 0 && !s.Broken && s.Dirty == 0) y += Block(T("clue.hurt"), 0, y, w, Tone.White);
            }
            else
            {
                if (feel != Symptom.None) { p.Pic("icon/" + Icon(feel), Tone.Amber, hx, y + 11, 22, 22); hx += 30; } p.Word(feel == Symptom.None ? T("body.whole") : Words.Get("symptom." + feel), Tablet ? 17 : 15, true, Tone.White, hx, y, w - hx, 44); y += 44; if (feel != Symptom.None) y += Block(T("clue." + feel), 0, y, w, Tone.White);
            }
            y += 8;

            care.Clear(); foreach (var i in Pack.Items) if (i.Type.Kind == ItemKind.Medicine && ForWound(i.Type.Heals.Value) == (chosen != null) && ItemUse.Possible(i, Pack, b, chosen) && !care.Exists(o => o.Id == i.Id)) care.Add(i);
            if (picked != null && !care.Exists(i => i.Id == picked)) picked = null; float z = Tablet ? 52 : 40, tx = z + 12;
            foreach (var item in care)
            {
                string id = item.Id; var to = chosen; bool on = picked == id; float top = y; p.Pic((Sprite)null, Tone.Light(0.2f), 0, y, w, 1); Image lit = null; if (on) lit = p.Pic("frame/round_10", Tone.Light(0.08f), 0, y + 4, w, 10);
                p.Pic(UiArt.Item(id), Tone.Light(busy ? 0.4f : 1), 4, y + 10, z, z); float cw = p.Word(Pack.CountOf(id).ToString(), size, false, Tone.White, w - 48, y + 8, 40, 20, TextAnchor.MiddleRight) + 12;
                p.Word(item.Type.Name, size, true, Tone.Light(busy ? 0.4f : 0.95f), tx, y + 8, w - tx - cw, 20); y += Mathf.Max(z + 20, 32 + Block(T("cure." + id), tx, y + 30, w - tx - 8, Tone.Soft) + 8);
                Taps.Add(new Tap { Id = "item." + id, R = new Rect(0, top, w, y - top), On = !busy, Scroll = list, Do = () => { if (picked == id) return; picked = id; since = 0; reveal = true; Dirty = true; } });
                if (!on) continue;
                y += 4; Button(p, "use", tx, y, null, to is Region t ? string.Format(T("body.treat_part"), Words.Of(t)) : T(item.Type.Heals is Medicine.AntibioticShot or Medicine.Saline ? "body.inject" : "body.swallow"), true, !busy, () => Use(item, to), list); y += 52; lit.rectTransform.sizeDelta = new Vector2(w, y - top - 4); lit.rectTransform.anchoredPosition = new Vector2(w / 2, -(top + 4) - (y - top - 4) / 2); y += 4;
                if (reveal) { reveal = false; list.Offset = Mathf.Clamp(list.Offset, Mathf.Min(top, y - list.View.height), top); }
            }
            if (care.Count == 0) { p.Pic((Sprite)null, Tone.Light(0.2f), 0, y, w, 1); y += 8; y += Block(T(chosen is Region c && State(b[c]) is "unhurt" or "hurt" or "splinted" ? "body.part_fine" : chosen == null ? "body.no_medicine" : "body.no_supplies"), 0, y, w, Tone.Soft); }
            return y;
        }

        /// <summary>選んだばかりの間は始めない。始めた後は全身へ戻り、傷がどうなるかを見せる。</summary>
        void Use(ItemStack item, Region? to) { if (since < Steady || !Run.Game.Use(item, to)) return; toldFor = 0; Look(null); }

        static readonly Symptom[] symptoms = { Symptom.Vomiting, Symptom.Cough, Symptom.Fever, Symptom.BlurredSight, Symptom.Shivering, Symptom.PaleSight, Symptom.Limp };
        static string Icon(Symptom s) => s switch { Symptom.Vomiting => "vomit", Symptom.Cough => "cough", Symptom.Fever => "fever", Symptom.BlurredSight => "blur", Symptom.Shivering => "shiver", Symptom.PaleSight => "pale", _ => "limp" };
        static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
