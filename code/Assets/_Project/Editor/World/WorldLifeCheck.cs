using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>鳥と波打ちぎわを再生して撮り、飛び立つ・戻る・描画命令の数を確かめる。-quit は付けない。</summary>
    [InitializeOnLoad]
    public static class WorldLifeCheck
    {
        const string Key = "VargsundLifeCheck"; static IEnumerator<float> run; static float until; static int bad; static readonly StringBuilder log = new();
        static WorldLifeCheck() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }
        public static void Run() { EditorSceneManager.OpenScene(WorldBuilder.Scene); SessionState.SetBool(Key, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode(); }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return; run ??= Steps(); if (Time.time < until) return; try { if (run.MoveNext()) { until = Time.time + run.Current; return; } } catch (System.Exception e) { bad++; log.AppendLine(e.ToString()); Debug.LogException(e); }
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/life.txt", log.ToString()); Debug.Log("[life]\n" + log); EditorApplication.Exit(bad == 0 ? 0 : 7);
        }
        static void P(bool ok, string s) { if (!ok) bad++; log.AppendLine((ok ? "合格 " : "不合格 ") + s); }
        static IEnumerator<float> Steps()
        {
            yield return .4f; var env = Object.FindFirstObjectByType<WorldEnvironment>(); env.run = false; env.Snap(11.5f, Weather.Overcast); var d = Object.FindFirstObjectByType<WorldScatter>().data; var cam = WorldShots.Cam(); cam.tag = "MainCamera"; var b = Object.FindFirstObjectByType<Birds>(); int flew = 0; string kind = ""; Birds.Flew += (p, k) => { flew++; kind = k; };
            float G(float x, float z) => Mathf.Max(0, d.Height(x, z)); var all = b.flocks.ToList(); int ci = all.FindIndex(f => f.kind == "crow"), gi = all.FindIndex(f => f.kind == "gull" && !f.soar);
            foreach (var f in all.Where(f => !f.soar)) { int n = f.spots.Count(s => s.y > d.Height(s.x, s.z) - .06f); P(n == f.spots.Length, $"とまる場所 {f.kind} ({f.centre.x:0},{f.centre.z:0}) {n}/{f.spots.Length}、地面から {f.spots.Min(s => s.y - d.Height(s.x, s.z)):0.00}〜{f.spots.Max(s => s.y - d.Height(s.x, s.z)):0.00}m"); }
            // とまる姿を近くから
            foreach (var (n, i) in new[] { ("crow_road", ci), ("gull_beach", gi), ("crow_roof", ci + 1) })
            {
                var f = b.flocks[i]; cam.transform.position = f.centre + new Vector3(0, 2, -8); yield return 1.5f; P(f.birds.All(q => q.mode == Birds.Mode.Perch), $"{n} とまっている"); var a = f.birds[0].pos; float y = f.birds[0].yaw * Mathf.Deg2Rad; var side = new Vector3(Mathf.Cos(y), 0, -Mathf.Sin(y)); WorldShots.Shoot(cam, $"life/{n}_near", a + side * (f.kind == "crow" ? 1.1f : 1.45f) + Vector3.up * (f.kind == "crow" ? .45f : .62f) + new Vector3(Mathf.Sin(y), 0, Mathf.Cos(y)) * .4f, a + Vector3.up * (f.kind == "crow" ? .13f : .29f), 30); var o = a - f.centre; o.y = 0; var e = a + o.normalized * 5 + Vector3.up * 1.5f; WorldShots.Shoot(cam, $"life/{n}", new Vector3(e.x, Mathf.Max(e.y, G(e.x, e.z) + 1.5f), e.z), new Vector3(f.centre.x, a.y + .2f, f.centre.z), 50); P(b.DrawCalls <= 5, $"{n} 描画命令 {b.DrawCalls} / {b.Triangles} 三角形");
            }
            // 銃声で飛び立ち、離れると戻る
            {
                var f = b.flocks[ci]; cam.transform.position = f.centre + new Vector3(3, 1.6f, -9); yield return .5f; flew = 0; Birds.Startle(f.centre + Vector3.right * 40, 60); P(flew >= 1 && kind == "crow", $"銃声で飛び立つ知らせ {flew} 回 {kind}"); var e = f.centre + new Vector3(2, 0, -7); for (int k = 0; k < 5; k++) { yield return k == 0 ? .28f : .22f; WorldShots.Shoot(cam, $"life/fly_{k}", new Vector3(e.x, G(e.x, e.z) + 1.6f, e.z), f.centre + Vector3.up * (1.0f + k * .7f), 48); } yield return 1.5f; P(f.birds.All(q => q.mode == Birds.Mode.Fly), "全部飛んでいる");
                yield return 5; { var q = f.birds[0]; WorldShots.Shoot(cam, "life/crow_air", q.pos + new Vector3(1.4f, .9f, -1.4f), q.pos + Vector3.up * .15f, 38); }
                cam.transform.position = f.centre + new Vector3(3, 1.6f, -9); f.quiet = f.wait; Time.timeScale = 4; yield return 70; Time.timeScale = 1; int on = f.birds.Count(q => q.mode == Birds.Mode.Perch); P(on == f.count, $"静かになると戻る {on}/{f.count}");
            }
            // 走って近づくと飛び立つ
            { int was = flew; var f = b.flocks[ci]; var man = new GameObject("man").AddComponent<CharacterController>(); man.enabled = false; man.transform.position = new Vector3(f.centre.x, G(f.centre.x, f.centre.z - 26) + 1.1f, f.centre.z - 26); man.enabled = true; float t = 0; yield return 1.7f; int fr = Time.frameCount; while (t < 14 && flew == was) { if (Time.frameCount != fr) { fr = Time.frameCount; var to = f.centre - man.transform.position; to.y = 0; man.Move(to.normalized * 5.2f * Time.deltaTime + Vector3.down * .05f); t += Time.deltaTime; } yield return 0; } P(flew > was, $"走って近づくと {Vector3.Distance(man.transform.position, f.centre):0.0}m で飛び立つ"); Object.Destroy(man.gameObject); }
            // 空のカモメ
            var eye = new Vector3(-72, G(-72, -366) + 1.65f, -366); cam.transform.position = eye; yield return 3; { var q = b.flocks[0].birds[0]; WorldShots.Shoot(cam, "life/gull_air", q.pos + new Vector3(1.7f, -.6f, 1.7f), q.pos + Vector3.up * .18f, 42); WorldShots.Shoot(cam, "life/gull_sky", eye, new Vector3(-84, 12, -392), 58); P(b.DrawCalls <= 5, $"浜の空 描画命令 {b.DrawCalls} / {b.Triangles} 三角形"); }
            // 波打ちぎわ。1つの波を 1 秒おきに
            Vector3 Edge(float x, float z0) { float z = z0; while (d.Height(x, z) > .10f && z > -470) z -= .25f; return new Vector3(x, d.Height(x, z), z); } var sh = Edge(-60, -345); log.AppendLine($"  水ぎわ {sh}");
            cam.transform.position = sh + new Vector3(3, 1.65f, 3); yield return 1; for (int k = 0; k < 7; k++) { WorldShots.Shoot(cam, $"life/wave_{k}", sh + new Vector3(4.5f, 1.65f, 3.0f), sh + new Vector3(-3.5f, -.1f, -3.2f), 58); yield return .92f; }
            WorldShots.Shoot(cam, "life/wave_wide", sh + new Vector3(10, 1.8f, 5), sh + new Vector3(-24, .2f, -10), 58); WorldShots.Shoot(cam, "life/wave_foot", sh + new Vector3(.6f, 1.6f, 1.4f), sh + new Vector3(-.6f, 0, -.8f), 58);
            foreach (var (n, h, we) in new[] { ("storm", 12f, Weather.Storm), ("dusk", 17.3f, Weather.Clear), ("night", 22.5f, Weather.Overcast) }) { env.Snap(h, we); yield return .8f; WorldShots.Shoot(cam, "life/wave_" + n, sh + new Vector3(10, 1.8f, 5), sh + new Vector3(-24, .2f, -10), 58); } env.Snap(11.5f, Weather.Overcast);
            // 岩のしぶき。波が当たってから 0.3〜0.9 秒
            { var sp = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("Splash_")).ToList(); P(sp.Count > 0, $"しぶき {sp.Count} 組 {sp.Sum(m => m.sharedMesh.GetIndexCount(0) / 3)} 三角形"); var m0 = sp.OrderBy(m => (m.GetComponent<Renderer>().bounds.center - new Vector3(-80, 0, -390)).sqrMagnitude).First().sharedMesh; var vs = m0.vertices; var ss = new List<Vector4>(); m0.GetUVs(1, ss); int bi = 0; float bd = 1e9f; for (int i = 4; i < vs.Length; i += 92) { float q = (vs[i] - sh).magnitude - ss[i].y * 14; if (q < bd) { bd = q; bi = i; } } var c = vs[bi]; var dir = new Vector3(ss[bi].z, 0, ss[bi].w); cam.transform.position = c; var e = c + dir * 1.5f + Vector3.Cross(Vector3.up, dir) * 5f; e.y = G(e.x, e.z) + 1.65f; cam.transform.position = e; log.AppendLine($"  しぶきの岩 {c} 半径 {ss[bi].y:0.0}"); env.Snap(11.5f, Weather.Storm); int most = 0, at = 0; var rs = sp.Select(m => m.GetComponent<Renderer>()).ToList(); Color32[] Px(string f) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes("Preview/world/life/" + f + ".png")); var q = t.GetPixels32(); Object.DestroyImmediate(t); return q; }
                for (int k = 0; k < 30; k++)
                {   // 同じ瞬間を、しぶき有り・無しで撮り比べる
                    yield return .25f; WorldShots.Shoot(cam, $"life/splash_{k:00}", e, c + Vector3.up * .5f, 50); foreach (var r in rs) r.enabled = false; WorldShots.Shoot(cam, "life/_off", e, c + Vector3.up * .5f, 50); foreach (var r in rs) r.enabled = true; var x = Px($"splash_{k:00}"); var y = Px("_off"); int n = 0; for (int i = 1600 * 385; i < x.Length; i++) if (Mathf.Abs(x[i].g - y[i].g) > 12) n++; log.AppendLine($"  しぶき {k}: {n} 画素"); if (n > most) { most = n; at = k; }
                }
                File.Delete("Preview/world/life/_off.png"); P(most > 4000, $"水面より 0.5m 上までしぶきが飛ぶ: 最大 {most} 画素（{at} コマ目）"); env.Snap(11.5f, Weather.Overcast); }
            cam.transform.position = eye; bool low = false; for (int k = 0; k < 20 && !low; k++) { yield return .5f; foreach (var f in b.flocks) if (f.ready) foreach (var q in f.birds) if (q.pos.y < d.Height(q.pos.x, q.pos.z) - .06f || float.IsNaN(q.pos.x)) { low = true; log.AppendLine($"  地面の下 {f.kind} {q.pos} {q.mode}"); } } P(!low, "10秒、地面に潜らない");
        }
    }
}
