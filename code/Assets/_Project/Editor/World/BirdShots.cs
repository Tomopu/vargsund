using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>カラスとカモメの、とまる・歩く・飛び立つ・飛ぶ・降りる姿を、再生しながら 5m と 40m から撮る。-quit は付けない。</summary>
    [InitializeOnLoad]
    public static class BirdShots
    {
        const string Key = "VargsundBirdShots"; static IEnumerator<float> run; static float until; static readonly System.Text.StringBuilder log = new();
        static BirdShots() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }
        public static void Run() { EditorSceneManager.OpenScene(WorldBuilder.Scene); SessionState.SetBool(Key, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode(); }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return; run ??= Steps(); if (Time.time < until) return; int code = 0; try { if (run.MoveNext()) { until = Time.time + run.Current; return; } } catch (System.Exception e) { code = 7; log.AppendLine(e.ToString()); Debug.LogException(e); }
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/birds.txt", log.ToString()); Debug.Log("[birds]\n" + log); EditorApplication.Exit(code);
        }
        /// <summary>目と鳥の間にかかる木の数。</summary>
        static int Trees(ScatterData d, Vector3 e, Vector3 at)
        {
            var v = at - e; v.y = 0; float l = v.magnitude; v /= l; int n = 0; foreach (var k in d.kinds) { if (k.height < 6) continue; for (int i = 0; i < k.data.Length; i += 5) { var w = new Vector3(k.data[i] - e.x, 0, k.data[i + 2] - e.z); float t = Vector3.Dot(w, v); if (t > -2 && t < l + 1 && (w - v * t).magnitude < k.radius + .4f) n++; } } return n;
        }
        static IEnumerator<float> Steps()
        {
            yield return .4f; var env = Object.FindFirstObjectByType<WorldEnvironment>(); env.run = false; env.Snap(11.5f, Weather.Overcast); var d = Object.FindFirstObjectByType<WorldScatter>().data; var cam = WorldShots.Cam(); cam.tag = "MainCamera"; var b = Object.FindFirstObjectByType<Birds>();
            foreach (var kind in new[] { "crow", "gull" })
            {
                var f = b.flocks.First(q => q.kind == kind && !q.soar && q.spots.All(s => s.y < d.Height(s.x, s.z) + .1f)); cam.transform.position = f.centre + new Vector3(0, 2, -9); yield return 1.2f; float up = kind == "gull" ? .3f : .16f;
                // 同じ瞬間を 5m と 40m から。40m は同じ画角で大きく撮り、鳥のまわりを切り出す
                void Two(string pose, Birds.Bird q) { for (int k = 0; k < 2; k++) { float dist = k == 0 ? 5 : 40; Vector3 at = q.pos + Vector3.up * (q.mode == Birds.Mode.Perch ? up : 0), best = default; float bs = -1e9f; for (int a = 0; a < 16; a++) { float g = (q.yaw + 55 + a * 22.5f) * Mathf.Deg2Rad; var e = at + new Vector3(Mathf.Sin(g), 0, Mathf.Cos(g)) * dist; e.y = Mathf.Max(at.y + .5f, Mathf.Max(0, d.Height(e.x, e.z)) + 1.6f); float s = -a * .1f - Trees(d, e, at) * 9 - (Physics.Linecast(e, at + Vector3.up * .1f) ? 50 : 0) - (d.Roof(e.x, e.z) > .1f ? 50 : 0); if (s > bs) { bs = s; best = e; } } WorldShots.Shoot(cam, $"birds/{kind}_{pose}_{dist:0}m", best, at, 60, k == 0 ? 1600 : 3200, k == 0 ? 1000 : 2000); if (k == 1) log.AppendLine($"{kind} {pose} {Vector3.Distance(best, at):0.0}m 描画命令 {b.DrawCalls} {b.Triangles} 三角形"); } cam.transform.position = f.centre + new Vector3(0, 2, -9); }
                { var q = f.birds.First(); q.next = 9; q.peck = false; q.head = q.headTo = .3f; q.pitch = 0; yield return .1f; Two("perch", q); }
                { Birds.Bird w = null; for (int k = 0; k < 400 && w == null; k++) { w = f.birds.FirstOrDefault(q => q.walk > .95f && (q.goal - q.off).magnitude > .25f); yield return .05f; } if (w == null) log.AppendLine($"{kind} 歩かなかった"); else { var a = w.pos; for (int k = 0; k < 4; k++) { if (k == 1) Two("walk", w); WorldShots.Shoot(cam, $"birds/{kind}_step_{k}", w.pos + Quaternion.Euler(0, w.yaw + 90, 0) * Vector3.forward * 1.5f + Vector3.up * .5f, w.pos + Vector3.up * up * .8f, 34, 800, 600); yield return kind == "gull" ? .16f : .09f; } log.AppendLine($"{kind} 歩いた {Vector3.Distance(a, w.pos):0.00}m"); } }
                Birds.Startle(f.centre + Vector3.right * 40, 70); { var q = f.birds[0]; while (q.mode != Birds.Mode.Fly) yield return .01f; for (int k = 0; k < 4; k++) { yield return k == 0 ? .05f : .10f; WorldShots.Shoot(cam, $"birds/{kind}_up_{k}", q.pos + new Vector3(2.4f, .5f, -2.4f), q.pos, 40, 800, 600); if (k == 1) Two("takeoff", q); } }
                yield return 7; { var q = f.birds[0]; Two("fly", q); }
                f.quiet = f.wait; { Birds.Bird q = null; for (int k = 0; k < 1500 && q == null; k++) { q = f.birds.FirstOrDefault(x => x.mode == Birds.Mode.Land && (f.spots[x.spot] - x.pos).magnitude < 1.3f); if (f.birds.All(x => x.mode == Birds.Mode.Fly)) f.quiet = f.wait; yield return .02f; } if (q == null) log.AppendLine($"{kind} 降りなかった"); else { Two("land", q); for (int k = 0; k < 4; k++) { WorldShots.Shoot(cam, $"birds/{kind}_down_{k}", q.pos + new Vector3(2.0f, .4f, -2.0f), q.pos, 40, 800, 600); yield return .22f; } } }
            }
        }
    }
}
