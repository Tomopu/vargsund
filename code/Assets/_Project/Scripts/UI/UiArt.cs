using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vargsund.UI
{
    /// <summary>画面の絵。1枚にまとめた絵から、名前で切り出す。作り方は Tools/design/atlas.py。</summary>
    public static class UiArt
    {
        [Serializable] public sealed class Entry { public string n; public int x, y, w, h, b; public float s; public float empty, full; }
        [Serializable] sealed class Sheet { public Entry[] sprites; }

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();

        static void Load()
        {
            if (entries.Count > 0 && sprites.TryGetValue("frame/circle", out var alive) && alive != null) return;
            sprites.Clear(); entries.Clear();
            Read("ui_atlas", ""); Read("items_atlas", "item/"); Read("body_atlas", ""); if (sprites.Count == 0) throw new InvalidOperationException("まとめ絵が無い");
        }

        /// <summary>1枚に入りきらない分は、名前の後ろに _2、_3 … と付いた絵に続く。</summary>
        static void Read(string file, string prefix) { for (int n = 1; ReadOne(n == 1 ? file : file + "_" + n, prefix); n++) { } }

        static bool ReadOne(string file, string prefix)
        {
            var list = Resources.Load<TextAsset>(file); if (list == null) return false; var picture = Resources.Load<Texture2D>(file);
            foreach (var e in JsonUtility.FromJson<Sheet>(list.text).sprites)
            {
                var s = Sprite.Create(picture, new Rect(e.x, e.y, e.w, e.h), new Vector2(0.5f, 0.5f), 100 * e.s, 0, SpriteMeshType.FullRect, Vector4.one * e.b);
                s.name = prefix + e.n; sprites[s.name] = s; entries[s.name] = e;
            }
            return true;
        }

        public static Sprite Get(string name) { Load(); return sprites.TryGetValue(name, out var s) ? s : throw new KeyNotFoundException("絵が無い: " + name); }
        public static bool Has(string name) { Load(); return sprites.ContainsKey(name); }
        /// <summary>品物の絵。まだ描けていない品物は、箱の印で代わりに出す。</summary>
        public static Sprite Item(string id) => Has("item/" + id) ? Get("item/" + id) : Get("icon/crate");
        /// <summary>品物の絵の、幅に対する高さ。銃などの長い物だけが横長で、ほかは 1。</summary>
        public static float Tall(Sprite s) => s.name.StartsWith("item/") ? s.rect.height / s.rect.width : 1;
        /// <summary>ゲージの量 0〜1 を、その絵の fillAmount に直す。</summary>
        public static float Fill(string name, float v) { Load(); var e = entries[name]; return e.empty + (e.full - e.empty) * Mathf.Clamp01(v); }
    }

    /// <summary>
    /// 画面の色。spec.md の濃さは sRGB で重ねた時の見え方で決めてある。
    /// 端末は明るさ（線形）のまま重ねるので、同じ数字だと白は強く、黒は弱く出る。ここで1度だけ直す。
    /// </summary>
    public static class Tone
    {
        const float Dark = 0.09f, Scene = 0.5f;      // 換算の基準にする背景。白は暗い幕の上、黒は景色の上
        static float Linear(float s) => Mathf.GammaToLinearSpace(s);

        /// <summary>sRGB で重ねた時と同じ見え方になる濃さへ直す。back は後ろの明るさ（sRGB）。</summary>
        public static Color Fix(Color c, float back = Dark)
        {
            if (c.a <= 0 || c.a >= 1 || QualitySettings.activeColorSpace != ColorSpace.Linear) return c;
            float g = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f; if (Mathf.Abs(g - back) < 0.05f) return c;
            c.a = Mathf.Clamp01((Linear(g * c.a + back * (1 - c.a)) - Linear(back)) / (Linear(g) - Linear(back))); return c;
        }

        public static Color Light(float a) => Fix(new Color(1, 1, 1, a));
        public static Color Glass(float a) => Fix(new Color(8 / 255f, 11 / 255f, 13 / 255f, a), Scene);
        /// <summary>全面の画面の後ろに敷く幕。</summary>
        public static Color Veil => Glass(0.84f);
        public static Color White => Light(0.95f);
        public static Color Soft => Light(0.7f);
        public static readonly Color Ink = new Color32(16, 21, 23, 255), Amber = new Color32(0xF3, 0xC0, 0x69, 255), Red = new Color32(0xFF, 0x7A, 0x66, 255);

        // ゲージの色。残り量では変えない。量は長さで見せ、色は「何のゲージか」だけを表す
        public static readonly Color Water = new Color32(0x60, 0xB0, 0xF0, 255), Food = new Color32(0x96, 0xC8, 0x6E, 255), Blood = new Color32(0xD8, 0x5C, 0x5C, 255), Wet = new Color32(0x9F, 0xD0, 0xE6, 255), Stamina = new Color32(0xF2, 0xCB, 0x4E, 255);
        public static Color Health => White;
    }
}
