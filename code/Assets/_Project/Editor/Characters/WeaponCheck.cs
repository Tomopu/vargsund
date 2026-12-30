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
    /// <summary>主人公が武器を持った姿を、構え・振り・背中と腰に付けた状態で撮る。</summary>
    public static class WeaponCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/weapons/");
        public static void Run() { WeaponSetup.Build(); CharacterBuilder.Build("SurvivorM"); CharacterBuilder.Build("SurvivorF"); AssetDatabase.SaveAssets(); Shoot(); EditorApplication.Exit(0); }
        public static void Shoot()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f);
            foreach (var n in new[] { "SurvivorM", "SurvivorF" }) foreach (var (id, cn, t, back, hip) in new[] { ("rifle", "Rifle_Aim", .5f, (string)null, (string)null), ("rifle", "Rifle_Ready", .5f, null, null), ("pistol", "Pistol_Aim", .5f, null, null), ("hatchet", "Melee1H_Idle", .5f, null, null), ("hatchet", "Melee1H_Swing", .44f, null, null), ("bat", "Melee2H_Idle", .5f, null, null), ("bat", "Melee2H_Swing", .52f, null, null), ("rifle", "Rifle_Reload", .92f, null, null), ("rifle", "Rifle_Reload", 1.97f, null, null), ("rifle", "Rifle_Bolt", .40f, null, null), ((string)null, "Idle", .5f, "rifle", "pistol") })
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; g.GetComponent<Outfit>().Show(id, back, hip);
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{cn}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var graph = PlayableGraph.Create(); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var p = AnimationClipPlayable.Create(graph, clip); AnimationPlayableOutput.Create(graph, "o", an).SetSourcePlayable(p); p.SetTime(t); p.SetTime(t); graph.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var o = CharacterPreview.Freeze(g);
                var at = id == null ? new Vector3(0, 1.15f, 0) : new Vector3(0, 1.32f, .22f); var ds = id == null ? new[] { new Vector3(.6f, .1f, -1), new Vector3(1, .05f, .3f) } : new[] { new Vector3(1, .08f, .35f), new Vector3(-.45f, .1f, 1) };
                for (int i = 0; i < 2; i++) { cam.fieldOfView = 24; cam.transform.position = at + ds[i].normalized * 3; cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Out}{n}_{id ?? "carry"}_{cn}_{t * 100:000}_{i}.png", 460, 460); }
                graph.Destroy(); Object.DestroyImmediate(o); Object.DestroyImmediate(g);
            }
        }
    }
}
