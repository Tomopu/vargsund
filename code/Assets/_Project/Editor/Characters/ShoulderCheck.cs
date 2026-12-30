using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Vargsund.Characters;
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>腕を前や上へ出した時の、肩の形を調べる。後ろ斜め上・横・真上から撮り、鎖骨に対する上腕のねじれと、付け根の太さを表にする。</summary>
    public static class ShoulderCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/shoulder/");
        public static void Run() { Check(); EditorApplication.Exit(0); }
        /// <summary>動きと男女を作り直してから調べる。</summary>
        public static void BuildAndRun() { if (!Names("").Any(x => x.StartsWith("Infected"))) AnimationSetup.Run(); foreach (var n in Names("SurvivorM SurvivorF")) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }
        static string[] Names(string d) => (Environment.GetEnvironmentVariable("CHARS") ?? d).Split(' ', StringSplitOptions.RemoveEmptyEntries);

        static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f);
            var csv = new System.Text.StringBuilder("人物,服,場面,上腕のねじれ 右,左,肩の付け根の太さcm 直す前,直した後,立ち姿,骨2本と4本の差mm\n");
            foreach (var n in Names("SurvivorM SurvivorF"))
            {
                bool inf = n.StartsWith("Infected"); var looks = inf ? new[] { ("そのまま", 0) } : new[] { ("素", 0), ("上着", Outfit.Bit("wool_coat")), ("防水", Outfit.Bit("oilskin")) };
                var cases = inf ? new[] { ("立つ", "Inf_IdleA", 0f), ("つかむ", "Inf_AttackGrab", .45f), ("ひっかく", "Inf_AttackClaw", .45f), ("叩く", "Inf_PoundFists", .4f), ("追う", "Inf_Sprint", .2f) }
                    : new[] { ("立つ", "Idle", 0f), ("構える", "Fists_Idle", 0f), ("ジャブ", "Fists_JabL", .167f), ("ストレート", "Fists_CrossR", .234f), ("フック", "Fists_HookR", .267f), ("拳銃", "gun:pistol", 0f), ("小銃", "gun:rifle", 0f), ("登る", "StepUp", .35f), ("越える", "Vault", .4f) };
                foreach (var (look, clothes) in looks)
                {
                    float rest = 0; foreach (var (label, clip, time) in cases)
                    {
                        var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; bool gun = clip.StartsWith("gun:"); if (!inf) g.GetComponent<Outfit>().Show(gun ? clip[4..] : null, null, null, null, clothes); var sh = g.GetComponent<ShoulderTwist>();
                        if (gun) { an.Rebind(); bool hand = clip == "gun:pistol"; an.SetInteger("Weapon", hand ? 3 : 4); an.SetInteger("WeaponKind", hand ? 1 : 6); an.SetBool("Aim", true); var h = g.GetComponent<GunHands>(); h.Look = Quaternion.identity; for (float t = 0; t < 1.5f; t += 1 / 60f) { an.Update(1 / 60f); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(1 / 60f); } }
                        else
                        {
                            string p = clip.StartsWith("Fists_") ? $"{CharacterPostprocessor.Root}Animations/Fists/{(n.StartsWith("SurvivorF") ? "F" : "M")}/{clip}.fbx" : $"{CharacterPostprocessor.Root}Animations/{clip}.fbx"; var c = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); an.runtimeAnimatorController = null;
                            var gr = UnityEngine.Playables.PlayableGraph.Create(); gr.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual); var q = UnityEngine.Animations.AnimationClipPlayable.Create(gr, c); UnityEngine.Animations.AnimationPlayableOutput.Create(gr, "o", an).SetSourcePlayable(q); q.SetTime(time); q.SetTime(time); gr.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); gr.Destroy();
                        }
                        foreach (var tw in g.GetComponents<ForearmTwist>()) tw.Solve(); var b = CharacterBuilder.Bones(g); Transform up = b["R UpperArm"], fo = b["R Forearm"]; float before = Thick(g, up, fo), after = before; string turn = ",";
                        if (sh != null) { sh.Solve(); after = Thick(g, up, fo); turn = string.Join(",", sh.arms.Reverse().Select(a => ShoulderTwist.Twist(a.upper.localRotation * Quaternion.Inverse(a.upperRest), a.upperRest * a.axis).ToString("F0"))); } if (label == "立つ") rest = after;
                        csv.AppendLine($"{n},{look},{label},{turn},{before * 100:F1},{after * 100:F1},{rest * 100:F1},{Two(g) * 1000:F1}");
                        var still = CharacterPreview.Freeze(g); bool left = label == "ジャブ"; var at = (left ? b["L UpperArm"] : up).position; float m = left ? -1 : 1; int i = 0; foreach (var d in new[] { new Vector3(.39f * m, .56f, -1), new Vector3(1 * m, .1f, 0), new Vector3(.2f * m, 1, -.3f) }) { cam.nearClipPlane = .03f; cam.fieldOfView = 28; cam.transform.position = at + d.normalized * 1.45f; cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Out}{n}_{look}_{label}_{i++}.png", 700, 620); }
                        Object.DestroyImmediate(still); Object.DestroyImmediate(g);
                    }
                }
            }
            File.WriteAllText(Out + "shoulder.csv", csv.ToString()); Debug.Log("[肩] 検査 完了");
        }
        /// <summary>上腕の付け根から 10〜35% の所の、軸からの距離の平均。絞られると小さくなる。</summary>
        static float Thick(GameObject g, Transform up, Transform fo)
        {
            Vector3 a = up.position, d = (fo.position - a).normalized; float L = Vector3.Distance(a, fo.position), s = 0; int k = 0; foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (!r.enabled || r.name.StartsWith("Close_") || r.name.Contains("LOD1") || r.name.Contains("LOD2")) continue; var m = new Mesh(); r.BakeMesh(m, true); foreach (var v in m.vertices) { var p = r.transform.TransformPoint(v) - a; float t = Vector3.Dot(p, d) / L; if (t < .10f || t > .35f) continue; float q = (p - d * (t * L)).magnitude; if (q > .11f) continue; s += q; k++; } Object.DestroyImmediate(m); } return k == 0 ? 0 : s / k;
        }
        /// <summary>iPhone の画質設定（1点に骨2本）と、最高の設定で、見えている形が最大どれだけ違うか。0 なら部品ごとの4本の指定が効いている。</summary>
        static float Two(GameObject g)
        {
            int now = QualitySettings.GetQualityLevel(); Vector3[][] Get(int q) { QualitySettings.SetQualityLevel(q, false); return g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.enabled && !r.name.Contains("LOD1") && !r.name.Contains("LOD2")).Select(r => { var m = new Mesh(); r.BakeMesh(m, true); var v = m.vertices; Object.DestroyImmediate(m); return v; }).ToArray(); }
            var a = Get(2); var b = Get(5); QualitySettings.SetQualityLevel(now, false); float w = 0; for (int i = 0; i < a.Length; i++) for (int j = 0; j < a[i].Length; j++) w = Mathf.Max(w, Vector3.Distance(a[i][j], b[i][j])); return w;
        }
    }
}
