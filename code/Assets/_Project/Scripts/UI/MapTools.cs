using UnityEngine;
using UnityEngine.UI;

namespace Vargsund.UI
{
    /// <summary>
    /// 地図の上に置いた方位磁石と定規の見た目。立体から真上に描いた層を重ね、台・輪・針を別々に回す。
    /// 光と映り込みは部屋の側にあるので、ふたのガラスだけは回さない。地図を開いている間しか動かない。
    /// </summary>
    public sealed class MapTools
    {
        const float Span = 4.4f;      // 絵の幅が、輪の半径の何倍か
        static Material over; readonly RectTransform compass, rule; readonly RectTransform plate, plateShade, ring, bowl, needle, needleShade, glass, ruler, rulerShade; readonly CanvasGroup needleFade;
        float swing, speed, lastTurn; Vector2 lastAt; bool shown; float settled;
        public float Needle => swing;
        static Material Over { get { if (over == null) over = new Material(Resources.Load<Shader>("UiOver")) { hideFlags = HideFlags.DontSave }; return over; } }

        static RectTransform Layer(Transform to, string art)
        {
            var i = UiKit.Box(art, to).gameObject.AddComponent<RawImage>(); i.texture = Resources.Load<Texture2D>("tool_" + art); i.material = Over; i.raycastTarget = false; return i.rectTransform;
        }

        public MapTools(RectTransform port)
        {
            compass = UiKit.Box("Compass", port); compass.anchorMin = compass.anchorMax = new Vector2(0, 1); compass.Split(); plateShade = Layer(compass, "plate_shadow"); plate = Layer(compass, "plate"); bowl = Layer(compass, "bowl"); needleShade = Layer(compass, "needle_shadow"); needle = Layer(compass, "needle"); ring = Layer(compass, "ring"); glass = Layer(compass, "glass");
            foreach (RectTransform r in compass) { r.anchorMin = r.anchorMax = r.pivot = Vector2.one * 0.5f; r.anchoredPosition = Vector2.zero; } compass.gameObject.SetActive(false);
            rule = UiKit.Box("Ruler", port); rule.anchorMin = rule.anchorMax = new Vector2(0, 1); rule.Split(); rulerShade = Sliced("ruler_shadow", 2); ruler = Sliced("ruler", 1); rule.gameObject.SetActive(false);
            RectTransform Sliced(string art, int half)
            {
                // 定規は両端を残し、真ん中の 1 目盛りぶん（絵の 6.6 のうち 1.0）を繰り返して伸ばす
                var t = Resources.Load<Texture2D>("tool_" + art); var i = UiKit.Box(art, rule).gameObject.AddComponent<Image>(); i.sprite = t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect, new Vector4(t.width * 2.8f / 6.6f, 0, t.width * 2.8f / 6.6f, 0)); i.type = Image.Type.Tiled; i.material = Over; i.raycastTarget = false; return i.rectTransform;
            }
        }

        /// <summary>at は輪の真ん中（左上から下向き）、radius は輪の半径、turn は台の矢の向き（度、右回り）。</summary>
        public void Compass(bool on, Vector2 at, float radius, float turn)
        {
            if (compass.gameObject.activeSelf != on) compass.gameObject.SetActive(on); if (!on) { shown = false; return; }
            compass.anchoredPosition = new Vector2(at.x, -at.y); foreach (RectTransform r in compass) r.sizeDelta = Vector2.one * radius * Span; plate.localRotation = plateShade.localRotation = Quaternion.Euler(0, 0, -turn); plateShade.anchoredPosition = new Vector2(radius * 0.055f, -radius * 0.075f); needleShade.anchoredPosition = new Vector2(radius * 0.020f, -radius * 0.030f);
            // 置いた時と動かした時に、針が揺れる
            if (!shown) { shown = true; speed = 260; swing = -34; } else { speed += Mathf.Clamp(Mathf.DeltaAngle(lastTurn, turn) * 2.6f, -90, 90) + Mathf.Clamp((at.x - lastAt.x) * 1.4f, -40, 40); } lastTurn = turn; lastAt = at; Point();
        }
        void Point() { needle.localRotation = needleShade.localRotation = Quaternion.Euler(0, 0, -swing); }

        /// <summary>針は北（紙の上）へ引かれ、液の中で少しずつ止まる。</summary>
        public void Tick(float dt)
        {
            if (!shown || Mathf.Abs(swing) < 0.02f && Mathf.Abs(speed) < 0.05f) return; for (float t = 0; t < dt; t += 0.01f) { speed += (-swing * 46 - speed * 3.1f) * 0.01f; swing = Mathf.Clamp(swing + speed * 0.01f, -70, 70); } Point();
        }

        /// <summary>a から b へ向けて定規を当てる。目盛りの側の辺が、測る線に沿う。</summary>
        public void Rule(bool on, Vector2 a, Vector2 b, float wide)
        {
            if (rule.gameObject.activeSelf != on) rule.gameObject.SetActive(on); if (!on) return; var d = b - a; float len = Mathf.Max(d.magnitude + wide * 1.1f, wide * 6), scale = wide / (0.6f * 320); rule.anchoredPosition = new Vector2(a.x, -a.y); float turn = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; rule.localRotation = Quaternion.Euler(0, 0, turn);
            foreach (var (r, shade) in new[] { (rulerShade, true), (ruler, false) })
            {
                var i = r.GetComponent<Image>(); if (i.sprite == null) continue; float unit = i.sprite.rect.width / 6.6f; i.pixelsPerUnitMultiplier = unit * 0.6f / wide * (100f / 100f) * (1 / Mathf.Max(0.01f, i.canvas != null ? i.canvas.referencePixelsPerUnit / 100f : 1)); r.pivot = new Vector2(0, 0.5f); r.anchorMin = r.anchorMax = Vector2.one * 0.5f;
                Vector2 away = shade ? (Vector2)(Quaternion.Euler(0, 0, -turn) * new Vector2(wide * 0.07f, -wide * 0.10f)) : Vector2.zero; r.sizeDelta = new Vector2(len, wide * 0.9f / 0.6f); r.anchoredPosition = new Vector2(-wide * 0.4f, -wide * 0.5f) + away;
            }
        }
    }
}
