using UnityEngine;

namespace Vargsund.Characters
{
    /// <summary>
    /// 手首を回した分を、前腕の途中の2本の補助の骨へ 45% と 90% ずつ配る（場所の割合と同じ。Tools/characters/twist_bones.py）。人の前腕と同じように、ひじから手首まで少しずつねじれる。
    /// 補助の骨が無い形では何もしない。すべての動きと手の合わせ込みが終わった後に働く。
    /// </summary>
    [DefaultExecutionOrder(300)]
    public sealed class ForearmTwist : MonoBehaviour
    {
        [System.Serializable] public struct Arm { public Transform fore, hand, near, far; public Quaternion rest; public Vector3 axis; }
        public Arm[] arms;
        void LateUpdate() => Solve();
        public void Solve()
        {
            if (arms == null) return;
            foreach (var a in arms)
            {
                if (a.fore == null || a.hand == null || a.near == null || a.far == null) continue;
                // 手の向きの変化から、前腕の軸まわりの分だけを取り出す
                var q = a.hand.localRotation * Quaternion.Inverse(a.rest); float along = Vector3.Dot(new Vector3(q.x, q.y, q.z), a.axis), angle = 2 * Mathf.Atan2(along, q.w) * Mathf.Rad2Deg; if (angle > 180) angle -= 360; if (angle < -180) angle += 360;
                a.near.localRotation = Quaternion.AngleAxis(angle * .45f, a.axis); a.far.localRotation = Quaternion.AngleAxis(angle * .90f, a.axis);
            }
        }
    }
}
