using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Vargsund.Characters;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>決まった構え（Tools/characters/work/holds.json。hold_export.py が作る）を、握りの値へ移す。載っている銃は GripSetup の自動の計算を使わない。</summary>
    public static class HoldSetup
    {
        [Serializable] class Entry { public string who, gun, mode; public Vector3 gunPos, support, rightPos, leftPos; public Quaternion gunRot, rightRot, leftRot; public Vector3[] bodyPos, joints; public Quaternion[] bodyRot, rightFingers, safe, leftFingers; public float eyeBack; }
        [Serializable] class Book { public Entry[] poses; }

        public static bool Apply(string who, string gun, ref GunHands.Grip g)
        {
            string path = Path.GetFullPath("Tools/characters/work/holds.json"); if (!File.Exists(path)) return false; var all = JsonUtility.FromJson<Book>(File.ReadAllText(path)).poses; who = who.StartsWith("SurvivorF") ? "SurvivorF" : "SurvivorM"; var a = all.FirstOrDefault(x => x.who == who && x.gun == gun && x.mode == "aim"); var r = all.FirstOrDefault(x => x.who == who && x.gun == gun && x.mode == "ready");
            if (a == null || r == null) return false;
            g.right = new GunHands.Hold { pos = a.rightPos, rot = a.rightRot.normalized, fingers = N(a.rightFingers) }; g.left = new GunHands.Hold { pos = a.leftPos, rot = a.leftRot.normalized, fingers = N(a.leftFingers) }; g.safe = N(a.safe); g.leftAt = a.support; g.ownLeft = true; bool hand = gun.StartsWith("pistol") || gun == "revolver"; g.push = hand ? a.eyeBack : 0; g.aim = Of(a); g.ready = Of(r);
            if (!hand && Mathf.Abs(a.eyeBack - GunHands.EyeBack) > .001f) Debug.LogWarning($"[構え] {who} {gun} 目の後ろへの距離 {a.eyeBack * 1000:F0}mm が、ゲームの {GunHands.EyeBack * 1000:F0}mm と違う");
            return true;
        }
        static Quaternion[] N(Quaternion[] q) => q.Select(x => x.normalized).ToArray();
        // joints の順：左の上腕・前腕・手、右の上腕・前腕・手、左の太もも・すね・足、右の太もも・すね・足
        static GunHands.Pose Of(Entry e)
        {
            var body = N(e.bodyRot); Vector3 chest = e.bodyPos[3]; var back = Quaternion.Inverse(body[3]); Vector3 In(Vector3 p) => back * (p - chest); Vector3 Bend(int i) { Vector3 s = e.joints[i], m = e.joints[i + 1], h = e.joints[i + 2], d = (h - s).normalized, v = m - s; return (v - d * Vector3.Dot(v, d)).normalized; }
            return new GunHands.Pose { on = true, body = body, pelvis = e.bodyPos[0], neck = In(e.bodyPos[4]), clavL = In(e.bodyPos[6]), clavR = In(e.bodyPos[7]), gunPos = In(e.gunPos), gunRot = back * e.gunRot.normalized, elbowL = back * Bend(0), elbowR = back * Bend(3), footL = e.joints[8], footR = e.joints[11], kneeL = Bend(6), kneeR = Bend(9) };
        }
    }
}
