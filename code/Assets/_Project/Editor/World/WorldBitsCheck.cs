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
    /// <summary>水場・手紙・壊れた扉・幹の透過・道ばたの草を、再生して撮り、手が届くかも確かめる。-quit は付けない。</summary>
    [InitializeOnLoad]
    public static class WorldBitsCheck
    {
        const string Key = "VargsundBitsCheck"; static IEnumerator<float> run; static float until; static int bad; static readonly StringBuilder log = new();
        static WorldBitsCheck() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }
        public static void Run() { EditorSceneManager.OpenScene(WorldBuilder.Scene); SessionState.SetBool(Key, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode(); }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return; run ??= Steps(); if (Time.time < until) return; try { if (run.MoveNext()) { until = Time.time + run.Current; return; } } catch (System.Exception e) { bad++; log.AppendLine(e.ToString()); Debug.LogException(e); }
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; File.WriteAllText("Preview/world/checks/bits.txt", log.ToString()); Debug.Log("[bits]\n" + log); EditorApplication.Exit(bad == 0 ? 0 : 7);
        }
        static void P(bool ok, string s) { if (!ok) bad++; log.AppendLine((ok ? "合格 " : "不合格 ") + s); }
        static IEnumerator<float> Steps()
        {
            yield return .4f; var env = Object.FindFirstObjectByType<WorldEnvironment>(); env.run = false; var d = Object.FindFirstObjectByType<WorldScatter>().data; var cam = WorldShots.Cam(); cam.tag = "MainCamera"; foreach (var q in Door.All.ToList()) q.Restore(true, false); yield return .5f;
            // 立てる所: 目印から 1.7m 以内に、見通しのある床があるか
            bool Stand(Vector3 at, float far, out Vector3 eye) { eye = default; float best = 9; for (int r = 0; r < 4; r++) for (int a = 0; a < 16; a++) { var q = at + Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward * (.6f + r * .35f); if (!NavMesh.SamplePosition(new Vector3(q.x, at.y - .8f, q.z), out var h, 1.1f, 1)) continue; var e = h.position + Vector3.up * 1.6f; float m = Vector3.Distance(e, at); if (m > far || Physics.Linecast(e, Vector3.Lerp(at, e, .12f), out _, ~0, QueryTriggerInteraction.Ignore)) continue; float s = Mathf.Abs(m - 1.15f); if (s < best) { best = s; eye = e; } } return best < 9; }
            var notes = Object.FindObjectsByType<WorldMarker>(FindObjectsSortMode.None).Where(m => m.type == MarkerType.Note).OrderBy(m => m.site).ToList(); P(notes.Count == 10, $"手紙 {notes.Count} 枚: {string.Join(" ", notes.Select(n => n.site))}");
            foreach (var n in notes) P(n.GetComponentInChildren<MeshRenderer>(true) || n.transform.parent.GetComponentInChildren<MeshRenderer>(true) && n.transform.parent.name.StartsWith("note_"), $"手紙 {n.site} に紙の見た目がある"); var loot = Object.FindObjectsByType<WorldMarker>(FindObjectsSortMode.None).Where(m => m.type == MarkerType.Loot).ToList(); foreach (var n in notes.Where(n => n.site is not ("beach" or "cabin" or "tarn"))) { float m = loot.Min(o => Vector3.Distance(o.transform.position, n.transform.position)); log.AppendLine($"  手紙 {n.site}: 一番近い拾える物まで {m:0.00}m"); }
            foreach (var n in notes) { bool ok = Stand(n.transform.position, 1.75f, out var e); P(ok, $"手紙 {n.site} に手が届く"); if (!ok) e = n.transform.position + new Vector3(.8f, .6f, -.8f);
                if (n.site is "village2" or "sawmill" or "camp" or "checkpoint")
                {   // 壁の紙は、正面に立って読めること
                    var f = n.transform.position - n.transform.forward * .9f; bool on = false; for (float dy = 0; dy < 2.4f && !on; dy += .2f) on = UnityEngine.AI.NavMesh.SamplePosition(f + Vector3.down * dy, out var hit, .35f, -1);
                    P(on, $"手紙 {n.site} の正面に立てる"); e = f + Vector3.up * .15f;
                } foreach (var (k, h) in new[] { ("day", 11.5f), ("night", 22.5f) }) { env.Snap(h, Weather.Overcast); cam.transform.position = e; yield return 1.4f; WorldShots.Shoot(cam, $"bits/note_{n.site}_{k}", e, n.transform.position, 50); } }
            env.Snap(11.5f, Weather.Overcast); var wells = Object.FindObjectsByType<WorldMarker>(FindObjectsSortMode.None).Where(m => m.type == MarkerType.Water && m.kind == "well").OrderBy(m => m.transform.position.z).ToList(); P(wells.Count == 3, $"水場 {wells.Count} か所"); int w = 0;
            foreach (var m in wells) { w++; bool ok = NavMesh.SamplePosition(m.transform.position, out var h, 1.6f, 1); var r = m.transform.parent; bool over = Physics.OverlapBox(r.position + Vector3.up * 1.0f, new Vector3(.95f, .8f, .95f), r.rotation).Any(o => !(o is TerrainCollider) && !o.transform.IsChildOf(r)); P(ok && !over, $"水場 {w} ({m.transform.position.x:0},{m.transform.position.z:0}) 手が届く・建物と重ならない"); var a = r.TransformPoint(new Vector3(1.6f, 0, 2.0f)); a.y = Mathf.Max(d.Height(a.x, a.z), r.position.y) + 1.55f; WorldShots.Shoot(cam, $"bits/well_{w}", a, r.position + Vector3.up * .6f, 50); var b = r.TransformPoint(new Vector3(4.5f, 0, 6)); b.y = d.Height(b.x, b.z) + 1.7f; WorldShots.Shoot(cam, $"bits/well_{w}_far", b, r.position + Vector3.up, 55); }
            // 壊れた扉
            foreach (var q in Door.All.ToList()) q.Restore(false, false); yield return .3f; foreach (var (b, k, inside) in new[] { ("cottage_a_", "home", false), ("clinic_", "ward", true), ("cabin_", "cabin", false) })
            {
                var q = Door.All.First(o => o.transform.parent.name.StartsWith(b) && (o.Indoor == 0) == inside); int s = q.Indoor == 0 ? 1 : -q.Indoor; q.Toggle(q.transform.TransformPoint(new Vector3(.45f, 1, s))); while (q.Moving) yield return 0; q.SetBroken(true); yield return .2f; P(q.Broken && !q.Leaf.GetComponent<BoxCollider>().enabled, $"壊れた扉 {k}: 当たり判定が無い"); env.boostOverride = 0; var e = q.transform.TransformPoint(new Vector3(.9f, 1.55f, s * 2.2f)); cam.transform.position = e; yield return 1.2f; WorldShots.Shoot(cam, "bits/broken_" + k, e, q.Center + Vector3.down * .25f, 62); { var e3 = q.transform.TransformPoint(new Vector3(-.9f, 1.5f, -s * 2.0f)); env.boostOverride = inside || k == "home" || k == "cabin" ? 1 : 0; cam.transform.position = e3; yield return 1.2f; WorldShots.Shoot(cam, "bits/broken_" + k + "_b", e3, q.transform.TransformPoint(new Vector3(.4f, .75f, -s * .35f)), 64); } q.SetBroken(false); P(q.Leaf.GetComponent<BoxCollider>().enabled, $"壊れた扉 {k}: 元に戻せる");
            }
            // 幹がカメラと主人公の間に入る所
            var man = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(man.GetComponent<Collider>()); man.transform.localScale = new Vector3(.45f, .88f, .45f); var cc = man.AddComponent<CharacterController>(); cc.radius = .3f; cc.height = 1.75f; var pine = d.kinds.First(k => k.name == "pine"); var spot = new Vector2(130, -160); int bi = 0; float bd = 1e9f; for (int i = 0; i < pine.data.Length; i += 5) { float m = (new Vector2(pine.data[i], pine.data[i + 2]) - spot).sqrMagnitude; if (m < bd) { bd = m; bi = i; } }
            var tree = new Vector3(pine.data[bi], pine.data[bi + 1], pine.data[bi + 2]); cc.enabled = false; man.transform.position = new Vector3(tree.x, d.Height(tree.x, tree.z + 1.6f) + .9f, tree.z + 1.6f); cc.enabled = true; yield return 1.2f; var ca = new Vector3(tree.x, tree.y + 1.7f, tree.z - 1.9f); WorldShots.Shoot(cam, "bits/trunk", ca, man.transform.position + Vector3.up * .3f, 58); cc.enabled = false; yield return .1f; WorldShots.Shoot(cam, "bits/trunk_before", ca, man.transform.position + Vector3.up * .3f, 58); Object.Destroy(man); yield return .1f;
            foreach (var (k, x, z, yaw) in new[] { ("road", 11f, -92f, 6f), ("road2", 20f, -150f, 185f), ("field", 24f, -72f, 20f), ("beach_eye", -72f, -366f, 237f), ("forest", 130f, -160f, 35f) }) { var a = new Vector3(x, d.Height(x, z) + 1.65f, z); cam.transform.position = a; yield return 1.2f; WorldShots.Shoot(cam, "bits/grass_" + k, a, a + Quaternion.Euler(9, yaw, 0) * Vector3.forward * 10, 58); }
        }
    }
}
