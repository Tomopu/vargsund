using UnityEngine;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 開始画面と一時停止。世界の上に重ね、左に項目を並べる。開いている間は体・時計・感染者が進まない。
    /// 続きがある時に新しく始める場合は、今の生存者が終わることを先に確かめる。
    /// </summary>
    public sealed class MenuScreen : UiPanel
    {
        bool pause, asking;
        /// <summary>始める時の種。試験では固定する。</summary>
        public System.Func<int> Seed = () => unchecked((int)System.DateTime.UtcNow.Ticks);
        public bool Asking => asking;
        public bool Pausing => pause;
        /// <summary>起動の時に用意された新しい生存者で、まだ1度も始めていない。</summary>
        bool fresh;

        public void ShowStart() { pause = false; fresh = !Run.Game.Continued; Open(); }
        public void ShowPause() { pause = true; fresh = false; Open(); }
        protected override bool CanOpen => Run.Game.Life != null;
        protected override bool CanClose => pause;
        protected override void Opened() => asking = false;
        protected override void Back() { if (asking) Ask(false); else if (pause) Close(); }
        protected override string First => asking ? "no" : "go";
        void Ask(bool on) { asking = on; Dirty = true; }
        protected override void Layout() { }

        /// <summary>左を濃く、右へ薄く。右側には世界がそのまま見える。</summary>
        protected override void Backdrop(Rect all)
        {
            var p = Layer("Back"); p.Begin(); p.Pic((Sprite)null, Tone.Glass(0.36f), all.x, all.y, all.width, all.height);
            const float over = 32;      // 絵の縁の薄い所が見えないよう、画面の外まで広げる
            float w = Mathf.Min(all.width * 0.86f, Tablet ? 980 : 740) + over, h = all.height + over * 2; p.Pic("frame/fade_down", Tone.Glass(0.94f), all.x - over + w / 2 - h / 2, all.y - over + h / 2 - w / 2, h, w, -90); p.End();
        }

        protected override void Draw()
        {
            float x = Tablet ? 24 : 12, y = Tablet ? H * 0.14f : 0; int big = Tablet ? 48 : 34;
            if (pause) { Ink.Word(T("menu.paused"), Tablet ? 28 : 22, true, Tone.White, x, y, W * 0.5f, 36); y += Tablet ? 64 : 48; }
            else { Name(x, y, big); y += big + (Tablet ? 56 : 16); }
            if (asking) { DrawAsk(x, y); return; }

            var life = Run.Game.Life; float w = Tablet ? 360 : 288;
            string who = fresh ? null : string.Format(T("menu.who"), life.Number, RecordScreen.Span(life.Body.SecondsAlive, Run.Game.DayMinutes * 60));
            Row("go", pause ? "menu.resume" : fresh ? "menu.begin" : "menu.continue", "play", who, true, Close);
            if (!fresh) Row("new", "menu.new", "shore", null, false, () => Ask(true));
            if (RecordScreen.Any(Run.Game)) Row("records", "rec.title", "book", null, false, () => Go(Hud.Records, Hud.Records.ShowAll));
            Row("guide", "guide.title", "move", null, false, () => Go(Hud.Guide, Hud.Guide.Open));
            Row("settings", "set.title", "gear", null, false, () => Go(Hud.Settings, Hud.Settings.Open));

            void Row(string id, string word, string icon, string more, bool main, System.Action act)
            {
                float h = more != null ? 56 : 44; if (main) { Ink.Pic("frame/round_12", Tone.Light(0.14f), x - 12, y, w, h); Ink.Pic("frame/ring_12", Tone.Light(0.9f), x - 12, y, w, h); }
                Ink.Pic("icon/" + icon, Tone.White, x, y + h / 2 - 11, 22, 22); int size = Tablet ? 17 : 15;
                Ink.Word(T(word), size, main, Tone.White, x + 34, more != null ? y + 8 : y, w - 58, more != null ? 22 : h); if (more != null) Ink.Word(more, Tablet ? 13 : 11, false, Tone.Light(0.86f), x + 34, y + 30, w - 58, 18);
                Taps.Add(new Tap { Id = id, R = new Rect(x - 12, y, w, h), Do = act }); y += h + (Tablet ? 12 : 4);
            }
        }

        /// <summary>題字。字間を少し空ける。</summary>
        void Name(float x, float y, int size)
        { foreach (char c in "VARGSUND") { string s = c.ToString(); float w = UiKit.Wide(s, size, true) - 2; Ink.Word(s, size, true, Tone.White, x, y, w + 2, size + 8); x += w + size * 0.08f; } }

        void DrawAsk(float x, float y)
        {
            var life = Run.Game.Life; float w = Mathf.Min(W - x, Tablet ? 460 : 380); int size = Tablet ? 15 : 13;
            Ink.Word(T("menu.ask"), Tablet ? 20 : 17, true, Tone.White, x, y, w, 28); y += 32;
            Ink.Word(string.Format(T("menu.who"), life.Number, RecordScreen.Span(life.Body.SecondsAlive, Run.Game.DayMinutes * 60)), size, false, Tone.Light(0.86f), x, y, w, 24); y += 32;
            foreach (var k in new[] { "menu.ask_more", "menu.ask_keep" }) { Ink.Word(T(k), size, false, Tone.White, x, y, w, 24); y += 24; }
            y += 20; float a = Button(Ink, "no", x, y, null, T("menu.no"), true, true, () => Ask(false));
            Button(Ink, "yes", x + a + 12, y, "shore", T("menu.yes"), false, true, () => { int seed = Seed(); Hud.Pass(() => { Close(); Run.Game.StartOver(seed); }); });
        }

        void Go(UiPanel to, System.Action open) { bool p = pause, f = fresh; Go(to, open, () => { pause = p; fresh = f; Open(); }); }
    }
}
