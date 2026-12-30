using UnityEngine;

namespace Vargsund.Characters
{
    /// <summary>背負い袋の目印を、背骨2本の動きの間に置く。1本だけに付けると、しゃがんだ時や走る時に、丸まった背中から袋が離れる。</summary>
    [DefaultExecutionOrder(302)]
    public sealed class BagRide : MonoBehaviour
    {
        public Transform mark, low, high; [Tooltip("下の骨に付いて行く割合")] public float share = .75f;
        public Vector3 lowAt, highAt; public Quaternion lowTurn = Quaternion.identity, highTurn = Quaternion.identity;
        void LateUpdate() => Solve();
        public void Solve() { if (mark == null || low == null || high == null) return; mark.SetPositionAndRotation(Vector3.Lerp(high.TransformPoint(highAt), low.TransformPoint(lowAt), share), Quaternion.Slerp(high.rotation * highTurn, low.rotation * lowTurn, share)); }
    }
}
