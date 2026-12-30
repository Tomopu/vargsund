using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vargsund.Characters;
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>決まった構えが、ゲームの体でも同じ形になるかを調べる。届いた画と同じ4方向で撮り、銃から見た骨の位置のずれと、体への当たりを表にする。</summary>
    public static class HoldCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/hold/");
        static string[] Env(string k, string d) => (Environment.GetEnvironmentVariable(k) ?? d).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        public static void BuildAndRun() { foreach (var n in Env("CHARS", "SurvivorM SurvivorF")) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }
        public static void Run() { Check(); EditorApplication.Exit(0); }

        static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f);
            var csv = new System.Text.StringBuilder("人物,銃,場面,ずれmm 頭,胸,右肩,左肩,右ひじ,左ひじ,右手,左手,手首の曲がり 右,左,前腕の傾き 右,左,胴の前傾,届かないmm 右,左\n");
            var cases = new (string label, bool aim, float speed, bool crouch, float pitch, bool fire)[] { ("構える", true, 0, false, 0, false), ("下げる", false, 0, false, 0, false), ("構えて歩く", true, 1.5f, false, 0, false), ("構えてしゃがむ", true, 0, true, 0, false), ("上", true, 0, false, -35, false), ("下", true, 0, false, 30, false), ("撃つ", true, 0, false, 0, true), ("下げて歩く", false, 1.5f, false, 0, false), ("下げて走る", false, 6, false, 0, false) };
            foreach (var n in Env("CHARS", "SurvivorM SurvivorF")) foreach (var gun in Env("GUNS", "rifle assault_ak")) foreach (var c in cases)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var h = g.GetComponent<GunHands>(); g.GetComponent<Outfit>().Show(gun, null, null); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); bool hand = gun.StartsWith("pistol") || gun == "revolver"; an.SetInteger("Weapon", hand ? 3 : 4); an.SetInteger("WeaponKind", gun == "revolver" ? 2 : hand ? 1 : gun == "assault_ak" ? 5 : 6); an.SetBool("Aim", c.aim); an.SetFloat("Speed", c.speed); an.SetBool("Crouch", c.crouch); if (c.aim) h.Look = Quaternion.Euler(c.pitch, 0, 0);
                void Step(float s) { for (float t = 0; t < s; t += 1 / 60f) { an.Update(1 / 60f); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(1 / 60f); if (g.TryGetComponent<ForearmTwist>(out var a)) a.Solve(); if (g.TryGetComponent<ShoulderTwist>(out var b)) b.Solve(); } } Step(1.6f); if (c.fire) { an.SetTrigger("Fire"); Step(.05f); }
                int at = Array.FindIndex(h.grips, x => x.id == gun); string off = ",,,,,,,"; if (at >= 0 && h.grips[at].aim.on)
                {
                    // 銃から見た骨の位置を、決まった形と比べる
                    var p = c.aim ? h.grips[at].aim : h.grips[at].ready; var grip = h.Gun.GetComponentsInChildren<Transform>().First(x => x.name == "grip").position; var q = Quaternion.Inverse(h.Gun.rotation); Quaternion back = Quaternion.Inverse(p.gunRot); Vector3 Mine(Vector3 w) => q * (w - grip); Vector3 Want(Vector3 fromChest) => back * (fromChest - p.gunPos); float D(Vector3 w, Vector3 f) => Vector3.Distance(Mine(w), Want(f)) * 1000; var inv = Quaternion.Inverse(p.body[3]); Vector3 head = p.neck + inv * p.body[4] * h.head.localPosition * h.head.parent.lossyScale.x, sr = p.clavR + inv * p.body[7] * h.right[0].localPosition * h.right[0].parent.lossyScale.x, sl = p.clavL + inv * p.body[6] * h.left[0].localPosition * h.left[0].parent.lossyScale.x;
                    Vector3 Elbow(Transform[] a, Vector3 s, GunHands.Hold k, Vector3 pole) { Vector3 w = p.gunPos + p.gunRot * k.pos, d = w - s; float l1 = Vector3.Distance(a[0].position, a[1].position), l2 = Vector3.Distance(a[1].position, a[2].position), len = Mathf.Min(d.magnitude, l1 + l2); d.Normalize(); float x = (l1 * l1 + len * len - l2 * l2) / (2 * len); pole = (pole - d * Vector3.Dot(pole, d)).normalized; return s + d * x + pole * Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x)); }
                    off = string.Join(",", new[] { D(h.head.position, head), D(h.chest.position, Vector3.zero), D(h.right[0].position, sr), D(h.left[0].position, sl), D(h.right[1].position, Elbow(h.right, sr, h.grips[at].right, p.elbowR)), D(h.left[1].position, Elbow(h.left, sl, h.grips[at].left, p.elbowL)), Vector3.Distance(Mine(h.right[2].position), h.grips[at].right.pos) * 1000, Vector3.Distance(Mine(h.left[2].position), h.grips[at].left.pos) * 1000 }.Select(x => x.ToString("F0")));
                }
                float Bend(Transform[] a, Transform[] f) => Vector3.Angle(a[2].position - a[1].position, f[6].position - a[2].position); float Slope(Transform[] a) { var d = a[2].position - a[1].position; return Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; } var up = h.chest.position - h.pelvis.position;
                csv.AppendLine($"{n},{gun},{c.label},{off},{Bend(h.right, h.rightFingers):F0},{Bend(h.left, h.leftFingers):F0},{Slope(h.right):F0},{Slope(h.left):F0},{Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg:F0},{h.Miss.x * 1000:F0},{h.Miss.y * 1000:F0}");
                var hp = h.Gun.position + h.Gun.forward * (hand ? .03f : .16f); var gf = h.Gun.rotation; var still = CharacterPreview.Freeze(g); var mid = new Vector3(0, .92f, .12f); int i = 0; foreach (var d in new[] { new Vector3(1, .02f, 0), new Vector3(-.75f, .15f, .8f), new Vector3(0, .02f, 1), new Vector3(0, 1, -.02f) }) { cam.nearClipPlane = .05f; cam.fieldOfView = 30; cam.transform.position = mid + d.normalized * 3.9f; cam.transform.rotation = i == 3 ? Quaternion.LookRotation(Vector3.down, Vector3.forward) : Quaternion.LookRotation(mid - cam.transform.position); CharacterPreview.Save(cam, $"{Out}{n}_{gun}_{c.label}_{i++}.png", 810, 980); }
                if (c.label is "構える" or "下げる") { cam.fieldOfView = 45; cam.transform.position = new Vector3(.42f, 1.62f, -.95f); cam.transform.rotation = Quaternion.LookRotation(new Vector3(-.10f, -.12f, 1)); CharacterPreview.Save(cam, $"{Out}{n}_{gun}_{c.label}_肩越し.png", 1200, 900); cam.fieldOfView = 24; cam.transform.position = hp + Quaternion.Euler(0, 40, 0) * new Vector3(0, .12f, -1.1f); cam.transform.LookAt(hp - Vector3.forward * .15f); CharacterPreview.Save(cam, $"{Out}{n}_{gun}_{c.label}_左後ろ.png", 1200, 900); }
                Object.DestroyImmediate(still);
                if (c.label is "構える" or "下げる")
                {
                    foreach (var s in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.enabled = false; var o = g.GetComponent<Outfit>(); o.Show(gun, null, null); o.ShowCloseHands(true); var near = new GameObject("near"); foreach (var s in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { bool on = s.enabled && s.name.StartsWith("Close_"); s.enabled = false; if (!on) continue; var m = new Mesh(); s.BakeMesh(m, true); var x = new GameObject(s.name); x.transform.SetParent(near.transform); x.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation); x.AddComponent<MeshFilter>().sharedMesh = m; x.AddComponent<MeshRenderer>().sharedMaterial = s.sharedMaterial; }
                    i = 0; foreach (var d in new[] { new Vector3(1, .25f, .2f), new Vector3(-1, .25f, .2f), new Vector3(-.15f, -.9f, .5f), new Vector3(.1f, 1, -.25f) }) { cam.nearClipPlane = .02f; cam.fieldOfView = hand ? 24 : 40; cam.transform.position = hp + gf * d.normalized * .6f; cam.transform.LookAt(hp, gf * (Mathf.Abs(d.y) > .7f ? Vector3.forward : Vector3.up)); CharacterPreview.Save(cam, $"{Out}{n}_{gun}_{c.label}_手{i++}.png", 800, 640); }
                    // 見本（grip_*.jpg）と同じ、左後ろ・真後ろ・右後ろ・目
                    if (hand) { i = 0; var look = hp - gf * Vector3.up * .03f - gf * Vector3.forward * .02f; foreach (var d in new[] { new Vector3(-.643f, .10f, -.766f), new Vector3(0, .05f, -1), new Vector3(.643f, .10f, -.766f) }) { cam.nearClipPlane = .02f; cam.fieldOfView = 24; cam.transform.position = look + gf * d.normalized * .62f; cam.transform.LookAt(look, gf * Vector3.up); CharacterPreview.Save(cam, $"{Out}{n}_{gun}_{c.label}_寄{i++}.png", 1200, 1200); }
                        cam.fieldOfView = 50; cam.transform.SetPositionAndRotation(h.EyeWorld, c.aim ? gf : Quaternion.LookRotation(look - h.EyeWorld)); CharacterPreview.Save(cam, $"{Out}{n}_{gun}_{c.label}_寄3.png", 1200, 1200); } Object.DestroyImmediate(near);
                }
                Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "hold.csv", csv.ToString()); Debug.Log("[構え] 検査 完了");
        }
    }
}
