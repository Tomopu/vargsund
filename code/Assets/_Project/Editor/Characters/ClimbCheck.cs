using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Vargsund.Characters;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>台を置き、ゲームと同じ運び方（PlayerMotor.Climb）で乗り越えと段上がりを動かして、手の位置と脚のめり込みを測る。</summary>
    public static class ClimbCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/climb/");
        public static void Run() { AnimationSetup.Run(); Check(); EditorApplication.Exit(0); }
        public static void Check()
        {
            Directory.CreateDirectory(Out); var csv = new System.Text.StringBuilder("動き,台の高さm,台へのめり込み最大mm,その時刻,手首と上面の差mm,手の前後のずれmm\n");
            foreach (var (name, over, seconds, depth) in new[] { ("Vault", true, .85f, .12f), ("StepUp", false, .75f, 2f) }) foreach (float top in new[] { .55f, .9f, 1.2f })
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false;
                var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); float face = .70f; var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.transform.localScale = new Vector3(2, top, depth); box.transform.position = new Vector3(0, top / 2, face + depth / 2); var mt = new Material(Shader.Find("Universal Render Pipeline/Lit")); mt.SetColor("_BaseColor", new Color(.36f, .28f, .20f)); box.GetComponent<Renderer>().sharedMaterial = mt;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPostprocessor.Root + "SurvivorM/SurvivorM.prefab")); var an = g.GetComponent<Animator>(); an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; g.GetComponent<Outfit>().Show(null, null, null); var b = CharacterBuilder.Bones(g);
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{name}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var graph = PlayableGraph.Create(); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var play = AnimationClipPlayable.Create(graph, clip); AnimationPlayableOutput.Create(graph, "o", an).SetSourcePlayable(play);
                Vector3 from = Vector3.zero, to = over ? new Vector3(0, 0, face + depth + .55f) : new Vector3(0, top, face + .47f); float worst = 0, when = 0, gap = 99, near = 99, far = -99; int shot = 0;
                for (int f = 0; f <= 24; f++)
                {
                    float t = f / 24f, s = t * seconds; Vector3 p = Vector3.Lerp(from, to, Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .12f) / .88f))); float peak = top - .42f, up = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / .45f)), down = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .55f) / .45f)); p.y = Mathf.Lerp(Mathf.Lerp(from.y, Mathf.Max(peak, Mathf.Max(from.y, to.y - .2f)), up), to.y, down);
                    play.SetTime(s); play.SetTime(s); graph.Evaluate(0); g.transform.SetPositionAndRotation(p, Quaternion.identity);
                    var still = CharacterPreview.Freeze(g); var bd = new Bounds(box.transform.position, box.transform.localScale);
                    foreach (var mf in still.GetComponentsInChildren<MeshFilter>()) foreach (var v in mf.sharedMesh.vertices) { var w = mf.transform.TransformPoint(v); if (!bd.Contains(w)) continue; float d = Mathf.Min(bd.max.y - w.y, Mathf.Min(w.z - bd.min.z, bd.max.z - w.z)); if (d > worst) { worst = d; when = s; } }
                    if (s > .27f && s < .52f) { gap = gap > 90 ? 0 : gap; gap = Mathf.Max(gap, b["L Hand"].position.y - top); near = Mathf.Min(near, b["L Hand"].position.z); far = Mathf.Max(far, b["L Hand"].position.z); }
                    if (f % 3 == 0) { cam.fieldOfView = 30; var at = new Vector3(0, .95f, .75f); cam.transform.position = at + new Vector3(-4.6f, .5f, -1.4f); cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Out}{name}_{top * 100:000}_{shot++}.png", 330, 330); }
                    UnityEngine.Object.DestroyImmediate(still); foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.enabled = !r.name.Contains("_Wear_");
                }
                csv.AppendLine($"{name},{top:F2},{worst * 1000:F0},{when:F2},{gap * 1000:F0},{(far - near) * 1000:F0}"); graph.Destroy();
            }
            File.WriteAllText(Out + "climb.csv", csv.ToString()); Debug.Log("[越える] 検査 完了");
        }
    }
}
