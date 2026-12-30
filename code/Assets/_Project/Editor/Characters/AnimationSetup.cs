using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Vargsund.Characters;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>動きの読み込み設定と、主人公・感染者の Animator Controller を作る。値の名前は docs/CHARACTERS.md を参照。</summary>
    public static class AnimationSetup
    {
        const string Root = CharacterPostprocessor.Root, Dir = Root + "Animations/";
        [Serializable] public class ClipInfo { public string name, weapon; public float sec, speed, slip, slipBefore; public bool loop; public float[] hits, root; public string[] events; }
        [Serializable] class ClipList { public ClipInfo[] clips; }
        static Dictionary<string, ClipInfo> info; static Dictionary<string, AnimationClip> clip; static readonly Dictionary<string, AnimationClip> female = new();

        public static void ImportClips()
        {
            CharacterBuilder.Publish("Animations");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Root + "SurvivorM/SurvivorM.fbx").OfType<Avatar>().First();
            info = JsonUtility.FromJson<ClipList>(File.ReadAllText(Dir + "clips.json")).clips.ToDictionary(c => c.name); clip = new Dictionary<string, AnimationClip>();
            foreach (var c in info.Values)
            {
                clip[c.name] = ClipFix.Apply(c.name, Read($"{Dir}{c.name}.fbx", avatar, c));
            }
            female.Clear(); Fists(avatar); Jumps(avatar);
            AnimationClip Read(string path, Avatar avatar, ClipInfo c)
            {
                var m = (ModelImporter)AssetImporter.GetAtPath(path); if (m == null) { Debug.LogError("[動き] 無い: " + path); return null; }
                m.animationType = ModelImporterAnimationType.Human; m.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; m.sourceAvatar = avatar; m.importAnimation = true; m.resampleCurves = true;
                m.animationCompression = ModelImporterAnimationCompression.Optimal; m.animationRotationError = .25f; m.animationPositionError = .25f; m.animationScaleError = 1;
                var d = m.defaultClipAnimations; if (d.Length == 0) { m.SaveAndReimport(); d = m.defaultClipAnimations; }
                var a = d[0]; a.name = c.name; a.loopTime = c.loop; a.loopPose = false; a.lockRootRotation = a.lockRootHeightY = a.lockRootPositionXZ = true; a.keepOriginalOrientation = a.keepOriginalPositionY = a.keepOriginalPositionXZ = true; a.heightFromFeet = false;
                m.clipAnimations = c.name == "Inf_ChaseStart" ? new[] { a, Hold(d[0], a) } : new[] { a }; m.SaveAndReimport(); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);      // 人型の基準だけが変わった時は、設定が同じで再取り込みが省かれる
                if (c.name == "Inf_ChaseStart") clip["Inf_Ready"] = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(x => x.name == "Inf_Ready");
                return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(x => x.name == c.name);
            }
            // 素手の動きは、腕の長さが違うので男女別。女性の分は上書き用の Controller で差し替える
            void Fists(Avatar male)
            {
                string from = Path.GetFullPath("Tools/characters/work/stage_fists/");
                foreach (var sex in new[] { "M", "F" })
                {
                    string to = $"{Dir}Fists/{sex}/"; Directory.CreateDirectory(to); if (Directory.Exists(from + sex)) { bool fresh = false; foreach (var p in Directory.GetFiles(from + sex)) { string q = to + Path.GetFileName(p); if (File.Exists(q) && File.GetLastWriteTimeUtc(q) >= File.GetLastWriteTimeUtc(p)) continue; File.Copy(p, q, true); fresh = true; } if (fresh) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport); }
                    var body = sex == "M" ? male : AssetDatabase.LoadAllAssetsAtPath(Root + "SurvivorF/SurvivorF.fbx").OfType<Avatar>().First();
                    foreach (var c in JsonUtility.FromJson<ClipList>(File.ReadAllText(to + "clips.json")).clips) { var x = Read($"{to}{c.name}.fbx", body, c); if (sex == "M") { clip[c.name] = x; info[c.name] = c; } else female[c.name] = x; }
                }
            }
            // 跳ぶ動きも、骨組みの比が違うので男女別
            void Jumps(Avatar male)
            {
                foreach (var sex in new[] { "M", "F" })
                {
                    string at = $"{Dir}Jump/{sex}/"; if (!File.Exists(at + "clips.json")) continue; var body = sex == "M" ? male : AssetDatabase.LoadAllAssetsAtPath(Root + "SurvivorF/SurvivorF.fbx").OfType<Avatar>().First();
                    foreach (var c in JsonUtility.FromJson<ClipList>(File.ReadAllText(at + "clips.json")).clips) { var x = Read($"{at}{c.name}.fbx", body, c); if (sex == "M") { clip[c.name] = x; info[c.name] = c; } else female[c.name] = x; }
                }
            }
            { var w = clip["Walk"]; var rb = AnimationUtility.GetCurveBindings(w).First(x => x.propertyName == "RootT.y"); float y = AnimationUtility.GetEditorCurve(w, rb).Evaluate(0); Debug.Log($"[動き] 体の高さ {y:F2}（1 前後が正常）"); if (y < .5f || y > 1.5f) throw new Exception("動きの高さが異常"); }
            Debug.Log($"[動き] 読み込み {clip.Count} 本、人型でない {clip.Values.Count(x => !x.isHumanMotion)} 本、合計 {clip.Values.Sum(x => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(x)) / 1024} KB");
        }

        /// <summary>走り出す直前の低い構え。Inf_AlertIdle が届くまで、最初の形で止めて使う。</summary>
        static ModelImporterClipAnimation Hold(ModelImporterClipAnimation d, ModelImporterClipAnimation a) => new() { takeName = d.takeName, name = "Inf_Ready", firstFrame = d.firstFrame, lastFrame = d.firstFrame + 1, loopTime = true, lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true, keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true, heightFromFeet = false };

        static AvatarMask Upper()
        {
            string p = Root + "Animations/UpperBody.mask"; var m = AssetDatabase.LoadAssetAtPath<AvatarMask>(p); if (m == null) { m = new AvatarMask(); AssetDatabase.CreateAsset(m, p); }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) { var b = (AvatarMaskBodyPart)i; m.SetHumanoidBodyPartActive(b, b is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers); }
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>片腕だけの面。懐中電灯を持つ腕を、歩きや走りに重ねる。</summary>
        static AvatarMask Arm(bool right)
        {
            string p = Root + $"Animations/{(right ? "Right" : "Left")}Arm.mask"; var m = AssetDatabase.LoadAssetAtPath<AvatarMask>(p); if (m == null) { m = new AvatarMask(); AssetDatabase.CreateAsset(m, p); }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) { var b = (AvatarMaskBodyPart)i; m.SetHumanoidBodyPartActive(b, right ? b is AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.RightFingers : b is AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.LeftFingers); }
            EditorUtility.SetDirty(m); return m;
        }

        static AnimatorController New(string name) { string p = $"{Dir}{name}.controller"; AssetDatabase.DeleteAsset(p); return AnimatorController.CreateAnimatorControllerAtPath(p); }
        static AnimatorState Add(AnimatorStateMachine m, string n, Motion c, float speed = 1) { var s = m.AddState(n); s.motion = c; s.speed = speed; s.writeDefaultValues = true; s.iKOnFeet = false; return s; }
        static AnimatorStateTransition To(AnimatorState a, AnimatorState b, float blend, params (AnimatorConditionMode, float, string)[] c) { var t = a.AddTransition(b); t.hasExitTime = false; t.hasFixedDuration = true; t.duration = blend; foreach (var (m, v, n) in c) t.AddCondition(m, v, n); return t; }
        static void Back(AnimatorState a, AnimatorState b, float blend) { var t = a.AddTransition(b); t.hasExitTime = true; t.hasFixedDuration = true; t.exitTime = Mathf.Clamp01(1 - blend / Mathf.Max(.05f, ((AnimationClip)a.motion).length / a.speed)); t.duration = blend; }
        static AnimatorStateTransition Any(AnimatorStateMachine m, AnimatorState b, float blend, bool self, params (AnimatorConditionMode, float, string)[] c) { var t = m.AddAnyStateTransition(b); t.hasExitTime = false; t.hasFixedDuration = true; t.duration = blend; t.canTransitionToSelf = self; foreach (var (k, v, n) in c) t.AddCondition(k, v, n); return t; }

        /// <summary>Speed（m/s）でつなぐ。各動きの本来の速さを目盛りにし、間は歩幅と周期が自然に混ざる。</summary>
        static BlendTree Move(AnimatorController ac, string n, params string[] names)
        {
            var t = new BlendTree { name = n, blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(t, ac);
            foreach (var x in names) t.AddChild(clip[x], info[x].speed); return t;
        }
        const AnimatorConditionMode If = AnimatorConditionMode.If, IfNot = AnimatorConditionMode.IfNot, Eq = AnimatorConditionMode.Equals, Ne = AnimatorConditionMode.NotEqual, Less = AnimatorConditionMode.Less;

        public static AnimatorController Survivor()
        {
            var ac = New("Survivor"); ac.AddParameter("Speed", AnimatorControllerParameterType.Float); ac.AddParameter("Crouch", AnimatorControllerParameterType.Bool); ac.AddParameter("Aim", AnimatorControllerParameterType.Bool); ac.AddParameter("Weapon", AnimatorControllerParameterType.Int); ac.AddParameter("WeaponKind", AnimatorControllerParameterType.Int); ac.AddParameter("Loading", AnimatorControllerParameterType.Bool);      // Loading は GunHands が入れる
            ac.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1 });      // 足の運びの速さ。SurvivorMotion が実際の速さに合わせる
            foreach (var x in new[] { "Attack", "Hit", "Fire", "Reload", "Die", "PickUp", "Drink", "Bandage", "Vomit", "Cough", "Revive", "Vault", "StepUp" }) ac.AddParameter(x, AnimatorControllerParameterType.Trigger);
            var m = ac.layers[0].stateMachine; var stand = Add(m, "Stand", Move(ac, "Stand", "Idle", "Walk", "WalkFast", "Run", "Sprint")); var low = Add(m, "Crouch", Move(ac, "Crouch", "CrouchIdle", "CrouchWalk")); m.defaultState = stand; foreach (var s in new[] { stand, low }) { s.speedParameterActive = true; s.speedParameter = "Rate"; }
            To(stand, low, .28f, (If, 0, "Crouch")); To(low, stand, .28f, (IfNot, 0, "Crouch"));
            var hit = Add(m, "Hit", clip["HitFront"]); Any(m, hit, .05f, true, (If, 0, "Hit")); Back(hit, stand, .15f);
            var die = Add(m, "Die", clip["DeathBack"]); Any(m, die, .10f, false, (If, 0, "Die")); var up = die.AddTransition(stand); up.hasExitTime = false; up.duration = 0; up.AddCondition(If, 0, "Revive");
            foreach (var x in new[] { "PickUp", "Vomit" }) { var s = Add(m, x, clip[x]); To(stand, s, .15f, (If, 0, x)); To(low, s, .15f, (If, 0, x)); Back(s, stand, .2f); }

            foreach (var x in new[] { "Vault", "StepUp" }) { var s = Add(m, x, clip[x]); Any(m, s, .06f, false, (If, 0, x)); Back(s, stand, .14f); }

            // 跳ぶ：踏み切り → 空中（着くまで繰り返す）→ 着地。立ち止まりと走りで、踏み切りと着地を分ける。上半身の層はそのままなので、銃の構えは崩れない
            if (clip.ContainsKey("Jump_Air"))
            {
                const AnimatorConditionMode More = AnimatorConditionMode.Greater; ac.AddParameter("Jump", AnimatorControllerParameterType.Trigger); ac.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
                var air = Add(m, "Jump_Air", clip["Jump_Air"]); var land = Add(m, "Land_Stand", clip["Land_Stand"]); var landRun = Add(m, "Land_Run", clip["Land_Run"]);
                void Down(AnimatorState from, float blend) { To(from, landRun, blend, (IfNot, 0, "Airborne"), (More, 1.4f, "Speed")); To(from, land, blend, (IfNot, 0, "Airborne")); }
                foreach (var (x, k) in new[] { ("Jump_Run", More), ("Jump_Stand", Less) }) { var off = Add(m, x, clip[x]); Any(m, off, .05f, false, (If, 0, "Jump"), (k, 1.4f, "Speed")); Down(off, .08f); Back(off, air, .03f); }
                Down(air, .08f); Back(land, stand, .10f); To(land, stand, .14f, (More, .6f, "Speed")); Back(landRun, stand, .06f); landRun.transitions[^1].offset = (18f - .06f * 30) / 22; To(landRun, stand, .12f, (Less, .6f, "Speed"));
            }

            // 作業（Work）と座る（Sit）。入れている間は続き、0 と false で立ち上がる
            ac.AddParameter("Work", AnimatorControllerParameterType.Int); ac.AddParameter("Sit", AnimatorControllerParameterType.Bool); ac.AddParameter("Torch", AnimatorControllerParameterType.Int); int job = 1;
            foreach (var x in new[] { "WorkFill", "WorkScoop", "WorkFire", "WorkFish" }) { var s = Add(m, x, clip[x]); foreach (var f in new[] { stand, low }) To(f, s, job == 4 ? .35f : .45f, (Eq, job, "Work")); To(s, stand, .45f, (Ne, job, "Work")); job++; }
            { var down = Add(m, "SitDown", clip["SitDown"]); var sit = Add(m, "SitIdle", clip["SitIdle"]); var rise = Add(m, "StandUp", clip["StandUp"]); foreach (var f in new[] { stand, low }) To(f, down, .2f, (If, 0, "Sit")); Back(down, sit, .15f); To(down, rise, .25f, (IfNot, 0, "Sit")); To(sit, rise, .15f, (IfNot, 0, "Sit")); Back(rise, stand, .2f); }

            // 上半身：歩きながら構える・撃つ・振る・飲む
            ac.AddLayer(new AnimatorControllerLayer { name = "Upper", defaultWeight = 1, avatarMask = Upper(), blendingMode = AnimatorLayerBlendingMode.Override, stateMachine = new AnimatorStateMachine { name = "Upper", hideFlags = HideFlags.HideInHierarchy } }); var u = ac.layers[1].stateMachine; AssetDatabase.AddObjectToAsset(u, ac);
            var none = Add(u, "Empty", null); u.defaultState = none;
            // Weapon: 0=素手 1=片手（斧など） 2=両手（バットなど） 3=拳銃 4=小銃
            void Gun(int w, string p)
            {
                var aim = Add(u, p + "_Aim", clip[p + "_Aim"]); To(none, aim, .18f, (If, 0, "Aim"), (Eq, w, "Weapon")); To(aim, none, .2f, (IfNot, 0, "Aim")); To(aim, none, .2f, (Ne, w, "Weapon"));
                var fire = Add(u, p + "_Fire", clip[p + "_Fire"]); fire.tag = "Fire"; To(aim, fire, .02f, (If, 0, "Fire")); To(none, fire, .06f, (If, 0, "Fire"), (Eq, w, "Weapon")); To(fire, fire, .02f, (If, 0, "Fire")); Back(fire, aim, .06f);
                // 込めている間の体。腕と銃は GunHands が動かす。Loading が消えるまで続く
                var rel = Add(u, p + "_Reload", clip[p == "Rifle" ? "Rifle_Ready" : "Pistol_Aim"]); rel.tag = "Load"; foreach (var f in new[] { aim, none }) { To(f, rel, .2f, (If, 0, "Loading"), (Eq, w, "Weapon")); To(f, rel, .2f, (If, 0, "Reload"), (Eq, w, "Weapon")); } To(rel, aim, .2f, (IfNot, 0, "Loading"), (If, 0, "Aim")); To(rel, none, .2f, (IfNot, 0, "Loading"), (IfNot, 0, "Aim")); To(rel, none, .15f, (Ne, w, "Weapon"));
                if (p == "Rifle") { var rest = Add(u, "Rifle_Ready", clip["Rifle_Ready"]); To(none, rest, .25f, (Eq, w, "Weapon"), (IfNot, 0, "Aim")); To(rest, none, .2f, (Ne, w, "Weapon")); To(rest, aim, .18f, (If, 0, "Aim")); To(rest, fire, .06f, (If, 0, "Fire")); To(rest, rel, .15f, (If, 0, "Reload")); To(rest, rel, .15f, (If, 0, "Loading")); }
            }
            Gun(3, "Pistol"); Gun(4, "Rifle");
            void Swing(int w, string p, params string[] outs) { var s = Add(u, p, clip[p]); To(none, s, .08f, (If, 0, "Attack"), (Eq, w, "Weapon")); Back(s, none, .18f); }
            Swing(1, "Melee1H_Swing"); Swing(2, "Melee2H_Swing"); Punch(u, none, false); Punch(m, stand, true);
            foreach (var x in new[] { "Drink", "Bandage", "Cough" }) { var s = Add(u, x, clip[x]); Any(u, s, .18f, false, (If, 0, x)); Back(s, none, .22f); }
            // 作業中と座っている間は、武器の構えを外して両手を空ける
            { var busy = Add(u, "Busy", null); for (int j = 1; j <= 4; j++) Any(u, busy, .2f, false, (Eq, j, "Work")); Any(u, busy, .2f, false, (If, 0, "Sit")); To(busy, none, .3f, (Eq, 0, "Work"), (IfNot, 0, "Sit")); }
            // 越える・上がる間は両手を空ける（1秒の空の状態。時間が来たら元の構えへ戻る）
            { var free = Add(u, "Climb", null); foreach (var x in new[] { "Vault", "StepUp" }) Any(u, free, .06f, false, (If, 0, x)); var t = free.AddTransition(none); t.hasExitTime = true; t.exitTime = .78f; t.hasFixedDuration = true; t.duration = .12f; }
            Any(u, none, .06f, false, (If, 0, "Hit")); Any(u, none, .06f, false, (If, 0, "Die"));
            // 懐中電灯：1 右手、2 左手
            foreach (var (right, v) in new[] { (true, 1), (false, 2) })
            {
                string ln = right ? "TorchR" : "TorchL"; ac.AddLayer(new AnimatorControllerLayer { name = ln, defaultWeight = 1, avatarMask = Arm(right), blendingMode = AnimatorLayerBlendingMode.Override, stateMachine = new AnimatorStateMachine { name = ln, hideFlags = HideFlags.HideInHierarchy } }); var h = ac.layers[^1].stateMachine; AssetDatabase.AddObjectToAsset(h, ac);
                var off = Add(h, "Empty", null); h.defaultState = off; var hold = Add(h, "Hold", clip[right ? "Torch_HoldR" : "Torch_HoldL"]); To(off, hold, .22f, (Eq, v, "Torch"), (Eq, 0, "Work"), (IfNot, 0, "Sit")); To(hold, off, .22f, (Ne, v, "Torch")); To(hold, off, .2f, (Ne, 0, "Work")); To(hold, off, .2f, (If, 0, "Sit")); foreach (var x in new[] { "Die", "Vault", "StepUp" }) To(hold, off, .06f, (If, 0, x));
            }
            // 手がほかの動きに使われる状態。この間 GunHands は銃から手を離す
            var taken = new[] { "Hit", "Die", "PickUp", "Vomit", "Vault", "StepUp", "WorkFill", "WorkScoop", "WorkFire", "WorkFish", "SitDown", "SitIdle", "StandUp", "Drink", "Bandage", "Cough", "Climb", "Busy" };
            foreach (var q in new[] { m, u }) foreach (var c in q.states) if (taken.Contains(c.state.name)) c.state.tag = "Free";
            EditorUtility.SetDirty(ac); return ac;
        }

        /// <summary>
        /// 素手の構えと3連打。上半身の層では、歩き・走りに重ねる。土台の層では、立ち止まっている時だけ同じ動きを脚と腰にも出す。
        /// 1発ごとに「続きを待つ構え」を挟み、待つ時間が過ぎたら最初のジャブからになる。
        /// </summary>
        static void Punch(AnimatorStateMachine m, AnimatorState from, bool legs)
        {
            const AnimatorConditionMode More = AnimatorConditionMode.Greater; var still = legs ? new[] { (Less, .3f, "Speed"), (IfNot, 0f, "Crouch") } : new (AnimatorConditionMode, float, string)[0]; var bare = (Eq, 0f, "Weapon"); string end = legs ? "_Body" : "";
            (AnimatorConditionMode, float, string)[] C(params (AnimatorConditionMode, float, string)[] a) => a.Concat(still).ToArray();
            var idle = clip["Fists_Idle"]; var guard = Add(m, "Fists_Idle" + end, idle); var hits = FistMoves.All.Select(x => Add(m, x.State + end, clip[x.State])).ToArray(); var waits = FistMoves.All.Select(x => Add(m, x.State + "_Wait" + end, idle)).ToArray();
            To(from, guard, .20f, C((If, 0, "Aim"), bare)); To(from, hits[0], .06f, C((If, 0, "Attack"), bare)); To(guard, hits[0], .05f, C((If, 0, "Attack"), bare)); To(guard, from, .22f, (IfNot, 0, "Aim")); To(guard, from, .12f, (Ne, 0, "Weapon"));
            if (legs) { To(guard, from, .18f, (More, .3f, "Speed")); To(guard, from, .18f, (If, 0, "Crouch")); }
            for (int i = 0; i < 3; i++)
            {
                var x = FistMoves.All[i]; var next = hits[(i + 1) % 3]; if (legs) { To(hits[i], from, .15f, (More, .3f, "Speed")); To(waits[i], from, .18f, (More, .3f, "Speed")); To(waits[i], from, .18f, (If, 0, "Crouch")); }
                To(waits[i], from, .12f, (Ne, 0, "Weapon"));
                var chain = To(hits[i], next, .07f, C((If, 0, "Attack"), bare)); chain.hasExitTime = true; chain.exitTime = x.Next / hits[i].motion.averageDuration; Back(hits[i], waits[i], .05f); To(waits[i], next, .05f, C((If, 0, "Attack"), bare));
                foreach (var (mode, to) in new[] { (If, guard), (IfNot, from) }) { var t = To(waits[i], to, .22f, (mode, 0, "Aim")); t.hasExitTime = true; t.exitTime = FistMoves.Window / idle.length; }
            }
        }

        /// <summary>女性用：素手の動きだけを差し替えた Controller。</summary>
        static RuntimeAnimatorController Female(AnimatorController ac)
        {
            string p = Dir + "SurvivorF.overrideController"; var o = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(p); if (o == null) { o = new AnimatorOverrideController(); AssetDatabase.CreateAsset(o, p); } o.runtimeAnimatorController = ac;
            o.ApplyOverrides(female.Select(x => new KeyValuePair<AnimationClip, AnimationClip>(clip[x.Key], x.Value)).ToList()); EditorUtility.SetDirty(o); return o;
        }
        /// <summary>人物に合う Controller の場所。</summary>
        public static string ControllerOf(string who, bool infected) => Dir + (infected ? "Infected.controller" : who.StartsWith("SurvivorF") && File.Exists(Dir + "SurvivorF.overrideController") ? "SurvivorF.overrideController" : "Survivor.controller");

        /// <summary>State は InfectedState の番号（0 ふらつき 1 気づく 2 追う 3 攻撃 4 探す 5 死亡）。</summary>
        public static AnimatorController Infected()
        {
            var ac = New("Infected"); ac.AddParameter("Speed", AnimatorControllerParameterType.Float); ac.AddParameter("State", AnimatorControllerParameterType.Int); ac.AddParameter("Variant", AnimatorControllerParameterType.Int); ac.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1 }); foreach (var x in new[] { "Attack", "Hit", "Die", "Revive", "Pound" }) ac.AddParameter(x, AnimatorControllerParameterType.Trigger);
            // -1 は「指定なし」。前からある動き（Inf_Stagger、Variant で選ぶ倒れ方）になる
            foreach (var (x, d) in new[] { ("HitPart", -1), ("DeathKind", -1), ("PoundKind", 0), ("Idle", -1) }) ac.AddParameter(new AnimatorControllerParameter { name = x, type = AnimatorControllerParameterType.Int, defaultInt = d });
            var m = ac.layers[0].stateMachine; var a = Add(m, "WanderA", Move(ac, "WanderA", "Inf_IdleA", "Inf_WalkA", "Inf_WalkC", "Inf_RunA")); var b = Add(m, "WanderB", Move(ac, "WanderB", "Inf_IdleB", "Inf_WalkB", "Inf_WalkC", "Inf_RunB")); m.defaultState = a;
            // 追う：1本の動きを、実際の速さに合わせて再生する（Stride は InfectedMoves が入れる）。止まった時は低く構え、走り出しは必ず ChaseStart を通る。脚を引きずる個体（Limp）だけは別の動き
            ac.AddParameter(new AnimatorControllerParameter { name = "Stride", type = AnimatorControllerParameterType.Float, defaultFloat = 1 }); ac.AddParameter("Limp", AnimatorControllerParameterType.Bool); ac.AddParameter("Moving", AnimatorControllerParameterType.Bool); ac.AddParameter(new AnimatorControllerParameter { name = "AttackKind", type = AnimatorControllerParameterType.Int, defaultInt = 0 });
            var see = Add(m, "Notice", clip["Inf_Notice"]); var ready = Add(m, "Ready", clip[clip.ContainsKey("Inf_AlertIdle") ? "Inf_AlertIdle" : "Inf_Ready"], clip.ContainsKey("Inf_AlertIdle") ? 1 : 0); var go = Add(m, "ChaseStart", clip["Inf_ChaseStart"]); var runA = Add(m, "ChaseA", clip["Inf_ChaseA"]); var runB = Add(m, "ChaseB", clip["Inf_ChaseB"]); var limp = Add(m, "ChaseLimp", clip["Inf_ChaseLimp"]);
            var chase = new[] { ready, go, runA, runB, limp }; var hits = new[] { "Grab", "ClawR", "ClawL", "Lunge" }.Select(x => Add(m, "Attack" + x, clip["Inf_Attack" + x])).ToArray(); foreach (var x in hits) x.tag = "Strike";
            void Off(AnimatorState from, float blend) { To(from, go, blend, (Eq, 2, "State"), (IfNot, 0, "Limp")); To(from, ready, blend, (Eq, 2, "State"), (If, 0, "Limp")); }      // 追い始める
            void Strike(AnimatorState from) { for (int i = 0; i < 4; i++) To(from, hits[i], .12f, (Eq, 3, "State"), (Eq, i, "AttackKind")); }
            // 終わりの形が ChaseA の 0.100 秒と同じ。混ぜる間も足の運びがそろうよう、始まりをその分だけ前へずらす
            void Into(AnimatorState to, float blend, float at, float variant) { var t = go.AddTransition(to); t.hasExitTime = true; t.hasFixedDuration = true; t.exitTime = 1 - blend / .6f; t.duration = blend; t.offset = Mathf.Repeat((at - blend) / ((AnimationClip)to.motion).length, 1); t.AddCondition(variant == 0 ? Eq : Ne, 0, "Variant"); } var hit = Add(m, "Hit", clip["Inf_Stagger"]); var die = Add(m, "Die", clip["Inf_DeathBack"]); var die2 = Add(m, "DieFront", clip["Inf_DeathFront"]);
            foreach (var s in new[] { a, b }) { s.speedParameterActive = true; s.speedParameter = "Rate"; }      // 実際の速さに足の運びを合わせる
            foreach (var s in new[] { runA, runB, limp }) { s.speedParameterActive = true; s.speedParameter = "Stride"; }
            To(a, b, .4f, (Eq, 1, "Variant")); To(b, a, .4f, (Eq, 0, "Variant"));
            foreach (var w in new[] { a, b }) { To(w, see, .15f, (Eq, 1, "State")); Off(w, .15f); Strike(w); }
            Off(see, .12f); Strike(see); To(see, a, .4f, (Eq, 0, "State")); To(see, a, .4f, (Eq, 4, "State"));
            foreach (var s in chase) { Strike(s); To(s, a, .4f, (Eq, 0, "State")); To(s, a, .4f, (Eq, 4, "State")); To(s, see, .2f, (Eq, 1, "State")); }
            To(ready, limp, .18f, (If, 0, "Moving"), (If, 0, "Limp")); To(ready, go, .10f, (If, 0, "Moving"), (IfNot, 0, "Limp")); foreach (var s in new[] { runA, runB, limp }) To(s, ready, .16f, (IfNot, 0, "Moving")); { var t = To(go, ready, .14f, (IfNot, 0, "Moving")); t.hasExitTime = true; t.exitTime = .3f; }
            Into(runA, .05f, .10f, 0); Into(runB, .12f, .10f, 1);
            foreach (var x in hits) { foreach (int s in new[] { 0, 1, 4 }) To(x, a, .25f, (Eq, s, "State")); Off(x, .12f); }
            Any(m, hit, .05f, true, (If, 0, "Hit"), (Less, 0, "HitPart")); Back(hit, ready, .15f); Any(m, die, .08f, false, (If, 0, "Die"), (Eq, 0, "Variant"), (Less, 0, "DeathKind")); Any(m, die2, .08f, false, (If, 0, "Die"), (Ne, 0, "Variant"), (Less, 0, "DeathKind"));
            // 倒れ方：0 後ろ 1 前 2 横 3 ひざから 4 走った勢いで前へ
            var ends = new[] { die, die2, Add(m, "DieSide", clip["Inf_DeathSide"]), Add(m, "DieKnees", clip["Inf_DeathKnees"]), Add(m, "DieRun", clip["Inf_DeathRun"]) }; for (int i = 0; i < 5; i++) Any(m, ends[i], .08f, false, (If, 0, "Die"), (Eq, i, "DeathKind"));
            // 脚に当たった時は全身で片ひざをつく。頭・胴・腕は、走りや攻撃を止めずに上半身だけへ重ねる
            foreach (var (i, x) in new[] { (4, "Inf_HitLegL"), (5, "Inf_HitLegR") }) { var s = Add(m, x[4..], clip[x]); Any(m, s, .05f, true, (If, 0, "Hit"), (Eq, i, "HitPart")); Back(s, ready, .12f); }
            foreach (var (i, x) in new[] { (0, "Inf_PoundFists"), (1, "Inf_PoundShoulder") }) { var s = Add(m, x[4..], clip[x]); Any(m, s, .10f, true, (If, 0, "Pound"), (Eq, i, "PoundKind")); Back(s, ready, .2f); }
            // 立ち止まっている間の動き。Phase で始まりをずらし、同じ動きの個体が並んでもそろわないようにする
            ac.AddParameter("Phase", AnimatorControllerParameterType.Float); int kind = 0;
            foreach (var x in new[] { "Inf_IdleStill", "Inf_IdleRock", "Inf_IdleEat", "Inf_IdleListen" })
            {
                var s = Add(m, x[4..], clip[x]); s.cycleOffsetParameterActive = true; s.cycleOffsetParameter = "Phase"; float blend = x == "Inf_IdleEat" ? .9f : .7f;
                foreach (var w in new[] { a, b }) To(w, s, blend, (Eq, kind, "Idle"), (Eq, 0, "State"), (Less, .12f, "Speed"));
                To(s, a, .45f, (Ne, kind, "Idle"), (Eq, 0, "Variant")); To(s, b, .45f, (Ne, kind, "Idle"), (Ne, 0, "Variant")); To(s, a, .40f, (AnimatorConditionMode.Greater, .2f, "Speed"), (Eq, 0, "Variant")); To(s, b, .40f, (AnimatorConditionMode.Greater, .2f, "Speed"), (Ne, 0, "Variant"));
                To(s, see, .15f, (Eq, 1, "State")); Off(s, .25f); Strike(s); To(s, a, .4f, (Eq, 4, "State")); kind++;
            }
            ac.AddLayer(new AnimatorControllerLayer { name = "HitUpper", defaultWeight = 1, avatarMask = Upper(), blendingMode = AnimatorLayerBlendingMode.Override, stateMachine = new AnimatorStateMachine { name = "HitUpper", hideFlags = HideFlags.HideInHierarchy } }); var u = ac.layers[1].stateMachine; AssetDatabase.AddObjectToAsset(u, ac); var none = Add(u, "Empty", null); u.defaultState = none;
            foreach (var (i, x) in new[] { (0, "Inf_HitHead"), (1, "Inf_HitBody"), (2, "Inf_HitArmL"), (3, "Inf_HitArmR") }) { var s = Add(u, x[4..], clip[x]); Any(u, s, .06f, true, (If, 0, "Hit"), (Eq, i, "HitPart")); Back(s, none, .16f); }
            Any(u, none, .05f, false, (If, 0, "Die"));
            foreach (var d in ends) { var r = d.AddTransition(a); r.hasExitTime = false; r.duration = 0; r.AddCondition(If, 0, "Revive"); }
            EditorUtility.SetDirty(ac); return ac;
        }

        /// <summary>動きを作った体（SurvivorM）に対する大きさ。</summary>
        public static float Size(Animator an) { var g = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "SurvivorM/SurvivorM.prefab")); float a = g.GetComponent<Animator>().humanScale; UnityEngine.Object.DestroyImmediate(g); return an.humanScale > 0 && a > 0 ? an.humanScale / a : 1; }

        public static void Run()
        {
            AssetDatabase.Refresh(); ImportClips(); var s = Survivor(); var f = Female(s); var i = Infected(); AssetDatabase.SaveAssets();
            foreach (var d in Directory.GetDirectories(Root)) foreach (var p in Directory.GetFiles(d, "*.prefab"))
            {
                var g = PrefabUtility.LoadPrefabContents(p); if (g.TryGetComponent<Animator>(out var an)) { an.runtimeAnimatorController = Path.GetFileName(d).StartsWith("Infected") ? i : Path.GetFileName(d).StartsWith("SurvivorF") ? f : s; an.applyRootMotion = false; if (Path.GetFileName(d).StartsWith("Infected")) { if (!g.TryGetComponent<InfectedMoves>(out var mv)) mv = g.AddComponent<InfectedMoves>(); mv.size = Size(an); Debug.Log($"[動き] {Path.GetFileName(d)} 体の大きさ {mv.size:F3}"); } PrefabUtility.SaveAsPrefabAsset(g, p); } PrefabUtility.UnloadPrefabContents(g);
            }
            AssetDatabase.SaveAssets(); Debug.Log("[動き] Controller 完了");
        }
        public static void RunAndQuit() { Run(); EditorApplication.Exit(0); }
    }
}
