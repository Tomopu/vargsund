using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>書いた人と道具。書体に頼らず、傾き・筆圧・かすれまで人ごとに変える。</summary>
    public sealed class InkHand
    {
        /// <summary>書体。null なら、日本語の公の紙に使う明朝。</summary>
        public System.Func<Font> Ja, En; public Color Color; public float Size = 1, Spacing = 1.12f, SpacingEn;
        /// <summary>1文字ごとの傾き（度）、上下のずれ・大きさのむら・形のゆがみ（文字の大きさに対する割合）、行の傾き（度）、字全体の右上がり・寝かせ。</summary>
        public float Turn, Shift, Vary, Warp, Slope, Rise, Lean; public float Kana = 1, Press = 0.25f;
        public float Thin = 0.3f, Grain = 0.5f, Dry = 0.3f, Bleed = 0.3f, Rough = 0.8f, Stroke;

        static readonly System.Func<Font> klee = () => InkFonts.All.Klee, kleeBold = () => InkFonts.All.KleeBold, thin = () => InkFonts.All.Kurenaido, typed = () => InkFonts.All.Elite;

        // 村の台所：急いで書いた鉛筆。右上がり
        public static readonly InkHand Pencil = new InkHand { Ja = klee, En = klee, Color = new Color(.055f, .055f, .07f, .98f), Turn = 3.4f, Shift = .050f, Vary = .080f, Warp = .042f, Slope = .7f, Rise = .055f, Lean = .05f, Kana = .92f, Press = .28f, Thin = .0f, Grain = .50f, Dry = .30f, Bleed = .05f, Rough = 1.0f, Stroke = .16f };
        // 製材所：太い大工の鉛筆。大きさも傾きも荒い
        public static readonly InkHand Carpenter = new InkHand { Ja = kleeBold, En = kleeBold, Color = new Color(.045f, .045f, .055f, 1f), Size = 1.13f, Turn = 5.0f, Shift = .070f, Vary = .10f, Warp = .046f, Slope = 1.0f, Rise = .03f, Lean = -.05f, Kana = .89f, Press = .26f, Thin = .24f, Grain = .30f, Dry = .30f, Bleed = .12f, Rough = .7f, Stroke = .12f };
        // 見張り小屋：寒さで手が震えた鉛筆
        public static readonly InkHand Cold = new InkHand { Ja = klee, En = klee, Color = new Color(.06f, .06f, .075f, .98f), Size = .98f, Turn = 4.0f, Shift = .060f, Vary = .07f, Warp = .075f, Slope = .9f, Rise = .02f, Lean = .10f, Kana = .94f, Press = .32f, Thin = .0f, Grain = .48f, Dry = .34f, Bleed = .05f, Rough = 1.4f, Stroke = .14f };
        // 船の名簿：詰めて書いた青いボールペン
        public static readonly InkHand Ball = new InkHand { Ja = klee, En = klee, Color = new Color(.020f, .075f, .42f, 1f), Size = .98f, Turn = 2.6f, Shift = .038f, Vary = .06f, Warp = .036f, Slope = .5f, Rise = .035f, Lean = .02f, Kana = .89f, Press = .26f, Thin = .16f, Grain = .22f, Dry = .40f, Bleed = .12f, Rough = .6f };
        // 釣り人の手帳：細く崩れた黒いボールペン
        public static readonly InkHand Loose = new InkHand { Ja = thin, En = thin, Color = new Color(.07f, .07f, .10f, .94f), Size = 1.08f, Turn = 2.6f, Shift = .045f, Vary = .08f, Warp = .034f, Slope = .8f, Rise = .02f, Lean = .06f, Kana = .96f, Press = .24f, Thin = .02f, Grain = .28f, Dry = .45f, Bleed = .15f, Rough = .7f };
        // 診療所：乱れた青黒の万年筆。書き込みの線が太い
        public static readonly InkHand Fountain = new InkHand { Ja = thin, En = thin, Color = new Color(.035f, .06f, .16f, .97f), Size = 1.10f, Turn = 3.0f, Shift = .048f, Vary = .09f, Warp = .040f, Slope = .6f, Rise = .06f, Lean = .12f, Kana = .92f, Press = .34f, Thin = .0f, Grain = .20f, Dry = .18f, Bleed = 1.0f, Rough = .8f };
        // 灯台守：几帳面な黒の万年筆
        public static readonly InkHand Keeper = new InkHand { Ja = kleeBold, En = kleeBold, Color = new Color(.05f, .05f, .065f, .97f), Turn = 1.7f, Shift = .026f, Vary = .045f, Warp = .026f, Slope = .35f, Rise = .02f, Lean = .08f, Kana = .92f, Press = .36f, Thin = .24f, Grain = .22f, Dry = .16f, Bleed = .70f, Rough = .7f };
        // 検問の伝言板：太い黒の油性ペン。大きく角ばった字
        public static readonly InkHand Marker = new InkHand { Ja = kleeBold, En = kleeBold, Color = new Color(.018f, .018f, .022f, 1f), Size = 1.24f, Turn = 2.2f, Shift = .032f, Vary = .06f, Warp = .022f, Slope = .5f, Rise = .02f, Lean = -.03f, Kana = .97f, Press = .06f, Thin = .0f, Grain = .10f, Dry = .22f, Bleed = 1.0f, Rough = .5f };
        // 伝言板の最後の一言：急いで、強く押し付けた太い字
        public static readonly InkHand Angry = new InkHand { Ja = kleeBold, En = kleeBold, Color = new Color(.34f, .02f, .02f, .97f), Turn = 4.6f, Shift = .065f, Vary = .13f, Warp = .055f, Slope = 1.0f, Rise = .07f, Lean = .16f, Kana = .96f, Press = .20f, Thin = .0f, Grain = .42f, Dry = .58f, Bleed = 1.0f, Rough = 1.3f };
        // 公の紙：タイプと印刷。活字のまま、打ち込みの強さ・位置・かすれだけが揺れる
        public static readonly InkHand Typed = new InkHand { En = typed, SpacingEn = 1.42f, Color = new Color(.05f, .045f, .055f, .98f), Turn = .8f, Shift = .032f, Warp = .008f, Slope = .12f, Press = .46f, Thin = .10f, Grain = .52f, Dry = .38f, Bleed = .60f, Rough = 1.1f };
        public static readonly InkHand Printed = new InkHand { En = typed, SpacingEn = 1.42f, Color = new Color(.055f, .05f, .05f, .98f), Turn = .3f, Shift = .010f, Warp = .006f, Slope = .05f, Press = .22f, Thin = .10f, Grain = .52f, Dry = .42f, Bleed = .55f, Rough = 1.1f };
        /// <summary>地図の地名と番号。製図者がペンで書き入れた字。</summary>
        public static readonly InkHand Map = new InkHand { Ja = kleeBold, En = kleeBold, Color = new Color(.12f, .09f, .065f, .96f), Turn = 1.8f, Shift = .024f, Vary = .04f, Warp = .022f, Slope = .5f, Rise = .02f, Kana = .96f, Press = .24f, Thin = .08f, Grain = .40f, Dry = .30f, Bleed = .55f, Rough = .8f };

        /// <summary>紙ごとの書き手。tail は、途中から別の人・別の道具で書き足した所。</summary>
        public static (InkHand main, InkHand tail) Of(string letter) => letter switch
        {
            "beach" => (Ball, null), "village" => (Pencil, null), "village2" => (Printed, Pencil), "sawmill" => (Carpenter, null), "clinic" => (Fountain, null), "cabin" => (Cold, null), "tarn" => (Loose, null), "lighthouse" => (Keeper, null), "camp" => (Typed, Ball), "checkpoint" => (Marker, null), _ => (Pencil, null)
        };

        static Font mincho; readonly Dictionary<int, Material> materials = new Dictionary<int, Material>(); static Shader shader;
        public Font Font { get { var f = Words.Current == Language.Japanese ? Ja : En; if (f != null) return f(); return mincho != null ? mincho : mincho = UiKit.Pick("HiraMinProN-W3", "Hiragino Mincho ProN W3", "Hiragino Mincho ProN", "Hiragino Mincho Pro", "Times New Roman"); } }
        public Material Material => Inked(1);
        /// <summary>calm が小さいほど、にじみ・かすれ・輪郭の乱れが弱い。小さい字に使う。</summary>
        Material Inked(float calm)
        {
            int key = Mathf.RoundToInt(calm * 20); if (materials.TryGetValue(key, out var m) && m != null) return m; if (shader == null) shader = Resources.Load<Shader>("UiInk"); m = materials[key] = new Material(shader) { hideFlags = HideFlags.DontSave };
            m.SetFloat("_Thin", Thin + (1 - calm) * 0.16f); m.SetFloat("_Grain", Grain * calm); m.SetFloat("_Dry", Dry * calm); m.SetFloat("_Bleed", Bleed * calm); m.SetFloat("_Rough", Rough * calm); m.SetFloat("_Stroke", Stroke * calm); return m;
        }
        public void Apply(Text t, int size, float calm = 1) { t.font = Font; t.fontStyle = FontStyle.Normal; t.fontSize = Mathf.RoundToInt(size * Size); t.color = Color; t.material = Inked(calm); t.lineSpacing = SpacingEn > 0 && Words.Current == Language.English ? SpacingEn : Spacing; var ink = t.TryGetComponent<InkText>(out var i) ? i : t.gameObject.AddComponent<InkText>(); ink.Hand = this; ink.Calm = calm; t.SetVerticesDirty(); }
    }

    /// <summary>1文字ずつ、傾き・ずれ・大きさ・形をわずかに変える。同じ文字でも毎回少し違い、書き直しても同じ場所なら同じ形になる。</summary>
    [RequireComponent(typeof(Text))]
    public sealed class InkText : BaseMeshEffect
    {
        public InkHand Hand; /// <summary>書いた日や人ごとの違い。Salt は形、Rise は右上がり、Lean は寝かせ方。</summary>
        public int Salt; public float Rise, Lean, Calm = 1; const int Cells = 3; static readonly List<UIVertex> old = new List<UIVertex>(), made = new List<UIVertex>(); static readonly List<int> order = new List<int>();
        protected override void OnEnable() { base.OnEnable(); Channel(); }
        protected override void OnTransformParentChanged() { base.OnTransformParentChanged(); Channel(); }
        void Channel() { var c = GetComponentInParent<Canvas>(); if (c == null) return; c.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1; if (c.rootCanvas != null) c.rootCanvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1; }
        static float Rand(int seed, int n) { unchecked { uint h = (uint)(seed * 374761393 + n * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f * 2 - 1; } }
        static bool Kana(char c) => c >= '\u3041' && c <= '\u30ff' && c != 'ー';

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Hand == null || vh.currentVertCount == 0) return; var text = (Text)graphic; string s = text.text; old.Clear(); vh.GetUIVertexStream(old); made.Clear(); order.Clear(); float size = text.fontSize; int seedAll = 17 + Salt; foreach (char c in s) seedAll = unchecked(seedAll * 31 + c);
            // Text は文字ごとに 6 頂点。空白は面積が 0 なので、位置から行を数え直す
            int glyphs = old.Count / 6, line = 0, at = 0; float baseY = float.NaN, startX = 0, tight = 0;
            for (int g = 0; g < glyphs; g++)
            {
                UIVertex tl = old[g * 6], tr = old[g * 6 + 1], br = old[g * 6 + 2], bl = old[g * 6 + 4]; float w = Mathf.Abs(tr.position.x - tl.position.x), h = Mathf.Abs(tl.position.y - bl.position.y); while (at < s.Length && (s[at] == '\n' || char.IsWhiteSpace(s[at]))) at++; if (w < 0.01f || h < 0.01f) continue; char ch = at < s.Length ? s[at] : 'x'; at++;
                Vector2 mid = (tl.position + br.position) / 2; if (float.IsNaN(baseY) || Mathf.Abs(mid.y - baseY) > size * 0.75f) { line++; startX = mid.x; tight = 0; } baseY = float.IsNaN(baseY) || Mathf.Abs(mid.y - baseY) > size * 0.75f ? mid.y : Mathf.Lerp(baseY, mid.y, 0.2f);
                bool kana = Kana(ch); if (kana) tight += size * (1 - Hand.Kana) * 0.45f; float close = tight; if (kana) tight += size * (1 - Hand.Kana) * 0.45f;      // 小さく書く字は、間も詰める
                int seed = unchecked(seedAll + g * 7919); float turn = (Rand(seed, 1) * 0.7f + Rand(seed, 2) * 0.3f) * Hand.Turn * Mathf.Deg2Rad, scale = (1 + Rand(seed, 3) * Hand.Vary) * (kana ? Hand.Kana : 1), slope = Mathf.Tan((Rand(seedAll, line * 5) * 0.8f + 0.35f) * Hand.Slope * Mathf.Deg2Rad), up = (Rand(seed, 4) * Hand.Shift + (scale - 1) * 0.25f) * size + (mid.x - startX) * slope + Mathf.Sin((mid.x - startX) / size * 0.33f + line * 2.1f) * Hand.Shift * size * 0.7f, side = Rand(seed, 5) * Hand.Shift * size * 0.6f - close;
                float cos = Mathf.Cos(turn) * scale, sin = Mathf.Sin(turn) * scale, lean = Rand(seed, 6) * Hand.Warp * 0.8f, press = 1 - Hand.Press * (0.5f + 0.5f * (0.6f * Rand(seed, 7) + 0.4f * Mathf.Sin(g * 0.37f + line))); int first = made.Count;
                for (int j = 0; j <= Cells; j++) for (int i = 0; i <= Cells; i++)
                {
                    float u = i / (float)Cells, v = j / (float)Cells; var n = tl; Vector2 p = Vector2.Lerp(Vector2.Lerp(tl.position, tr.position, u), Vector2.Lerp(bl.position, br.position, u), v) - mid; n.uv0 = Vector4.Lerp(Vector4.Lerp(tl.uv0, tr.uv0, u), Vector4.Lerp(bl.uv0, br.uv0, u), v);
                    p.y += p.x * (Hand.Rise + Rise); p.x += p.y * (lean + Hand.Lean + Lean) + Rand(seed, 20 + j * 4 + i) * Hand.Warp * Calm * size * 0.62f; p.y += Rand(seed, 60 + j * 4 + i) * Hand.Warp * Calm * size * 0.62f; var q = mid + new Vector2(p.x * cos - p.y * sin + side, p.x * sin + p.y * cos + up); n.position = new Vector3(q.x, q.y, tl.position.z);
                    n.uv1 = new Vector4(q.x + (seedAll & 1023), q.y + (seedAll >> 10 & 1023), 0, 0); Color c = n.color; c.a *= press * (1 - Hand.Press * 0.35f * (Rand(seed, 90 + j) * 0.5f + 0.5f)); n.color = c; made.Add(n);
                }
                for (int j = 0; j < Cells; j++) for (int i = 0; i < Cells; i++) { int k = first + j * (Cells + 1) + i; order.Add(k); order.Add(k + 1); order.Add(k + Cells + 2); order.Add(k); order.Add(k + Cells + 2); order.Add(k + Cells + 1); }
            }
            vh.Clear(); vh.AddUIVertexStream(made, order);
        }
    }

    /// <summary>手で引いた線。まっすぐのつもりで、少し曲がり、始まりと終わりで力が抜ける。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class InkLine : MaskableGraphic
    {
        public int Seed = 3; public float Thick = 1.4f;
        protected override void OnEnable() { base.OnEnable(); var c = canvas; if (c != null) c.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1; }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect; int n = Mathf.Max(8, Mathf.RoundToInt(r.width / 7)); for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, x = r.x + r.width * t, y = r.center.y + (Mathf.PerlinNoise(t * 2.3f + Seed, .3f) - .5f) * 3.6f + (Mathf.PerlinNoise(t * 11 + Seed, 7.1f) - .5f) * 1.1f + (t - .5f) * .8f, w = Thick * (.55f + .8f * Mathf.PerlinNoise(t * 9 + Seed, 3.7f)) * Mathf.Clamp01(.35f + Mathf.Min(t, 1 - t) * 14); Color c = color; c.a *= .72f + .4f * Mathf.PerlinNoise(t * 7 + Seed, 9.9f);
                foreach (int s in new[] { 1, -1 }) { var v = UIVertex.simpleVert; v.position = new Vector3(x, y + s * w / 2); v.color = c; v.uv0 = new Vector4(.5f, .5f); v.uv1 = new Vector4(x + 90 + Seed * 31, y + s * w / 2 + 40); vh.AddVert(v); } if (i > 0) { int k = i * 2; vh.AddTriangle(k - 2, k, k + 1); vh.AddTriangle(k - 2, k + 1, k - 1); }
            }
        }
    }
}
