using System;
using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.Characters
{
    /// <summary>持ち物から姿を決める。Show(Inventory) を呼ぶと、武器・袋・服が付け替わる。毎こま呼んでも、変わった時しか働かない。</summary>
    public sealed class Outfit : MonoBehaviour
    {
        [Serializable] public struct Weapon { public string id; public GameObject prefab; public bool leftHand; }
        /// <summary>体か服の1部品。hiddenBy のどれかの服を着ると消え、服は id の品物を着た時だけ出る。needs は「上着の上に着る形」で、そのどれかを着ている時だけ出る。</summary>
        [Serializable] public struct Part { public SkinnedMeshRenderer shape; public string id; public int hiddenBy, needs; }

        [Tooltip("品物の名前と形。leftHand は左手に固定する物（猟銃：右手で遊底や弾倉を扱うため）")] public Weapon[] weapons;
        public Weapon[] bags; public Part[] parts;
        public Transform rightHand, leftHand, back, hip, bag, backBeside;
        [Tooltip("上着の厚み（m）。着ている間、背中の物をこの分だけ後ろへずらす")] public float coatDepth;

        /// <summary>服の印。Tools/characters/outfit.py の BIT と同じ並び。</summary>
        static readonly string[] Clothes = { "work_vest", "wool_coat", "oilskin", "wool_cap", "work_gloves", "thick_trousers", "worn_trousers", "rubber_boots", "worn_shoes", "canvas_bag" };
        /// <summary>上着の印。ベストと肩ひもは、これを着ていると上から着る形に替わる。</summary>
        public static readonly int Coats = Bit("wool_coat") | Bit("oilskin");
        public static int Bit(string id) { int i = string.IsNullOrEmpty(id) ? -1 : Array.IndexOf(Clothes, id); return i < 0 ? 0 : 1 << i; }

        /// <summary>名前から部品の表を作る。決まりは &lt;人物&gt;_Body_&lt;隠す服の印の合計&gt;、_Head_、_Wear_&lt;品物ID&gt;、上着の上に着る形は末尾が _over、ほかの服で隠れる服（長靴の下のズボンの裾など）は末尾が _h&lt;隠す服の印の合計&gt;、ある服を着た時だけ出る形（長靴に入れて絞った裾など）は _n&lt;その服の印&gt;。</summary>
        public static Part[] Collect(GameObject who)
        {
            var all = who.GetComponentsInChildren<SkinnedMeshRenderer>(true); var list = new List<Part>();
            foreach (var r in all)
            {
                var q = r.name.Split(new[] { '_' }, 3); if (q.Length < 3) continue;
                string item = q[2]; int need = Tail(ref item, "_n");
                if (q[1] is "Body" or "Head") { if (int.TryParse(item, out int bits)) list.Add(new Part { shape = r, hiddenBy = bits, needs = need }); continue; }
                if (q[1] != "Wear") continue;
                int under = Tail(ref item, "_h");
                bool over = item.EndsWith("_over"), hasOver = Array.Exists(all, x => x.name == r.name + "_over");
                list.Add(new Part { shape = r, id = over ? item.Substring(0, item.Length - 5) : item, needs = over ? Coats : need, hiddenBy = under | (hasOver ? Coats : 0) });
            }
            return list.ToArray();
        }

        /// <summary>名前の末尾の「印の合計」を読み取って取り除く。無ければ 0。</summary>
        static int Tail(ref string s, string mark)
        {
            int i = s.LastIndexOf(mark, StringComparison.Ordinal); if (i < 0 || !int.TryParse(s.Substring(i + mark.Length), out int bits)) return 0; s = s.Substring(0, i); return bits;
        }

        /// <summary>形だけが新しくなって表の参照が切れていると、すべての服が重なって出る。その時は名前から作り直し、最初は何も着ていない姿にする。</summary>
        void Awake()
        {
            var fresh = Collect(gameObject); bool broken = parts == null || parts.Length != fresh.Length || Array.Exists(parts, p => p.shape == null);
            if (broken && fresh.Length > 0) { Debug.LogWarning($"[服] {name}：部品の表が形と合わないので、名前から作り直した"); parts = fresh; }
            if (!shown) Dress();
        }

        void Dress()
        {
            if (parts != null) foreach (var p in parts) if (p.shape != null) p.shape.enabled = (p.hiddenBy & worn) == 0 && (string.IsNullOrEmpty(p.id) || (Bit(p.id) & worn) != 0) && (p.needs == 0 || (p.needs & worn) != 0);
            if (parts != null && rests != null && (worn & Bit("canvas_bag")) != 0) { int i = Array.FindIndex(rests, x => x.clothes == Thick(worn)); if (i >= 0 && rests[i].strap != null) foreach (var p in parts) if (p.id == "canvas_bag" && p.shape != null && p.shape.enabled) p.shape.sharedMesh = rests[i].strap; }
            if (near) Swap();
        }

        /// <summary>近接用の手と袖。kind は Skin・Glove・knit・wool・oil・cuff。</summary>
        [Serializable] public struct Close { public SkinnedMeshRenderer shape; public string kind; }
        [Tooltip("覗いている間だけ使う、細かい手と袖")] public Close[] close; bool near;
        /// <summary>近接用の手が出ているか。</summary>
        public bool CloseHands => near;

        /// <summary>覗いている間 true にする。ふだんの体と服は影だけを残して隠し、細かい手と、着ている服に合った袖を出す。毎こま呼んでよい。</summary>
        public void ShowCloseHands(bool on)
        {
            if (on == near || close == null || close.Length == 0) return; near = on; Swap();
        }
        void Swap()
        {
            if (close == null) return; bool glove = (worn & Bit("work_gloves")) != 0; string sleeve = (worn & Bit("wool_coat")) != 0 ? "wool" : (worn & Bit("oilskin")) != 0 ? "oil" : "knit";
            foreach (var c in close) if (c.shape != null) c.shape.enabled = near && (c.kind == "Skin" ? !glove : c.kind == "Glove" ? glove : c.kind == "cuff" ? glove && sleeve == "knit" : c.kind == sleeve);
            if (parts != null) foreach (var p in parts) if (p.shape != null) p.shape.shadowCastingMode = near ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        [Tooltip("懐中電灯の形と、左手で持つ時の目印")] public GameObject torch; public Transform leftGrip;
        GameObject lampR, lampL; int lamp;

        /// <summary>光の出る面。前（+Z）が照らす向き。懐中電灯を手に出している時だけ返す（出していなければ null）。</summary>
        public Transform TorchLens { get; private set; }

        /// <summary>懐中電灯を手に出す。0 しまう、1 右手、2 左手。Animator の Torch と同じ値を渡す。</summary>
        public void ShowTorch(int hand)
        {
            if (hand == lamp) return; lamp = hand;
            if (hand == 1 && lampR == null) lampR = Lamp(rightHand); if (hand == 2 && lampL == null) lampL = Lamp(leftGrip);
            if (lampR != null) lampR.SetActive(hand == 1); if (lampL != null) lampL.SetActive(hand == 2);
            var now = hand == 1 ? lampR : hand == 2 ? lampL : null; TorchLens = now != null ? now.transform.Find("Lens") : null; Changed?.Invoke();
        }
        GameObject Lamp(Transform at)
        {
            if (torch == null || at == null) return null; var o = Instantiate(torch, at, false); o.name = "torch"; foreach (var t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer; return o;
        }

        /// <summary>右手に物を持つ品物か。懐中電灯を右手（1）と左手（2）のどちらで持つか、持たない（0）かを決めるのに使う。猟銃とバットは両手なので 0。</summary>
        public static int TorchHand(string held) => string.IsNullOrEmpty(held) ? 1 : held is "rifle" or "bat" ? 0 : 2;

        readonly Dictionary<string, GameObject> made = new Dictionary<string, GameObject>();
        string held, onBack, onHip, bagged; int worn; bool shown;

        public GameObject Held { get; private set; }
        /// <summary>姿が変わった時に呼ばれる。持ち物画面の絵を描き直す合図に使う。</summary>
        public event Action Changed;

        /// <summary>true の間、手の物をしまう（乗り越える時など、手を台につく動きのため）。背中が空いていれば背中へ、ふさがっていれば見えなくする。</summary>
        public bool Stowed { get; set; }

        public void Show(Inventory p)
        {
            if (p == null) { Show(null, null, null); return; }
            string hand = p.Held?.Id, behind = p.Back?.Id; if (Stowed) { if (string.IsNullOrEmpty(behind) && p.Held != null && p.Held.Type.Size > 2) behind = hand; hand = null; }
            Show(hand, behind, p.Hip?.Id, p.Bag?.Id, Bit(p.Head?.Id) | Bit(p.Coat?.Id) | Bit(p.Vest?.Id) | Bit(p.Gloves?.Id) | Bit(p.Trousers?.Id) | Bit(p.Shoes?.Id));
        }

        /// <param name="clothes">着ている服の印の合計（Bit(品物ID) を足した数）</param>
        public void Show(string inHand, string behind, string side, string sack = null, int clothes = 0)
        {
            clothes |= Bit(sack);
            if (shown && inHand == held && behind == onBack && side == onHip && sack == bagged && clothes == worn) return;
            shown = true; held = inHand; onBack = behind; onHip = side; bagged = sack; worn = clothes;
            foreach (var o in made.Values) o.SetActive(false);
            Held = Put(weapons, inHand, 'h'); Put(weapons, behind, string.IsNullOrEmpty(sack) ? 'b' : 'n'); Put(weapons, side, 's'); Put(bags, sack, 'p');
            Dress();
            Changed?.Invoke();
        }

        /// <summary>服ごとの、袋の背負い方。clothes は背中の厚みに関わる服（ベストと上着）の印の合計、at と turn は bag の目印から見た置き場所。Editor の BagSetup が測って入れる。</summary>
        [Serializable] public struct Rest { public int clothes; public Vector3 at; public Quaternion turn; [Tooltip("その服の肩に載せ直した肩ひも")] public Mesh strap; }
        public Rest[] rests;
        /// <summary>袋の置き場所を決める服の印だけを残す。</summary>
        public static int Thick(int clothes) => clothes & (Coats | Bit("work_vest"));

        /// <summary>背中の骨に対する体の前の向き。姿勢が変わっても、骨と一緒に回る。</summary>
        Vector3 Behind() => bag != null ? bag.forward : transform.forward;

        GameObject Put(Weapon[] from, string id, char place)
        {
            if (string.IsNullOrEmpty(id) || from == null) return null;
            int i = Array.FindIndex(from, w => w.id == id); if (i < 0 || from[i].prefab == null) return null;
            string key = place + id;                         // 同じ品物を手と背中に同時に持てる
            if (!made.TryGetValue(key, out var o))
            {
                var at = place switch { 'b' => back, 'n' => backBeside != null ? backBeside : back, 's' => hip, 'p' => bag, _ => from[i].leftHand ? leftHand : rightHand }; if (at == null) return null;
                o = Instantiate(from[i].prefab, at, false); o.name = id; made[key] = o;
                foreach (var t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            }
            int rest = place == 'p' && rests != null ? Array.FindIndex(rests, x => x.clothes == Thick(worn)) : -1; if (rest >= 0) o.transform.SetLocalPositionAndRotation(rests[rest].at, rests[rest].turn);
            else if (place is 'b' or 'n' or 'p') o.transform.position = o.transform.parent.position - Behind() * ((worn & Coats) != 0 ? coatDepth : 0);
            if (place is 'b' or 'n') { var s = o.transform.Find("support"); if (s != null && o.transform.Find("grip") != null) o.transform.position -= o.transform.TransformVector(s.localPosition); }      // 銃は原点が握りなので、重さの中心あたりで背負う
            o.SetActive(true); return o;
        }
    }
}
