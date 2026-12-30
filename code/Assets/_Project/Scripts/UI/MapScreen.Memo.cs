using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>文字の入力。端末の文字盤を開き、終わりを待つ。試験では差し替える。</summary>
    public interface ITyping { string Text { get; } bool Done { get; } bool Stopped { get; } void Close(); }

    /// <summary>端末の文字盤。入力の欄と「完了」は端末が出す。</summary>
    public sealed class DeviceTyping : ITyping
    {
        readonly TouchScreenKeyboard board;
        DeviceTyping(TouchScreenKeyboard b) => board = b;
        /// <summary>文字盤が無い所では null。変換の途中で切れないよう、長さはここでは縛らない。</summary>
        public static ITyping Open(string text, string hint) => TouchScreenKeyboard.isSupported ? new DeviceTyping(TouchScreenKeyboard.Open(text, TouchScreenKeyboardType.Default, false, false, false, false, hint)) : null;
        public string Text => board.text;
        public bool Done => board.status == TouchScreenKeyboard.Status.Done;
        public bool Stopped => board.status is TouchScreenKeyboard.Status.Canceled or TouchScreenKeyboard.Status.LostFocus;
        public void Close() => board.active = false;
    }

    /// <summary>
    /// 地図の印に書く短いメモ。印を押すと、そばに札が出て、書く・消すを選べる。
    /// 文字は紙に鉛筆で書いたように見せ、込み合って重なる物は出さない（広げるか、印を押せば読める）。
    /// </summary>
    public sealed partial class MapScreen
    {
        public const int MemoMost = 20;
        MapMark open; ITyping typing; readonly List<Text> memos = new List<Text>(); readonly List<Rect> taken = new List<Rect>(); RectTransform memoLayer; static Font memoFont;
        /// <summary>試験用。文字盤の代わり。</summary>
        public System.Func<string, string, ITyping> Keys = DeviceTyping.Open;
        public MapMark OpenMark => open;
        public bool Typing => typing != null;

        MapMark Near(Vector2 w) { MapMark near = null; float best = 22 / Scale; foreach (var m in Marks) { float d = Vector2.Distance(new Vector2(m.X, m.Z), w); if (d < best) { best = d; near = m; } } return near; }
        void CloseMark() { open = null; if (typing != null) { typing.Close(); typing = null; } Dirty = true; }

        void WriteMemo()
        {
            if (open == null || typing != null) return; typing = Keys(open.Memo ?? "", string.Format(T("map.memo_hint"), MemoMost)); if (typing == null) { note = "map.no_keys"; noteLeft = 3; } Dirty = true;
        }
        void EraseMark() { if (open == null || typing != null) return; Marks.Remove(open); CloseMark(); Run.Game.Save(); }

        void TickMemo()
        {
            if (open != null && !Marks.Contains(open)) CloseMark(); if (typing == null) return;
            if (typing.Done) { open.Memo = Neat(typing.Text); typing = null; Dirty = true; Run.Game.Save(); } else if (typing.Stopped) { typing = null; Dirty = true; }
        }

        /// <summary>改行や見えない字を除き、前後の空きを取り、20字までにする。絵文字や濁点の組は途中で切らない。</summary>
        public static string Neat(string s)
        {
            if (string.IsNullOrEmpty(s)) return ""; var b = new StringBuilder(); foreach (char k in s) if (!char.IsControl(k)) b.Append(k); else if (k is '\n' or '\t') b.Append(' ');
            s = b.ToString().Trim(); var at = StringInfo.ParseCombiningCharacters(s); return at.Length <= MemoMost ? s : s.Substring(0, at[MemoMost]).TrimEnd();
        }

        // ---- 見た目

        /// <summary>手紙と地名の書体は、使う字だけに絞ってある。自分で書く字は何が来るか分からないので、端末の書体を使う。</summary>
        static Font MemoFont => memoFont != null ? memoFont : memoFont = UiKit.Pick("HiraMaruProN-W4", "Hiragino Maru Gothic ProN", "HiraginoSans-W3", "Hiragino Sans");

        Text Label(int i)
        {
            while (memos.Count <= i) { var t = UiKit.Label("memo", memoLayer, 12, false, pencil, TextAnchor.MiddleLeft); InkHand.Map.Apply(t, 12); t.font = MemoFont; t.color = pencil; t.supportRichText = false; t.lineSpacing = 1; memos.Add(t); }
            return memos[i];
        }

        /// <summary>2行に折る。空きか句読点が真ん中の近くにあれば、そこで切る。</summary>
        static string Halve(string s)
        {
            var at = StringInfo.ParseCombiningCharacters(s); if (at.Length < 6) return s; int best = at.Length / 2 + at.Length % 2; float least = 3.5f;
            for (int i = 2; i < at.Length - 1; i++) { char k = s[at[i] - 1]; float d = Mathf.Abs(i - at.Length / 2f); if ((k is ' ' or '、' or '。') && d < least) { least = d; best = i; } } return s.Substring(0, at[best]).TrimEnd() + "\n" + s.Substring(at[best]).TrimStart();
        }

        void DrawMemos()
        {
            taken.Clear(); foreach (var t in written) if (t.enabled) { var p = t.rectTransform.anchoredPosition; taken.Add(new Rect(p.x - t.preferredWidth / 2, -p.y - t.fontSize * 0.6f, t.preferredWidth, t.fontSize * 1.2f)); }
            float z = 20 + 4 * zoom; foreach (var m in Marks) { var at = ToPaper(m.X, m.Z); taken.Add(new Rect(at.x - z / 2 + 2, at.y - z / 2 + 2, z - 4, z - 4)); }
            // 紙に書いた字なので、地図の枠の内側（見えている所）だけに置く
            var mid = ToPaper(0, 0); float half = side * zoom * Printed / 2 - 4; var inner = Rect.MinMaxRect(Mathf.Max(50, mid.x - half), Mathf.Max(2, mid.y - half), Mathf.Min(W - 4, mid.x + half), Mathf.Min(H - 2, mid.y + half));
            int n = 0, size = UiKit.Size(Tablet ? 14 : 12); foreach (var m in Marks)
            {
                if (string.IsNullOrEmpty(m.Memo) || m == open) continue; var at = ToPaper(m.X, m.Z); if (at.x < -z || at.x > W + z || at.y < 0 || at.y > H) continue;
                var t = Label(n); t.enabled = true; t.fontSize = size; bool put = false;
                for (int rows = 1; rows <= 2 && !put; rows++)
                {
                t.text = rows == 1 ? m.Memo : Halve(m.Memo); float w = t.preferredWidth, h = size * 1.3f * rows;
                foreach (var r in new[] { new Rect(at.x + z / 2 + 2, at.y - h / 2, w, h), new Rect(at.x - z / 2 - 2 - w, at.y - h / 2, w, h), new Rect(at.x - w / 2, at.y + z / 2 + 1, w, h), new Rect(at.x - w / 2, at.y - z / 2 - h - 1, w, h) })
                {
                    if (r.x < inner.x || r.xMax > inner.xMax || r.y < inner.y || r.yMax > inner.yMax || taken.Exists(k => k.Overlaps(r))) continue; taken.Add(r); Place(t.rectTransform, new Rect(r.x, r.y, w + 4, h)); t.rectTransform.localRotation = Quaternion.Euler(0, 0, ((m.X * 7 + m.Z * 3) % 17) / 17 * 1.4f); put = true; break;
                }
                }
                if (put) n++; else Off(t);
            }
            for (int i = n; i < memos.Count; i++) Off(memos[i]);
        }

        /// <summary>押した印の札。書いてあることと、書く・消す。</summary>
        void DrawCard()
        {
            if (open == null) return; var at = ToPaper(open.X, open.Z); bool has = !string.IsNullOrEmpty(open.Memo); string text = has ? open.Memo : T("map.memo_none"), write = T(has ? "map.memo_edit" : "map.memo_write"), erase = T("map.erase");
            float ww = 46 + UiKit.Wide(write, 13, true) + 14, ew = 46 + UiKit.Wide(erase, 13, false) + 14, w = Mathf.Max(ww + ew + 8, memoWide(text)) + 24, h = 96, x = Mathf.Clamp(at.x - w / 2, 52, W - w - 52), y = at.y - h - 22; if (y < 0) y = Mathf.Min(at.y + 22, H - h);
            Hide(new Rect(x, y, w, h)); tools.Pic("frame/round_12", Tone.Glass(0.9f), x, y, w, h); float ring = 34; tools.Pic("frame/circle_line2", Color.white, at.x - ring / 2, at.y - ring / 2, ring, ring);
            var l = Card(); l.enabled = true; l.text = text; l.color = has ? Tone.White : Tone.Soft; Place(l.rectTransform, new Rect(x + 12, y + 8, w - 24 + 2, 28)); float by = y + 44;
            void One(string id, float bx, float bw, string pic, string pad, string word, bool main, System.Action act)
            {
                tools.Pic("frame/round_10", Tone.Light(main ? 0.92f : 0.12f), bx, by, bw, 44); var c = main ? Tone.Ink : Tone.White; if (PadMode) tools.Pic("pad/" + pad, main ? Tone.Ink : Color.white, bx + 11, by + 9, 26, 26); else tools.Pic("icon/" + pic, c, bx + 13, by + 11, 22, 22);
                tools.Word(word, 13, main, c, bx + 44, by, bw - 48, 44); if (!PadMode) Taps.Add(new Tap { Id = id, R = new Rect(bx, by, bw, 44), Do = act });
            }
            One("memo", x + 12, ww, "memo", "bd", write, true, WriteMemo); One("erase", x + w - 12 - ew, ew, "close", "bu", erase, false, EraseMark); if (!PadMode) Taps.Add(new Tap { Id = "card.memo", R = new Rect(x, y, w, h), Do = () => { } });
            float memoWide(string s) { var t = Card(); t.text = s; return t.preferredWidth + 4; }
        }
        Text cardText;
        Text Card() { if (cardText == null) { cardText = UiKit.Label("card memo", tools_, 15, true, Tone.White); cardText.supportRichText = false; cardText.fontSize = UiKit.Size(15); } return cardText; }
    }
}
