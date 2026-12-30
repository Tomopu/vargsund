using UnityEngine;
using UnityEngine.UI;

namespace Vargsund.UI
{
    /// <summary>画面の大きさ。点への直し方は WorldRun の TouchReader と同じ式にして、絵と押せる範囲を一致させる。</summary>
    public struct UiScreen
    {
        public Vector2 Pixels; public Rect Safe; public float PixelsPerPoint;
        public Vector2 SafePoints => Safe.size / PixelsPerPoint;
        public bool Tablet => Mathf.Min(Pixels.x, Pixels.y) / PixelsPerPoint > 600;
        // ---- 余白の決まり。画面の端（安全領域）からこの幅の中には、ボタン・ゲージ・文字・知らせのどれも置かない。値はここだけ
        public const float EdgePhone = 20, EdgeTablet = 32;
        /// <summary>箱や札の、縁から中身までの最低の余白。</summary>
        public const float Pad = 12;
        public static float EdgeOf(bool tablet) => tablet ? EdgeTablet : EdgePhone;
        public float Edge => EdgeOf(Tablet);
        /// <summary>中身を置いてよい範囲。画面全体の pt、左下が原点。</summary>
        public Rect Room { get { float k = PixelsPerPoint, e = Edge; return Rect.MinMaxRect(Safe.x / k + e, Safe.y / k + e, Safe.xMax / k - e, Safe.yMax / k - e); } }
        public static UiScreen Now => new UiScreen { Pixels = new Vector2(Screen.width, Screen.height), Safe = Screen.safeArea, PixelsPerPoint = Vargsund.Game.DisplayScale.PixelsPerPoint };
        public bool Same(in UiScreen o) => Pixels == o.Pixels && Safe == o.Safe && PixelsPerPoint == o.PixelsPerPoint;
    }

    /// <summary>部品を作る道具。大きさと位置はすべて pt。</summary>
    public static class UiKit
    {
        static Font regular, bold;
        /// <summary>端末にある書体から選ぶ。名前は OS で違うので、入っている一覧と照らす。</summary>
        public static Font Pick(params string[] wanted)
        {
            var have = new System.Collections.Generic.HashSet<string>(Font.GetOSInstalledFontNames());
            foreach (var w in wanted) if (have.Contains(w)) return Font.CreateDynamicFontFromOSFont(w, 16);
            return Font.CreateDynamicFontFromOSFont(wanted, 16);
        }
        public static Font Regular => regular != null ? regular : regular = Pick("HiraginoSans-W3", "Hiragino Sans W3", "Hiragino Kaku Gothic ProN W3", "HiraKakuProN-W3", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Helvetica Neue");
        public static Font Bold => bold != null ? bold : bold = Pick("HiraginoSans-W6", "Hiragino Sans Bold", "Hiragino Sans W6", "Hiragino Kaku Gothic ProN W6", "HiraKakuProN-W6", "Hiragino Kaku Gothic ProN Bold", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Helvetica Neue");

        public static RectTransform Box(string name, Transform parent)
        {
            var o = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var r = (RectTransform)o.transform; r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = Vector2.zero; r.pivot = new Vector2(0.5f, 0.5f);
            return r;
        }

        /// <summary>左下からの位置と大きさで置く。pivot が (0.5,0.5) なら中心の位置。</summary>
        public static T At<T>(this T c, float x, float y, float w, float h) where T : Component
        { var r = (RectTransform)c.transform; r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return c; }

        public static T Pivot<T>(this T c, float x, float y) where T : Component { ((RectTransform)c.transform).pivot = new Vector2(x, y); return c; }
        public static T Stretch<T>(this T c) where T : Component
        { var r = (RectTransform)c.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return c; }

        public static Image Picture(string name, Transform parent, string art, Color c)
        {
            var i = Box(name, parent).gameObject.AddComponent<Image>();
            i.raycastTarget = false; i.color = c; i.sprite = UiArt.Get(art);
            if (i.sprite.border.x > 0) i.type = Image.Type.Sliced;
            return i;
        }

        public static Image Round(this Image i, Image.Origin360 from, bool clockwise)
        { i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Radial360; i.fillOrigin = (int)from; i.fillClockwise = clockwise; return i; }

        public static Image Upward(this Image i) { i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Vertical; i.fillOrigin = (int)Image.OriginVertical.Bottom; return i; }

        public static Text Label(string name, Transform parent, int size, bool strong, Color c, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Box(name, parent).gameObject.AddComponent<Text>();
            t.font = strong ? Bold : Regular; if (strong && Bold.name == Regular.name) t.fontStyle = FontStyle.Bold; t.fontSize = Size(size); t.color = c; t.alignment = align; t.raycastTarget = false; t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.alignByGeometry = false;
            return t;
        }

        /// <summary>設定の「文字の大きさ」を当てる。読みにくいのは小さい文字なので、17 までを大きくし、題字や数字の見出しはそのまま。</summary>
        public static int Size(int s) => !UserSettings.LargeText || s > 17 ? s : s > 15 ? s + 1 : s + 2;

        static readonly TextGenerator ruler = new TextGenerator();
        /// <summary>1行で書いた時の幅。</summary>
        public static float Wide(string s, int size, bool strong) => Mathf.Ceil(ruler.GetPreferredWidth(s, new TextGenerationSettings { font = strong ? Bold : Regular, fontSize = Size(size), scaleFactor = 1, horizontalOverflow = HorizontalWrapMode.Overflow, verticalOverflow = VerticalWrapMode.Overflow, generationExtents = Vector2.one * 1000, color = Color.white, lineSpacing = 1 })) + 2;

        public static CanvasGroup Group(this Component c) => c.TryGetComponent<CanvasGroup>(out var g) ? g : c.gameObject.AddComponent<CanvasGroup>();

        /// <summary>変わる所だけを別の Canvas に分け、ほかの絵の作り直しを防ぐ。</summary>
        public static Canvas Split(this RectTransform r) => r.gameObject.AddComponent<Canvas>();
    }
}
