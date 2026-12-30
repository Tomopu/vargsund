using UnityEngine;
using UnityEngine.AI;

namespace Vargsund.Characters
{
    /// <summary>
    /// 感染者の動きの選び方と、足の運び。追う足を実際の速さと体の大きさに合わせ、襲い方を毎回選び、踏み込む間の足を地面に合わせる。
    /// State（InfectedState の番号）は外から渡される。State が変わった次の Update で、Animator が動く前に決める。
    /// </summary>
    [DefaultExecutionOrder(290)]
    public sealed class InfectedMoves : MonoBehaviour
    {
        public const float Fast = 4.8f, Limping = 2.9f;      // 追う動きの本来の速さ（m/s）
        public const int Grab = 0, ClawR = 1, ClawL = 2, Lunge = 3;
        /// <summary>動きを作った体に対する、この体の大きさ。歩幅がこの倍率で縮む。</summary>
        public float size = 1;
        static readonly int State = Animator.StringToHash("State"), Stride = Animator.StringToHash("Stride"), Limp = Animator.StringToHash("Limp"), Kind = Animator.StringToHash("AttackKind"), Moving = Animator.StringToHash("Moving"), Strike = Animator.StringToHash("Strike");
        Animator body; NavMeshAgent agent; int last = -1, before = -1; float recent, was; bool moving;

        void Awake() { body = GetComponent<Animator>(); agent = GetComponentInParent<NavMeshAgent>(); }
        void Start() { if (agent == null) agent = GetComponentInParent<NavMeshAgent>(); }
        void Update()
        {
            if (agent == null || body == null) return; Vector3 v = agent.enabled ? agent.velocity : Vector3.zero; v.y = 0; Tick(Time.deltaTime, v.magnitude, agent.speed);
        }
        void LateUpdate() => Plant(Time.deltaTime);

        /// <summary>speed は今の速さ、run はその個体の追う速さ。</summary>
        public void Tick(float dt, float speed, float run)
        {
            if (body == null) body = GetComponent<Animator>();
            int state = body.GetInteger(State);
            if (state == 3 && last != 3) { before = Choose(before, recent, Random.value); body.SetInteger(Kind, before); }      // 攻撃に入ると速さは0になるので、直前の速さで選ぶ
            // 走り出しと止まり際を、速さの増減で見分ける。止まりかけで走り出しの動きに戻らないように
            float step = 1.2f * dt; if (speed > was + step && speed > .2f) moving = true; else if (speed < .2f || speed < was - step && speed < 2) moving = false;
            recent = Mathf.Max(speed, recent - 25 * dt); last = state; was = speed; body.SetBool(Moving, moving);
            if (state != 2) return;
            bool slow = run < 3.6f; body.SetBool(Limp, slow); body.SetFloat(Stride, Mathf.Clamp(speed / ((slow ? Limping : Fast) * size), .3f, 1.4f));
        }

        /// <summary>つかむ・右・左・組み付くを 3:3:3:1。直前と同じ物は選ばず、組み付くのは走ってきた時だけ。</summary>
        public static int Choose(int before, float speed, float roll)
        {
            float[] w = { 3, 3, 3, speed >= 3 ? 1 : 0 }; if (before >= 0) w[before] = 0; float all = w[0] + w[1] + w[2] + w[3], x = roll * all;
            for (int i = 0; i < 4; i++) { if (w[i] > 0 && x < w[i]) return i; x -= w[i]; }
            return before == Grab ? ClawR : Grab;
        }

        // ---- 踏み込む間の足 ----
        // 襲う動きの足はその場で踏み替える作りで、体はゲームが最大 0.85m 進める。進む間は後ろ足を浮かせて跳び込み、前の左足が着いたらそこに止めて、体だけをその上へ進める
        const float Down = .467f, Up = .967f, Rise = .07f;       // 左足が着く時刻、離れる時刻、浮かせる高さ（m）
        Transform[] legL, legR; Vector3 at, held; float lift, time = -1; bool pinned;

        /// <summary>襲う動きの時刻（秒）。ほかの動きなら -1。</summary>
        float Striking()
        {
            var n = body.GetNextAnimatorStateInfo(0); if (body.IsInTransition(0) && n.tagHash == Strike) return n.normalizedTime * n.length;
            var c = body.GetCurrentAnimatorStateInfo(0); return c.tagHash == Strike ? c.normalizedTime * c.length : -1;
        }

        public void Plant(float dt)
        {
            if (body == null || dt <= 0) return; float t = Striking(); Vector3 here = transform.position, moved = here - at; at = here;
            if (t < 0) { time = -1; lift = 0; pinned = false; return; }
            if (time < 0 || t < time) { time = t; lift = 0; pinned = false; moved = Vector3.zero; } time = t; moved.y = 0;
            legL ??= Leg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot); legR ??= Leg(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
            float speed = moved.magnitude / dt; lift = Mathf.MoveTowards(lift, t < .56f ? Mathf.Clamp01(speed / .6f) : 0, dt / (speed > .2f ? .05f : .10f));
            if (lift > 0) { Reach(legR, legR[2].position + Vector3.up * (Rise * lift)); if (t < Down) Reach(legL, legL[2].position + Vector3.up * (Rise * lift * Mathf.Clamp01((Down - t) / .08f))); }
            if (t < Down) return;
            if (!pinned) { pinned = true; held = legL[2].position; }
            float k = 1 - Mathf.Clamp01((t - Up) / .12f); if (k <= 0) return; Vector3 foot = legL[2].position, off = held - foot; off.y = 0; Reach(legL, foot + Vector3.ClampMagnitude(off, .35f) * k);
        }
        Transform[] Leg(HumanBodyBones a, HumanBodyBones b, HumanBodyBones c) => new[] { body.GetBoneTransform(a), body.GetBoneTransform(b), body.GetBoneTransform(c) };

        /// <summary>足首を goal へ置く。ひざの向きと足の向きは保つ。</summary>
        static void Reach(Transform[] g, Vector3 goal)
        {
            Vector3 a = g[0].position, b = g[1].position, c = g[2].position; var keep = g[2].rotation; float ab = (b - a).magnitude, bc = (c - b).magnitude, d = Mathf.Clamp((goal - a).magnitude, Mathf.Abs(ab - bc) + .01f, (ab + bc) * .998f);
            Vector3 axis = Vector3.Cross(b - a, c - b); if (axis.sqrMagnitude < 1e-8f) axis = g[0].right; axis.Normalize();
            float now = Vector3.Angle(a - b, c - b), want = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - d * d) / (2 * ab * bc), -1, 1)) * Mathf.Rad2Deg;
            g[1].rotation = Quaternion.AngleAxis(now - want, axis) * g[1].rotation; g[0].rotation = Quaternion.FromToRotation(g[2].position - a, goal - a) * g[0].rotation; g[2].rotation = keep;
        }
    }
}
