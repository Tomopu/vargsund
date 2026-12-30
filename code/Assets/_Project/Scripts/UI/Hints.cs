using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 初めての人への短い案内。必要になった時に1つだけ、1回だけ出す。使うボタンは光の輪で示す。
    /// できたら消え、できなくても10秒で消える。出したことは端末に残し、次の生存者でも繰り返さない。
    /// </summary>
    public sealed class Hints
    {
        const string OnKey = "hints", SeenKey = "hints.seen"; const float Longest = 10, Shortest = 2;
        /// <summary>急ぐ順。</summary>
        public static readonly string[] All = { "treat", "crouch", "night", "search", "look", "move" };
        static readonly Dictionary<string, (Act act, string icon)> about = new Dictionary<string, (Act, string)>
        { ["treat"] = (Act.Treat, "treat"), ["crouch"] = (Act.Crouch, "crouch"), ["night"] = (Act.Torch, "torch"), ["search"] = (Act.Interact, "search"), ["look"] = (Act.None, "look"), ["move"] = (Act.None, "move") };

        public static bool On { get => PlayerPrefs.GetInt(OnKey, 1) == 1; set { PlayerPrefs.SetInt(OnKey, value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool Seen(string id) => ("," + PlayerPrefs.GetString(SeenKey, "") + ",").Contains("," + id + ",");
        static void Mark(string id) { if (Seen(id)) return; string s = PlayerPrefs.GetString(SeenKey, ""); PlayerPrefs.SetString(SeenKey, s == "" ? id : s + "," + id); PlayerPrefs.Save(); }
        /// <summary>もう一度、最初から出す。</summary>
        public static void Again() { PlayerPrefs.DeleteKey(SeenKey); On = true; Fresh++; }
        static int Fresh; int fresh = -1;

        readonly Hud hud; readonly HashSet<string> done = new HashSet<string>(); RectTransform pill, ring; CanvasGroup fade, glow; Image icon, ringPicture; Text words;
        float age, wait = 1.2f, look, near; Vector3 from; float turned, yaw; bool placed; string shown;
        /// <summary>今出している案内。無ければ null。</summary>
        public string Now { get; private set; }
        /// <summary>同じ場所に方角を出している間は、案内を控える。</summary>
        public bool Quiet;
        public Hints(Hud hud) => this.hud = hud;

        public void Build(RectTransform safe, RectTransform touch, Vector2 size)
        {
            pill = UiKit.Box("Hint", safe).Pivot(0.5f, 0.5f).At(size.x * 0.5f, size.y - hud.Screen.Edge - (hud.Screen.Tablet ? 80 : 74), 200, 40); pill.Split(); fade = pill.Group(); UiKit.Picture("face", pill, "frame/round_12", Tone.Glass(0.78f)).Stretch();
            icon = UiKit.Picture("icon", pill, "icon/move", Color.white).At(24, 20, 24, 24); words = UiKit.Label("text", pill, 13, true, Tone.White); ring = UiKit.Box("Hint ring", touch); ring.Split(); glow = ring.Group(); ringPicture = UiKit.Picture("ring", ring, "frame/circle_line2", Color.white).Stretch();
            shown = null; pill.gameObject.SetActive(false); ring.gameObject.SetActive(false);
        }

        WorldRun Run => hud.Run;
        Survivor Body => Run.Game.Life.Body;

        /// <summary>今、その案内が役に立つか。</summary>
        bool Wanted(string id) => id switch
        {
            "treat" => Body.OpenWounds > 0 && !Run.Game.Using.Busy,
            "crouch" => near < 32 && !Run.Game.Player.Crouching,
            "night" => Run.Game.Night,
            "search" => Run.Offer.Any && Run.Offer.Enabled && !Run.Doing.Busy,
            "look" => done.Contains("move") || Seen("move"),
            _ => true
        };
        bool Finished(string id) => id switch
        {
            "treat" => Body.OpenWounds == 0 || Run.Game.Using.Busy, "crouch" => Run.Game.Player.Crouching, "search" => Run.Frame.Hit(Act.Interact), "night" => Run.Frame.Hit(Act.Torch),
            "look" => turned > 70, _ => (Run.Game.Player.transform.position - from).magnitude > 2.5f
        };

        public void Tick(float dt)
        {
            if (fresh != Fresh) { fresh = Fresh; done.Clear(); Now = null; wait = 1.2f; }
            if (!On) { Now = null; Draw(); return; }
            var p = Run.Game.Player.transform; float y = p.eulerAngles.y; if (!placed) { placed = true; from = p.position; yaw = y; } turned += Mathf.Abs(Mathf.DeltaAngle(yaw, y)); yaw = y;
            if ((look -= dt) <= 0)
            {
                look = 0.3f; near = 999; foreach (var i in Run.Game.Infected) if (i.Mind.State != InfectedState.Dead && i.Mind.State != InfectedState.Chase && i.Mind.State != InfectedState.Attack) near = Mathf.Min(near, Vector3.Distance(i.transform.position, p.position));
            }
            if (Now != null)
            {
                age += dt; if (age >= Shortest) Mark(Now);
                if (Finished(Now) && age > 0.8f || age > Longest) { Mark(Now); done.Add(Now); Now = null; wait = 1.2f; }
            }
            if (wait > 0) wait -= dt;
            foreach (var id in All)
            {
                if (id == Now) break; if (done.Contains(id) || Seen(id) || !Wanted(id)) continue;
                if (Now == null && wait > 0 && id != "treat") break;
                Now = id; age = 0; from = p.position; turned = 0; break;
            }
            Draw();
        }

        void Draw()
        {
            if (Now == null) { if (shown != null) { shown = null; pill.gameObject.SetActive(false); ring.gameObject.SetActive(false); } return; }
            bool pad = hud.Device == Device.Gamepad; string key = Now + (pad ? "+" : "");
            if (key != shown)
            {
                shown = key; var (act, art) = about[Now]; bool right = hud.StickOnRight; string side = UiWords.Get(right ? "side.right" : "side.left"), other = UiWords.Get(right ? "side.left" : "side.right");
                words.text = Now == "move" ? pad ? UiWords.Get("hint.move_pad") : string.Format(UiWords.Get("hint.move"), side) : Now == "look" ? pad ? UiWords.Get("hint.look_pad") : string.Format(UiWords.Get("hint.look"), other) : UiWords.Get("hint." + Now);
                icon.sprite = UiArt.Get(!pad ? "icon/" + art : Now == "move" ? "pad/sl" : Now == "look" ? "pad/sr" : hud.GlyphOf(act)); float w = Mathf.Ceil(words.preferredWidth); pill.sizeDelta = new Vector2(w + 62, 40); words.rectTransform.Pivot(0, 0.5f).At(46, 20, w + 2, 20); pill.gameObject.SetActive(true);
                var to = Now == "look" || pad ? null : hud.PieceOf(act); ring.gameObject.SetActive(to != null); if (to != null) { ring.anchorMin = to.anchorMin; ring.anchorMax = to.anchorMax; ring.pivot = to.pivot; ring.anchoredPosition = to.anchoredPosition; ring.sizeDelta = to.sizeDelta; }
            }
            float a = Quiet ? 0 : Mathf.Clamp01(Mathf.Min(age / 0.3f, (Longest - age) / 0.5f)); if (fade.alpha != a) fade.alpha = a; if (ring.gameObject.activeSelf) glow.alpha = a * (0.65f + 0.35f * Mathf.Cos(age * Mathf.PI * 2 / 1.2f));
        }
    }
}
