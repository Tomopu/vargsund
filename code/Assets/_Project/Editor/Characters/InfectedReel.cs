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
    /// <summary>感染者を、ゲームと同じ速さ・切り替え・振り向きで動かし、横と正面の連続こまを撮って、動きの癖を測る。値は InfectedActor・InfectedMind・InfectedMotion と同じ。</summary>
    public static class InfectedReel
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/infected_reel/");
        const float Dt = 1 / 60f, Accel = 14, AttackTurn = 220;
        /// <summary>1こま分の指示。state は InfectedState の番号、speed は目標の速さ、face は向きたい角度。</summary>
        sealed class Now { public int State; public float Speed, Face; public bool Stop, Attack; }
        sealed class Scene { public string Name; public float Length, Start; public int Variant; public Func<float, Now> At; public (float t, string trigger, string par, int value)[] Cues = Array.Empty<(float, string, string, int)>(); public int Idle = -1, Kind; public float Warm = 1.5f, Gap = .42f, Run = 5; public bool Quiet; }
        static Now N(int state, float speed, float face = 0, bool stop = false, bool attack = false) => new Now { State = state, Speed = speed, Face = face, Stop = stop, Attack = attack };

        static Now Hunt(float t) => t < .5f ? N(2, 5) : t < 1.8f ? N(3, 0, 0, true, true) : N(2, 5);
        static readonly Scene[] Scenes =
        {
            new() { Name = "うろつきA", Length = 2.5f, Variant = 0, At = _ => N(0, .75f) },
            new() { Name = "うろつきB", Length = 2.5f, Variant = 1, At = _ => N(0, .75f) },
            new() { Name = "探すA", Length = 2.2f, Variant = 0, At = _ => N(4, 1.6f) },
            new() { Name = "探すB", Length = 2.2f, Variant = 1, At = _ => N(4, 1.6f) },
            new() { Name = "気づく→追うA", Length = 3.0f, Variant = 0, At = t => t < .3f ? N(0, .75f) : t < 1.5f ? N(1, 0, 0, true) : N(2, 5) },
            new() { Name = "気づく→追うB", Length = 3.0f, Variant = 1, At = t => t < .3f ? N(0, .75f) : t < 1.5f ? N(1, 0, 0, true) : N(2, 5) },
            new() { Name = "追うA速い", Length = 1.2f, Variant = 0, Run = 5.1f, Warm = 2, At = _ => N(2, 5.1f) },
            new() { Name = "追うA遅め", Length = 1.2f, Variant = 0, Run = 4.3f, Warm = 2, At = _ => N(2, 4.3f) },
            new() { Name = "追うB速い", Length = 1.2f, Variant = 1, Run = 5.1f, Warm = 2, At = _ => N(2, 5.1f) },
            new() { Name = "脚を引きずって追う", Length = 1.5f, Variant = 0, Run = 2.9f, Warm = 2, At = _ => N(2, 2.9f) },
            new() { Name = "追って止まる→追う", Length = 2.4f, Variant = 0, At = t => t is > .3f and < 1.3f ? N(2, 5, 0, true) : N(2, 5) },
            new() { Name = "追う→つかむ→追う", Length = 2.6f, Variant = 0, Kind = 0, At = Hunt },
            new() { Name = "追う→右で払う→追う", Length = 2.6f, Variant = 1, Kind = 1, At = Hunt },
            new() { Name = "追う→左で払う→追う", Length = 2.6f, Variant = 0, Kind = 2, At = Hunt },
            new() { Name = "追う→組み付く→追う", Length = 2.6f, Variant = 1, Kind = 3, At = Hunt },
            new() { Name = "滑り_つかむ_0", Length = 2.2f, Variant = 0, Kind = 0, Gap = 0f, Quiet = true, At = Hunt },
            new() { Name = "滑り_つかむ_.42", Length = 2.2f, Variant = 0, Kind = 0, Gap = .42f, Quiet = true, At = Hunt },
            new() { Name = "滑り_つかむ_.85", Length = 2.2f, Variant = 0, Kind = 0, Gap = .85f, Quiet = true, At = Hunt },
            new() { Name = "滑り_右で払う_0", Length = 2.2f, Variant = 0, Kind = 1, Gap = 0f, Quiet = true, At = Hunt },
            new() { Name = "滑り_右で払う_.42", Length = 2.2f, Variant = 0, Kind = 1, Gap = .42f, Quiet = true, At = Hunt },
            new() { Name = "滑り_右で払う_.85", Length = 2.2f, Variant = 0, Kind = 1, Gap = .85f, Quiet = true, At = Hunt },
            new() { Name = "滑り_左で払う_0", Length = 2.2f, Variant = 0, Kind = 2, Gap = 0f, Quiet = true, At = Hunt },
            new() { Name = "滑り_左で払う_.42", Length = 2.2f, Variant = 0, Kind = 2, Gap = .42f, Quiet = true, At = Hunt },
            new() { Name = "滑り_左で払う_.85", Length = 2.2f, Variant = 0, Kind = 2, Gap = .85f, Quiet = true, At = Hunt },
            new() { Name = "滑り_組み付く_0", Length = 2.2f, Variant = 0, Kind = 3, Gap = 0f, Quiet = true, At = Hunt },
            new() { Name = "滑り_組み付く_.42", Length = 2.2f, Variant = 0, Kind = 3, Gap = .42f, Quiet = true, At = Hunt },
            new() { Name = "滑り_組み付く_.85", Length = 2.2f, Variant = 0, Kind = 3, Gap = .85f, Quiet = true, At = Hunt },
            new() { Name = "扉を叩く", Length = 1.6f, Variant = 0, Warm = .6f, At = _ => N(2, 0, 0, true), Cues = new[] { (.1f, "Pound", "PoundKind", 0) } },
            new() { Name = "振り向く", Length = 1.8f, Variant = 0, At = t => N(0, .75f, t < .4f ? 0 : 130) },
            new() { Name = "追って曲がる", Length = 1.2f, Variant = 0, At = t => N(2, 5, t < .3f ? 0 : 90) },
            new() { Name = "胴に当たる", Length = 1.2f, Variant = 0, At = t => N(2, 5, 0, t is > .3f and < .45f), Cues = new[] { (.3f, "Hit", "HitPart", 1) } },
            new() { Name = "脚に当たる", Length = 1.5f, Variant = 0, At = t => N(2, 5, 0, t is > .3f and < .75f), Cues = new[] { (.3f, "Hit", "HitPart", 4) } },
            new() { Name = "倒れる後ろ", Length = 2.6f, Variant = 0, Run = 2.9f, At = t => N(2, t < .3f ? 2.9f : 0, 0, t >= .3f), Cues = new[] { (.3f, "Die", "DeathKind", 0) } },
            new() { Name = "倒れるひざから", Length = 3.2f, Variant = 0, Run = 2.9f, At = t => N(2, t < .3f ? 2.9f : 0, 0, t >= .3f), Cues = new[] { (.3f, "Die", "DeathKind", 3) } },
            new() { Name = "倒れる走りながら", Length = 2.4f, Variant = 0, At = t => N(2, t < .3f ? 5 : 0, 0, t >= .3f), Cues = new[] { (.3f, "Die", "DeathKind", 4) } },
        };

        static float Rate(int state, int variant) => state switch { 2 => 1.01f, 4 => variant == 0 ? 1.05f : 1.16f, 1 or 3 => 1, _ => variant == 0 ? 1.24f : .96f };
        static string[] Names => (Environment.GetEnvironmentVariable("CHARS") ?? "InfectedTowns InfectedFisher InfectedWoods InfectedMedic InfectedDrifter").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        public static void Run() { Shoot(); EditorApplication.Exit(0); }

        static void Shoot()
        {
            Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; Lines(); var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f);
            var sum = new System.Text.StringBuilder("体,場面,足の滑り m/s 右 平均,最大,左 平均,最大,腰の上下mm,腰の左右mm,重心が足から外れる最大mm,腕の振り度 右,左,頭の揺れ度 前後,左右,ひざの曲がり度 右,左,右足が着く割合%,左足が着く割合%,手の最大の速さ m/s 右,時刻,左,時刻,1こまの姿勢の飛び最大 度,骨,時刻\n"); var trace = new System.Text.StringBuilder("体,場面,時刻,状態,進んだm,向き,速さ,腰高,頭高,右手 前,上,左手 前,上,右足 高さ,速さ,左足 高さ,速さ\n");
            var only = Environment.GetEnvironmentVariable("SCENES"); foreach (var n in Names) foreach (var s in Scenes.Where(x => string.IsNullOrEmpty(only) || only.Split(' ').Contains(x.Name)))
            {
                var root = new GameObject("actor").transform; var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab"), root); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); an.SetInteger("Variant", s.Variant); an.SetInteger("Idle", s.Idle);
                float speed = 0, shown = 0, face = 0, bend = 0, heading = 0, since = 0, moved = 0; Vector3 at = Vector3.zero; bool was = false;
                void Step(Now q)
                {
                    bool attack = q.State == 3; float want = q.Stop ? 0 : q.Speed; speed = attack ? 0 : Mathf.MoveTowards(speed, want, (q.Stop ? 15 : Accel) * Dt); face = Mathf.MoveTowardsAngle(face, q.Face, (attack ? AttackTurn : q.State == 2 ? 260 : q.State == 4 ? 170 : 95) * Dt); since = attack ? since + Dt : 0; if (!attack) moved = 0; if (since > .12f && since < .55f) { float need = Mathf.Min(.85f, s.Gap) - moved, step = Mathf.Max(0, Mathf.Min(need, need * Dt / Mathf.Max(Dt, .55f - since) * 1.35f)); at += Quaternion.Euler(0, face, 0) * Vector3.forward * step; moved += step; } heading = speed < .05f ? face : Mathf.MoveTowardsAngle(heading, q.Face, 600 * Dt);
                    at += Quaternion.Euler(0, heading, 0) * Vector3.forward * (speed * Dt); float lean = speed > .32f && !attack ? Mathf.Clamp(Mathf.DeltaAngle(face, heading), -40, 40) : 0; bend = Mathf.Lerp(bend, lean, 1 - Mathf.Exp(-14 * Dt)); shown = Mathf.Lerp(shown, speed, 1 - Mathf.Exp(-Dt / .15f * 2)); root.SetPositionAndRotation(at, Quaternion.Euler(0, face, 0)); g.transform.localRotation = Quaternion.Euler(0, bend, 0); g.transform.localPosition = Vector3.zero;
                    an.SetInteger("State", q.State); an.SetFloat("Rate", Rate(q.State, s.Variant)); an.SetFloat("Speed", shown); if (q.Attack && !was) an.SetInteger("Variant", s.Variant); was = q.Attack; if (g.TryGetComponent<InfectedMoves>(out var mv)) { mv.Tick(Dt, speed, s.Run); an.SetInteger("AttackKind", s.Kind); } an.Update(Dt); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.Euler(0, bend, 0); if (mv != null) mv.Plant(Dt); if (g.TryGetComponent<ShoulderTwist>(out var st)) st.Solve(); if (g.TryGetComponent<ForearmTwist>(out var ft)) ft.Solve();
                }
                for (float t = 0; t < s.Warm; t += Dt) Step(s.At(0)); at = Vector3.zero; root.position = Vector3.zero;
                Transform B(HumanBodyBones x) => an.GetBoneTransform(x); Transform hip = B(HumanBodyBones.Hips), head = B(HumanBodyBones.Head), chest = B(HumanBodyBones.Chest); var hand = new[] { B(HumanBodyBones.RightHand), B(HumanBodyBones.LeftHand) }; var foot = new[] { B(HumanBodyBones.RightFoot), B(HumanBodyBones.LeftFoot) }; var toe = new[] { B(HumanBodyBones.RightToes), B(HumanBodyBones.LeftToes) }; var arm = new[] { B(HumanBodyBones.RightUpperArm), B(HumanBodyBones.LeftUpperArm) }; var fore = new[] { B(HumanBodyBones.RightLowerArm), B(HumanBodyBones.LeftLowerArm) }; var thigh = new[] { B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.LeftUpperLeg) }; var shin = new[] { B(HumanBodyBones.RightLowerLeg), B(HumanBodyBones.LeftLowerLeg) };
                var bones = Enum.GetValues(typeof(HumanBodyBones)).Cast<HumanBodyBones>().Where(x => x < HumanBodyBones.LeftToes && B(x) != null).ToArray(); var last = bones.Select(x => B(x).localRotation).ToArray(); var rate = new float[bones.Length]; Vector3 Sole(int i) => toe[i] != null ? (toe[i].position + foot[i].position) / 2 : foot[i].position; var lf = new[] { Sole(0), Sole(1) }; var lh = new[] { hand[0].position - at, hand[1].position - at };
                var slip = new[] { new List<float>(), new List<float>() }; var knee = new[] { new List<float>(), new List<float>() }; var swing = new[] { new List<float>(), new List<float>() }; var hx = new List<float>(); var hy = new List<float>(); var off = new List<float>(); var np = new List<float>(); var nr = new List<float>(); int[] down = { 0, 0 }; float[] vm = { 0, 0 }, vt = { 0, 0 }; float jump = 0, jumpAt = 0; string jumpBone = ""; int all = 0, cue = 0, shot = 0; float every = s.Length / 11.99f, next = 0; float floor = Mathf.Min(foot[0].position.y, foot[1].position.y);
                for (float t = 0; t < s.Length; t += Dt)
                {
                    while (cue < s.Cues.Length && s.Cues[cue].t <= t) { var c = s.Cues[cue++]; an.SetInteger(c.par, c.value); an.SetTrigger(c.trigger); }
                    Step(s.At(t)); all++; var side = root.right; var fwd = root.forward; float low = Mathf.Min(foot[0].position.y, foot[1].position.y); floor = Mathf.Min(floor, low); var fv = new float[2];
                    for (int i = 0; i < 2; i++)
                    {
                        var f = Sole(i); fv[i] = new Vector2(f.x - lf[i].x, f.z - lf[i].z).magnitude / Dt; lf[i] = f; if (foot[i].position.y < floor + .035f) { slip[i].Add(fv[i]); down[i]++; }
                        var h = hand[i].position - at; float v = (h - lh[i]).magnitude / Dt; lh[i] = h; if (v > vm[i]) { vm[i] = v; vt[i] = t; } var u = fore[i].position - arm[i].position; swing[i].Add(Mathf.Atan2(Vector3.Dot(u, fwd), -u.y) * Mathf.Rad2Deg); knee[i].Add(Vector3.Angle(shin[i].position - thigh[i].position, foot[i].position - shin[i].position));
                    }
                    hy.Add(hip.position.y); hx.Add(Vector3.Dot(hip.position - at, side)); var com = (hip.position + chest.position) / 2; var under = new List<Vector3>(); for (int i = 0; i < 2; i++) if (foot[i].position.y < floor + .05f) under.Add(Sole(i)); if (under.Count > 0) { Vector3 a = under[0], b = under[^1]; a.y = b.y = 0; var p = new Vector3(com.x, 0, com.z); var ab = b - a; off.Add(Vector3.Distance(p, a + ab * (ab.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude)))); }
                    var nk = head.position - chest.position; np.Add(Mathf.Atan2(Vector3.Dot(nk, fwd), nk.y) * Mathf.Rad2Deg); nr.Add(Mathf.Atan2(Vector3.Dot(nk, side), nk.y) * Mathf.Rad2Deg);
                    for (int i = 0; i < bones.Length; i++) { var q = B(bones[i]).localRotation; float d = Quaternion.Angle(q, last[i]); last[i] = q; float kick = d - rate[i]; rate[i] = d; if (t > Dt * 2 && kick > jump) { jump = kick; jumpAt = t; jumpBone = bones[i].ToString(); } }
                    var st0 = an.GetCurrentAnimatorClipInfo(0); string clip = st0.Length > 0 ? st0.OrderByDescending(c => c.weight).First().clip.name : "-"; float D(Vector3 x, Vector3 y) => Vector3.Dot(x, y);
                    trace.AppendLine($"{n},{s.Name},{t:F3},{clip},{at.magnitude:F3},{face:F0},{speed:F2},{hip.position.y:F3},{head.position.y:F3},{D(hand[0].position - at, fwd):F2},{hand[0].position.y:F2},{D(hand[1].position - at, fwd):F2},{hand[1].position.y:F2},{foot[0].position.y:F3},{fv[0]:F2},{foot[1].position.y:F3},{fv[1]:F2}");
                    if (s.Quiet || t < next || shot >= 12) continue; next += every; var seen = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(x => x.enabled).ToArray(); var still = CharacterPreview.Freeze(g); int k = 0; bool fall = s.Name.StartsWith("倒れ"); var mid = at + Vector3.up * (fall ? .75f : .95f); foreach (var dir in new[] { Vector3.right, Vector3.forward }) { cam.nearClipPlane = .05f; cam.fieldOfView = fall ? 40 : 34; cam.transform.position = mid + (Quaternion.Euler(0, s.Name is "振り向く" or "追って曲がる" ? 0 : face, 0) * dir + Vector3.up * .08f).normalized * 3.9f; cam.transform.LookAt(mid); CharacterPreview.Save(cam, $"{Out}{n}_{s.Name}_{shot:00}_{k++}.png", 300, 330); } Object.DestroyImmediate(still); foreach (var x in seen) x.enabled = true; shot++;
                }
                float Span(List<float> v) => v.Count == 0 ? 0 : v.Max() - v.Min(); string Avg(List<float> v) => v.Count == 0 ? "-" : v.Average().ToString("F2"); string Max(List<float> v) => v.Count == 0 ? "-" : v.Max().ToString("F2");
                sum.AppendLine($"{n},{s.Name},{Avg(slip[0])},{Max(slip[0])},{Avg(slip[1])},{Max(slip[1])},{Span(hy) * 1000:F0},{Span(hx) * 1000:F0},{(off.Count == 0 ? 0 : off.Max() * 1000):F0},{Span(swing[0]):F0},{Span(swing[1]):F0},{Span(np):F0},{Span(nr):F0},{Span(knee[0]):F0},{Span(knee[1]):F0},{100f * down[0] / all:F0},{100f * down[1] / all:F0},{vm[0]:F1},{vt[0]:F2},{vm[1]:F1},{vt[1]:F2},{jump:F0},{jumpBone},{jumpAt:F2}"); Object.DestroyImmediate(root.gameObject);
            }
            File.WriteAllText(Out + "summary.csv", sum.ToString()); File.WriteAllText(Out + "trace.csv", trace.ToString()); Debug.Log("[感染者の連続こま] 完了");
        }

        /// <summary>足の滑りが見えるよう、床に 0.5m ごとの線を引く。</summary>
        static void Lines()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.16f, .17f, .17f) }; for (int i = -40; i <= 60; i++) foreach (bool x in new[] { true, false }) { var c = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(c.GetComponent<Collider>()); c.transform.position = x ? new Vector3(0, .002f, i * .5f) : new Vector3(i * .5f, .002f, 5); c.transform.localScale = x ? new Vector3(40, .002f, i % 2 == 0 ? .022f : .010f) : new Vector3(i % 2 == 0 ? .022f : .010f, .002f, 50); c.GetComponent<MeshRenderer>().sharedMaterial = m; c.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }
    }
}
