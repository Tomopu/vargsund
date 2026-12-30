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
    /// <summary>素手の連打を、遊ぶ時と同じ Controller で出す。つながる順、当たりの時刻、手首の曲がりを表にし、横・一人称・斜め前の連続画像を撮る。</summary>
    public static class FistCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/fists/");
        public static void Run() { Check(); EditorApplication.Exit(0); }
        static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f);
            var csv = new System.Text.StringBuilder("人物,場面,出た順（始まった秒）,当たりの時刻,手首の曲がり最大 右,左,最後の状態\n"); const float dt = 1 / 60f;
            foreach (var n in new[] { "SurvivorM", "SurvivorF" }) foreach (var (label, speed, press, end, shoot) in new[] { ("連打", 0f, new[] { .3f, .5f, .8f }, 3.6f, true), ("歩き", 1.5f, new[] { .3f, .5f, .8f }, 3.6f, true), ("間を空ける", 0f, new[] { .3f, 2.4f }, 4.6f, false), ("続きを待つ", 0f, new[] { .3f, 1.3f }, 3.6f, false) })
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); g.GetComponent<Outfit>().Show(null, null, null); var h = g.GetComponent<GunHands>(); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); an.SetInteger("Weapon", 0); an.SetFloat("Speed", speed);
                float now = 0; int k = 0, last = -1, shot = 0; bool struck = false; string order = "", hits = ""; float r = 0, l = 0, next = .30f; float Bend(Transform[] a, Transform[] f) => Vector3.Angle(a[2].position - a[1].position, f[6].position - a[2].position);
                while (now < end)
                {
                    if (k < press.Length && now >= press[k]) { an.SetTrigger("Attack"); k++; } an.Update(dt); now += dt; g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(dt); if (g.TryGetComponent<ForearmTwist>(out var a)) a.Solve(); if (g.TryGetComponent<ShoulderTwist>(out var b)) b.Solve();
                    int i = FistMoves.Now(an, out float t); if (i != last) { if (i >= 0) order += $" {FistMoves.All[i].State[6..]}({now:F2})"; last = i; struck = false; } bool hit = i >= 0 && !struck && t >= FistMoves.All[i].Hit; if (hit) { struck = true; hits += $" {now:F2}（拳の高さ {(i == 0 ? h.left : h.right)[2].position.y - h.right[0].position.y:F2} 前 {(i == 0 ? h.left : h.right)[2].position.z:F2}）"; } if (i >= 0) { r = Mathf.Max(r, Bend(h.right, h.rightFingers)); l = Mathf.Max(l, Bend(h.left, h.leftFingers)); }
                    if (!shoot || shot >= 24 || !(hit || now >= next)) continue; if (now >= next) next += .10f;
                    var look = Quaternion.LookRotation(Vector3.forward); Vector3 eye = h.eye.position; var seen = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(x => x.enabled).ToArray(); var still = CharacterPreview.Freeze(g); cam.nearClipPlane = .03f;
                    cam.fieldOfView = 34; cam.transform.position = new Vector3(3.2f, 1.15f, .35f); cam.transform.LookAt(new Vector3(0, 1.0f, .25f)); CharacterPreview.Save(cam, $"{Out}{n}_{label}_{shot:00}{(hit ? "当" : "")}_a.png", 460, 500);
                    cam.fieldOfView = 34; cam.transform.position = new Vector3(-1.5f, 1.5f, 2.9f); cam.transform.LookAt(new Vector3(0, 1.0f, .2f)); CharacterPreview.Save(cam, $"{Out}{n}_{label}_{shot:00}{(hit ? "当" : "")}_b.png", 460, 500);
                    cam.fieldOfView = 60; cam.transform.SetPositionAndRotation(eye + new Vector3(0, .02f, .05f), look); CharacterPreview.Save(cam, $"{Out}{n}_{label}_{shot:00}{(hit ? "当" : "")}_c.png", 660, 500); Object.DestroyImmediate(still); foreach (var s in seen) s.enabled = true; shot++;
                }
                var st = an.GetCurrentAnimatorStateInfo(1); string rest = st.IsName("Empty") ? "元に戻った" : "戻っていない"; csv.AppendLine($"{n},{label},{order},{hits},{r:F0},{l:F0},{rest}"); Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "fists.csv", csv.ToString()); Debug.Log("[素手] 検査 完了");
        }
    }
}
