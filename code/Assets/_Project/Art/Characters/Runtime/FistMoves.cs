using UnityEngine;

namespace Vargsund.Characters
{
    /// <summary>
    /// 素手の攻撃の時刻表。Attack を送るたびに ジャブ → ストレート → フック の順で出て、間が空くと最初へ戻る。
    /// 当たり判定は、Attack を送ってからではなく Now で得た「今の1発」の経過時間が Hit を過ぎた所で行う（前の1発の途中で送った分は、少し遅れて始まるため）。
    /// </summary>
    public static class FistMoves
    {
        /// <summary>Hit は始まってから当たるまで、Next は次の1発へつながり始める時刻、Seconds は全体（秒）。Reach は胸から拳までの前の距離の目安（男・女 m）。</summary>
        public readonly struct Move { public readonly string State; public readonly float Hit, Next, Seconds, ReachM, ReachF; public Move(string s, float h, float n, float l, float m, float f) { State = s; Hit = h; Next = n; Seconds = l; ReachM = m; ReachF = f; } }
        public static readonly Move[] All = { new("Fists_JabL", .15f, .30f, .567f, .79f, .68f), new("Fists_CrossR", .20f, .42f, .767f, .79f, .68f), new("Fists_HookR", .24f, .52f, .800f, .59f, .51f) };
        /// <summary>打ち終えて構えに戻ってから、この秒数の間に次を送れば続きの1発になる。</summary>
        public const float Window = .9f;
        /// <summary>上半身の層。</summary>
        public const int Layer = 1;

        /// <summary>今出している1発の番号（0 ジャブ、1 ストレート、2 フック、出していなければ -1）と、始まってからの秒数。</summary>
        public static int Now(Animator a, out float time)
        {
            var s = a.GetCurrentAnimatorStateInfo(Layer); int i = Of(s); if (a.IsInTransition(Layer)) { var n = a.GetNextAnimatorStateInfo(Layer); int j = Of(n); if (j >= 0) { s = n; i = j; } else i = -1; }
            time = i < 0 ? 0 : s.normalizedTime * All[i].Seconds; return i;
        }
        static int Of(AnimatorStateInfo s) { for (int i = 0; i < All.Length; i++) if (s.IsName(All[i].State)) return i; return -1; }
    }
}
