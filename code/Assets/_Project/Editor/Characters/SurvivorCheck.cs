using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vargsund.Characters;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>主人公の作業・座る・懐中電灯を、遊ぶ時と同じ Controller で切り替えて撮る。光の出る位置と向きも測る。</summary>
    public static class SurvivorCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/survivor/");
        /// <summary>武器と主人公と Controller を作り直してから調べる。</summary>
        public static void BuildAndRun() { AnimationSetup.Run(); WeaponSetup.Build(); CharacterBuilder.Build("SurvivorM"); CharacterBuilder.Build("SurvivorF"); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }
        public static void Run() { Check(); EditorApplication.Exit(0); }

        // held は手の品物、speed は歩く速さ、then は「終えた後」に着くはずの状態
        static readonly (string label, int work, bool sit, bool torch, string held, int weapon, bool aim, float speed, string want, float wait, string then)[] Cases =
        {
            ("汲む", 1, false, false, null, 0, false, 0, "WorkFill", 1.2f, "Locomotion"), ("すくう", 2, false, false, null, 0, false, 0, "WorkScoop", 1.6f, "Locomotion"), ("火の世話", 3, false, false, null, 0, false, 0, "WorkFire", 1.4f, "Locomotion"), ("釣り", 4, false, false, null, 0, false, 0, "WorkFish", 1.9f, "Locomotion"),
            ("座る", 0, true, false, null, 0, false, 0, "SitIdle", 3f, "Locomotion"), ("拳銃を持って汲む", 1, false, false, "pistol", 3, false, 0, "WorkFill", 1.2f, "Locomotion"),
            ("灯り 素手 立つ", 0, false, true, null, 0, false, 0, "Hold", 1f, null), ("灯り 素手 歩く", 0, false, true, null, 0, false, 1.4f, "Hold", 1f, null), ("灯り 素手 走る", 0, false, true, null, 0, false, 3.6f, "Hold", 1f, null),
            ("灯り 斧", 0, false, true, "hatchet", 1, false, 0, "Hold", 1f, null), ("灯り 拳銃を構える", 0, false, true, "pistol", 3, true, 0, "Hold", 1f, null), ("灯り 猟銃（持たない）", 0, false, true, "rifle", 4, false, 0, "Empty", 1f, null), ("灯りのまま汲む", 1, false, true, null, 0, false, 0, "WorkFill", 1.2f, "Locomotion")
        };

        static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false;
            RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); var csv = new System.Text.StringBuilder("人物,場面,期待,結果,終えた後,最も低い点mm,光の位置（右,上,前 m）,光の向き（左右度,上下度）\n");
            foreach (var n in new[] { "SurvivorM", "SurvivorF" }) for (int k = 0; k < Cases.Length; k++)
            {
                var c = Cases[k]; var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); var o = g.GetComponent<Outfit>(); o.Show(c.held, null, null);
                int hand = c.torch ? Outfit.TorchHand(c.held) : 0; an.SetInteger("Weapon", c.weapon); an.SetBool("Aim", c.aim); an.SetFloat("Speed", c.speed); Step(an, .6f); an.SetInteger("Torch", hand); o.ShowTorch(c.work > 0 || c.sit ? 0 : hand); an.SetInteger("Work", c.work); an.SetBool("Sit", c.sit); Step(an, c.wait);
                bool ok = Enumerable.Range(0, an.layerCount).Any(i => an.GetLayerName(i).StartsWith("Torch") == (c.want is "Hold" or "Empty") && an.GetCurrentAnimatorStateInfo(i).IsName(c.want)); if (c.want == "Empty") ok = Enumerable.Range(0, an.layerCount).Where(i => an.GetLayerName(i).StartsWith("Torch")).All(i => an.GetCurrentAnimatorStateInfo(i).IsName("Empty"));
                g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); string lens = ",";
                if (o.TorchLens != null) { var p = o.TorchLens.position; var f = o.TorchLens.forward; lens = $"{p.x:F2} {p.y:F2} {p.z:F2},{Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg:F0} {Mathf.Asin(f.y) * Mathf.Rad2Deg:F0}"; }
                var still = CharacterPreview.Freeze(g); float low = 9; foreach (var mf in still.GetComponentsInChildren<MeshFilter>()) foreach (var v in mf.sharedMesh.vertices) low = Mathf.Min(low, mf.transform.TransformPoint(v).y);
                var at = new Vector3(0, c.work is 1 or 2 or 3 || c.sit ? .55f : 1.0f, .1f); int s = 0; foreach (var d in new[] { new Vector3(-1, .15f, .75f), new Vector3(.9f, .2f, .9f) }) { cam.fieldOfView = 30; cam.transform.position = at + d.normalized * (at.y < .8f ? 2.9f : 3.7f); cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Out}{n}_{k:00}_{s++}.png", 420, 460); } Object.DestroyImmediate(still);
                string after = "－"; if (c.then != null) { an.SetInteger("Work", 0); an.SetBool("Sit", false); Step(an, 2.6f); var now = an.GetCurrentAnimatorStateInfo(0); after = now.IsName(c.then) || (!now.IsName(c.want) && !now.IsName("StandUp")) ? "戻った" : "戻らない"; }
                csv.AppendLine($"{n},{c.label},{c.want},{(ok ? "合格" : "不合格")},{after},{low * 1000:F0},{lens}"); Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "survivor.csv", csv.ToString()); Debug.Log("[主人公] 作業・座る・灯りの検査 完了");
        }
        static void Step(Animator a, float t) { for (float q = 0; q < t; q += 1 / 60f) a.Update(1 / 60f); }
    }
}
