using UnityEngine;

namespace Vargsund.Characters
{
    /// <summary>
    /// 腕を前や上へ出した時に、肩の付け根が絞られてつぶれるのを防ぐ。鎖骨に対する上腕のねじれを取り出し、付け根の骨では全部、中ほどの骨では半分戻す。
    /// 肩の丸みの骨は、ねじれを除いた腕の振りの半分だけ回す（骨と重みは Tools/characters/shoulder_bones.py）。すべての動きと手の合わせ込みが終わった後に働く。
    /// </summary>
    [DefaultExecutionOrder(301)]
    public sealed class ShoulderTwist : MonoBehaviour
    {
        /// <summary>rest は基準の姿勢の、親から見た向き。axis は上腕から見たひじの方向。</summary>
        [System.Serializable] public struct Arm { public Transform upper, root, middle, swing; public Quaternion upperRest, rootRest, middleRest, swingRest; public Vector3 axis; }
        public Arm[] arms;
        void LateUpdate() => Solve();
        public void Solve()
        {
            if (arms == null) return;
            foreach (var a in arms)
            {
                if (a.upper == null || a.root == null || a.middle == null || a.swing == null) continue;
                var turn = a.upper.localRotation * Quaternion.Inverse(a.upperRest); var ax = a.upperRest * a.axis; float t = Twist(turn, ax);
                a.root.localRotation = Quaternion.AngleAxis(-t, a.axis) * a.rootRest; a.middle.localRotation = Quaternion.AngleAxis(-t * .5f, a.axis) * a.middleRest;
                a.swing.localRotation = Quaternion.Slerp(Quaternion.identity, turn * Quaternion.AngleAxis(-t, ax), .5f) * a.swingRest;
            }
        }
        /// <summary>回転のうち、軸まわりの分（度、-180〜180）。</summary>
        public static float Twist(Quaternion q, Vector3 axis) { float t = 2 * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg; return t > 180 ? t - 360 : t < -180 ? t + 360 : t; }
    }
}
