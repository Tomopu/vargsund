using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Vargsund.World
{
    /// <summary>蝶番で回る扉。閉まっている間は経路をふさぐ。動いている間は人を押さず、すり抜ける。</summary>
    public sealed class Door : MonoBehaviour
    {
        /// <summary>開け閉めにかかる時間（秒）。</summary>
        public const float Seconds = .6f;
        static readonly List<Door> all = new();
        static readonly Collider[] hits = new Collider[16];

        [SerializeField] Transform leaf;
        [SerializeField] NavMeshObstacle obstacle;
        [SerializeField] BoxCollider solid;
        [SerializeField] bool open, locked;
        [SerializeField] int id;
        [SerializeField, Tooltip("蝶番の +z 側・-z 側へ、壁や家具に当たらず開ける角度")] float front = 100, back = 100;
        [SerializeField, Tooltip("屋内がある側。+1 / -1、0 = 両側とも屋内")] int indoor;
        [SerializeField] float openAngle = 100;
        [SerializeField] Renderer[] whole; [SerializeField] Renderer hang, bits; bool broken;
        float angle, from, clock = 1; bool settle;

        /// <summary>今ある扉すべて。</summary>
        public static IReadOnlyList<Door> All => all;
        /// <summary>位置から決まる番号。世界を作り直しても、扉の位置が同じなら変わらない。</summary>
        public int Id => id;
        public bool Open => open;
        /// <summary>鍵。閉まっている扉を外から開けられなくする。屋内の側からはいつでも開くので、閉じ込められない。</summary>
        public bool Locked { get => locked; set => locked = value; }
        public bool Moving => clock < 1;
        /// <summary>開け閉めが始まった時に1回。</summary>
        public event Action<Door> Moved;
        /// <summary>戸口の中央（音や操作表示の位置）。</summary>
        public Vector3 Center => transform.TransformPoint(obstacle.center);
        public static Door Find(int id) { foreach (var d in all) if (d.id == id) return d; return null; }

        /// <summary>破られた扉か。</summary>
        public bool Broken => broken;
        /// <summary>破られた姿にする／戻す。割れた板が蝶番に残って傾き、破片は開いた側の床に散る。戸板の当たり判定は無くなり、経路も塞がらない。開け閉めの状態は変えない。</summary>
        public void SetBroken(bool value)
        {
            broken = value; if (whole != null) foreach (var r in whole) if (r) r.enabled = !value; if (hang) hang.enabled = value;
            if (bits) { bits.enabled = value; bits.transform.localScale = new Vector3(1, 1, openAngle > 0 ? -1 : 1); } // 開く側へ飛ぶ
            solid.enabled = !value; obstacle.enabled = !value && !open;
        }

        void OnEnable() { all.Add(this); Snap(); }
        void OnDisable() => all.Remove(this);

        /// <summary>from は押した人の位置。その反対側へ開く。</summary>
        public void Toggle(Vector3 from)
        {
            if (open) { if (!Occupied()) Begin(false); return; } // 戸口に人がいる間は閉めない
            if (!CanOpen(from)) return;
            bool plus = transform.InverseTransformPoint(from).z > 0; float away = plus ? back : front, near = plus ? front : back;
            // +z にいる人には -z 側へ（+の角度）。反対側が家具でつかえる時だけ手前へ開く
            float a = plus ? away : -away, b = plus ? -near : near; bool first = away >= 60 || away >= near;
            if (first && near >= 60 && Crowded(a) && !Crowded(b)) first = false; // 向かいの扉の戸板と重なるなら、反対へ
            openAngle = first ? a : b;
            Begin(true);
        }
        /// <summary>この位置の人が開けられるか。鍵が掛かっていても、屋内からは開く。</summary>
        public bool CanOpen(Vector3 from) => !locked || indoor == 0 || transform.InverseTransformPoint(from).z * indoor > 0;

        /// <summary>保存から戻す時に使う。動きも知らせも無く、すぐその状態になる。</summary>
        public void Restore(bool isOpen, bool isLocked) { open = isOpen; locked = isLocked; Snap(); }

        void Begin(bool value) { open = value; from = angle; clock = 0; settle = false; solid.isTrigger = true; obstacle.enabled = !open && !broken; Moved?.Invoke(this); }
        void Snap() { clock = 1; settle = false; angle = open ? openAngle : 0; if (!leaf) return; leaf.localRotation = Quaternion.Euler(0, angle, 0); solid.isTrigger = false; obstacle.enabled = !open && !broken; }

        void Update()
        {
            if (clock < 1)
            {
                clock = Mathf.Min(1, clock + Time.deltaTime / Seconds); angle = Mathf.Lerp(from, open ? openAngle : 0, clock * clock * (3 - 2 * clock)); leaf.localRotation = Quaternion.Euler(0, angle, 0); settle = clock >= 1;
            }
            else if (settle && !Touching(solid.transform.TransformPoint(solid.center), Vector3.Scale(solid.size, solid.transform.lossyScale) * .5f, solid.transform.rotation)) { solid.isTrigger = false; settle = false; } // 板に重なった人が離れてから固める
        }
        /// <summary>この角度まで開くと、ほかの扉の戸板に重なるか。</summary>
        bool Crowded(float a)
        {
            var q = transform.rotation * Quaternion.Euler(0, a, 0); var size = Vector3.Scale(solid.size, leaf.localScale);
            int n = Physics.OverlapBoxNonAlloc(leaf.position + q * new Vector3(size.x * .5f, size.y * .5f, 0), new Vector3(size.x * .5f, .8f, .04f), hits, q, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++) if (hits[i] != solid && hits[i].GetComponentInParent<Door>() is { open: true }) return true;
            return false;
        }
        bool Occupied() => Touching(Center, new Vector3(obstacle.size.x * .5f, .9f, .22f), transform.rotation);
        static bool Touching(Vector3 c, Vector3 half, Quaternion q)
        {
            int n = Physics.OverlapBoxNonAlloc(c, half, hits, q, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++) if (hits[i] is CharacterController || hits[i].GetComponentInParent<NavMeshAgent>()) return true;
            return false;
        }

#if UNITY_EDITOR
        public void SetupBroken(Renderer[] w, Renderer h, Renderer b) { whole = w; hang = h; bits = b; }
        public Transform Leaf => leaf; public float Front => front; public float Back => back; public int Indoor => indoor;
        public void Setup(Transform l, NavMeshObstacle o, BoxCollider s, bool isOpen) { leaf = l; obstacle = o; solid = s; open = isOpen; Snap(); }
        /// <summary>組み立ての最後に、開ける角度・屋内の側・番号を書き込む。</summary>
        public void Fit(float plus, float minus, int inside, int number) { front = plus; back = minus; indoor = inside; id = number; bool f = front >= back; openAngle = f ? -front : back; Snap(); }
        public static int IdOf(Vector3 p) => (Mathf.RoundToInt(p.x * 2) + 2048) * 4096 + Mathf.RoundToInt(p.z * 2) + 2048;
#endif
    }
}
