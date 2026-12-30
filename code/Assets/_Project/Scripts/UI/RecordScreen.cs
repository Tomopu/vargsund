using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 記録。倒れた時は、その人の記録と折れ線を出し、次の生存者で始められる。
    /// 「すべての記録」は横に送り、選んだ人の記録を下に出す。
    /// </summary>
    public sealed class RecordScreen : UiPanel
    {
        const float Step = 44;
        LifeRecord latest; bool all; int picked; float slide, head;
        /// <summary>始める時の種。試験では固定する。</summary>
        public System.Func<int> Seed = () => unchecked((int)System.DateTime.UtcNow.Ticks);
        public bool All => all;
        public int Picked => picked;
        List<LifeRecord> sample;
        List<LifeRecord> Past => sample ?? Run.Game.Book.Past;
        float Day => Run.Game.DayMinutes * 60;
        float SlideMost => Mathf.Max(0, Past.Count * Step - (W - 56));
        int Fit => Mathf.Min(Past.Count, Mathf.FloorToInt((W - 56) / Step));

        protected override bool CanClose => all;
        protected override string First => !all ? Revealing ? "skip" : "next" : letters ? "tab.letters" : "tab.records";
        protected override void Layout() { head = Tablet ? 48 : 44; float w = Mathf.Min(W - 20, 860), top = head + (Tablet ? 32 : 6); why = Layer("Why"); graph = Layer("Graph"); foot = Layer("Foot"); headFade = ((RectTransform)Page.Find("Ink")).Group(); whyFade = ((RectTransform)Page.Find("Why")).Group(); graphFade = ((RectTransform)Page.Find("Graph")).Group(); footFade = ((RectTransform)Page.Find("Foot")).Group(); list = Scroller(new Rect((W - w) / 2, top, w, H - top)); }

        bool letters; UiScroll list;
        public bool Reading => letters;
        /// <summary>今の人が読んだ紙。</summary>
        List<string> Read => Run.Game.Life?.Read;
        public static bool Any(Vargsund.Game.GameSession g) => g.Book.Past.Count > 0 || g.Life != null && g.Life.Read.Count > 0;

        /// <summary>「すべての記録」と「読んだ手紙」の切り替え。</summary>
        void Tabs()
        {
            float x = 0; foreach (var (id, word, on, ok) in new[] { ("tab.records", "rec.title", !letters, Past.Count > 0), ("tab.letters", "rec.letters", letters, Read != null) })
            {
                if (!ok) continue; bool which = id == "tab.letters"; float w = Mathf.Max(80, UiKit.Wide(T(word), 13, true) + 28); Ink.Pic("frame/round_10", Tone.Light(on ? 0.92f : 0.1f), x, head / 2 - 22, w, 44); Ink.Word(T(word), 13, on, on ? Tone.Ink : Tone.White, x + 4, head / 2 - 22, w - 8, 44, TextAnchor.MiddleCenter);
                Taps.Add(new Tap { Id = id, R = new Rect(x, head / 2 - 22, w, 44), Do = () => { letters = which; list.Offset = 0; Dirty = true; } }); x += w + 4;
            }
            if (!letters) Ink.Word(string.Format(T("rec.count"), Past.Count), Tablet ? 13 : 11, false, Tone.Soft, x + 10, 0, 160, head);
        }

        void DrawLetters()
        {
            Title("", head); Tabs(); var p = list.Pool; float w = list.View.width, row = Tablet ? 64 : 48, y = 6; int n = 0; if (Read.Count == 0) { p.Word(T("rec.no_letters"), 13, false, Tone.Soft, 0, y, w, 32); list.Total = 40; return; }
            foreach (var id in Read)
            {
                var l = Letters.Find(id); if (l == null) continue; if (n++ > 0) p.Pic((Sprite)null, Tone.Light(0.18f), 0, y, w, 1); p.Pic("icon/read", Tone.White, 6, y + row / 2 - 11, 22, 22); p.Word(l.Title, Tablet ? 15 : 13, false, Tone.White, 42, y, w - 80, row); p.Pic("icon/next", Tone.White, w - 24, y + row / 2 - 10, 20, 20);
                Taps.Add(new Tap { Id = "letter." + id, R = new Rect(0, y + row / 2 - 22, w, 44), Scroll = list, Do = () => { float at = list.Offset; Go(Hud.Letter, () => Hud.Letter.Show(l), () => { latest = null; all = letters = true; Open(); list.Offset = at; Dirty = true; }); } }); y += row;
            }
            list.Total = y + 6;
        }

        /// <summary>slow は倒れた直後。名前と時間、訳、折れ線、ボタンの順に、静かに出す。</summary>
        public void Show(LifeRecord r, bool slow = false) { if (r == null) return; latest = r; all = letters = false; shown = slow ? 0 : Whole; Open(); }
        const float Whole = 3.6f; float shown = Whole; UiPool why, graph, foot; CanvasGroup headFade, whyFade, graphFade, footFade; UiPool G => all ? Ink : graph;
        /// <summary>まだ出そろっていないか。触れると、すぐ全部出る。</summary>
        public bool Revealing => shown < Whole;
        static float Part(float t, float from, float time) { t = Mathf.Clamp01((t - from) / time); return t * t * (3 - 2 * t); }
        float Grown => Part(shown, 1.4f, 1.5f);
        void Reveal() { headFade.alpha = Part(shown, 0, 0.8f); whyFade.alpha = Part(shown, 0.6f, 0.6f); graphFade.alpha = Part(shown, 1.0f, 0.6f); footFade.alpha = Part(shown, 3.0f, 0.6f); }
        protected override void Tick(float dt) { if (!Revealing) return; shown = Mathf.Min(Whole, shown + dt); Dirty = true; }
        public void ShowAll() { if (!Any(Run.Game)) return; latest = null; Turn(); letters = Past.Count == 0; Open(); }
        /// <summary>記録がまだ無くても描けるよう、見本の2人で1度描く。見本は残さない。</summary>
        protected override void Rehearse()
        {
            sample = new List<LifeRecord> { new LifeRecord { Number = 1, SecondsAlive = Day * 1.4f, MetresWalked = 2300, InfectedKilled = 5, CauseOfDeath = "infected" }, new LifeRecord { Number = 2, SecondsAlive = Day * 0.6f, MetresWalked = 780, InfectedKilled = 9, CauseOfDeath = "cold" } };
            latest = sample[1]; all = false; try { base.Rehearse(); } finally { sample = null; latest = null; Taps.Clear(); }
        }
        void Turn() { all = true; picked = Past.Count - 1; slide = float.MaxValue; Dirty = true; }
        protected override void Back() { if (!all) return; if (latest == null) { Close(); return; } all = false; Dirty = true; }

        /// <summary>生き延びた時間。1日は作中の1日。</summary>
        public static string Span(float seconds, float day)
        {
            int m = Mathf.Max(1, Mathf.RoundToInt(seconds / day * 1440)), d = m / 1440, h = m % 1440 / 60, n = m % 60; string F(string k, int v) => string.Format(T(k), v);
            return d > 0 ? F("rec.d", d) + (h > 0 ? " " + F("rec.h", h) : "") : h > 0 ? F("rec.h", h) + (n > 0 ? " " + F("rec.m", n) : "") : F("rec.m", n);
        }

        /// <summary>縦の目盛りの上端と、その単位（日・時間・分）。</summary>
        public static (float top, float unit, string word) Scale(float most, float day)
        {
            float unit = most >= day ? day : most >= day / 24 ? day / 24 : day / 1440, v = Mathf.Max(most / unit, 0.5f), ten = Mathf.Pow(10, Mathf.Floor(Mathf.Log10(v * 1.05f))); string word = unit == day ? "rec.d" : unit == day / 24 ? "rec.h" : "rec.m";
            foreach (float k in new[] { 1f, 2, 3, 4, 5, 6, 8, 10 }) if (k * ten >= v * 1.02f) return (k * ten, unit, word);
            return (10 * ten, unit, word);
        }

        static string Icon(string cause) => cause switch { "infected" => "claw", "bleeding" => "blood", "fall" => "fall", "starvation" => "hungry", "thirst" => "thirst", "cold" => "cold", "infection" => "taint", "left" => "left", _ => "warn" };
        /// <summary>倒れた訳は赤、自分で終えた時は白。</summary>
        static Color CauseTone(string cause) => cause == "left" ? Tone.White : Tone.Red;
        static string Metres(float m) => m < 1000 ? Mathf.RoundToInt(m) + " m" : (m / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " km";

        protected override void Draw() { list.Total = 0; why.Begin(); graph.Begin(); foot.Begin(); Reveal(); if (all && letters) DrawLetters(); else if (all) DrawAll(); else DrawOne(); why.End(); graph.End(); foot.End(); }

        /// <summary>左にその人の記録、右にこれまでの折れ線。</summary>
        void DrawOne()
        {
            var r = latest; float best = 0; foreach (var o in Past) best = Mathf.Max(best, o.SecondsAlive); bool longest = r.SecondsAlive >= best && Past.Count > 1; int big = Tablet ? 48 : 32, mid = Tablet ? 15 : 13;
            float lw = Tablet ? Mathf.Min(420, W * 0.36f) : W * 0.42f, gap = Tablet ? 72 : Small ? 28 : 40, y = Tablet ? H * 0.12f : 0, top = y, base_ = H - 44;
            Ink.Word(string.Format(T("rec.survivor"), r.Number), Tablet ? 15 : 12, false, Tone.Soft, 0, y, lw, 18); y += Tablet ? 26 : 18;
            Ink.Word(Span(r.SecondsAlive, Day), big, true, Tone.White, 0, y, lw, big + 8); y += big + (Tablet ? 20 : 12);
            why.Pic("icon/" + Icon(r.CauseOfDeath), CauseTone(r.CauseOfDeath), 0, y, 20, 20); why.Word(Words.Get("cause." + r.CauseOfDeath), Tablet ? 17 : 14, true, CauseTone(r.CauseOfDeath), 28, y - 1, lw - 28, 22); y += Tablet ? 48 : 32;
            float row = Tablet ? 56 : Mathf.Min(40, (base_ - 12 - y) / 3);
            foreach (var (word, value) in new[] { (T("rec.walked"), Metres(r.MetresWalked)), (T("rec.killed"), r.InfectedKilled.ToString()), (T("rec.best"), longest || Past.Count == 1 ? T("rec.this") : Span(best, Day)) })
            { why.Pic((Sprite)null, Tone.Light(0.3f), 0, y, lw, 1); float w = UiKit.Wide(value, mid + 1, true); why.Word(value, mid + 1, true, Tone.White, lw - w, y, w, row, TextAnchor.MiddleRight); why.Word(word, mid, false, Tone.White, 0, y, lw - w - 12, row); y += row; }

            float gx = lw + gap; graph.Word(T("rec.past"), Tablet ? 15 : 12, false, Tone.Soft, gx, top, W - gx, 18); float cy = top + (Tablet ? 34 : 24), ch = Tablet ? Mathf.Max(y - cy, H * 0.42f) : H - cy; if (!Tablet && 100 + UiKit.Wide(T("rec.next"), 13, true) + (Past.Count > 1 ? UiKit.Wide(T("rec.all"), 13, false) : 0) > gx - 8) ch = base_ - 12 - cy;      // ボタンが長い時は、その上で止める
            int from = Mathf.Max(0, Past.Count - (Small ? 8 : 10)), me = Past.IndexOf(r);
            Chart(new Rect(gx, cy, W - gx, ch), from, Past.Count - from, me, me, 0, 0, longest);
            if (Revealing) { Taps.Add(new Tap { Id = "skip", R = new Rect(0, 0, W, H), Do = () => { shown = Whole; Dirty = true; } }); if (shown < 3) return; }
            float bw = Button(foot, "next", 0, base_, "shore", T("rec.next"), true, true, () => { int seed = Seed(); Hud.Pass(() => { Close(); Run.Game.StartNew(seed); }); });
            if (Past.Count > 1) Button(foot, "all", bw + 12, base_, null, T("rec.all"), false, true, Turn);
        }

        void DrawAll()
        {
            Title("", head); Tabs();
            slide = Mathf.Clamp(slide, 0, SlideMost); int shown = Fit, from = Mathf.Clamp(Mathf.RoundToInt(slide / Step), 0, Past.Count - shown); bool strip = Past.Count > shown; float foot = H - 44, bottom = foot - (strip ? 48 : 8);
            Chart(new Rect(0, head + 4, W, bottom - head - 8), from, shown, picked, Past.Count - 1, Step, Past.Count > 10 ? 5 : 1, false); if (strip) Strip(new Rect(0, bottom + 4, W, 32), shown);

            var r = Past[picked]; float x = 0, gap = Small ? 12 : 24, right = W; int s = Tablet ? 15 : Small ? 12 : 13;
            void Put(string word, bool strong, Color c, float after) => x += Ink.Word(word, s, strong, c, x, foot, W - x, 44) + after;
            Put(string.Format(T("rec.no"), r.Number), true, Tone.White, 10); Put(Span(r.SecondsAlive, Day), false, Tone.White, gap); Ink.Pic("icon/" + Icon(r.CauseOfDeath), CauseTone(r.CauseOfDeath), x, foot + 12, 20, 20); x += 26; Put(Words.Get("cause." + r.CauseOfDeath), false, CauseTone(r.CauseOfDeath), gap);
            void End(string word, string value) { float v = UiKit.Wide(value, s, true), k = UiKit.Wide(word, 11, false); right -= v; Ink.Word(value, s, true, Tone.White, right, foot, v, 44); right -= k + 6; Ink.Word(word, 11, false, Tone.Soft, right, foot, k, 44); right -= gap; }
            End(T("rec.killed"), r.InfectedKilled.ToString()); End(T("rec.walked"), Metres(r.MetresWalked));
        }

        /// <summary>0 から始まる縦軸の折れ線。値は今回（選んだ人）だけに添え、ほかは押して見る。</summary>
        void Chart(Rect a, int from, int n, int sel, int now, float step, int every, bool record)
        {
            float most = 0, best = 0; for (int i = 0; i < Past.Count; i++) { float v = Past[i].SecondsAlive; most = Mathf.Max(most, v); if (!record || i != now) best = Mathf.Max(best, v); }
            var (top, unit, word) = Scale(most, Day); float left = 48, pw = a.width - left - 8, y0 = a.y + 18, ph = a.height - 40, st = step > 0 ? step : n <= 4 ? Mathf.Min(120, pw / n) : pw / n, x0 = a.x + left + (n == 1 ? pw / 2 : st / 2 + (n <= 4 && step == 0 ? 24 : 0));
            float X(int i) => x0 + i * st; float Y(float v) => y0 + ph * (1 - v / unit / top);
            foreach (float v in new[] { 0, top / 2, top })
            { float y = Y(v * unit); G.Pic((Sprite)null, Tone.Light(v == 0 ? 0.34f : 0.1f), a.x + left, y - 0.5f, a.width - left, 1); G.Word(v == 0 ? "0" : string.Format(T(word), v.ToString("0.#", CultureInfo.InvariantCulture)), 11, false, Tone.Soft, a.x, y - 8, left - 8, 16, TextAnchor.MiddleRight); }
            if (best > 0 && Past.Count > 1)
            {
                float y = Y(best); for (float x = a.x + left; x < a.xMax - 4; x += 9) G.Pic((Sprite)null, Tone.Light(0.46f), x, y - 0.5f, 4, 1);
                string s = string.Format(T(record ? "rec.before" : "rec.longest"), Span(best, Day)); float w = UiKit.Wide(s, 11, false), ly = record ? y + 3 : y - 18, lx = a.x + left + 2;
                for (int i = 0; i < n; i++) if (Past[from + i].SecondsAlive == best && X(i) < lx + w + 24) { lx = a.xMax - w - 8; break; }      // 最長の点が左端にある時は、札を右へ逃がす
                G.Word(s, 11, false, Tone.Soft, lx + 4, ly, w, 16, TextAnchor.MiddleLeft, true);
            }
            float reach = all ? n : Grown * Mathf.Max(1, n - 1) + (Grown >= 1 ? 1 : 0);      // 線がどこまで伸びたか
            for (int i = 0; i + 1 < n && reach > i; i++) { Vector2 a0 = new Vector2(X(i), Y(Past[from + i].SecondsAlive)), b0 = new Vector2(X(i + 1), Y(Past[from + i + 1].SecondsAlive)); G.Line(a0, Vector2.Lerp(a0, b0, reach - i), 1.75f, Tone.Light(0.8f)); }
            for (int i = 0; i < n; i++)
            {
                int k = from + i; var r = Past[k]; float x = X(i), y = Y(r.SecondsAlive), z = k == sel ? 14 : 8; bool on = k == sel; if (every <= 1 && reach < i) { G.Word(r.Number.ToString(), 11, on, on ? Tone.White : Tone.Soft, x - 20, a.yMax - 18, 40, 16, TextAnchor.MiddleCenter); continue; } if (on) { float t = all ? y0 - 6 : y; G.Pic((Sprite)null, Tone.Light(0.34f), x - 0.5f, t, 1, y0 + ph - t); }
                G.Pic("frame/circle", new Color(0.09f, 0.11f, 0.12f, 1), x - z / 2 - 2, y - z / 2 - 2, z + 4, z + 4); G.Pic("frame/circle", on ? Color.white : new Color(0.8f, 0.82f, 0.83f, 1), x - z / 2, y - z / 2, z, z);
                if (on || every <= 1 || (k + 1) % every == 0 && Mathf.Abs(k - sel) > 1) G.Word(r.Number.ToString(), 11, on, on ? Tone.White : Tone.Soft, x - 20, a.yMax - 18, 40, 16, TextAnchor.MiddleCenter);
                if (on && !all)
                {
                    string s = Span(r.SecondsAlive, Day); float w = UiKit.Wide(s, 13, true); bool under = i > 0 && Past[k - 1].SecondsAlive > r.SecondsAlive && y < y0 + ph - 34;
                    G.Word(s, 13, true, Tone.White, Mathf.Min(x - w / 2, a.xMax - w), under ? y + 11 : y - 29, w, 18, TextAnchor.MiddleCenter, true);
                }
                if (all) Taps.Add(new Tap { Id = "life" + k, R = new Rect(x - Step / 2, a.y, Step, a.height), Do = () => { picked = k; Dirty = true; } });
            }
        }

        /// <summary>全体のどこを見ているか。人数が多い時は、隣どうしの大きい方を残して間引く。</summary>
        void Strip(Rect a, int shown)
        {
            float most = 1; foreach (var r in Past) most = Mathf.Max(most, r.SecondsAlive); int n = Mathf.Min(Past.Count, 120); Vector2 before = default;
            for (int i = 0; i < n; i++)
            {
                int s = i * Past.Count / n, e = Mathf.Max(s + 1, (i + 1) * Past.Count / n); float v = 0; for (int k = s; k < e; k++) v = Mathf.Max(v, Past[k].SecondsAlive);
                var p = new Vector2(a.x + 4 + (a.width - 8) * i / Mathf.Max(1, n - 1), a.yMax - 4 - v / most * (a.height - 8)); if (i > 0) Ink.Line(before, p, 1, Tone.Light(0.55f)); before = p;
            }
            float w = a.width * shown / Past.Count, x = a.x + (a.width - w) * (SlideMost > 0 ? slide / SlideMost : 0); Ink.Pic("frame/round_6", Tone.Light(0.12f), x, a.y, w, a.height); Ink.Pic("frame/ring_6", Color.white, x, a.y, w, a.height);
        }

        protected override bool Drag(Vector2 start, Vector2 step)
        {
            if (!all || letters || step.x == 0) return false; bool strip = Past.Count > Fit && start.y > H - 92 && start.y < H - 44; float before = slide;
            slide = Mathf.Clamp(slide + (strip ? step.x * SlideMost / Mathf.Max(1, W * (1 - (float)Fit / Past.Count)) : -step.x), 0, SlideMost); if (slide != before) Dirty = true; return true;
        }

        protected override bool Steer(Vector2 way)
        {
            if (!all || letters) return false; if (way.x == 0) return Read == null;
            picked = Mathf.Clamp(picked + (int)way.x, 0, Past.Count - 1); slide = Mathf.Clamp(slide, (picked - Fit + 1) * Step, picked * Step); Dirty = true; return true;
        }
    }
}
