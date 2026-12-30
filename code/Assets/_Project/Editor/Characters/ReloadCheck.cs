using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vargsund.Characters;
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>構える → 込める → 構えに戻るまでを通して動かす。部品は App の GunParts と同じ計算で動かし、部品が動く間の手との距離、手と銃の飛び、戻り残りを測って、横と一人称の連続画像を撮る。</summary>
    public static class ReloadCheck
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/reload/");
        static string[] Env(string k, string d) => (Environment.GetEnvironmentVariable(k) ?? d).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        public static void Run() { Check(); EditorApplication.Exit(0); }
        public static void BuildAndRun() { foreach (var n in Env("CHARS", "SurvivorM SurvivorF")) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }

        static readonly string[] Joints = { "右ひじ", "左ひじ", "右前腕", "左前腕", "右上腕", "左上腕", "床尾", "銃床の中ほど", "銃床と右上腕", "銃床と左上腕", "銃床と首・頭", "床尾と肩の面", "銃床の後ろ寄りと肩の面" };
        static Vector3[] Points(GunHands h, Vector3 butt)
        {
            var p = new List<Vector3> { h.right[1].position, h.left[1].position, (h.right[1].position + h.right[2].position) * .5f, (h.left[1].position + h.left[2].position) * .5f, (h.right[0].position + h.right[1].position) * .5f, (h.left[0].position + h.left[1].position) * .5f };
            if (butt != Vector3.zero) { var grip = h.Gun.GetComponentsInChildren<Transform>().First(x => x.name == "grip").position; p.Add(grip + h.Gun.rotation * butt); p.Add(grip + h.Gun.rotation * (butt * .6f)); } return p.ToArray();
        }

        /// <summary>銃床の軸と、上腕・首・頭の間の余裕 mm。負ならめり込んでいる。</summary>
        static float[] Around(GunHands h, Vector3 butt)
        {
            var grip = h.Gun.GetComponentsInChildren<Transform>().First(x => x.name == "grip").position; Vector3 a = grip + h.Gun.rotation * (butt * .35f), b = grip + h.Gun.rotation * butt, skull = ReloadSetup.Skull(h);
            return new[] { ReloadSetup.Gap(a, b, Vector3.Lerp(h.right[0].position, h.right[1].position, .4f), h.right[1].position) - ReloadSetup.ArmRound, ReloadSetup.Gap(a, b, Vector3.Lerp(h.left[0].position, h.left[1].position, .4f), h.left[1].position) - ReloadSetup.ArmRound, Mathf.Min(ReloadSetup.Gap(a, b, h.head.parent.position, h.head.position) - ReloadSetup.NeckRound, ReloadSetup.Gap(a, b, skull, skull) - ReloadSetup.HeadRound) }.Select(x => x * 1000).ToArray();
        }

        /// <summary>胴（腰と背骨に付く面）の中に点があるかを、面が点を囲む立体角で調べる。袖の穴が開いていても判定できる。</summary>
        sealed class Trunk
        {
            readonly List<(SkinnedMeshRenderer shape, int[] tris)> parts = new(); readonly Mesh mesh = new();
            public Trunk(GameObject g, bool shoulders)
            {
                foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!r.enabled || r.name.StartsWith("Close_") || !r.gameObject.activeInHierarchy) continue; var bones = r.bones.Select(b => b != null && (b.name.Contains("Pelvis") || b.name.Contains("Spine") || shoulders && (b.name.Contains("Clavicle") || b.name.Contains("UpperArm") || b.name.Contains("UpTwist") || b.name.Contains("ShoulderSwing")))).ToArray(); var w = r.sharedMesh.boneWeights; if (w.Length == 0) continue; var t = r.sharedMesh.triangles; var keep = new List<int>();
                    for (int i = 0; i < t.Length; i += 3) if (bones[w[t[i]].boneIndex0] && bones[w[t[i + 1]].boneIndex0] && bones[w[t[i + 2]].boneIndex0]) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                    if (keep.Count > 900) parts.Add((r, keep.ToArray()));
                }
                if (parts.Count == 0) Debug.LogError("[再装填] 胴の面が見つからない"); else Debug.Log($"[再装填] 胴の面 {g.name} " + string.Join(" ", parts.Select(x => $"{x.shape.name}:{x.tris.Length / 3}")));
            }
            /// <summary>胴の面までの距離 mm。中に入っていれば負。</summary>
            public float[] Depth(Vector3[] points)
            {
                var best = points.Select(_ => 9f).ToArray(); var deep = new bool[points.Length];
                foreach (var (shape, tris) in parts)
                {
                    shape.BakeMesh(mesh, true); var to = shape.transform.localToWorldMatrix; var v = mesh.vertices.Select(x => to.MultiplyPoint3x4(x)).ToArray();
                    for (int k = 0; k < points.Length; k++)
                    {
                        var p = points[k]; double sum = 0; for (int i = 0; i < tris.Length; i += 3) { Vector3 a = v[tris[i]] - p, b = v[tris[i + 1]] - p, c = v[tris[i + 2]] - p; float la = a.magnitude, lb = b.magnitude, lc = c.magnitude; sum += 2 * Mathf.Atan2(Vector3.Dot(a, Vector3.Cross(b, c)), la * lb * lc + Vector3.Dot(a, b) * lc + Vector3.Dot(b, c) * la + Vector3.Dot(c, a) * lb); best[k] = Mathf.Min(best[k], ((a + b + c) / 3).magnitude); }
                        deep[k] |= System.Math.Abs(sum) > 2 * System.Math.PI;
                    }
                }
                return best.Select((d, k) => d * (deep[k] ? -1000 : 1000)).ToArray();
            }
        }

        static void Check()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); const float dt = 1 / 60f;
            var inside = new System.Text.StringBuilder("人物,銃," + string.Join(",", Joints.Select(x => x + " 胴の面まで最小mm（負は中）,時刻")) + "\n");
            var csv = new System.Text.StringBuilder("人物,銃,込める秒,部品,動く間の手との距離mm 最小,最大,手の速さ最大m/s 右,左,その時刻 右,左,銃の速さ最大m/s,時刻,戻り残りmm 右,左,銃の向きの残り度,手首の曲がり最大 右,その時刻,左,その時刻,届かないmm 右,左\n");
            foreach (var n in Env("CHARS", "SurvivorM SurvivorF")) foreach (var gun in Env("GUNS", "pistol pistol_45 revolver rifle assault_ak")) foreach (var wear in Env("WEAR", "none"))
            {
                string tag = wear == "none" ? n : n + "_" + wear;
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var h = g.GetComponent<GunHands>(); var o = g.GetComponent<Outfit>(); o.Show(gun, null, null, null, wear == "none" ? 0 : Outfit.Bit(wear)); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); bool hand = gun.StartsWith("pistol") || gun == "revolver"; int kind = gun == "revolver" ? 2 : hand ? 1 : gun == "assault_ak" ? 5 : 6; an.SetInteger("Weapon", hand ? 3 : 4); an.SetInteger("WeaponKind", kind); an.SetBool("Aim", true); h.Look = Quaternion.identity;
                float opened = 0; Dictionary<Transform, (Vector3 at, Quaternion turn)> pieces = null; void Parts()
                {
                    float open = h.Part("cylinder"); if (open >= .99f) opened += dt; else opened = 0; float push = opened > 0 ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(opened / .22f)) : 0; pieces ??= h.Gun.GetComponentsInChildren<Transform>(true).Where(t => t != h.Gun && t.name is "slide" or "bolt" or "pump" or "magazine" or "cylinder" or "barrels" or "crane" or "rounds" or "ejector").ToDictionary(t => t, t => (t.localPosition, t.localRotation));
                    foreach (var (t, q) in pieces) { float a = h.Part(t.name); if (t.name == "magazine") t.gameObject.SetActive(a < .98f); t.localPosition = q.at; t.localRotation = q.turn; if (gun == "revolver") { a = h.Part("cylinder"); if (t.name == "rounds") t.gameObject.SetActive(a < .98f); if (t.name == "ejector") t.position -= h.Gun.forward * (.022f * push); var arm = pieces.Keys.First(x => x.name == "crane"); if (a > 0 && t != arm) { var pivot = arm.parent.TransformPoint(pieces[arm].at); var swing = Quaternion.AngleAxis(GunMoves.CylinderSwing * a, h.Gun.forward); t.SetPositionAndRotation(pivot + swing * (t.position - pivot), swing * t.rotation); } if (a > 0 && t == arm) t.rotation = Quaternion.AngleAxis(GunMoves.CylinderSwing * a, h.Gun.forward) * t.rotation; continue; }
                        if (t.name == "bolt") { float lift = h.Part("bolt_lift"); if (lift > 0) { var axis = h.Gun.GetComponentsInChildren<Transform>().First(x => x.name == "grip").position + h.Gun.rotation * GunMoves.BoltAxis; var turn = Quaternion.AngleAxis(GunMoves.BoltLift * lift, h.Gun.forward); t.SetPositionAndRotation(axis + turn * (t.position - axis), turn * t.rotation); } }
                        if (a > 0 && GunMoves.Travel.TryGetValue(t.name, out var way)) t.position += h.Gun.rotation * (way * a); }
                }
                void Step() { an.Update(dt); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(dt); if (g.TryGetComponent<ForearmTwist>(out var a)) a.Solve(); if (g.TryGetComponent<ShoulderTwist>(out var b)) b.Solve(); Parts(); }
                for (int i = 0; i < 90; i++) Step(); Vector3 r0 = h.right[2].position, l0 = h.left[2].position; var q0 = h.Gun.rotation; Vector3 rp = r0, lp = l0, gp = h.Gun.position; int shots = hand && gun != "revolver" || kind == 5 ? 1 : 3; float total = GunMoves.Seconds((GunKind)kind, shots), now = 0, next = 0, vr = 0, vl = 0, vg = 0, tr = 0, tl = 0, tg = 0; int shot = 0; float br = 0, bl = 0, mr = 0, ml = 0, tbr = 0, tbl = 0; float Wrist(Transform[] a, Transform[] f) => Vector3.Angle(a[2].position - a[1].position, f[6].position - a[2].position); var near = new Dictionary<string, (float lo, float hi)>(); var last = new Dictionary<string, float>(); h.Reload(shots); float every = (total + .7f) / 20.99f; int tick = 0; var body = new Trunk(g, false); var wide = hand ? null : new Trunk(g, true); var butt = hand ? Vector3.zero : ReloadSetup.Butt(h.Gun); var worst = Joints.Select(_ => (mm: 999f, at: 0f)).ToArray();
                while (now < total + .7f)
                {
                    Step(); now += dt; if (Environment.GetEnvironmentVariable("TRACE") != null) { var rt = Quaternion.Inverse(h.Gun.rotation); string V(Vector3 v) => $"{v.x * 100:F0}/{v.y * 100:F0}/{v.z * 100:F0}"; Debug.Log($"[追跡] {tag} {gun} {now:F3} 手首 {Wrist(h.right, h.rightFingers):F0} {Wrist(h.left, h.leftFingers):F0} 右肩→ひじ {V(h.right[1].position - h.right[0].position)} 右肩→手 {V(h.right[2].position - h.right[0].position)} 左肩→ひじ {V(h.left[1].position - h.left[0].position)} 左肩→手 {V(h.left[2].position - h.left[0].position)} 銃 {V(h.Gun.position - h.right[0].position)} {h.Gun.eulerAngles:F0} 銃から右手 {V(rt * (h.right[2].position - h.Gun.position))}"); } if (tick++ % 2 == 0) { var d = body.Depth(Points(h, butt)); if (!hand) { var gp0 = h.Gun.GetComponentsInChildren<Transform>().First(x => x.name == "grip").position; d = d.Concat(Around(h, butt)).Concat(wide.Depth(new[] { gp0 + h.Gun.rotation * butt, gp0 + h.Gun.rotation * (butt * .8f) })).ToArray(); } for (int j = 0; j < d.Length; j++) if (d[j] < worst[j].mm && (j < 8 || now > .25f && now < total - .05f)) worst[j] = (d[j], now); } float a = (h.right[2].position - rp).magnitude / dt, b = (h.left[2].position - lp).magnitude / dt, c = (h.Gun.position - gp).magnitude / dt; if (a > vr) { vr = a; tr = now; } if (b > vl) { vl = b; tl = now; } if (c > vg) { vg = c; tg = now; } rp = h.right[2].position; lp = h.left[2].position; gp = h.Gun.position; { float x = Wrist(h.right, h.rightFingers), y = Wrist(h.left, h.leftFingers); if (x > br) { br = x; tbr = now; } if (y > bl) { bl = y; tbl = now; } mr = Mathf.Max(mr, h.Miss.x); ml = Mathf.Max(ml, h.Miss.y); }
                    foreach (var t in pieces.Keys)
                    {
                        float v = h.Part(t.name), was = last.TryGetValue(t.name, out var w) ? w : 0; last[t.name] = v; if (Mathf.Abs(v - was) < .004f || !t.gameObject.activeSelf) continue; float d = 9; foreach (var m in t.GetComponentsInChildren<MeshFilter>()) { var vs = m.sharedMesh.vertices; var to = m.transform; foreach (var hd in new[] { h.leftFingers, h.rightFingers }) for (int f = 0; f < 15; f++) { var p = to.InverseTransformPoint(hd[f].position + (f % 3 == 2 ? (hd[f].position - hd[f - 1].position) * .5f : Vector3.zero)); foreach (var x in vs) { float e = (x - p).sqrMagnitude; if (e < d) d = e; } } d = Mathf.Sqrt(d) * to.lossyScale.x; d *= 1000; } if (d > 8999) continue;
                        near[t.name] = near.TryGetValue(t.name, out var k) ? (Mathf.Min(k.lo, d), Mathf.Max(k.hi, d)) : (d, d);
                    }
                    if (now < next || shot >= 21) continue; next += every; var seen = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(x => x.enabled).ToArray(); var still = CharacterPreview.Freeze(g); var mid = h.chest.position + new Vector3(0, .02f, .25f); cam.nearClipPlane = .03f; cam.fieldOfView = 34;
                    int s = 0; foreach (var d in new[] { new Vector3(1, .12f, .25f), new Vector3(-1, .15f, .35f) }) { cam.transform.position = mid + d.normalized * 1.75f; cam.transform.LookAt(mid); CharacterPreview.Save(cam, $"{Out}{tag}_{gun}_{shot:00}_{s++}.png", 480, 420); } Object.DestroyImmediate(still); foreach (var x in seen) x.enabled = true;
                    o.ShowCloseHands(true); var close = new GameObject("close"); foreach (var x in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { bool on = x.enabled && x.name.StartsWith("Close_"); x.enabled = false; if (!on) continue; var m = new Mesh(); x.BakeMesh(m, true); var e = new GameObject("c"); e.transform.SetParent(close.transform); e.transform.SetPositionAndRotation(x.transform.position, x.transform.rotation); e.AddComponent<MeshFilter>().sharedMesh = m; e.AddComponent<MeshRenderer>().sharedMaterial = x.sharedMaterial; }
                    cam.fieldOfView = 60; cam.transform.SetPositionAndRotation(h.eye.position + new Vector3(0, .03f, .02f), Quaternion.Euler(24, 0, 0)); CharacterPreview.Save(cam, $"{Out}{tag}_{gun}_{shot:00}_2.png", 480, 420); { bool rightHand = kind == 6 || kind == 5 && now > 1.70f; var c0 = (rightHand ? h.right : h.left)[2].position; c0 = Vector3.Lerp(c0, (rightHand ? h.rightFingers : h.leftFingers)[7].position, .7f); int q = 3; foreach (var d in new[] { new Vector3(-.7f, .35f, .55f), new Vector3(.8f, .45f, .1f) }) { cam.nearClipPlane = .02f; cam.fieldOfView = 34; cam.transform.position = c0 + d.normalized * .52f; cam.transform.LookAt(c0); CharacterPreview.Save(cam, $"{Out}{tag}_{gun}_{shot:00}_{q++}.png", 480, 420); } } Object.DestroyImmediate(close); o.ShowCloseHands(false); foreach (var x in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) x.enabled = seen.Contains(x); shot++;
                }
                string head = $"{tag},{gun},{total:F2}", tail = $"{vr:F1},{vl:F1},{tr:F2},{tl:F2},{vg:F1},{tg:F2},{(h.right[2].position - r0).magnitude * 1000:F0},{(h.left[2].position - l0).magnitude * 1000:F0},{Quaternion.Angle(q0, h.Gun.rotation):F1},{br:F0},{tbr:F2},{bl:F0},{tbl:F2},{mr * 1000:F0},{ml * 1000:F0}"; foreach (var (k, v) in near) csv.AppendLine($"{head},{k},{v.lo:F0},{v.hi:F0},{tail}"); if (near.Count == 0) csv.AppendLine($"{head},－,,,{tail}"); inside.AppendLine($"{tag},{gun}," + string.Join(",", worst.Select(x => x.mm > 900 ? "," : $"{x.mm:F0},{x.at:F2}"))); Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "reload.csv", csv.ToString()); File.WriteAllText(Out + "inside.csv", inside.ToString()); Debug.Log("[再装填] 検査 完了");
        }
    }
}
