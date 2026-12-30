using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.UI
{
    /// <summary>
    /// コントローラーの割り当て。操作を選び、使いたいボタンを押すと決まる。元の操作とは入れ替わり、どの操作も無くならない。
    /// 一時停止のボタンは変えられない。待っている間に押すと、やめる。
    /// </summary>
    public sealed class BindScreen : UiPanel
    {
        static readonly Act[] order = { Act.Attack, Act.Aim, Act.Reload, Act.Sprint, Act.Crouch, Act.Vault, Act.Interact, Act.Pack, Act.Treat, Act.Torch, Act.PreviousWeapon, Act.NextWeapon };
        ControlSettings edit; Act? waiting; bool ready, hush, linked; string message; bool alarm; float left;
        /// <summary>試験用。入れると、本物のコントローラーの代わりに使う。</summary>
        public Func<PadButton, bool> Fake;
        public Act? Waiting => waiting;
        public string Message => message;

        bool Linked => Fake != null || Gamepad.current != null;
        bool Down(PadButton b) => Fake != null ? Fake(b) : Gamepad.current != null && GamepadReader.Down(Gamepad.current, b);
        protected override bool PadBusy => waiting != null || hush;
        protected override string First => "act." + Act.Attack;
        protected override void Opened() { edit = SettingsScreen.Copy(Run.Controls); waiting = null; hush = false; message = null; left = 0; linked = Linked; }
        protected override void Layout() { }
        protected override void Back() { if (waiting != null) { Cancel(); return; } Close(); }
        void Cancel() { waiting = null; hush = true; Dirty = true; }
        void Say(string s, bool bad = false) { message = s; alarm = bad; left = 4; Dirty = true; }

        protected override void Tick(float dt)
        {
            if (left > 0 && (left -= dt) <= 0) { message = null; Dirty = true; }
            if (linked != Linked) { linked = Linked; waiting = null; Dirty = true; }
            PadButton? hit = null; for (var b = PadButton.South; b <= PadButton.Options; b++) if (Down(b)) { hit = b; break; }
            if (hit == null) { ready = true; hush = false; return; }
            if (waiting == null || !ready) return;       // 決定を押したままの指を、割り当てのボタンと取り違えない
            ready = false; if (hit == PadButton.Menu) { Cancel(); return; } Put(hit.Value, waiting.Value); waiting = null; hush = true;
        }

        void Put(PadButton b, Act act)
        {
            var map = edit.Pad; var before = map[b]; int old = Array.IndexOf(map.Acts, act); if (before == act || !map.Assign(b, act)) { Dirty = true; return; }
            if (old >= 0 && old != (int)b && map.Acts[old] == act) map.Acts[old] = Act.None;      // 空いていたボタンへ移した時は、元のボタンを空ける
            Run.ApplyControls(SettingsScreen.Copy(edit)); bool swapped = before != Act.None && old >= 0 && map.Acts[old] == before; Say(string.Format(T(swapped ? "bind.swapped" : "bind.done"), T("act." + (swapped ? before : act))));
        }

        protected override void Draw()
        {
            float head = Tablet ? 48 : 44; Title(T("bind.title"), head); float rw = 56 + UiKit.Wide(T("bind.reset"), 13, false), rx = W - rw - (PadMode ? UiKit.Wide(T("pack.close"), 13, false) + 52 : 56);
            Button(Ink, "reset", rx, head / 2 - 22, "undo", T("bind.reset"), false, waiting == null, () => { edit.Pad = new PadMap(); Run.ApplyControls(SettingsScreen.Copy(edit)); message = null; Dirty = true; });
            float gap = Tablet ? 64 : Small ? 20 : 32, w = (Mathf.Min(W, 1040) - gap) / 2, x0 = (W - w * 2 - gap) / 2, top = head + (Tablet ? 40 : 4), row = Tablet ? 64 : 46; int size = Tablet ? 15 : 13;
            for (int i = 0; i < order.Length; i++)
            {
                var act = order[i]; float x = x0 + i / 6 * (w + gap), y = top + i % 6 * row; bool on = waiting == act; if (i % 6 > 0) Ink.Pic((Sprite)null, Tone.Light(0.2f), x, y, w, 1); if (on) { Ink.Pic("frame/round_10", Tone.Light(0.16f), x, y + 1, w, row - 2); Ink.Pic("frame/ring_10", Color.white, x, y + 1, w, row - 2); }
                Ink.Pic(Hud.IconOf(act), Tone.White, x + 10, y + row / 2 - 11, 22, 22); float right = x + w - 10;
                if (on) { float k = UiKit.Wide(T("bind.press"), 13, true) + 6; Ink.Word(T("bind.press"), 13, true, Tone.White, right - k, y, k, row, TextAnchor.MiddleRight); right -= k; }
                else for (int b = 15; b >= 0; b--) if (edit.Pad.Acts[b] == act) { Ink.Pic(Hud.Glyph((PadButton)b), Tone.Light(linked ? 1 : 0.6f), right - 28, y + row / 2 - 14, 28, 28); right -= 34; }
                Ink.Word(T("act." + act), size, on, Tone.White, x + 42, y, right - x - 46, row); Taps.Add(new Tap { Id = "act." + act, R = new Rect(x, y + row / 2 - 22, w, 44), Do = () => Pick(act) });
            }
            float fy = Mathf.Min(H - 28, top + 6 * row + (Tablet ? 24 : 6));
            if (waiting != null) { Ink.Pic(Hud.Glyph(PadButton.Menu), Color.white, x0 + 6, fy, 28, 28); Ink.Word(T("bind.cancel"), 13, false, Tone.White, x0 + 42, fy, W - x0 - 42, 28); }
            else if (message != null || !linked) { bool warn = alarm && message != null || !linked; Ink.Pic(warn ? "icon/warn" : "icon/check", warn ? Tone.Amber : Tone.White, x0 + 10, fy + 4, 20, 20); Ink.Word(message ?? T("bind.none"), 13, true, warn ? Tone.Amber : Tone.White, x0 + 42, fy, W - x0 - 42, 28); }
            else Ink.Word(T("bind.fixed"), Tablet ? 13 : 11, false, Tone.Soft, x0 + 10, fy, W - x0 - 10, 28);
        }

        void Pick(Act act) { if (!Linked) { Say(T("bind.none"), true); return; } waiting = waiting == act ? null : act; ready = false; message = null; Dirty = true; }
    }
}
