using UnityEngine;

namespace Vargsund.App
{
    /// <summary>倒れた体を地面の傾きに合わせる。水平のままだと、斜面で頭か足が宙に浮く。</summary>
    public struct GroundFit
    {
        const float Along = 0.8f, Across = 0.3f, Settle = 0.55f, Watch = 3;      // 体の長さと幅の半分。倒れ込みと同じくらいの時間で合わせ、数秒で計算をやめる
        public static bool Off;                                                  // 試験で直す前と比べるため
        Quaternion start; Vector3 from, root; float yaw, time; bool on;

        /// <summary>倒れ始めに1度呼ぶ。at は足もと、look は見た目の体。</summary>
        public void Begin(Transform look, Vector3 at) { start = look.rotation; from = look.position; root = at; yaw = look.eulerAngles.y; time = 0; on = !Off; }
        /// <summary>倒れながら滑った分だけ、足もとを動かす。</summary>
        public void Move(Vector3 at) { from += at - root; root = at; }
        public void Stop() => on = false;

        /// <summary>hips は腰の骨。倒れた先の地面で傾きを測る。</summary>
        public void Tick(Transform look, Transform hips, float dt)
        {
            if (!on) return;
            time += dt; if (time > Watch) { on = false; return; }
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward, right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Vector3 mid = hips != null ? new Vector3(hips.position.x, root.y, hips.position.z) : root;
            float here = Height(root, root.y), a = Height(mid + fwd * Along, here), b = Height(mid - fwd * Along, here), l = Height(mid - right * Across, here), r = Height(mid + right * Across, here), c = Height(mid, here);
            float pitch = Mathf.Clamp((a - b) / (2 * Along), -1.2f, 1.2f), roll = Mathf.Clamp((r - l) / (2 * Across), -1.2f, 1.2f);
            float level = Mathf.Max(c, (a + b) / 2, (l + r) / 2);                 // 盛り上がりの上では埋まらない高さ。くぼみをまたぐ時は両端で支える
            Vector3 normal = new Vector3(0, 1, 0) - fwd * pitch - right * roll;
            Vector3 off = root - mid; float y = level + Vector3.Dot(off, fwd) * pitch + Vector3.Dot(off, right) * roll;
            float t = Mathf.SmoothStep(0, 1, time / Settle);
            look.SetPositionAndRotation(Vector3.Lerp(from, new Vector3(root.x, y, root.z), t), Quaternion.Slerp(start, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, yaw, 0), t));
        }

        /// <summary>その場所の地面の高さ。壁や崖の先（1m 以上の差）は、足もとと同じ高さとみなす。</summary>
        static float Height(Vector3 p, float near)
            => Physics.Raycast(new Vector3(p.x, near + 1, p.z), Vector3.down, out var h, 2.2f, WorldLink.Walls, QueryTriggerInteraction.Ignore) ? h.point.y : near;
    }
}
