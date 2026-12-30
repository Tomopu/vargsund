using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 作る。左に作れる物、中央にできる物、右に使う物と「作る」。持ち物の画面と見出しで行き来する。
    /// 始めても閉じず、同じ場所に進み具合と「やめる」を出す。世界は止めない。
    /// </summary>
    public sealed class CraftScreen : UiPanel
    {
        /// <summary>始めてから「やめる」が効くまで。「作る」の二度押しでやめないため。</summary>
        public const float Steady = 0.5f;
        const float Fade = 8;
        readonly List<CraftItem> items = new List<CraftItem>(); readonly List<string> order = new List<string>(), lines = new List<string>();
        UiScroll list, parts; float listW, midX, midW, rightX, rightW, head, look, since, toldFor; string chosen, told, making, want; bool good; int seen; LongAct heard;

        public CraftItem Chosen => items.Find(i => i.Id == chosen);
        public IReadOnlyList<CraftItem> Items => items;
        /// <summary>終わった時の知らせ。</summary>
        public string Told => toldFor > 0 ? told : null;
        Inventory Pack => Run.Game.Life.Pack;
        protected override bool CanOpen => Run.Game.Life != null && Hud.Bench != null;

        /// <summary>開く。持ち物で選んでいた品物を渡すと、それを使う物を先に選ぶ。</summary>
        public void Show(string material = null) { want = material; Open(); want = null; }

        protected override void Opened()
        {
            chosen = null; toldFor = 0; look = 0; seen = 0; making = null; Listen(false); if (IsOpen) Listen(true); order.Clear(); Fetch(true);
            chosen = (items.Find(i => i.Ready && Uses(i, want)) ?? items.Find(i => Uses(i, want)) ?? (items.Count > 0 ? items[0] : null))?.Id;
        }
        static bool Uses(CraftItem i, string id) { if (id != null) foreach (var p in i.Parts) if (p.Item == id) return true; return false; }
        protected override void Closed() => Listen(false);
        void OnDestroy() => Listen(false);
        void Listen(bool on) { if (heard != null) heard.Ended -= OnEnded; heard = on ? Run.Doing : null; if (heard != null) heard.Ended += OnEnded; }
        void OnEnded(string key, bool done)
        {
            if (making == null) return; good = done; told = done ? string.Format(T("craft.done"), making) : T("craft.stopped"); toldFor = 4; making = null; Dirty = true; look = 0;
        }

        /// <summary>並べ直す。押している間に行が動かないよう、開いた時の順を守り、新しく作れる物は後ろへ足す。</summary>
        void Fetch(bool sort)
        {
            items.Clear(); if (Hud.Bench != null) Hud.Bench.List(items); if (sort) { foreach (var i in items) if (i.Ready) order.Add(i.Id); }
            foreach (var i in items) if (!order.Contains(i.Id)) order.Add(i.Id); items.Sort((a, b) => order.IndexOf(a.Id).CompareTo(order.IndexOf(b.Id)));
            if (chosen != null && Chosen == null) chosen = items.Count > 0 ? items[0].Id : null;
        }

        protected override void Layout()
        {
            head = Tablet ? 48 : 44; float gap = Tablet ? 40 : Small ? 16 : 24, top = head + 12, h = H - top; listW = Tablet ? 320 : Small ? 188 : 212; midX = listW + 10 + gap; midW = Tablet ? 240 : Small ? 136 : 172;
            rightX = midX + midW + gap; rightW = W - rightX - 10; list = Scroller(new Rect(0, top - Fade, listW, h + Fade)); parts = Scroller(new Rect(rightX, top + 28 - Fade, rightW, h - 28 - 84 + Fade));
        }

        protected override void Tick(float dt)
        {
            if (Run.Game.Life == null || Hud.Bench == null) { Close(); return; } since += dt; if (toldFor > 0 && (toldFor -= dt) <= 0) Dirty = true;
            look -= dt; if (look > 0) return; bool busy = Run.Doing.Busy; look = busy ? 0.05f : 0.3f; Fetch(false); int n = busy ? 1 + Mathf.RoundToInt(Run.Doing.Progress * 200) : 0; void Mix(int v) => n = unchecked(n * 131 + v);
            foreach (var i in items) { Mix(i.Id.GetHashCode()); Mix(i.Ready ? 1 : 2); foreach (var p in i.Parts) { Mix(p.Have); Mix(p.Need); } } if (n != seen) { seen = n; Dirty = true; }
        }

        void ToPack() { Close(); Hud.Pack.Open(); }
        protected override bool Pressed(PadButton b) { if (b is not (PadButton.LeftShoulder or PadButton.LeftStick)) return false; ToPack(); return true; }
        protected override string First => Run.Doing.Busy ? "stop" : chosen == null ? null : "make." + chosen;
        protected override void Moved(Tap to) { if (to.Id.StartsWith("make.")) Pick(to.Id.Substring(5)); }
        void Pick(string id) { if (chosen == id) return; chosen = id; parts.To(0); Dirty = true; }

        protected override void Draw()
        {
            int big = Tablet ? 17 : 15, size = Tablet ? 15 : 13, fine = Tablet ? 13 : 11; float x = 0;
            if (PadMode) { Ink.Pic("pad/lb", Color.white, 0, head / 2 - 14, 28, 28); x = 36; }
            string back = T("pack.items"), here = T("craft.title"); float a = UiKit.Wide(back, big, true), b = UiKit.Wide(here, big, true); Ink.Word(back, big, true, Tone.Soft, x, 0, a + 2, head); if (!PadMode) Taps.Add(new Tap { Id = "pack", R = new Rect(0, head / 2 - 22, Mathf.Max(44, a + 10), 44), Do = ToPack });
            x += a + 20; Ink.Word(here, big, true, Tone.White, x, 0, b + 2, head); Ink.Pic((Sprite)null, Tone.White, x, head - 6, b, 2);
            if (PadMode) { float w = Ink.Word(T("pack.close"), 13, false, Tone.White, W - 120, 0, 120, head, TextAnchor.MiddleRight); Ink.Pic("pad/br", Color.white, W - w - 32, head / 2 - 13, 26, 26); }
            else { var r = new Rect(W - 44, head / 2 - 22, 44, 44); Ink.Pic("icon/close", Tone.White, r.xMax - 24, r.center.y - 12, 24, 24); Taps.Add(new Tap { Id = "close", R = r, Do = Back }); }
            if (Told != null) { float w = UiKit.Wide(told, size, false), at = W - 56 - (PadMode ? 60 : 0) - w; Ink.Pic(good ? "icon/check" : "icon/undo", Tone.White, at - 28, head / 2 - 10, 20, 20); Ink.Word(told, size, false, Tone.White, at, head / 2 - 12, w + 2, 24); }

            var it = Chosen; DrawList(size, fine); float top = head + 12;
            if (it == null) { list.Total = 0; parts.Total = 0; Ink.Word(T("craft.none"), size, true, Tone.White, 0, top, W, 28); Fold(T("craft.none_tip"), fine, Mathf.Min(W, 420), lines); for (int i = 0; i < lines.Count; i++) Ink.Word(lines[i], fine, false, Tone.Soft, 0, top + 32 + i * 20, W, 20); return; }

            // 中央：できる物
            float box = Mathf.Min(midW, H - top - (Tablet ? 160 : 100)); Ink.Pic("frame/round_14", Tone.Light(0.08f), midX, top, midW, box); float z = box - (Tablet ? 48 : 28); Ink.Pic(UiArt.Item(it.Gives), Color.white, midX + (midW - z) / 2, top + (box - z) / 2, z, z);
            float y = top + box + 12; Ink.Word(NameOf(it), big, true, Tone.White, midX, y, midW + 8, 24); y += 26; Fold(T("desc." + it.Gives), fine, midW, lines); float step = Tablet ? 20 : 16; for (int i = 0; i < lines.Count && y + step <= H; i++, y += step) Ink.Word(lines[i], fine, false, Tone.Soft, midX, y, midW + 4, step);

            // 右：使う物
            Ink.Word(T("craft.uses"), size, true, Tone.White, rightX, top - 4, rightW, 24); var p = parts.Pool; float row = Tablet ? 68 : 52, q = Tablet ? 48 : 36; y = Fade;
            foreach (var c in it.Parts)
            {
                p.Pic((Sprite)null, Tone.Light(0.2f), 0, y, rightW, 1); if (c.Item != null) p.Pic(UiArt.Item(c.Item), Tone.Light(c.Met ? 1 : 0.5f), 0, y + (row - q) / 2, q, q); else p.Pic("icon/" + c.Icon, c.Met ? Tone.White : Tone.Amber, (q - 24) / 2, y + row / 2 - 12, 24, 24);
                float right = rightW; if (c.Kept) { p.Pic(c.Met ? "icon/check" : "icon/warn", c.Met ? Tone.White : Tone.Amber, rightW - 20, y + row / 2 - 10, 20, 20); right -= 28; } else right -= p.Word(c.Have + " / " + c.Need, size, true, c.Met ? Tone.White : Tone.Amber, rightW - 72, y, 72, row, TextAnchor.MiddleRight) + 8;
                float tx = q + 12, ty = y + row / 2; string name = c.Item != null ? Words.Get("item." + c.Item) : T(c.Word); bool note = c.Kept && c.Item != null; p.Word(name, size, false, Tone.White, tx, note ? ty - 19 : ty - 12, right - tx, note ? 20 : 24); if (note) p.Word(T("craft.kept"), fine, false, Tone.Soft, tx, ty + 1, right - tx, 16); y += row;
            }
            p.Pic((Sprite)null, Tone.Light(0.2f), 0, y, rightW, 1); parts.Total = y + 1;

            bool busy = Run.Doing.Busy; float by = Tablet ? Mathf.Min(H - 48, parts.View.y + Mathf.Min(parts.Total, parts.View.height) + 52) : H - 48, ny = by - 28; string say = it.Why != null && !busy ? T(it.Why) : string.Format(T(it.Loud ? "craft.time_loud" : "craft.time"), Mathf.CeilToInt(it.Seconds)); float nx = rightX;
            if (it.Why != null && !busy) { Ink.Pic("icon/warn", Tone.Amber, nx, ny + 2, 16, 16); nx += 22; } else if (it.Loud) { Ink.Pic("icon/noise", Tone.Soft, nx, ny + 2, 16, 16); nx += 22; } Ink.Word(say, fine, false, it.Why != null && !busy ? Tone.Amber : Tone.Soft, nx, ny, rightX + rightW - nx, 20);
            if (busy)
            {
                Ink.Pic("frame/ring_10", Tone.Light(0.5f), rightX, by, rightW, 48); float bw = 24 + UiKit.Wide(T("body.stop"), 13, true); Bar(Ink, rightX + 16, by + 22, rightW - bw - 32, Run.Doing.Progress, Color.white); Ink.Word(T("body.stop"), 13, true, Tone.White, rightX + rightW - bw, by, bw - 8, 48, TextAnchor.MiddleCenter);
                Taps.Add(new Tap { Id = "stop", R = new Rect(rightX, by, rightW, 48), Do = () => { if (since >= Steady) Run.Doing.Cancel(); Dirty = true; } });
            }
            else
            {
                Ink.Pic(it.Ready ? "frame/round_10" : "frame/ring_10", Tone.Light(it.Ready ? 0.92f : 0.2f), rightX, by, rightW, 48); Ink.Word(T("craft.make"), size, true, it.Ready ? Tone.Ink : Tone.Light(0.38f), rightX, by, rightW, 48, TextAnchor.MiddleCenter); Taps.Add(new Tap { Id = "go", R = new Rect(rightX, by, rightW, 48), On = it.Ready, Do = () => Begin(it) });
            }
        }

        /// <summary>何から作るか。入りきらない時は、入る分だけ書く。</summary>
        static string From(CraftItem i, int size, float room)
        {
            string all = null; foreach (var c in i.Parts) { if (c.Item == null || c.Kept) continue; string next = Words.Get("item." + c.Item); if (all != null) next = all + (Words.Current == Language.Japanese ? "・" : ", ") + next; if (all != null && UiKit.Wide(next, size, false) > room) break; all = next; }
            return all ?? T(i.Word);
        }
        static string NameOf(CraftItem i) => Words.Get("item." + i.Gives);
        void Begin(CraftItem i) { making = NameOf(i); toldFor = 0; if (Hud.Bench.Begin(i)) since = 0; else making = null; look = 0; Dirty = true; }

        void DrawList(int size, int fine)
        {
            var p = list.Pool; float y = Fade, row = Tablet ? 64 : 48, q = Tablet ? 48 : 36;
            foreach (var i in items)
            {
                string id = i.Id; bool on = id == chosen; float dim = i.Ready ? 1 : on ? 0.8f : 0.55f; if (on) { p.Pic("frame/round_10", Tone.Light(0.1f), 0, y, listW, row); if (!PadMode) p.Pic("frame/ring_10", Tone.White, 0, y, listW, row); }
                p.Pic(UiArt.Item(i.Gives), Tone.Light(dim), 8, y + (row - q) / 2, q, q); float tx = 8 + q + 8, right = listW - 12; if (i.Count > 1) right -= p.Word("×" + i.Count, size, false, Tone.Light(0.7f * dim), listW - 52, y, 40, row, TextAnchor.MiddleRight) + 6;
                p.Word(NameOf(i), size, on, Tone.Light(0.95f * dim), tx, y + row / 2 - 19, right - tx, 20); p.Word(From(i, fine, right - tx), fine, false, Tone.Light(0.66f * dim), tx, y + row / 2 + 1, right - tx, 16);
                Taps.Add(new Tap { Id = "make." + id, R = new Rect(0, y, listW, row), Scroll = list, Do = () => Pick(id) }); y += row + 4;
            }
            list.Total = y;
        }
    }
}
