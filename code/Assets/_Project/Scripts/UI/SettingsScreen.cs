using System;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.UI
{
    /// <summary>設定。変えたその場で効き、端末に残る。実際に効く項目だけを並べる。</summary>
    public sealed class SettingsScreen : SlidePanel
    {
        int tab; float head, left, wide; UiScroll list; ControlSettings edit; bool changed;
        public bool Controls => tab == 1;

        protected override void Opened() { tab = 0; again = false; edit = Copy(Run.Controls); changed = false; }
        protected override void Closed() { Commit(); UserSettings.Save(); }
        protected override string First => "tab." + tabs[tab];
        static readonly string[] tabs = { "general", "controls", "comfort" };
        public static ControlSettings Copy(ControlSettings c) { var o = new ControlSettings(); if (c != null) JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(c), o); o.Repair(); return o; }

        /// <summary>配置や割り当てから戻った時は、「操作」の側を出す。</summary>
        public void OpenControls() { Open(); tab = 1; Dirty = true; }
        /// <summary>操作の設定は写しを変え、指を離した時にまとめて渡す。</summary>
        void Commit() { if (!changed) return; changed = false; Run.ApplyControls(Copy(edit)); }
        void Edit(Action a) { a(); changed = true; Commit(); Dirty = true; }

        protected override void Layout()
        {
            head = Tablet ? 48 : 44; wide = Tablet ? Mathf.Min(W, 760) : W - 12; left = Tablet ? (W - wide) / 2 : 0; float top = head + (Tablet ? 32 : 8);
            list = Scroller(new Rect(left, top, wide, H - top));
        }

        protected override void Draw()
        {
            Title(T("set.title"), head); ClearSlides(); float x = Mathf.Max(left, UiKit.Wide(T("set.title"), Tablet ? 17 : 15, true) + 24);
            for (int i = 0; i < tabs.Length; i++) { int k = i; string word = T("set." + tabs[i]); float w = Mathf.Max(Small ? 72 : 88, UiKit.Wide(word, 13, true) + (Small ? 24 : 32)); Cell(Ink, "tab." + tabs[i], new Rect(x, head / 2 - 22, w, 44), word, tab == i, () => { tab = k; list.Offset = 0; Dirty = true; }, null); x += w + 4; }
            if (tab == 1) DrawControls(); else if (tab == 2) DrawComfort(); else DrawGeneral();
        }

        float y; bool firstRow;
        float RowH => Tablet ? 72 : Small ? 48 : 50;
        const float Edge = 6;      // 送る区画の端はぼかすので、先頭と末尾を少し空ける

        void DrawGeneral()
        {
            y = Edge; firstRow = true;
            Choice("language", "set.language", new[] { "日本語", "English" }, Words.Current == Language.Japanese ? 0 : 1, i => { LanguageChoice.Choose(i == 0 ? Language.Japanese : Language.English); Dirty = true; });
            Slider("volume", "set.volume", () => UserSettings.Volume, v => UserSettings.Volume = v, v => Mathf.RoundToInt(v * 100) + "%");
            Choice("quality", "set.quality", new[] { T("set.auto"), T("set.low"), T("set.mid"), T("set.high") }, UserSettings.Quality, i => { UserSettings.Quality = i; Dirty = true; });
            Choice("haptics", "set.haptics", new[] { T("set.off"), T("set.on") }, Vargsund.App.Haptics.On ? 1 : 0, i => { Vargsund.App.Haptics.On = i == 1; Dirty = true; });
            Choice("hints", "set.hints", new[] { T("set.off"), T("set.on") }, Hints.On ? 1 : 0, i => { Hints.On = i == 1; Dirty = true; });
            Label("set.again", wide - 160); { float bw = UiKit.Wide(T(again ? "set.again_done" : "set.again_do"), 13, false) + 32; Button(list.Pool, "again", wide - bw, y + RowH / 2 - 22, null, T(again ? "set.again_done" : "set.again_do"), false, !again, () => { Hints.Again(); again = true; Dirty = true; }, list); y += RowH; }
            Label("cred.title", wide - 120); { float bw = UiKit.Wide(T("cred.open"), 13, false) + 32; Button(list.Pool, "credits", wide - bw, y + RowH / 2 - 22, null, T("cred.open"), false, true, () => Go(Hud.Credits, Hud.Credits.Open, Open), list); y += RowH; }
            list.Total = y + Edge;
        }
        bool again;

        void DrawComfort()
        {
            y = Edge; firstRow = true; string[] onOff = { T("set.off"), T("set.on") };
            Choice("text", "set.text", new[] { T("set.normal"), T("set.large") }, UserSettings.LargeText ? 1 : 0, i => { UserSettings.LargeText = i == 1; Hud.RebuildAll(); });
            Choice("shake", "set.shake", new[] { T("set.off"), T("set.weak"), T("set.normal") }, UserSettings.Shake, i => { UserSettings.Shake = i; Dirty = true; });
            Choice("hearing", "set.hearing", onOff, UserSettings.Hearing ? 1 : 0, i => { UserSettings.Hearing = i == 1; Dirty = true; });
            list.Pool.Word(T("set.hearing_more"), 11, false, Tone.Soft, 0, y - 6, wide, 28); list.Total = y + 28 + Edge;
        }

        void DrawControls()
        {
            y = Edge; firstRow = true; var c = edit; string[] onOff = { T("set.off"), T("set.on") }, way = { T("set.hold"), T("set.toggle") };
            Link("layout", "lay.title", "move", () => Go(Hud.Layout, Hud.Layout.Open, OpenControls)); Link("bind", "bind.title", "pad", () => Go(Hud.Bind, Hud.Bind.Open, OpenControls));
            Slider("look", "set.look", () => ToSlide(c.TouchSpeed), v => { c.TouchSpeed = FromSlide(v); changed = true; }, v => FromSlide(v).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "×");
            Slider("look_pad", "set.look_pad", () => ToSlide(c.PadSpeed), v => { c.PadSpeed = FromSlide(v); changed = true; }, v => FromSlide(v).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "×");
            Choice("leftfire", "set.leftfire", onOff, UserSettings.LeftFire ? 1 : 0, i => Edit(() => { UserSettings.LeftFire = i == 1; TouchPlan.Prepare(c, Tablet, Screen.SafePoints); }));
            Choice("invert", "set.invert", onOff, c.InvertY ? 1 : 0, i => Edit(() => c.InvertY = i == 1));
            Choice("aim", "set.aim", way, c.HoldToAim ? 0 : 1, i => Edit(() => c.HoldToAim = i == 0));
            Choice("sprint", "set.sprint", way, c.HoldToSprint ? 0 : 1, i => Edit(() => c.HoldToSprint = i == 0));
            list.Total = y + Edge;
        }

        // 0.2〜3 倍。真ん中が 1 倍になるように曲げる
        static float ToSlide(float v) => v <= 1 ? (v - 0.2f) / 0.8f * 0.5f : 0.5f + (v - 1) / 2 * 0.5f;
        static float FromSlide(float v) => Mathf.Round((v <= 0.5f ? 0.2f + v * 2 * 0.8f : 1 + (v - 0.5f) * 2 * 2) * 10) / 10;

        // ---- 行の部品

        void Label(string word, float room) { if (!firstRow) list.Pool.Pic((Sprite)null, Tone.Light(0.2f), 0, y, wide, 1); firstRow = false; list.Pool.Word(T(word), Tablet ? 15 : 13, false, Tone.White, 0, y, room, RowH); }

        void Cell(UiPool p, string id, Rect r, string word, bool on, Action act, UiScroll within)
        {
            p.Pic("frame/round_10", Tone.Light(on ? 0.92f : 0.1f), r.x, r.y, r.width, r.height); p.Word(word, 13, on, on ? Tone.Ink : Tone.White, r.x + 4, r.y, r.width - 8, r.height, TextAnchor.MiddleCenter);
            Taps.Add(new Tap { Id = id, R = r, Do = act, Scroll = within });
        }

        /// <summary>別の画面へ進む行。</summary>
        void Link(string id, string word, string icon, Action act)
        {
            Label(word, wide - 40); list.Pool.Pic("icon/next", Tone.White, wide - 24, y + RowH / 2 - 10, 20, 20);
            Taps.Add(new Tap { Id = id, R = new Rect(0, y + RowH / 2 - 22, wide, 44), Do = act, Scroll = list }); y += RowH;
        }

        void Choice(string id, string word, string[] names, int now, Action<int> pick)
        {
            float w = 60; foreach (var n in names) w = Mathf.Max(w, UiKit.Wide(n, 13, true) + (Small ? 24 : 28)); float all = names.Length * (w + 4) - 4, x = wide - all; Label(word, x - 12);
            for (int i = 0; i < names.Length; i++) { int k = i; Cell(list.Pool, id + "." + i, new Rect(x + i * (w + 4), y + RowH / 2 - 22, w, 44), names[i], i == now, () => pick(k), list); } y += RowH;
        }

        void Slider(string id, string word, Func<float> get, Action<float> set, Func<float, string> show)
        {
            float w = Tablet ? 320 : Small ? 200 : 240, x = wide - w; Label(word, x - 64); list.Pool.Word(show(Mathf.Clamp01(get())), 13, false, Tone.Soft, x - 56, y, 48, RowH, TextAnchor.MiddleRight);
            Slide(list.Pool, id, new Rect(x, y + RowH / 2 - 22, w, 44), get, set, list); y += RowH;
        }
        protected override void Settled() => Commit();

    }
}
