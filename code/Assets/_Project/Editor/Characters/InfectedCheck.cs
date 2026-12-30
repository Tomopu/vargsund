using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>感染者を種類・LOD・姿勢・距離の総当たりで撮り、崩れを数える。</summary>
    public static class InfectedCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/check/");
        public static void Run() { WeaponSetup.Build(); CharacterBuilder.BuildAll(); AnimationSetup.Run(); Check(); EditorApplication.Exit(0); }

        public static void CheckAndQuit() { foreach (var n in (System.Environment.GetEnvironmentVariable("CHARS") ?? "").Split(' ', System.StringSplitOptions.RemoveEmptyEntries)) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }
        /// <summary>Controller を実際に動かし、合図と値で正しい動きに移るか、倒れた体が床に収まるかを調べる。</summary>
        public static void RefreshStates() { AnimationSetup.Run(); States(); }
        public static void States()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false;
            RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); var csv = new System.Text.StringBuilder("合図,値,着いた状態,期待,結果,終わりの最も低い点mm,頭の高さm\n");
            var cases = new (string trig, string par, int v, int layer, string want, float wait)[] { ("Hit", "HitPart", -1, 0, "Hit", .2f), ("Hit", "HitPart", 0, 1, "HitHead", .1f), ("Hit", "HitPart", 1, 1, "HitBody", .1f), ("Hit", "HitPart", 2, 1, "HitArmL", .1f), ("Hit", "HitPart", 3, 1, "HitArmR", .1f), ("Hit", "HitPart", 4, 0, "HitLegL", .25f), ("Hit", "HitPart", 5, 0, "HitLegR", .25f),
                ("Pound", "PoundKind", 0, 0, "PoundFists", .55f), ("Pound", "PoundKind", 1, 0, "PoundShoulder", .55f), ("", "Idle", 0, 0, "IdleStill", 1.5f), ("", "Idle", 1, 0, "IdleRock", 1.5f), ("", "Idle", 2, 0, "IdleEat", 3.2f), ("", "Idle", 3, 0, "IdleListen", 2.6f), ("Die", "DeathKind", 0, 0, "Die", 3), ("Die", "DeathKind", 1, 0, "DieFront", 3), ("Die", "DeathKind", 2, 0, "DieSide", 3), ("Die", "DeathKind", 3, 0, "DieKnees", 3.4f), ("Die", "DeathKind", 4, 0, "DieRun", 3) }; int k = 0;
            foreach (var c in cases)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}InfectedWoods/InfectedWoods.prefab")); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); an.SetInteger("State", 2); an.SetFloat("Speed", c.par == "DeathKind" && c.v == 4 ? 5 : 0); for (int i = 0; i < 40; i++) an.Update(1 / 30f);
                if (c.par == "Idle") { an.SetInteger("State", 0); for (int i = 0; i < 30; i++) an.Update(1 / 30f); } an.SetInteger(c.par, c.v); if (c.trig != "") an.SetTrigger(c.trig); for (float t = 0; t < c.wait; t += 1 / 60f) an.Update(1 / 60f);
                var now = an.GetCurrentAnimatorStateInfo(c.layer); bool ok = now.IsName(c.want) || an.GetNextAnimatorStateInfo(c.layer).IsName(c.want); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var still = CharacterPreview.Freeze(g); float low = 9; foreach (var mf in still.GetComponentsInChildren<MeshFilter>()) foreach (var v in mf.sharedMesh.vertices) low = Mathf.Min(low, mf.transform.TransformPoint(v).y);
                float head = an.GetBoneTransform(HumanBodyBones.Head).position.y; string hits = an.runtimeAnimatorController.animationClips.Length.ToString(); csv.AppendLine($"{c.trig},{c.par}={c.v},{(ok ? c.want : "ちがう")},{c.want},{(ok ? "合格" : "不合格")},{low * 1000:F0},{head:F2}");
                var at = c.trig == "Die" ? new Vector3(0, .35f, c.v == 4 ? 1.3f : c.v == 0 ? -.4f : .3f) : new Vector3(0, .95f, .1f); cam.fieldOfView = 32; cam.transform.position = at + (c.trig == "Die" ? new Vector3(2.6f, 2.4f, 2.6f) : new Vector3(2.9f, .5f, 2.4f)); cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Out}state_{k++:00}.png", 380, 380); Object.DestroyImmediate(still); Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "states.csv", csv.ToString()); Debug.Log("[感染者] 状態の検査 完了"); EditorApplication.Exit(0);
        }

        public static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false;
            RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; var csv = new System.Text.StringBuilder("人物,LOD,姿勢,黒い画素%,3倍超に伸びた三角形,裏返った面\n");
            var poses = new (string, string, float)[] { ("立つ", "Inf_IdleA", 1f), ("走る", "Inf_RunA", .2f), ("攻撃", "Inf_AttackGrab", .55f), ("倒れた", "Inf_DeathBack", 2.1f) };
            foreach (var n in new[] { "InfectedMedic", "InfectedFisher", "InfectedWoods", "InfectedDrifter", "InfectedTowns" })
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; var skins = g.GetComponentsInChildren<SkinnedMeshRenderer>(true); var rest = new Dictionary<string, Mesh>();
                foreach (var s in skins) { var m = new Mesh(); s.BakeMesh(m, true); rest[s.name] = m; s.enabled = false; }
                foreach (var (label, cn, t) in poses)
                {
                    var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{cn}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var graph = PlayableGraph.Create(); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var p = AnimationClipPlayable.Create(graph, clip); AnimationPlayableOutput.Create(graph, "o", an).SetSourcePlayable(p); p.SetTime(t); p.SetTime(t); graph.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    foreach (var s in skins)
                    {
                        int lod = s.name[^1] - '0'; var m = new Mesh(); s.BakeMesh(m, true); var o = new GameObject("still"); o.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation); o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                        var v = m.vertices; var v0 = rest[s.name].vertices; var nm = m.normals; int stretch = 0, flip = 0; var body = m.GetTriangles(0);
                        for (int sub = 0; sub < m.subMeshCount; sub++) { var q = m.GetTriangles(sub); for (int i = 0; i < q.Length; i += 3) for (int e = 0; e < 3; e++) { int a = q[i + e], b = q[i + (e + 1) % 3]; float d = (v[a] - v[b]).magnitude, d0 = (v0[a] - v0[b]).magnitude; if (d > 3 * d0 && d > .02f) { stretch++; break; } } }
                        if (lod < 2) for (int i = 0; i < body.Length; i += 3) { var f = Vector3.Cross(v[body[i + 1]] - v[body[i]], v[body[i + 2]] - v[body[i]]); if (f.magnitude > 2e-6f && Vector3.Dot(f, nm[body[i]] + nm[body[i + 1]] + nm[body[i + 2]]) < 0) flip++; }
                        var c = m.bounds.center; c = o.transform.TransformPoint(c); long dark = 0, all = 0;
                        foreach (float dist in new[] { 1f, 3f, 6f })
                        {
                            cam.fieldOfView = dist < 2 ? 62 : dist < 5 ? 40 : 22; var dir = new Vector3(.45f, label == "倒れた" ? .8f : .12f, 1).normalized; cam.transform.position = (dist < 2 && label != "倒れた" ? c + Vector3.up * .35f : c) + dir * (dist + .25f); cam.transform.LookAt(dist < 2 && label != "倒れた" ? c + Vector3.up * .35f : c); cam.backgroundColor = new Color(.58f, .63f, .66f);
                            string f = $"{Out}{n}_{lod}_{label}_{dist}.png"; CharacterPreview.Save(cam, f, 300, 360); o.SetActive(false); CharacterPreview.Save(cam, f + "x", 300, 360); o.SetActive(true); var A = new Texture2D(2, 2); A.LoadImage(File.ReadAllBytes(f)); var B = new Texture2D(2, 2); B.LoadImage(File.ReadAllBytes(f + "x")); File.Delete(f + "x"); var pa = A.GetPixels32(); var pb = B.GetPixels32(); for (int i = 0; i < pa.Length; i++) { if (Mathf.Abs(pa[i].r - pb[i].r) + Mathf.Abs(pa[i].g - pb[i].g) + Mathf.Abs(pa[i].b - pb[i].b) < 10) continue; all++; if (pa[i].r + pa[i].g + pa[i].b < 36) dark++; }
                            Object.DestroyImmediate(A); Object.DestroyImmediate(B);
                        }
                        csv.AppendLine($"{n},{lod},{label},{100f * dark / Mathf.Max(1, all):F1},{stretch},{flip}"); Object.DestroyImmediate(o); Object.DestroyImmediate(m);
                    }
                    graph.Destroy();
                }
                Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "check.csv", csv.ToString()); Debug.Log("[感染者] 検査 完了");
        }
    }
}
