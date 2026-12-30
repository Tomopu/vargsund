using UnityEngine;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>眠っている間の画面。まぶたの分だけ暗くし、時刻・進み・起きるボタンだけを出す。目が覚めたら、操作はすぐ戻る。</summary>
    public sealed class SleepScreen : UiPanel
    {
        Image dark; CanvasGroup rest; Image arc; int minute = -1, step = -1; float shown = -1;
        bool Asleep => Run.Rest != null && Run.Rest.Asleep;
        protected override bool CanOpen => Run.Game.Life != null;
        protected override bool CanClose => false;
        protected override bool Audible => false;
        protected override void Opened() { minute = step = -1; shown = -1; }
        protected override void Back() => Wake();
        protected override string First => "wake";
        void Wake() => Run.Doing.Cancel();
        protected override bool PadBusy => !Asleep;

        protected override void Backdrop(Rect all) { dark = UiKit.Box("Dark", Page).gameObject.AddComponent<Image>(); dark.raycastTarget = false; dark.color = Color.clear; Place(dark.rectTransform, all); }
        protected override void Layout()
        {
            rest = ((RectTransform)Page.Find("Ink")).Group(); float z = Tablet ? 96 : 72; var r = UiKit.Box("Arc", Page.Find("Ink")); r.Split(); Place(r, new Rect(W / 2 - z / 2, H * 0.24f - z / 2, z, z));
            arc = UiKit.Picture("fill", r, "frame/circle_line2", Tone.White).Stretch().Round(Image.Origin360.Top, true); arc.fillAmount = 0; arc.preserveAspect = true; shown = step = -1;      // 作り直した時は、濃さと進みも当て直す
        }

        protected override void Tick(float dt)
        {
            float e = Run.Rest.Eyelids; if (!Asleep && e <= 0.001f || Run.Game.Life == null) { Close(); return; }
            if (e != shown) { shown = e; float k = e * e * (3 - 2 * e); dark.color = new Color(0, 0, 0, k); rest.alpha = Mathf.Clamp01((e - 0.55f) / 0.45f); }
            int m = Mathf.FloorToInt(Run.Game.Life.ClockHours * 60) / 5; if (m != minute) { minute = m; Dirty = true; }      // 5分きざみ。速く進むので、1分ごとでは読めない
            int q = Mathf.RoundToInt(Run.Doing.Progress * 240); if (Asleep && q != step) { step = q; arc.fillAmount = q / 240f; }
        }

        /// <summary>時刻。日本語は「午前6:20」、英語は「6:20 AM」。</summary>
        public static string Clock(float hours)
        {
            int m = Mathf.FloorToInt(Mathf.Repeat(hours, 24) * 60) / 5 * 5, h = m / 60; m %= 60; int t = h % 12 == 0 ? 12 : h % 12; bool am = h < 12;
            return Words.Current == Language.Japanese ? $"{(am ? "午前" : "午後")}{h % 12}:{m:00}" : $"{t}:{m:00} {(am ? "AM" : "PM")}";
        }

        protected override void Draw()
        {
            if (Run.Game.Life == null) return; float z = Tablet ? 96 : 72, y = H * 0.24f; Ink.Pic("frame/circle_line2", Tone.Light(0.2f), W / 2 - z / 2, y - z / 2, z, z); Ink.Pic("icon/rest", Tone.White, W / 2 - z * 0.24f, y - z * 0.24f, z * 0.48f, z * 0.48f);
            int size = Tablet ? 52 : 38; Ink.Word(Clock(Run.Game.Life.ClockHours), size, false, Tone.White, 0, y + z / 2 + 16, W, size + 12, TextAnchor.MiddleCenter);
            string word = T("sleep.wake"); float w = 32 + UiKit.Wide(word, 13, false); Button(Ink, "wake", (W - w) / 2, y + z / 2 + size + (Tablet ? 72 : 52), null, word, false, Asleep, Wake);
        }
    }
}
