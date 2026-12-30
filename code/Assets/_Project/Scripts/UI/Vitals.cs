using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>ハートの中身が体力、左の弧が水分、右の弧が満腹。値が見た目に出る分だけ変わった時に描き直す。</summary>
    public sealed class VitalGauge
    {
        public readonly RectTransform Root;
        readonly Image heart;
        const float HeartY = 36 - 5;       // 絵の中のハートは上寄りに描かれている。見た目の重心を円の中心に合わせる
        readonly Arc water, food;
        int shown = -1;

        sealed class Arc
        {
            readonly Image fill, mark; readonly RectTransform cap; readonly Image capImage; readonly string art; readonly bool right; readonly string icon;
            int last = -1;
            public Arc(Transform root, string which, string icon, bool right, Color tone)
            {
                this.right = right; this.icon = icon; art = "gauge/arc_" + which;
                UiKit.Picture(which + " track", root, art + "_track", Tone.Light(0.24f)).At(36, 36, 72, 72);
                fill = UiKit.Picture(which, root, art, tone).At(36, 36, 72, 72).Round(Image.Origin360.Bottom, !right);
                capImage = UiKit.Picture(which + " cap", root, "gauge/arc_cap", tone); cap = capImage.rectTransform; cap.sizeDelta = Vector2.one * 12;
                // 弧の下の端（125度）に印を置く。減ると中身の少ない絵に替わる
                Vector2 p = Point(125);
                mark = UiKit.Picture(which + " mark", root, "icon/" + icon, tone).At(p.x, p.y, 15, 15);
            }
            Vector2 Point(float degrees) { float a = degrees * Mathf.Deg2Rad, x = 30 * Mathf.Cos(a), y = -30 * Mathf.Sin(a); return new Vector2(36 + (right ? -x : x), 36 + y); }
            public void Set(float v)
            {
                int q = Mathf.RoundToInt(v * 2); if (q == last) return; last = q;
                fill.fillAmount = UiArt.Fill(art, v / 100); 
                cap.anchoredPosition = Point(150 + 112 * Mathf.Clamp01(v / 100));
                string want = "icon/" + (icon == "water" && v < 45 ? "thirst" : icon == "food" && v < 45 ? "hungry" : icon);
                var s = UiArt.Get(want); if (mark.sprite != s) mark.sprite = s;
            }
        }

        public VitalGauge(Transform parent)
        {
            Root = UiKit.Box("Vital", parent); Root.sizeDelta = Vector2.one * 72; Root.Split();
            UiKit.Picture("base", Root, "gauge/base", Tone.Glass(0.64f)).At(36, 36, 72, 72);
            water = new Arc(Root, "water", "water", false, Tone.Water); food = new Arc(Root, "food", "food", true, Tone.Food);
            heart = UiKit.Picture("health", Root, "gauge/heart_fill", Tone.Health).At(36, HeartY, 72, 72).Upward();
            UiKit.Picture("health line", Root, "gauge/heart_line", Tone.Health).At(36, HeartY, 72, 72);
        }

        public void Set(float health, float water, float food)
        {
            this.water.Set(water); this.food.Set(food);
            int q = Mathf.RoundToInt(health * 2); if (q == shown) return; shown = q;
            heart.fillAmount = UiArt.Fill("gauge/heart_fill", health / 100);
        }
    }

    /// <summary>体の異変。病名は出さず、見て分かることだけを印にする。</summary>
    public struct Sign { public string Icon; public bool Heavy, Worse; }

    public static class Signs
    {
        /// <summary>重い順に並べる。coldFalling は、体温が下がり続けている時に true。</summary>
        public static void Read(Survivor b, bool coldFalling, List<Sign> to)
        {
            to.Clear();
            var s = b.Symptoms;
            bool broken = false, loose = false;
            foreach (var r in b.Regions) if (r.Broken) { broken = true; if (!r.Splinted) loose = true; }
            bool freezing = b.Temperature < 35.5f;
            void Add(string icon, bool heavy, bool worse = false) => to.Add(new Sign { Icon = icon, Heavy = heavy, Worse = worse });
            if (b.OpenWounds > 0) Add("blood", true, true);
            if (loose) Add("bone", true);
            if ((s & Symptom.Vomiting) != 0) Add("vomit", true);
            if (freezing && b.Temperature < 34) Add("cold", true, coldFalling);
            if ((s & Symptom.PaleSight) != 0 && b.Blood < 40) Add("pale", true, b.OpenWounds > 0);
            if (broken && !loose) Add("bone", false);
            if ((s & Symptom.Fever) != 0) Add("fever", false);
            if ((s & Symptom.Cough) != 0) Add("cough", false);
            if ((s & Symptom.Shivering) != 0) Add("shiver", false);
            if (b.Temperature >= 34 && b.Temperature < 36.2f) Add("cold", false, coldFalling);
            if ((s & Symptom.BlurredSight) != 0) Add("blur", false);
            if ((s & Symptom.PaleSight) != 0 && b.Blood >= 40) Add("pale", false, b.OpenWounds > 0);
            if (b.DirtyDressings > 0) Add("taint", false);
            if (b.Wetness > 0.4f) Add("wet", false);
        }
    }

    public sealed class SignRow
    {
        const int Most = 5;
        public readonly RectTransform Root;
        readonly Image[] disc = new Image[Most], ring = new Image[Most], icon = new Image[Most], worse = new Image[Most];
        readonly Image moreDisc; readonly Text more;
        readonly List<Sign> now = new List<Sign>(14), before = new List<Sign>(14);
        float lastTemperature = Survivor.NormalTemperature, wait; bool falling, drawn, leftward;

        public SignRow(Transform parent)
        {
            Root = UiKit.Box("Signs", parent).Pivot(0, 0.5f); Root.sizeDelta = new Vector2(256, 60); Root.Split();
            for (int i = 0; i < Most; i++)
            {
                disc[i] = UiKit.Picture("disc", Root, "frame/circle", Tone.Red); ring[i] = UiKit.Picture("ring", Root, "frame/circle_line2", Tone.Amber);
                icon[i] = UiKit.Picture("icon", Root, "icon/blood", Tone.White); worse[i] = UiKit.Picture("worse", Root, "frame/worse", Tone.White);
            }
            moreDisc = UiKit.Picture("more disc", Root, "frame/circle", Tone.Glass(0.62f)); more = UiKit.Label("more", Root, 13, true, Tone.White, TextAnchor.MiddleCenter);
        }

        /// <summary>左利きの配置では、右端から左へ並べる。</summary>
        public void Flow(bool toLeft) { leftward = toLeft; drawn = false; }

        public void Tick(Survivor b, float dt)
        {
            wait -= dt; if (wait > 0 && drawn) return; wait = 0.2f;
            if (Mathf.Abs(b.Temperature - lastTemperature) > 0.02f) { falling = b.Temperature < lastTemperature; lastTemperature = b.Temperature; }
            Signs.Read(b, falling, now);
            bool same = drawn && now.Count == before.Count;
            for (int i = 0; same && i < now.Count; i++) same = now[i].Icon == before[i].Icon && now[i].Heavy == before[i].Heavy && now[i].Worse == before[i].Worse;
            if (same) return;
            drawn = true; before.Clear(); before.AddRange(now);
            for (int i = 0; i < Most; i++)
            {
                bool on = i < now.Count; disc[i].enabled = ring[i].enabled = icon[i].enabled = on; worse[i].enabled = on && now[i].Worse;
                if (!on) continue;
                var s = now[i]; float x = X(i);
                disc[i].At(x, 30, 36, 36).color = s.Heavy ? Tone.Red : Tone.Glass(0.62f); ring[i].At(x, 30, 36, 36).enabled = !s.Heavy;
                icon[i].At(x, 30, 24, 24); icon[i].sprite = UiArt.Get("icon/" + s.Icon); icon[i].color = s.Heavy ? Tone.Ink : Tone.Amber; worse[i].At(x, 7, 14, 12);
            }
            bool extra = now.Count > Most; moreDisc.enabled = more.enabled = extra;
            if (extra) { moreDisc.At(X(Most), 30, 36, 36); more.At(X(Most), 30, 36, 20).text = "+" + (now.Count - Most); }
        }
        float X(int i) => leftward ? 256 - 18 - i * 44 : 18 + i * 44;
    }
}
