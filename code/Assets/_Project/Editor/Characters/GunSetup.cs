using System;
using System.Collections.Generic;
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
    /// <summary>構えの動きから、銃に対する手・指・目の位置を写し取って GunHands に入れる。</summary>
    public static class GunSetup
    {
        static readonly Vector3 Support = new Vector3(0, .022f, .335f);      // clips.py の rifle() で左手が来る位置

        /// <summary>肩の補助の骨がある体に、肩のつぶれを防ぐ部品を付ける。</summary>
        public static void Shoulders(GameObject g, Dictionary<string, Transform> b)
        {
            if (!b.ContainsKey("L UpTwist1")) return; g.AddComponent<ShoulderTwist>().arms = new[] { "L", "R" }.Select(s => { Transform u = b[s + " UpperArm"], p = b[s + " UpTwist1"], q = b[s + " UpTwist2"], w = b[s + " ShoulderSwing"]; return new ShoulderTwist.Arm { upper = u, root = p, middle = q, swing = w, upperRest = u.localRotation, rootRest = p.localRotation, middleRest = q.localRotation, swingRest = w.localRotation, axis = b[s + " Forearm"].localPosition.normalized }; }).ToArray();
        }

        public static void Attach(GameObject g, Dictionary<string, Transform> b, Outfit o)
        {
            var h = g.AddComponent<GunHands>(); Transform[] L(params string[] n) => n.Select(x => b[x]).ToArray(); string[] F(string s) => Enumerable.Range(0, 5).SelectMany(i => new[] { $"{s} Finger{i}", $"{s} Finger{i}1", $"{s} Finger{i}2" }).ToArray();
            h.right = L("R UpperArm", "R Forearm", "R Hand"); h.left = L("L UpperArm", "L Forearm", "L Hand"); h.rightFingers = L(F("R")); h.leftFingers = L(F("L")); h.spine = L("Spine", "Spine1", "Spine2"); h.chest = b["Spine2"]; h.head = b["Head"]; h.pelvis = b["Pelvis"]; h.eye = b["REye"]; h.headRest = Quaternion.Inverse(g.transform.rotation) * b["Head"].rotation; h.chestRest = Quaternion.Inverse(g.transform.rotation) * b["Spine2"].rotation;
            if (b.ContainsKey("L ForeTwist1")) g.AddComponent<ForearmTwist>().arms = new[] { "L", "R" }.Select(s => { var f = b[s + " Forearm"]; var w = b[s + " Hand"]; return new ForearmTwist.Arm { fore = f, hand = w, near = b[s + " ForeTwist1"], far = b[s + " ForeTwist2"], rest = w.localRotation, axis = w.localPosition.normalized }; }).ToArray();
            Shoulders(g, b);
            h.rightPalm = o.rightHand.localPosition; h.rightPalmRot = o.rightHand.localRotation; h.leftPalm = o.leftHand.localPosition; h.leftPalmRot = o.leftHand.localRotation;
        }

        /// <summary>保存したプレハブを1体出して構えの動きを当て、写し取った値だけをプレハブへ書き戻す。組み立ての途中では動きが体に当たらないため、保存の後に行う。</summary>
        public static void Calibrate(string path)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)); var h = g.GetComponent<GunHands>(); if (h == null) { Object.DestroyImmediate(g); return; } var o = g.GetComponent<Outfit>(); var an = g.GetComponent<Animator>(); an.runtimeAnimatorController = null; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            void At(string clip, float t, Action f)
            {
                var c = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{clip}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var gr = PlayableGraph.Create(); gr.SetTimeUpdateMode(DirectorUpdateMode.Manual); var p = AnimationClipPlayable.Create(gr, c); AnimationPlayableOutput.Create(gr, "o", an).SetSourcePlayable(p); p.SetTime(t); p.SetTime(t); gr.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); f(); gr.Destroy();
            }
            GunHands.Hold Get(Transform hand, Transform[] f, Vector3 at) => new GunHands.Hold { pos = hand.position - at, rot = hand.rotation, fingers = f.Select(x => x.localRotation).ToArray() };
            Quaternion Ribs() => h.chest.rotation * Quaternion.Inverse(h.chestRest); float Yaw(Quaternion q) { var f = q * Vector3.forward; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; } var turn = Quaternion.identity;
            At("Rifle_Aim", 0, () => { var grip = o.leftHand.position - Support; h.longRight = Get(h.right[2], h.rightFingers, grip); h.longLeft = Get(h.left[2], h.leftFingers, o.leftHand.position); h.longEye = h.eye.position - grip; h.longYaw = Yaw(Ribs()); turn = Quaternion.Inverse(o.leftHand.rotation); });
            At("Rifle_Ready", 0, () => { var q = o.leftHand.rotation * turn; var grip = o.leftHand.position - q * Support; var r = Quaternion.Inverse(Ribs()); h.readyPos = r * (grip - h.right[0].position); h.readyRot = r * q; h.readyYaw = Yaw(Ribs()); });
            At("Pistol_Aim", 0, () => { var grip = o.rightHand.position; h.pistolRight = Get(h.right[2], h.rightFingers, grip); h.pistolLeft = Get(h.left[2], h.leftFingers, grip); h.pistolEye = h.eye.position - grip; h.pistolYaw = Yaw(Ribs()); GripSetup.AimR = h.right[0].position - h.eye.position; GripSetup.AimL = h.left[0].position - h.eye.position; });
            At("Idle", .5f, () => { h.openRight = Get(h.right[2], h.rightFingers, Vector3.zero); h.openLeft = Get(h.left[2], h.leftFingers, Vector3.zero); });
            if (h.longEye.magnitude > .45f || Mathf.Abs(h.longEye.x) > .12f) throw new Exception($"[銃の持ち方] {g.name} の写し取りに失敗（目 {h.longEye:F3}）");
            // 銃ごとの握り。近接用の手がある人物だけ
            var made = new List<GunHands.Grip>(); if (o.close != null && o.close.Length > 0) foreach (var gun in o.weapons.Where(x => x.prefab != null && AssetDatabase.GetAssetPath(x.prefab).StartsWith(WeaponSetup.Guns))) { var t = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)); try { made.Add(GripSetup.Solve(t, gun.prefab)); } finally { Object.DestroyImmediate(t); } }
            var c = PrefabUtility.LoadPrefabContents(path); var w = c.GetComponent<GunHands>(); w.grips = made.ToArray(); (w.longRight, w.longLeft, w.pistolRight, w.pistolLeft, w.openRight, w.openLeft, w.longEye, w.pistolEye, w.readyPos, w.readyRot, w.longYaw, w.pistolYaw, w.readyYaw) = (h.longRight, h.longLeft, h.pistolRight, h.pistolLeft, h.openRight, h.openLeft, h.longEye, h.pistolEye, h.readyPos, h.readyRot, h.longYaw, h.pistolYaw, h.readyYaw); ReloadSetup.Apply(w, path); PrefabUtility.SaveAsPrefabAsset(c, path); PrefabUtility.UnloadPrefabContents(c); Object.DestroyImmediate(g);
            Debug.Log($"[銃の持ち方] {Path.GetFileNameWithoutExtension(path)} 目 長物 {h.longEye:F3} 拳銃 {h.pistolEye:F3}、下げた時 {h.readyPos:F3} {h.readyRot.eulerAngles:F0}、ひねり {h.longYaw:F0} {h.readyYaw:F0} {h.pistolYaw:F0}");
        }

        // ---------- 確認 ----------
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/guns/");
        public static void BuildAndRun() { AnimationSetup.Run(); WeaponSetup.Build(); CharacterBuilder.Build("SurvivorM"); CharacterBuilder.Build("SurvivorF"); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }
        public static void Run() { Check(); EditorApplication.Exit(0); }

        static void Check()
        {
            Directory.CreateDirectory(Out); File.WriteAllText(Path.GetFullPath("Tools/characters/work/gun_moves.md"), GunMoves.Markdown());
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false;
            RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); var csv = new System.Text.StringBuilder("人物,銃,場面,右手の届かない距離mm,左手mm,銃と目の線のずれmm,銃の向き 左右 上下\n");
            var kinds = new (GunKind k, string id)[] { (GunKind.Pistol, "pistol"), (GunKind.Revolver, "pistol"), (GunKind.Pump, "rifle"), (GunKind.Double, "rifle"), (GunKind.Magazine, "rifle"), (GunKind.Bolt, "rifle") };
            foreach (var n in new[] { "SurvivorM", "SurvivorF" })
            {
                // 姿勢：構える・下げる・歩く・走る・しゃがむ・上下を狙う・撃った直後
                foreach (var (k, id) in new[] { kinds[0], kinds[5] }) foreach (var (label, aim, speed, crouch, pitch, fire) in new (string, bool, float, bool, float, bool)[] { ("構える", true, 0, false, 0, false), ("下げる", false, 0, false, 0, false), ("構えて歩く", true, 1.5f, false, 0, false), ("下げて歩く", false, 1.5f, false, 0, false), ("下げて走る", false, 3f, false, 0, false), ("全力", false, 6f, false, 0, false), ("しゃがんで構える", true, 0, true, 0, false), ("しゃがんで下げる", false, 0, true, 0, false), ("上を狙う", true, 0, false, -40, false), ("下を狙う", true, 0, false, 35, false), ("撃つ", true, 0, false, 0, true) })
                {
                    var (g, an, h) = Make(n, id, k); an.SetBool("Aim", aim); an.SetFloat("Speed", speed); an.SetBool("Crouch", crouch); if (aim) h.Look = Quaternion.Euler(pitch, 0, 0); Step(an, h, 1.35f); if (fire) { an.SetTrigger("Fire"); Step(an, h, .05f); }
                    Shoot(cam, g, h, $"{n}_{id}_{label}", csv, $"{n},{id},{label}", crouch); Object.DestroyImmediate(g);
                }
                // 再装填：全体を等間隔に 8 こま
                foreach (var (k, id) in kinds)
                {
                    var (g, an, h) = Make(n, id, k); Step(an, h, 1); h.Reload(2); float len = GunMoves.Seconds(k, 2), now = 0; for (int i = 0; i < 8; i++) { float to = len * (i + .5f) / 8; Step(an, h, to - now); now = to; Shoot(cam, g, h, $"{n}_reload_{(int)k}_{i}", csv, $"{n},{k},再装填 {to:F2}秒", false); } Step(an, h, len - now + .1f); if (h.Loading) Debug.LogError($"[銃の持ち方] {k} の再装填が {len:F2} 秒で終わらない"); Object.DestroyImmediate(g);
                    if (GunMoves.Of(k).Cycle == null) continue; (g, an, h) = Make(n, id, k); an.SetBool("Aim", true); Step(an, h, 1); h.Cycle(); now = 0; for (int i = 0; i < 4; i++) { float to = .7f * (i + .5f) / 4; Step(an, h, to - now); now = to; Shoot(cam, g, h, $"{n}_cycle_{(int)k}_{i}", csv, $"{n},{k},撃った後 {to:F2}秒", false); } Object.DestroyImmediate(g);
                }
            }
            File.WriteAllText(Out + "guns.csv", csv.ToString()); Debug.Log("[銃の持ち方] 検査 完了");
        }
        static (GameObject, Animator, GunHands) Make(string n, string id, GunKind k)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); g.GetComponent<Outfit>().Show(id, null, null); an.SetInteger("Weapon", k is GunKind.Pistol or GunKind.Revolver ? 3 : 4); an.SetInteger("WeaponKind", (int)k); return (g, an, g.GetComponent<GunHands>());
        }
        static void Step(Animator a, GunHands h, float t) { for (float q = 0; q < t - 1e-4f; q += 1 / 60f) { float d = Mathf.Min(1 / 60f, t - q); a.Update(d); a.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(d); } }
        static void Shoot(Camera cam, GameObject g, GunHands h, string file, System.Text.StringBuilder csv, string head, bool low)
        {
            string aim = "", dir = ""; if (h.Gun != null) { var f = h.Gun.forward; dir = $"{Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg:F0} {Mathf.Asin(f.y) * Mathf.Rad2Deg:F0}"; var e = h.eye.position - h.Gun.position; aim = $"{Mathf.Abs(Vector3.Dot(e, h.Gun.right)) * 1000:F0}"; } csv.AppendLine($"{head},{h.Miss.x * 1000:F0},{h.Miss.y * 1000:F0},{aim},{dir}");
            var still = CharacterPreview.Freeze(g); var at = h.right[0].position * .5f + h.left[0].position * .5f + new Vector3(0, -.06f, .18f); int i = 0; foreach (var d in new[] { new Vector3(-1, .12f, .55f), new Vector3(1, .15f, .75f) }) { cam.fieldOfView = 25; cam.transform.position = at + d.normalized * 2.5f; cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Out}{file}_{i++}.png", 340, 340); } Object.DestroyImmediate(still);
        }
    }
}
