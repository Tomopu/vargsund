#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.UI;

/// <summary>
/// 余白の決まりの検査。安全領域から iPhone 20pt・iPad 32pt の内側に、見えている部品が1つも入っていないことを調べる。
/// 数えないのは、画面全体に敷く幕だけ。送る区画や紙のように切り抜かれる物は、切り抜いた後の見える範囲で比べる。
/// </summary>
public static class EdgeRule
{
    static readonly HashSet<string> veils = new HashSet<string> { "Back", "Veil", "Dark", "Dusk", "Black" };

    public static IEnumerable<string> Broken(Canvas canvas, UiScreen s)
    {
        var root = (RectTransform)canvas.transform; Vector2 all = s.Pixels / s.PixelsPerPoint; var room = s.Room; var found = new List<string>();
        Rect Box(RectTransform r) { var c = new Vector3[4]; r.GetWorldCorners(c); Vector2 lo = Vector2.one * 1e9f, hi = -lo; foreach (var p in c) { Vector2 q = root.InverseTransformPoint(p); lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); } var o = root.rect.size * root.pivot; return Rect.MinMaxRect(lo.x + o.x, lo.y + o.y, hi.x + o.x, hi.y + o.y); }
        foreach (var g in canvas.GetComponentsInChildren<Graphic>())
        {
            if (!g.isActiveAndEnabled || g.color.a < 0.02f || g is Text w && w.text.Length == 0 || g is Image i && i.type == Image.Type.Filled && i.fillAmount <= 0) continue;
            bool veil = false; float fade = 1; for (Transform t = g.transform; t != null && t != root; t = t.parent) { if (veils.Contains(t.name)) veil = true; if (t.TryGetComponent<CanvasGroup>(out var cg)) fade *= cg.alpha; } if (veil || fade < 0.02f) continue;
            var r = Box(g.rectTransform); float turn = Mathf.Abs(Mathf.DeltaAngle(0, g.rectTransform.localEulerAngles.z)) % 90;
            if (g is Image thin && turn > 1 && turn < 89 && thin.sprite != null && thin.sprite.name.StartsWith("item/"))      // 斜めに置いた長い品物は、絵の上下が透明。帯として測る
            { var z = g.rectTransform.rect.size; float a = turn * Mathf.Deg2Rad; var half = new Vector2(z.x * Mathf.Cos(a) + z.y * 0.3f * Mathf.Sin(a), z.x * Mathf.Sin(a) + z.y * 0.3f * Mathf.Cos(a)) / 2; r = new Rect(r.center - half, half * 2); }
            if (g is Text x) { float wide = Mathf.Min(x.preferredWidth, r.width), h = x.horizontalOverflow == HorizontalWrapMode.Wrap ? r.height : x.fontSize * 0.9f, a = x.alignment is TextAnchor.MiddleRight ? r.xMax - wide : x.alignment is TextAnchor.MiddleCenter ? r.center.x - wide / 2 : r.x; r = new Rect(a, x.horizontalOverflow == HorizontalWrapMode.Wrap ? r.y : r.center.y - h / 2, wide, h); }
            foreach (var m in g.GetComponentsInParent<RectMask2D>()) { var v = Box(m.rectTransform); v = Rect.MinMaxRect(v.x + m.padding.x, v.y + m.padding.y, v.xMax - m.padding.z, v.yMax - m.padding.w); r = Rect.MinMaxRect(Mathf.Max(r.x, v.x), Mathf.Max(r.y, v.y), Mathf.Min(r.xMax, v.xMax), Mathf.Min(r.yMax, v.yMax)); }
            if (r.width <= 0 || r.height <= 0) continue; float over = Mathf.Max(room.x - r.x, r.xMax - room.xMax, room.y - r.y, r.yMax - room.yMax); if (over > 0.6f) found.Add($"余白に入った {(g is Text q ? q.text : g is Image p && p.sprite != null ? p.sprite.name : g.name)}（{g.transform.parent.name}）{over:F1}pt {r}");
        }
        return found.Distinct();
    }

    /// <summary>押せる所も余白の内側か。画面全体を受ける物（card）は数えない。</summary>
    public static IEnumerable<string> Broken(UiPanel p, UiScreen s) => Broken(p.Canvas, s).Concat(p.Taps.Where(t => !t.Id.StartsWith("card") && (t.Scroll == null)).Select(t => (t.Id, r: p.Seen(t))).Where(t => t.r.x < -0.6f || t.r.y < -0.6f || t.r.xMax > s.Room.width + 0.6f || t.r.yMax > s.Room.height + 0.6f).Select(t => $"押せる所が余白に入った {t.Id} {t.r}"));
}
#endif
