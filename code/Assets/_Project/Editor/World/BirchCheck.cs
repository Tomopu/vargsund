using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>白樺を近く・中くらい・遠くと、形が切り替わる距離の前後で撮る。</summary>
    public static class BirchCheck
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(WorldBuilder.Scene); var env = Object.FindFirstObjectByType<WorldEnvironment>(); env.Snap(11.5f, Weather.Overcast); var sc = Object.FindFirstObjectByType<WorldScatter>(); var d = sc.data; var k = d.kinds.First(q => q.name == "birch"); var cam = WorldShots.Cam(); var log = new System.Text.StringBuilder();
            // まわりに木が少なく、70m 先まで見通せる 1 本を選ぶ
            var all = d.kinds.Where(q => q.height > 6).SelectMany(q => Enumerable.Range(0, q.data.Length / 5).Select(i => new Vector3(q.data[i * 5], q.data[i * 5 + 1], q.data[i * 5 + 2]))).ToList(); Vector3 best = default, dir = default; float bs = -1; int n = k.data.Length / 5;
            for (int i = 0; i < n; i++) { var p = new Vector3(k.data[i * 5], k.data[i * 5 + 1], k.data[i * 5 + 2]); if (d.Roof(p.x, p.z) > 0) continue; for (int a = 0; a < 12; a++) { var v = Quaternion.Euler(0, a * 30, 0) * Vector3.forward; float s = 0; foreach (var q in all) { var w = q - p; float t = Vector3.Dot(w, v); if (t > 1 && t < 80 && (w - v * t).magnitude < 5 + t * .10f) s -= 1; } var e = p + v * 72; if (d.Height(e.x, e.z) < .5f || Mathf.Abs(d.Height(e.x, e.z) - p.y) > 9) s -= 50; if (s > bs || bs == -1) { bs = s; best = p; dir = v; } } }
            float ls = sc.lodScale, near = k.nearEnd * ls, far = k.midEnd * ls; log.AppendLine($"白樺 {n} 本 / 撮る木 {best} / 切り替わり 近→中 {near:0.0}m 中→遠 {far:0.0}m（木の遠景 {WorldScatter.TreeFar * ls:0.0}m） / 三角形 近 {k.near.Sum(q => q.mesh.GetIndexCount(q.sub)) / 3} 中 {k.mid.Sum(q => q.mesh.GetIndexCount(q.sub)) / 3}");
            float zm = Mathf.Tan(30 * Mathf.Deg2Rad) / .577f; near /= zm; far /= zm; void S(string nm, float dist) { var e = best + dir * dist; e.y = d.Height(e.x, e.z) + 1.65f; WorldShots.Shoot(cam, "birch/" + nm, e, best + Vector3.up * (dist < 9 ? 4.6f : 5.6f), 60, 3200, 3200); }
            S("near", 7); S("mid", near + 9); S("far", far + 5); S("sw1_a", near - 4); S("sw1_b", near + .8f); S("sw2_a", far - 7.5f); S("sw2_b", far + 1); Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/birch.txt", log.ToString()); Debug.Log("[birch]\n" + log);
        }
    }
}
