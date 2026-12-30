using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 素材の作者。表記が要る素材（CC BY・MIT・書体）は、作品名・作者・元の頁・ライセンス・変えた点を必ず出す。元の記録は docs/CREDITS.md と credits-*.md。
    /// ライセンスの全文は、素材に付いてきたファイルをそのまま読み込んで出す。
    /// </summary>
    public sealed class CreditsScreen : UiPanel
    {
        /// <summary>1点。Text はライセンス全文のファイル（Resources/licenses）。無ければ空。</summary>
        public sealed class Entry
        {
            public string Name, Author, Link, License, LicenseLink, Text; (string ja, string en) use;
            public Entry(string name, string author, string link, string license, string licenseLink, string text, (string, string) use) { Name = name; Author = author; Link = link; License = license; LicenseLink = licenseLink; Text = text; this.use = use; }
            public string Use => Words.Current == Language.Japanese ? use.ja : use.en;
        }
        const string By = "CC BY 4.0", ByLink = "creativecommons.org/licenses/by/4.0", Zero = "CC0 1.0", ZeroLink = "creativecommons.org/publicdomain/zero/1.0";
        public static readonly (string title, Entry[] all)[] Groups =
        {
            ("cred.birds", new[]
            {
                new Entry("Crow", "zixisun02 (zixisun51)", "sketchfab.com/3d-models/crow-45a169ef98804f06a9b7a4af1a04d6f9", By, ByLink, "", ("止まるカラス。面を減らし、首と脚の動きを足した。", "The standing crow. Simplified, with neck and leg motion added.")),
                new Entry("seagull v1", "Julian Johnson-Mortimer (FreddyFoxFreddy)", "sketchfab.com/3d-models/seagull-v1-f3fa166ff6bd4ffe8133f6f6eed74d64", By, ByLink, "", ("飛ぶカモメと飛ぶカラス。面を減らして形と色を変え、羽ばたきを足した。", "The flying gull and crow. Simplified, reshaped and recoloured, with wing beats added.")),
                new Entry("Seagull", "Bwinji Shamutete (MangyMedusa)", "sketchfab.com/3d-models/seagull-dd79fddb754f47caa3145e7d184e3e58", By, ByLink, "", ("立つカモメ。面を減らし、羽の模様を描き足し、首と脚の動きを足した。", "The standing gull. Simplified, with painted feathers and neck and leg motion added.")),
            }),
            ("cred.people", new[]
            {
                new Entry("Microsoft Rocketbox Avatar Library", "Copyright (c) Microsoft Corporation", "github.com/microsoft/Microsoft-Rocketbox", "MIT License", "", "rocketbox", ("人物と感染者の体と、歩きなどの動き。体つき・顔・服・動きを変えた。", "Bodies of people and infected, and walking and other motions. Build, faces, clothes and motions were changed.")),
            }),
            ("cred.fonts", new[]
            {
                new Entry("Klee One", "The Klee Project Authors (Fontworks)", "github.com/fontworks-fonts/Klee", "SIL Open Font License 1.1", "", "klee", ("手紙と地図の手書きの字。使う字だけに絞った。", "Handwriting in letters and on the map. Reduced to the characters in use.")),
                new Entry("Zen Kurenaido", "The Zen Kurenaido Project Authors", "github.com/googlefonts/zen-kurenaido", "SIL Open Font License 1.1", "", "kurenaido", ("手紙の、別の書き手の字。使う字だけに絞った。", "Another hand in the letters. Reduced to the characters in use.")),
                new Entry("Special Elite", "Brian J. Bonislawsky (Astigmatic)", "fonts.google.com/specimen/Special+Elite", "Apache License 2.0", "", "elite", ("英語のタイプ打ちの紙。", "Typewritten papers in English.")),
            }),
            ("cred.free", new[]
            {
                new Entry("Poly Haven", "Poly Haven", "polyhaven.com", Zero, ZeroLink, "", ("家具・樽・木箱・岩・草・苗木、地面と樹皮の画像。", "Furniture, barrels, crates, rocks, grass, saplings, ground and bark textures.")),
                new Entry("The Free Firearm Sound Library", "Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney", "opengameart.org/content/the-free-firearm-sound-library", Zero, ZeroLink, "", ("銃声。", "Gunshots.")),
            }),
        };

        UiScroll list; readonly List<Text> lines = new List<Text>(); int used; float y, wide, back; Entry reading;
        public Entry Reading => reading;
        protected override bool CanOpen => true;
        protected override void Opened() { reading = null; back = 0; }
        /// <summary>全文を読んでいる時の「戻る」は、一覧へ戻る。</summary>
        protected override void Back() { if (reading == null) { Close(); return; } reading = null; list.Offset = back; Dirty = true; }
        void Read(Entry e) { back = list.Offset; reading = e; list.Offset = 0; Dirty = true; }

        protected override void Layout() { wide = Tablet ? Mathf.Min(W - 12, 760) : W - 12; float top = Tablet ? 72 : 52; list = Scroller(new Rect(Tablet ? (W - wide) / 2 : 0, top, wide, H - top)); lines.Clear(); }

        /// <summary>幅で折り返す文。</summary>
        void Say(string s, int size, bool strong, Color c, float gap)
        {
            if (used == lines.Count) { var n = UiKit.Label("line", list.Content, size, false, c, TextAnchor.UpperLeft); n.horizontalOverflow = HorizontalWrapMode.Wrap; n.verticalOverflow = VerticalWrapMode.Overflow; lines.Add(n); }
            var t = lines[used++]; t.enabled = true; t.font = strong ? UiKit.Bold : UiKit.Regular; t.fontSize = UiKit.Size(size); t.color = c; t.text = s; t.rectTransform.sizeDelta = new Vector2(wide, 10); float h = Mathf.Ceil(t.preferredHeight) + 2; Place(t.rectTransform, new Rect(0, y, wide, h)); y += h + gap;
        }

        protected override void Draw()
        {
            Title(reading == null ? T("cred.title") : reading.Name, 44); used = 0; y = 8; if (reading == null) DrawList(); else DrawText(); for (int i = used; i < lines.Count; i++) lines[i].enabled = false; list.Total = y + 12;
        }

        void DrawList()
        {
            int big = Tablet ? 15 : 14, small = Tablet ? 13 : 12;
            foreach (var (title, all) in Groups)
            {
                Say(T(title), big + 1, true, Tone.White, 8);
                foreach (var e in all)
                {
                    list.Pool.Pic((Sprite)null, Tone.Light(0.2f), 0, y, wide, 1); y += 10; Say(e.Name, big, true, Tone.White, 2); Say(e.Author, small, false, Tone.White, 2); Say(e.Use, small, false, Tone.Soft, 2); Say(e.Link, small, false, Tone.Soft, 2); Say(e.LicenseLink == "" ? e.License : e.License + "　" + e.LicenseLink, small, false, Tone.Soft, 8);
                    if (e.Text != "") { var k = e; Button(list.Pool, "text." + e.Text, 0, y, null, T("cred.text"), near == "text." + e.Text, true, () => Read(k), list); y += 44 + 10; }
                }
                y += 18;
            }
            Say(T("cred.rest"), small, false, Tone.Soft, 0);
        }

        void DrawText()
        {
            var file = Resources.Load<TextAsset>("licenses/" + reading.Text); if (file == null) { Say("—", 13, false, Tone.Soft, 0); return; }
            foreach (var part in file.text.Replace("\r", "").Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries)) Say(part.Trim('\n'), Tablet ? 13 : 12, false, Tone.White, 10);
        }
        string near;
        /// <summary>コントローラーで決定した時に開く「全文を読む」。見えている中で、真ん中に一番近い物。</summary>
        protected override void Tick(float dt)
        {
            string now = null; if (PadMode && reading == null) { float least = 1e9f; foreach (var t in Taps) if (t.Id.StartsWith("text.")) { var q = Seen(t); float d = Mathf.Abs(q.center.y - list.View.center.y); if (q.y >= list.View.y && q.yMax <= list.View.yMax && d < least) { least = d; now = t.Id; } } }
            if (now != near) { near = now; Dirty = true; }
        }
        protected override string First => "none";
        /// <summary>文を読む画面なので、上下は送るのに使う。押せる所が見えていれば、それを選ぶ。</summary>
        protected override bool Steer(Vector2 way)
        {
            if (way.y == 0) return true; list.To(list.Offset + way.y * 72); return true;
        }
        protected override bool Pressed(PadButton b)
        {
            if (b != PadButton.South || reading != null) return false; Taps.Find(t => t.Id == near)?.Do(); return true;
        }
    }
}
