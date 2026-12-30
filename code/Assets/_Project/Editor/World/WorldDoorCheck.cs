using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Vargsund.World.EditorTools
{
    /// <summary>再生して扉を1枚ずつ開け閉めし、向き・時間・当たり・経路・鍵を確かめる。-quit は付けない。</summary>
    [InitializeOnLoad]
    public static class WorldDoorCheck
    {
        const string Key = "VargsundDoorCheck"; static IEnumerator<float> run; static float until; static readonly StringBuilder log = new(); static int bad;
        static WorldDoorCheck() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }
        public static void Run() { EditorSceneManager.OpenScene(WorldBuilder.Scene); SessionState.SetBool(Key, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode(); }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return; run ??= Steps(); if (Time.time < until) return;
            try { if (run.MoveNext()) { until = Time.time + run.Current; return; } } catch (System.Exception e) { bad++; log.AppendLine(e.ToString()); }
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/doors.txt", log.ToString()); Debug.Log("[door]\n" + log); EditorApplication.Exit(bad == 0 ? 0 : 7);
        }
        static void P(bool ok, string s) { if (!ok) bad++; log.AppendLine((ok ? "合格 " : "不合格 ") + s); }
        static string N(Door d) => $"{d.transform.parent.name} {d.Id}";
        static bool Path(Vector3 a, Vector3 b) { var p = new NavMeshPath(); return NavMesh.SamplePosition(a, out var x, .7f, 1) && NavMesh.SamplePosition(b, out var y, .7f, 1) && NavMesh.CalculatePath(x.position, y.position, 1, p) && p.status == NavMeshPathStatus.PathComplete; }
        /// <summary>葉には当たり判定が無いので、木の位置から見通せるかを調べる。</summary>
        static bool Clear(Vector3 a, Vector3 b)
        {
            var d = Object.FindFirstObjectByType<WorldScatter>().data; var p = new Vector2(a.x, a.z); var v = new Vector2(b.x, b.z) - p; float l = v.magnitude; v /= l;
            foreach (var k in d.kinds) if (k.height > 5) for (int i = 0; i < k.data.Length; i += 5) { var q = new Vector2(k.data[i], k.data[i + 2]) - p; float t = Mathf.Clamp(Vector2.Dot(q, v), 0, l); if ((q - v * t).magnitude < k.radius * k.data[i + 4] + .6f) return false; }
            return true;
        }
        static IEnumerator<float> Steps()
        {
            yield return .5f; var all = Door.All.ToList(); P(all.Count > 0, $"扉 {all.Count} 枚"); P(all.Select(d => d.Id).Distinct().Count() == all.Count, "番号に重複なし");
            var cam = WorldShots.Cam(); int moved = 0; foreach (var d in all) d.Moved += _ => moved++;
            var side = new List<string>(); var close = new List<string>(); var through = new List<string>(); var tight = new List<string>(); float slow = 0, fast = 9;
            foreach (int z in new[] { 1, -1 })
            {
                foreach (var d in all) d.Restore(false, false); yield return .3f;
                foreach (var d in all)
                {   // 閉まっている間は、戸口に経路が無い
                    if (z == 1 && NavMesh.SamplePosition(d.Center + Vector3.down * .95f, out var h, .12f, 1) && Mathf.Abs(d.transform.InverseTransformPoint(h.position).z) < .1f) close.Add(N(d));
                    var c = d.Leaf.GetComponent<BoxCollider>(); if (z == 1 && !(d.Leaf.localEulerAngles.y is < 1 or > 359)) close.Add(N(d) + " 閉じ角");
                }
                moved = 0; float t0 = Time.time; foreach (var d in all) d.Toggle(d.transform.TransformPoint(new Vector3(.45f, 1, z))); P(moved == all.Count, $"{(z > 0 ? "表" : "裏")}から押すと全部開く（知らせ {moved}）");
                while (all.Any(d => d.Moving)) yield return 0; float dt = Time.time - t0; slow = Mathf.Max(slow, dt); fast = Mathf.Min(fast, dt); yield return .4f;
                foreach (var d in all)
                {
                    float tip = d.transform.InverseTransformPoint(d.Leaf.TransformPoint(new Vector3(.962f, 1, 0))).z; float away = z > 0 ? d.Back : d.Front; if (away >= 60 && tip * z > 0) side.Add(N(d)); if (Mathf.Abs(tip) < .55f) tight.Add($"{N(d)} 表{d.Front:0}° 裏{d.Back:0}°");
                    // 経路は床の印の付いた所だけにあるので、戸口の両側 0.8m をつなげるか見る
                    var a = d.transform.TransformPoint(new Vector3(.48f, 0, .85f)); var b = d.transform.TransformPoint(new Vector3(.48f, 0, -.85f)); if (!Path(a, b)) through.Add(N(d));
                }
            }
            P(close.Count == 0, "閉まると経路がふさがる " + string.Join(", ", close.Take(8))); P(side.Count == 0, "押した人の反対側へ開く " + string.Join(", ", side.Take(8))); P(tight.Count == 0, "人が通れる幅まで開く " + string.Join(", ", tight.Take(8))); P(through.Distinct().Count() == 0, "開くと両側がつながる " + string.Join(", ", through.Distinct().Take(12)));
            P(slow < .72f && fast > .55f, $"動く時間 {fast:0.00}〜{slow:0.00} 秒");
            foreach (var d in all) log.AppendLine($"  {N(d)} 表 {d.Front:0}° 裏 {d.Back:0}° 屋内 {(d.Indoor == 0 ? "両側" : d.Indoor > 0 ? "表" : "裏")}");
            // 鍵: 外からは開かず、中からは開く。両側とも屋内の扉は対象外
            foreach (var d in all) d.Restore(false, true); var ext = all.Where(d => d.Indoor != 0).ToList(); foreach (var d in ext) d.Toggle(d.transform.TransformPoint(new Vector3(.45f, 1, -d.Indoor))); P(ext.All(d => !d.Open), $"鍵: 外からは開かない（{ext.Count} 枚）"); foreach (var d in all) d.Toggle(d.transform.TransformPoint(new Vector3(.45f, 1, d.Indoor == 0 ? 1 : d.Indoor))); P(all.All(d => d.Open), "鍵が掛かっていても、中からは全部開く"); while (all.Any(d => d.Moving)) yield return 0;
            // 向かい合う扉を順に中から開けても、戸板どうしが重ならない
            { foreach (var d in all) d.Restore(false, false); yield return .2f; var cl = all.Where(d => d.transform.parent.name.StartsWith("clinic_") && d.Indoor == 0).ToList(); var cen = cl.Aggregate(Vector3.zero, (s, d) => s + d.Center) / cl.Count; foreach (var d in cl) { float zc = d.transform.InverseTransformPoint(cen).z; d.Toggle(d.transform.TransformPoint(new Vector3(.45f, 1, zc > 0 ? -1 : 1))); while (d.Moving) yield return 0; yield return .1f; } int lap = 0; foreach (var d in cl) foreach (var e2 in cl) if (d.Id < e2.Id && Physics.ComputePenetration(d.Leaf.GetComponent<BoxCollider>(), d.Leaf.position, d.Leaf.rotation, e2.Leaf.GetComponent<BoxCollider>(), e2.Leaf.position, e2.Leaf.rotation, out _, out float dep) && dep > .005f) { lap++; log.AppendLine($"    重なり {N(d)} {N(e2)} {dep:0.00}m"); } P(lap == 0, $"診療所の {cl.Count} 枚を部屋の側から順に開けても戸板が重ならない"); }
            // 戸口に人がいる間は閉まらず、動く戸板は人を押さない
            var man = new GameObject("man").AddComponent<CharacterController>(); man.radius = .3f; man.height = 1.75f; var e = ext.First(d => d.transform.parent.name.StartsWith("cottage_a")); man.enabled = false; man.transform.position = e.Center; man.enabled = true; yield return .1f; e.Toggle(e.Center + e.transform.forward); P(e.Open, "戸口に人がいる間は閉まらない"); man.enabled = false; man.transform.position = e.transform.TransformPoint(new Vector3(.45f, 1, 1.5f)); man.enabled = true; yield return .1f; e.Toggle(man.transform.position); P(!e.Open, "離れると閉まる"); while (e.Moving) yield return 0; yield return .2f; P(!e.Leaf.GetComponent<BoxCollider>().isTrigger, "閉まった戸板は固い"); Object.Destroy(man.gameObject);
            // 絵: 閉じた所と開いた所
            var env = Object.FindFirstObjectByType<WorldEnvironment>(); foreach (var (b, n) in new[] { ("cottage_a_", "home"), ("clinic_", "clinic"), ("cabin_", "cabin"), ("outhouse_", "outhouse") })
            {
                var d = all.FirstOrDefault(q => q.transform.parent.name.StartsWith(b) && q.Indoor != 0); if (!d) continue; foreach (bool o in new[] { false, true }) { d.Restore(false, false); if (o) { d.Toggle(d.transform.TransformPoint(new Vector3(.45f, 1, -d.Indoor))); while (d.Moving) yield return 0; } var p = d.transform.TransformPoint(new Vector3(.9f, 1.55f, -d.Indoor * 2.6f)); WorldShots.Shoot(cam, $"doors/{n}_{(o ? "open" : "shut")}", p, d.Center + Vector3.up * .1f, 58); }
            }
            // 遠くから見た開いた扉: 簡略な形に替わる前後
if (env) env.boostOverride = 0; var land = Object.FindFirstObjectByType<WorldScatter>().data; foreach (var q in all) q.Restore(false, false); yield return .3f;
            foreach (float m in new[] { 60f, 85f, 110f })
            {   // その距離から見通せる扉を選び、閉じた時と開いた時を同じ所から撮る
                foreach (var d in ext) { bool ok = false; Vector3 p = default; for (int a = -40; a <= 40 && !ok; a += 10) { p = d.Center + Quaternion.Euler(0, a, 0) * d.transform.forward * -d.Indoor * m; p.y = land.Height(p.x, p.z) + 1.7f; ok = p.y > .8f && !Physics.Linecast(p, d.Center - d.transform.forward * d.Indoor * .4f) && !Physics.CheckSphere(p, .8f) && Clear(p, d.Center); } if (!ok) continue; foreach (bool o in new[] { false, true }) { d.Restore(o, false); yield return .2f; WorldShots.Shoot(cam, $"doors/far_{m:0}_{(o ? "open" : "shut")}", p, d.Center, 50); } log.AppendLine($"  遠景 {m:0}m {N(d)}"); break; }
            }
            { var d = all.FirstOrDefault(q => q.transform.parent.name.StartsWith("clinic_") && q.Indoor == 0); foreach (var q in all) q.Restore(false, false); foreach (bool o in new[] { false, true }) { d.Restore(false, false); if (o) { d.Toggle(d.transform.TransformPoint(new Vector3(.45f, 1, 1))); while (d.Moving) yield return 0; } if (env) env.boostOverride = 1; WorldShots.Shoot(cam, $"doors/ward_{(o ? "open" : "shut")}", d.transform.TransformPoint(new Vector3(1.0f, 1.55f, .85f)), d.Center, 70); } }
        }
    }
}
