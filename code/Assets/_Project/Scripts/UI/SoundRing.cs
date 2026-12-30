using UnityEngine;
using UnityEngine.UI;

namespace Vargsund.UI
{
    /// <summary>音の向き。感染者の声や足音、扉を叩く音がした方を、画面の中心のまわりの小さな弧で薄く示す。聞こえにくい人も遊べるように。最初は切。</summary>
    public sealed class SoundRing
    {
        const int Most = 6; const float Life = 1.5f;
        sealed class Arc { public RectTransform Root; public CanvasGroup Fade; public Image Mark; public Transform MarkBox; public string Kind; public Vector3 At; public float Left, Power; }
        readonly Arc[] arcs = new Arc[Most];
        public int Showing { get { int n = 0; foreach (var a in arcs) if (a != null && a.Left > 0) n++; return n; } }
        public bool IsOn(int i) => arcs[i] != null && arcs[i].Left > 0;
        /// <summary>試験用。出ている弧の向き（度。0 が正面、右回り）。</summary>
        public float AngleOf(int i) => -arcs[i].Root.localEulerAngles.z;

        public void Build(RectTransform parent, float radius)
        {
            for (int i = 0; i < Most; i++)
            {
                var r = UiKit.Box("Sound " + i, parent); r.anchorMin = r.anchorMax = r.pivot = Vector2.one * 0.5f; r.sizeDelta = Vector2.zero; r.anchoredPosition = Vector2.zero; r.Split(); var old = arcs[i];
                var line = UiKit.Picture("arc", r, "frame/hear", Color.white).rectTransform; line.anchorMin = line.anchorMax = line.pivot = Vector2.one * 0.5f; line.sizeDelta = new Vector2(64, 16); line.anchoredPosition = new Vector2(0, radius);
                var mark = UiKit.Picture("mark", r, "icon/claw", Color.white); mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = mark.rectTransform.pivot = Vector2.one * 0.5f; mark.rectTransform.sizeDelta = Vector2.one * 16; mark.rectTransform.anchoredPosition = new Vector2(0, radius + 16);
                arcs[i] = new Arc { Root = r, Fade = r.Group(), Mark = mark, MarkBox = mark.transform }; if (old != null) { arcs[i].Kind = old.Kind; arcs[i].At = old.At; arcs[i].Left = old.Left; arcs[i].Power = old.Power; if (old.Kind != null) mark.sprite = Picture(old.Kind); }
                r.gameObject.SetActive(false);
            }
        }
        static Sprite Picture(string kind) => UiArt.Get(kind == "door" ? "icon/door" : "icon/claw");

        static float Way(Transform player, Vector3 at) { Vector3 f = player.forward, d = at - player.position; f.y = d.y = 0; return d.sqrMagnitude < 0.01f ? 0 : Vector3.SignedAngle(f, d, Vector3.up); }

        /// <summary>同じ向きの同じ種類は1つにまとめる。空きが無ければ、いちばん弱い物を譲る。</summary>
        public void Hear(string kind, Vector3 at, float power, Transform player)
        {
            if (arcs[0] == null || power <= 0.02f) return; float way = Way(player, at); Arc use = null;
            foreach (var a in arcs) if (a.Left > 0 && a.Kind == kind && Mathf.Abs(Mathf.DeltaAngle(Way(player, a.At), way)) < 24) { use = a; break; }
            if (use == null) foreach (var a in arcs) if (use == null || a.Left * a.Power < use.Left * use.Power) use = a;
            if (use.Kind != kind) { use.Kind = kind; use.Mark.sprite = Picture(kind); } use.Power = use.Left > 0 ? Mathf.Max(power, use.Power * use.Left / Life) : power; use.At = at; use.Left = Life;
        }

        public void Tick(float dt, Transform player)
        {
            foreach (var a in arcs)
            {
                bool on = a.Left > 0; if (on) a.Left -= dt; if (a.Root.gameObject.activeSelf != on) a.Root.gameObject.SetActive(on); if (!on) continue;
                float way = Way(player, a.At); a.Root.localRotation = Quaternion.Euler(0, 0, -way); a.MarkBox.localRotation = Quaternion.Euler(0, 0, way); a.Fade.alpha = Mathf.Clamp01(a.Left / 0.8f) * Mathf.Lerp(0.3f, 0.85f, a.Power);
            }
        }
        public void Quiet() { foreach (var a in arcs) if (a != null) { a.Left = 0; if (a.Root.gameObject.activeSelf) a.Root.gameObject.SetActive(false); } }
    }
}
