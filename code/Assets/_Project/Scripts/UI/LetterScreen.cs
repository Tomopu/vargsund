using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>拾った紙を読む。全文を1枚の紙に収める。紙の大きさと字の大きさは、文章の量に合わせて手紙ごとに決まる。世界は止めない。×・紙の外・戻るで閉じる。</summary>
    public sealed class LetterScreen : UiPanel
    {
        static readonly Color ink = new Color(0.115f, 0.105f, 0.095f, 1);
        static Texture2D sheet; Letter letter; Rect paper; RectTransform page; RawImage pic; UiPool marks; Text title; InkLine rule; readonly List<Text> written = new List<Text>();
        /// <summary>選んだ字の大きさ（pt）と、一番小さくしても紙に入らなかったか。</summary>
        public int Fitted { get; private set; } public int Finest => Smallest(new List<Piece>(Pieces(letter)), Fitted); public bool Over { get; private set; } public Rect Paper => paper;
        public Letter Now => letter;

        public void Show(Letter l) { if (l == null) return; letter = l; if (IsOpen) Dirty = true; else Open(); }
        protected override bool CanOpen => letter != null;
        protected override void Closed() => Run.Rest.Close();
        protected override string First => "none";
        protected override void Rehearse() { var was = letter; letter = Letters.All[0]; base.Rehearse(); letter = was; }
        protected override void Backdrop(Rect all) { var p = Layer("Back"); p.Begin(); p.Pic((Sprite)null, Tone.Glass(0.62f), all.x, all.y, all.width, all.height); p.End(); }

        static Font hand;
        /// <summary>紙の字は明朝。画面の部品の字と見分けがつく。</summary>
        public static Font Hand => hand != null ? hand : hand = UiKit.Pick("HiraMinProN-W3", "Hiragino Mincho ProN W3", "Hiragino Mincho ProN", "Hiragino Mincho Pro", "Times New Roman");

        protected override void Layout()
        {
            if (sheet == null) sheet = Resources.Load<Texture2D>("letter_paper");
            pic = UiKit.Box("Paper", Page).gameObject.AddComponent<RawImage>(); pic.texture = sheet; pic.color = new Color(0.90f, 0.90f, 0.90f, 1); pic.raycastTarget = false; pic.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -6);
            marks = Layer("Marks"); page = UiKit.Box("Words", Page); Place(page, new Rect(0, 0, W, H)); page.Split(); title = Write(page, Tablet ? 24 : 17); title.alignment = TextAnchor.MiddleLeft;
            written.Clear(); rule = UiKit.Box("Rule", page).gameObject.AddComponent<InkLine>(); rule.raycastTarget = false;
        }
        static Text Write(Transform to, int size) { var t = UiKit.Label("ink", to, size, false, ink, TextAnchor.UpperLeft); t.font = Hand; t.horizontalOverflow = HorizontalWrapMode.Wrap; return t; }

        /// <summary>1つの書き込み。Gap・In は文字の大きさに対する割合、Dark は濃さ、Tilt は紙に対する傾き（度）。</summary>
        struct Piece { public string Text; public InkHand Hand; public float Gap, In, Size, Dark, Tilt, Rise, Lean; }
        static readonly InkHand[] board = { InkHand.Marker, InkHand.Pencil, InkHand.Ball, InkHand.Angry };

        /// <summary>
        /// 手紙を、書き手・書いた日ごとに分ける。伝言板は「・」だけの行で人が替わり、貼り紙と指示書は（ から後ろが別の人。日記は日ごとに濃さと傾きが違う。
        /// 文章そのものは変えない。
        /// </summary>
        static List<Piece> Pieces(Letter l)
        {
            var o = new List<Piece>(); var (hand, other) = InkHand.Of(l.Id); string all = l.Body; Piece Of(string text, InkHand h) => new Piece { Text = text, Hand = h, Size = 1, Dark = 1 };
            if (l.Id == "checkpoint")
            {
                var parts = Regex.Split(all, @"\n*^・$\n*", RegexOptions.Multiline); for (int i = 0; i < parts.Length; i++) { int k = Mathf.Min(i, 3); var p = Of(parts[i].Trim('\n'), board[k]); p.Gap = i == 0 ? 0 : 1.5f; p.In = new[] { 0, 1.2f, 2.4f, 0.4f }[k]; p.Tilt = new[] { 0.3f, -0.9f, 0.7f, 1.3f }[k]; p.Size = k == 3 ? 1.12f : 1; o.Add(p); } return o;
            }
            if (l.Id is "sawmill" or "lighthouse" or "cabin")
            {
                // 日記：空の行で日が替わる。日ごとに、濃さ・傾き・字の大きさ・書き出しの位置が少し違う
                int n = 0; foreach (var day in all.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries)) { int q = n * 37 + l.Id[0]; float V(int k) => Mathf.PerlinNoise(q * 0.713f + k * 3.1f, 0.37f) * 2 - 1; var p = Of(day, hand); p.Gap = n++ == 0 ? 0 : 0.85f; p.Dark = 0.88f + 0.16f * V(1); p.Rise = V(2) * 0.030f; p.Lean = V(3) * 0.10f; p.Tilt = V(4) * 0.5f; p.Size = 1 + V(5) * 0.04f; p.In = (V(6) + 1) * 0.25f; o.Add(p); } return o;
            }
            if (other != null) { int cut = all.IndexOf(Words.Current == Language.Japanese ? '（' : '('); if (cut > 0) { o.Add(Of(all.Substring(0, cut).TrimEnd('\n'), hand)); var p = Of(all.Substring(cut), other); p.Gap = 1.5f; p.In = 0.6f; p.Tilt = 0.6f; p.Size = 1.05f; o.Add(p); return o; } }
            if (l.Id is "village" or "clinic") { int cut = all.LastIndexOf("\n\n"); o.Add(Of(all.Substring(0, cut), hand)); var p = Of(all.Substring(cut + 2), hand); p.Gap = 0.9f; p.In = 99; p.Size = 1.12f; o.Add(p); return o; }      // 名前は、少し離して右寄りに
            o.Add(Of(all, hand)); return o;
        }
        /// <summary>空いた行は、1行分まるごとではなく、手で書いた時くらいの間にする。</summary>
        static IEnumerable<Piece> Paragraphs(List<Piece> all)
        {
            foreach (var p in all) { bool first = true; foreach (var t in p.Text.Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries)) { var q = p; q.Text = t; if (!first) q.Gap = 0.5f; first = false; yield return q; } }
        }
        const string NotFirst = "。、」』）！？ー・ぁぃぅぇぉっゃゅょァィゥェォッャュョ";
        static readonly Dictionary<(Font, int, char), float> wides = new Dictionary<(Font, int, char), float>();
        /// <summary>
        /// 手で書いた時のように折る。右端は行ごとに少しずつ違い、日本語は「。」や小さい字が行の頭に来ないように、英語は語の切れ目で折る。
        /// </summary>
        static string Fold(Text t, string s, float wide, int seed)
        {
            float Of(char c) { var k = (t.font, t.fontSize, c); if (wides.TryGetValue(k, out float v)) return v; var g = t.GetGenerationSettings(Vector2.zero); v = (t.cachedTextGeneratorForLayout.GetPreferredWidth("|" + c + "|", g) - t.cachedTextGeneratorForLayout.GetPreferredWidth("||", g)) / t.pixelsPerUnit; return wides[k] = v; }
            bool words = Words.Current == Language.English, neat = t.GetComponent<InkText>().Hand.Turn < 1; int row = 0; float Room() => wide * (1 - (neat ? 0.02f : 0.11f) * Mathf.PerlinNoise(seed * 0.37f + row * 1.73f, 4.2f)); var o = new System.Text.StringBuilder(); float x = 0, room = Room(); int start = 0;
            // 段の終わりの1〜3文字だけが次の行へ落ちる時は、紙の端まで使って同じ行に収める
            bool Tail(int i) { int e = s.IndexOf('\n', i); if (e < 0) e = s.Length; if (words || e - i > 3) return false; float w = x; for (int k = i; k < e; k++) w += Of(s[k]); return w <= wide; }
            // それでも3文字以下（英語は短い1語）だけの行が残る時は、前の行の終わりを少し送る
            int head = 0; void Even()
            {
                int last = o.Length - 1; while (last >= head && o[last] != '\n') last--; if (last <= head) return; int tail = o.Length - last - 1, prev = last - 1; while (prev >= head && o[prev] != '\n') prev--; prev++;
                if (words) { if (tail > 5) return; for (int k = last + 1; k < o.Length; k++) if (o[k] == ' ') return; int gap = last - 1; while (gap > prev && o[gap] != ' ') gap--; if (gap > prev) { o[last] = ' '; o[gap] = '\n'; } return; }
                if (tail > 3) return; int cut = last - (5 - tail); while (cut > prev + 1 && NotFirst.IndexOf(o[cut]) >= 0) cut--; if (cut > prev) { o.Remove(last, 1); o.Insert(cut, '\n'); }
            }
            for (int at = 0; at < s.Length; at++)
            {
                char c = s[at];
                if (c == '\n') { Even(); o.Append(c); x = 0; start = head = o.Length; row++; room = Room(); continue; } float a = Of(c);
                if (x + a > room && o.Length > start && !(words && c == ' ') && !Tail(at))
                {
                    int cut = o.Length; bool space = false; if (words) { while (cut > start && o[cut - 1] != ' ') cut--; if (cut == start) cut = o.Length; else space = true; } else if (NotFirst.IndexOf(c) >= 0) { cut--; while (cut > start + 1 && NotFirst.IndexOf(o[cut]) >= 0) cut--; }
                    x = 0; for (int k = cut; k < o.Length; k++) x += Of(o[k]); if (space) { o[cut - 1] = '\n'; start = cut; } else { o.Insert(cut, '\n'); start = cut + 1; } row++; room = Room();
                }
                o.Append(c); x += a;
            }
            Even(); return o.ToString();
        }
        /// <summary>紙の左右・下の余白と、題の帯の高さ。</summary>
        float Side => Tablet ? 44 : 22; float Foot => Tablet ? 36 : 14; float Head => Tablet ? 88 : 46;
        /// <summary>小さい字ほど、にじみとかすれを弱めて、つぶれないようにする。</summary>
        static float Calm(int size) => Mathf.Lerp(0.45f, 1, Mathf.InverseLerp(10, 18, size));
        /// <summary>紙の縦横比の好み。書いた紙が手紙ごとに違う。</summary>
        static float Shape(string id) => id switch { "village" => 1.05f, "clinic" => 1.15f, "camp" => 0.95f, "village2" => 1.0f, "tarn" => 0.85f, "cabin" => 1.5f, "lighthouse" => 1.6f, "sawmill" => 1.6f, "beach" => 1.45f, _ => 1.7f };

        /// <summary>行の送りを、書体によらず字の大きさから決める。小さい字ほど少し詰める。</summary>
        void Pitch(Text t) { var k = (t.font, t.fontSize, 1f); if (!rows.TryGetValue(k, out var v)) { t.lineSpacing = 1; t.text = "あA"; float one = t.preferredHeight; t.text = "あA\nあA"; v = rows[k] = new Vector2(one, t.preferredHeight - one); } t.lineSpacing = t.fontSize * Mathf.Lerp(1.34f, 1.5f, Mathf.InverseLerp(11, 18, t.fontSize)) / v.y; }
        /// <summary>紙の上で一番小さい字の大きさ。</summary>
        static int Smallest(List<Piece> all, int size) { int o = 99; foreach (var p in all) o = Mathf.Min(o, Mathf.RoundToInt(Mathf.RoundToInt(size * p.Size) * p.Hand.Size)); return o; }

        struct Note { public Piece P; public string Text; public Rect At; }
        Text Line(int i) { while (written.Count <= i) written.Add(Write(page, 15)); return written[i]; }
        readonly Dictionary<(Font, int, float), Vector2> rows = new Dictionary<(Font, int, float), Vector2>();
        float Tall(Text t, string s) { var k = (t.font, t.fontSize, t.lineSpacing); if (!rows.TryGetValue(k, out var v)) { t.text = "あA"; float one = t.preferredHeight; t.text = "あA\nあA"; v = rows[k] = new Vector2(one, t.preferredHeight - one); } int n = 0; foreach (char c in s) if (c == '\n') n++; return Mathf.Ceil(v.x + v.y * n) + 1; }

        /// <summary>字の大きさ size・幅 w で並べた時の置き場所。戻り値は全体の高さ。</summary>
        float Arrange(List<Piece> all, int size, float w, List<Note> to)
        {
            to.Clear(); bool board = letter.Id == "checkpoint", book = letter.Id is "sawmill" or "lighthouse" or "cabin"; float y = 0; var foot = new float[2]; int n = 0;
            foreach (var p in all)
            {
                var t = Line(n); p.Hand.Apply(t, Mathf.RoundToInt(size * p.Size), Calm(Mathf.RoundToInt(size * p.Hand.Size))); Pitch(t); n++; float x = Mathf.Min(p.In * size, w * 0.74f), wide = (book ? w * 0.475f : w) - x; int col = 0;
                // 伝言板：4人の書き込みを、紙の左右に散らす
                if (board) { int k = Mathf.Min(n - 1, 3); col = k % 2; x = new[] { 0, 0.575f, 0.05f, 0.535f }[k] * w; wide = new[] { 0.52f, 0.42f, 0.42f, 0.46f }[k] * w; y = foot[col] + (k == 1 ? 0.9f : k < 2 ? 0 : 1.5f) * size; } else y += p.Gap * size;
                string s = Fold(t, p.Text, wide - 2, n * 57 + letter.Id.Length); float h = Tall(t, s); to.Add(new Note { P = p, Text = s, At = new Rect(x, y, wide, h) }); y += h; foot[col] = y;
            }
            if (book && to.Count > 1)
            {
                // 日記：開いた手帳のように、前の日を左、続きを右のページに書く。左右の高さが近くなる所で分ける
                int cut = 1; float least = float.MaxValue; for (int i = 1; i < to.Count; i++) { float left = to[i - 1].At.yMax, right = y - to[i].At.y; if (Mathf.Max(left, right) < least) { least = Mathf.Max(left, right); cut = i; } }
                float top = to[cut].At.y; for (int i = cut; i < to.Count; i++) { var q = to[i]; q.At.x += w * 0.525f; q.At.y -= top; to[i] = q; } return least;
            }
            return board ? Mathf.Max(foot[0], foot[1]) + size * 0.4f : y;
        }

        readonly List<Note> best = new List<Note>(), trial = new List<Note>();
        /// <summary>一番大きく読める字を選び、その中で、その手紙らしい形の紙にする。</summary>
        void Fit()
        {
            var all = new List<Piece>(Paragraphs(Pieces(letter))); int most = Tablet ? 25 : 17, least = Tablet ? 16 : 11, last = most; float widest = Mathf.Min(W - 104, Tablet ? 940 : 640), narrow = Mathf.Min(widest, Tablet ? 460 : 300), room = H - Head - Foot, shape = Shape(letter.Id); best.Clear(); Over = false;
            for (int size = most; Smallest(all, size) >= least; size--)
            {
                last = size;                 float score = float.MaxValue; for (int i = 0; i <= 12; i++)
                {
                    float w = Mathf.Lerp(narrow, widest, i / 12f), h = Arrange(all, size, w - Side * 2, trial); if (h > room) continue; float tall = Mathf.Max(h + Head + Foot, Tablet ? 380 : 220), off = Mathf.Abs(Mathf.Log(w / tall / shape));
                    if (off < score) { score = off; best.Clear(); best.AddRange(trial); paper = new Rect(Mathf.Round((W - w) / 2), Mathf.Round((H - tall) / 2), Mathf.Round(w), Mathf.Round(tall)); }
                }
                if (best.Count > 0) { Fitted = size; return; }
            }
            Over = true; Fitted = last; Arrange(all, last, widest - Side * 2, best); paper = new Rect((W - widest) / 2, 0, widest, H);
        }

        protected override void Draw()
        {
            if (letter == null) return; Fit(); var hand = InkHand.Of(letter.Id).main; int head = Tablet ? 24 : 17; float x0 = paper.x + Side, y0 = paper.y + Head, w = paper.width - Side * 2; Place(pic.rectTransform, paper);
            hand.Apply(title, head); title.text = letter.Title; title.rectTransform.sizeDelta = new Vector2(w, 40); float th = Mathf.Max(Tablet ? 40 : 26, Mathf.Ceil(title.preferredHeight) + 2), mid = paper.y + (Tablet ? 48 : 25); Place(title.rectTransform, new Rect(x0, mid - th / 2, w, th)); int n = 0;
            foreach (var q in best)
            {
                var t = Line(n++); var p = q.P; t.enabled = true; p.Hand.Apply(t, Mathf.RoundToInt(Fitted * p.Size), Calm(Mathf.RoundToInt(Fitted * p.Hand.Size))); Pitch(t); var k = t.GetComponent<InkText>(); k.Salt = n * 131; k.Rise = p.Rise; k.Lean = p.Lean; var c = p.Hand.Color; c.a *= p.Dark; t.color = c; t.text = q.Text; Place(t.rectTransform, new Rect(x0 + q.At.x, y0 + q.At.y, q.At.width, q.At.height)); t.rectTransform.localRotation = Quaternion.Euler(0, 0, p.Tilt);
            }
            for (int i = n; i < written.Count; i++) written[i].enabled = false; rule.material = hand.Material; rule.color = hand.Color; rule.Seed = letter.Id.Length * 7 + letter.Id[0]; rule.Thick = Tablet ? 2 : 1.5f; Place(rule.rectTransform, new Rect(x0, y0 - (Tablet ? 18 : 11), w, 10)); rule.SetVerticesDirty();
            // 閉じるは、いつも紙の外の右上。字に重ならない
            var x = new Rect(paper.xMax + 8, paper.y, 44, 44); marks.Begin(); if (PadMode) marks.Pic("pad/br", Color.white, x.center.x - 14, x.center.y - 14, 28, 28); else { marks.Pic("icon/close", Color.white, x.center.x - 11, x.center.y - 11, 22, 22); Taps.Add(new Tap { Id = "close", R = x, Do = Close }); } marks.End();
            Taps.Add(new Tap { Id = "card", R = paper, On = false, Scroll = null }); Taps.Add(new Tap { Id = "card.outside", R = new Rect(-PageOrigin.x, -200, W + PageOrigin.x * 2 + 200, H + 400), Do = Close });
        }
        /// <summary>1枚で全部見えるので、上下で送る物も選ぶ物も無い。</summary>
        protected override bool Steer(Vector2 way) => true;
    }
}
