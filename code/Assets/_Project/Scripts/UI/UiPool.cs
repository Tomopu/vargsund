using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Vargsund.UI
{
    /// <summary>並べ直しのたびに部品を作らず、使い回す。文字は必ず絵の手前に出る。位置は左上から、下向きが正。</summary>
    public sealed class UiPool
    {
        readonly RectTransform under, over; readonly List<Image> images = new List<Image>(); readonly List<Text> texts = new List<Text>(); int i, t;

        public UiPool(Transform root) { under = Layer("pictures", root); over = Layer("words", root); }
        static RectTransform Layer(string n, Transform p) { var r = UiKit.Box(n, p); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.sizeDelta = Vector2.zero; return r; }

        public void Begin() { i = t = 0; }
        public void End() { for (int k = i; k < images.Count; k++) if (images[k].enabled) images[k].enabled = false; for (int k = t; k < texts.Count; k++) if (texts[k].enabled) texts[k].enabled = false; }

        static void Put(RectTransform r, float x, float y, float w, float h) { r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(x + w / 2, -y - h / 2); r.sizeDelta = new Vector2(w, h); }

        public Image Pic(Sprite s, Color c, float x, float y, float w, float h, float turn = 0)
        {
            if (i == images.Count) { var n = UiKit.Box("p", under).gameObject.AddComponent<Image>(); n.raycastTarget = false; images.Add(n); }
            if (s != null) { float tall = UiArt.Tall(s); if (tall != 1) { y += (h - w * tall) / 2; h = w * tall; } }      // 横長の品物の絵は、幅に合わせて縦を縮める
            var m = images[i++]; m.enabled = true; m.sprite = s; m.color = c; m.type = s != null && s.border.x > 0 ? Image.Type.Sliced : Image.Type.Simple;
            Put(m.rectTransform, x, y, w, h); m.rectTransform.localRotation = turn == 0 ? Quaternion.identity : Quaternion.Euler(0, 0, turn); m.rectTransform.localScale = Vector3.one; return m;
        }
        public Image Pic(string art, Color c, float x, float y, float w, float h, float turn = 0) => Pic(art == null ? null : UiArt.Get(art), c, x, y, w, h, turn);

        /// <summary>幅が足りない時は、末尾を「…」にする。戻り値は使った幅。</summary>
        public float Word(string s, int size, bool strong, Color c, float x, float y, float w, float h, TextAnchor align = TextAnchor.MiddleLeft, bool shade = false)
        {
            if (t == texts.Count) { var n = UiKit.Label("t", over, size, strong, c); n.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.8f); texts.Add(n); }
            var m = texts[t++]; m.enabled = true; m.font = strong ? UiKit.Bold : UiKit.Regular; m.fontSize = UiKit.Size(size); m.color = c; m.alignment = align; m.text = s; m.GetComponent<Shadow>().enabled = shade;
            float wide = m.preferredWidth; if (wide > w + 0.5f && m.fontSize > size) { m.fontSize = size; wide = m.preferredWidth; }      // 大きくして入らない所だけ、標準の大きさに戻す
            if (wide > w + 0.5f) { int n = s.Length; while (n > 1 && wide > w) { m.text = s.Substring(0, --n).TrimEnd() + "…"; wide = m.preferredWidth; } }
            Put(m.rectTransform, x, y, w, h); return Mathf.Min(w, Mathf.Ceil(wide));
        }

        /// <summary>細い線。</summary>
        public void Line(Vector2 a, Vector2 b, float thick, Color c)
        { Vector2 d = b - a, m = (a + b) / 2; float n = d.magnitude; Pic((Sprite)null, c, m.x - n / 2, m.y - thick / 2, n, thick, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg); }
    }
}
