using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>届いた動きの一部だけを、関節の角度（度）で手直しする。元の FBX は変えず、直した写しを Animations/Fixed へ作る。</summary>
    public static class ClipFix
    {
        const string Dir = CharacterPostprocessor.Root + "Animations/Fixed/";
        /// <summary>関節の名前（人型の筋肉名）と、時刻ごとに足す角度。</summary>
        public static readonly Dictionary<string, (string muscle, (float t, float deg)[] add)[]> All = new()
        {
            // つかむ：当たる時の手首を胸からあごの高さへ下げ、引き寄せる間はひじを脇へ閉じる
            ["Inf_AttackGrab"] = new[]
            {
                ("Right Arm Down-Up", new[] { (0f, 0f), (.30f, 0f), (.47f, -27f), (.64f, -29f), (.76f, -42f), (1.00f, -34f), (1.18f, 0f), (1.3f, 0f) }),
                ("Left Arm Down-Up", new[] { (0f, 0f), (.34f, 0f), (.52f, -18f), (.66f, -24f), (.78f, -40f), (1.00f, -32f), (1.18f, 0f), (1.3f, 0f) }),
            },
        };

        public static AnimationClip Apply(string name, AnimationClip from)
        {
            if (!All.TryGetValue(name, out var fix)) return from;
            Directory.CreateDirectory(Dir); string p = Dir + name + ".anim"; var c = UnityEngine.Object.Instantiate(from); c.name = name; var binds = AnimationUtility.GetCurveBindings(c);
            foreach (var (muscle, add) in fix)
            {
                int i = Array.IndexOf(HumanTrait.MuscleName, muscle); if (i < 0) throw new Exception("関節の名前が違う: " + muscle); float lo = -HumanTrait.GetMuscleDefaultMin(i), hi = HumanTrait.GetMuscleDefaultMax(i);
                float Deg(float v) => v < 0 ? v * lo : v * hi; float Val(float d) => d < 0 ? d / lo : d / hi;
                var b = binds.First(x => x.propertyName == muscle); var old = AnimationUtility.GetEditorCurve(c, b); var ease = new AnimationCurve(add.Select(k => new Keyframe(k.t, k.deg)).ToArray()); for (int k = 0; k < ease.length; k++) { AnimationUtility.SetKeyLeftTangentMode(ease, k, AnimationUtility.TangentMode.ClampedAuto); AnimationUtility.SetKeyRightTangentMode(ease, k, AnimationUtility.TangentMode.ClampedAuto); }
                var now = new AnimationCurve(); int n = Mathf.RoundToInt(from.length * 30); for (int k = 0; k <= n; k++) { float t = k * from.length / n; now.AddKey(new Keyframe(t, Val(Deg(old.Evaluate(t)) + ease.Evaluate(t)))); } for (int k = 0; k < now.length; k++) now.SmoothTangents(k, 0);
                AnimationUtility.SetEditorCurve(c, b, now);
            }
            var have = AssetDatabase.LoadAssetAtPath<AnimationClip>(p); if (have == null) { AssetDatabase.CreateAsset(c, p); return c; }
            EditorUtility.CopySerialized(c, have); EditorUtility.SetDirty(have); return have;
        }
    }
}
