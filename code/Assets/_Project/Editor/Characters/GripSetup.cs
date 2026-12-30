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
    /// <summary>銃ごとの握り。実際の銃の面に手のひらを当て、指を関節ごとに、面に触れるまで閉じる。結果は GunHands.grips に入れる。</summary>
    public static class GripSetup
    {
        const float Skin = .97f;      // 指の太さに掛ける。肉が少し押されて見える分
        /// <summary>拳銃を構えた時の、目から見た両肩の場所（GunSetup が写し取る）。</summary>
        public static Vector3 AimR = new Vector3(.18f, -.20f, -.08f), AimL = new Vector3(-.18f, -.20f, -.08f);
        const float Out = .52f, Shoulder = .030f;      // 目から照門まで、前へ出す肩
        /// <summary>構えた時の前腕の向き。GunHands.Reach と同じ解き方。</summary>
        static Vector3 Fore(Vector3 s, Vector3 wrist, float l1, float l2, float side, float down = -.65f)
        {
            var d = wrist - s; float len = Mathf.Clamp(d.magnitude, .1f, (l1 + l2) * .998f); d.Normalize(); var pole = new Vector3(side * .80f, down, 0); pole = (pole - d * Vector3.Dot(pole, d)).normalized; float c = Mathf.Clamp((l1 * l1 + len * len - l2 * l2) / (2 * l1 * len), -1, 1); return (wrist - (s + d * (c * l1) + pole * (Mathf.Sqrt(1 - c * c) * l1))).normalized;
        }
        /// <summary>手のひらの骨と親指の股が銃に触れている数。</summary>
        static int Inside(Hand q, int mask, float k) { var w = q.wrist.position; int n = 0; if (Touch(q.B(0, 1).position, q.B(1, 0).position, .0085f * k, mask)) n++; if (Touch(Vector3.Lerp(w, q.B(1, 0).position, .35f), q.B(1, 0).position, .0110f * k, mask)) n++; if (Touch(Vector3.Lerp(w, q.B(0, 1).position, .45f), q.B(0, 1).position, .0115f * k, mask)) n++; return n; }
        static readonly float[] Radius = { .0112f, .0094f, .0098f, .0092f, .0080f };

        sealed class Hand
        {
            public bool right; public Transform wrist, fore; public Transform[] bone; public Quaternion[] rest; public Vector3[] flex, spread; public Vector3 f, n, a, lf, ln, la; public float size; public float[] tip = new float[5];
            public Transform B(int i, int j) => bone[i * 3 + j];
            public Vector3 End(int i, int j) => j < 2 ? B(i, j + 1).position : B(i, 2).position + (B(i, 2).position - B(i, 1).position).normalized * tip[i];
            public void Set(int i, float a0, float a1, float a2, float side = 0) { B(i, 0).localRotation = rest[i * 3] * Quaternion.AngleAxis(side, spread[i]) * Quaternion.AngleAxis(a0, flex[i * 3]); B(i, 1).localRotation = rest[i * 3 + 1] * Quaternion.AngleAxis(a1, flex[i * 3 + 1]); B(i, 2).localRotation = rest[i * 3 + 2] * Quaternion.AngleAxis(a2, flex[i * 3 + 2]); }
        }

        /// <summary>基準の姿勢の手から、向きと指の曲がる軸を求める。</summary>
        static Hand Make(GunHands h, bool right)
        {
            var arm = right ? h.right : h.left; var q = new Hand { right = right, fore = arm[1], wrist = arm[2], bone = right ? h.rightFingers : h.leftFingers }; q.rest = q.bone.Select(b => b.localRotation).ToArray(); q.flex = new Vector3[15]; q.spread = new Vector3[5]; Vector3 W = q.wrist.position, m1 = q.B(1, 0).position, m2 = q.B(2, 0).position, m4 = q.B(4, 0).position;
            q.f = (m2 - W).normalized; q.a = m4 - m1; q.a = (q.a - q.f * Vector3.Dot(q.a, q.f)).normalized; q.n = Vector3.Cross(q.f, q.a).normalized; if (q.n.x * (W.x) < 0) q.n = -q.n;      // 手の甲は体の外を向く
            q.size = Vector3.Distance(m2, W) / .1035f; float[] tips = { .0285f, .0235f, .0250f, .0240f, .0205f };
            for (int i = 0; i < 5; i++)
            {
                q.tip[i] = tips[i] * q.size; var up = i > 0 ? q.n : (q.n * .50f - q.a * .86f);
                for (int j = 0; j < 3; j++) { var d = (q.End(i, j) - q.B(i, j).position).normalized; var u = (up - d * Vector3.Dot(up, d)).normalized; q.flex[i * 3 + j] = q.B(i, j).InverseTransformDirection(Vector3.Cross(u, d)).normalized; if (j == 0) q.spread[i] = q.B(i, 0).InverseTransformDirection(u).normalized; }
            }
            return q;
        }
        /// <summary>手首を、手の向き（指先 f・手の甲 n）と、中指の付け根の場所で決める。</summary>
        static void Place(Hand q, Vector3 f, Vector3 n, Vector3 knuckle)
        {
            n = (n - f * Vector3.Dot(n, f)).normalized; var now = Quaternion.LookRotation(q.wrist.TransformDirection(q.lf), q.wrist.TransformDirection(q.ln)); q.wrist.rotation = Quaternion.LookRotation(f, n) * Quaternion.Inverse(now) * q.wrist.rotation; q.wrist.position += knuckle - q.B(2, 0).position;
        }

        static readonly Collider[] hits = new Collider[8];
        static bool Touch(Vector3 a, Vector3 b, float r, int mask) => Physics.OverlapCapsuleNonAlloc(a, b, r, hits, mask) > 0;
        /// <summary>根元から順に、面に触れる直前まで閉じる。</summary>
        static float[] Close(Hand q, int i, int mask, Vector3 most, float side, float first = 0)
        {
            float r = Radius[i] * q.size * Skin; var a = new float[3]; a[0] = first;
            for (int j = 0; j < 3; j++)
            {
                float lim = most[j]; for (float t = j == 0 ? first : 0; t <= lim; t += 1.5f)
                {
                    a[j] = t; q.Set(i, a[0], a[1], a[2], side); var p = q.B(i, j).position; var e = q.End(i, j); var s = Vector3.Lerp(p, e, j == 0 ? .45f : .25f);
                    if (Touch(s, e, r * (j == 2 ? .86f : 1), mask) || j == 0 && Touch(q.End(i, 1), q.End(i, 1), r, mask)) { a[j] = Mathf.Max(j == 0 ? first : 0, t - 1.5f); break; }
                }
                q.Set(i, a[0], a[1], a[2], side);
            }
            return a;
        }

        static float Ray(Vector3 from, Vector3 dir, int mask, float far = .3f) => Physics.Raycast(from, dir, out var h, far, mask) ? h.distance : -1;

        const int GunLayer = 30, HandLayer = 31;
        static GameObject Solid(GameObject g)
        {
            foreach (var m in g.GetComponentsInChildren<MeshFilter>()) { if (m.name.ToLowerInvariant().Contains("lod") || m.name.ToLowerInvariant().Contains("far")) { m.gameObject.SetActive(false); continue; } var c = m.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = m.sharedMesh; m.gameObject.layer = GunLayer; } return g;
        }
        static Transform Find(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);

        /// <summary>遊底の取っ手の先の丸い所の中心。銃の右へ 3cm 以上張り出した所が無ければ 0。</summary>
        static Vector3 Knob(GameObject prefab)
        {
            var gun = Object.Instantiate(prefab); gun.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var grip = Find(gun.transform, "grip").position; var bolt = Find(gun.transform, "bolt"); var at = Vector3.zero; if (bolt != null) { var vs = bolt.GetComponentsInChildren<MeshFilter>().SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v) - grip)).ToArray(); float far = vs.Max(v => v.x); if (far > .03f) { var tip = vs.Where(v => v.x > far - .014f).ToArray(); at = tip.Aggregate(Vector3.zero, (x, y) => x + y) / tip.Length; } } Object.DestroyImmediate(gun); return at;
        }

        /// <summary>長物を支える左の親指を、近接の手の太さで、木に触れるまで寄せる（届いた値は、ふだんの体の手に合わせてあるため）。</summary>
        static string Snug(GameObject who, GameObject prefab, ref GunHands.Grip g)
        {
            if (g.push > 0) return ""; var h = who.GetComponent<GunHands>(); var gun = Solid(Object.Instantiate(prefab)); gun.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); gun.transform.position -= Find(gun.transform, "grip").position; Physics.queriesHitBackfaces = true; Physics.SyncTransforms(); int G = 1 << GunLayer; float k = Vector3.Distance(h.leftFingers[6].position, h.left[2].position) / .1035f, r = Radius[0] * k * .92f; var wrist = h.left[2]; var keep = (wrist.position, wrist.rotation, h.leftFingers.Select(x => x.localRotation).ToArray());
            wrist.SetPositionAndRotation(g.left.pos, g.left.rot); for (int i = 0; i < 15; i++) h.leftFingers[i].localRotation = g.left.fingers[i]; Transform a = h.leftFingers[0], b = h.leftFingers[1], c = h.leftFingers[2]; int n = 0; bool Hit() { var tip = c.position + (c.position - b.position).normalized * .0285f * k; return Touch(Vector3.Lerp(c.position, tip, .3f), tip, r, G) || Touch(b.position, c.position, r, G); }
            while (n < 32 && !Hit()) { a.rotation = Quaternion.AngleAxis(-1, Vector3.forward) * a.rotation; n++; } var f = g.left.fingers.ToArray(); f[0] = a.localRotation; if (n < 32) g.left.fingers = f;
            wrist.SetPositionAndRotation(keep.Item1, keep.Item2); for (int i = 0; i < 15; i++) h.leftFingers[i].localRotation = keep.Item3[i]; Object.DestroyImmediate(gun); return n < 32 ? $"（左の親指を {n} 度寄せた）" : "（左の親指は届かない）";
        }

        public static GunHands.Grip Solve(GameObject who, GameObject prefab)
        {
            { var ready = new GunHands.Grip { id = prefab.name }; if (HoldSetup.Apply(who.name, prefab.name, ref ready)) { ready.knob = Knob(prefab); Debug.Log($"[握り] {who.name} {prefab.name} 決まった構えを使う{Snug(who, prefab, ref ready)}"); return ready; } }
            var h = who.GetComponent<GunHands>(); var gun = Solid(Object.Instantiate(prefab)); gun.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var grip = Find(gun.transform, "grip"); gun.transform.position -= grip.position; Physics.queriesHitBackfaces = true; Physics.SyncTransforms(); int G = 1 << GunLayer, both = G | 1 << HandLayer;
            var sup = Find(gun.transform, "support").position; bool pistol = sup.z < .12f; var trig = Find(gun.transform, "trigger"); Vector3 tr = trig != null ? trig.GetComponentInChildren<Renderer>().bounds.center : new Vector3(0, .03f, .055f);
            var all = who.GetComponentsInChildren<Transform>(true).Select(t => (t, t.localPosition, t.localRotation)).ToArray(); var R = Make(h, true); var L = Make(h, false); foreach (var q in new[] { R, L }) { q.lf = q.wrist.InverseTransformDirection(q.f); q.ln = q.wrist.InverseTransformDirection(q.n); q.la = q.wrist.InverseTransformDirection(q.a); }

            // ---- 腕の伸び ---- 目から照門まで 52cm を目標に、両手が届く所まで
            float l1 = Vector3.Distance(h.right[0].position, h.right[1].position), l2 = Vector3.Distance(h.right[1].position, h.right[2].position), push = 0; var mark = Find(gun.transform, "eye"); var rear = Find(gun.transform, "sight_rear"); Vector3 sR = default, sL = default;
            if (pistol && mark != null)
            {
                float from = (rear != null ? rear.position.z : -.02f) - mark.position.z; for (push = Mathf.Max(0, Out - from); push > 0; push -= .005f) { var e = mark.position - new Vector3(0, 0, push - Shoulder); if (Vector3.Distance(e + AimR, new Vector3(.015f, -.015f, -.078f)) < (l1 + l2) * .985f && Vector3.Distance(e + AimL, new Vector3(-.03f, -.03f, -.055f)) < (l1 + l2) * .985f) break; } push = Mathf.Max(0, push);
                var eye = mark.position - new Vector3(0, 0, push - Shoulder); sR = eye + AimR; sL = eye + AimL; Debug.Log($"[握り] {who.name} {prefab.name} 目から照門まで {(from + push) * 100:F0}cm（印から {push * 100:F0}cm 伸ばす）");
            }

            // 長物：銃床の後ろの板を肩のくぼみへ当てた時の、両肩の場所（銃から見て）。支える手は、ひじが約120度になる所まで前へ
            Vector3 butt = default; float half = 0; if (!pistol)
            {
                float back = 0, hiB = -1, loB = 1; var ms = gun.GetComponentsInChildren<MeshFilter>(); foreach (var m in ms) foreach (var v in m.sharedMesh.vertices) back = Mathf.Min(back, m.transform.TransformPoint(v).z); foreach (var m in ms) foreach (var v in m.sharedMesh.vertices) { var p = m.transform.TransformPoint(v); if (p.z < back + .012f) { hiB = Mathf.Max(hiB, p.y); loB = Mathf.Min(loB, p.y); } }
                butt = new Vector3(0, (hiB + loB) / 2, back); half = (hiB - loB) / 2; var body = Quaternion.Euler(11, 34, 7); sR = butt - new Vector3(0, half * .5f, 0) - body * GunHands.Pocket; sL = sR + body * new Vector3(-Mathf.Abs(AimR.x - AimL.x), 0, 0);
                float wood = Ray(new Vector3(0, sup.y - .15f, sup.z), Vector3.up, G); float wantReach = Mathf.Sqrt(l1 * l1 + l2 * l2 - 2 * l1 * l2 * Mathf.Cos(120 * Mathf.Deg2Rad)); for (int i = 0; i < 20 && Vector3.Distance(sL, sup + new Vector3(-.03f, -.05f, -.07f)) < wantReach; i++) { float next = Ray(new Vector3(0, sup.y - .15f, sup.z + .045f), Vector3.up, G); if (next < 0 || Mathf.Abs(next - wood) > .014f) break; sup.z += .005f; }
            }

            // ---- 右手 ---- 握りの横・前・後ろの面を測り、手のひらを右の面に、親指の股を後ろの面の上端に当てる
            Vector3 up = Vector3.up; float lowY = -.045f, hiY = pistol ? .012f : 0; float backLo = Ray(new Vector3(0, lowY, -.25f), Vector3.forward, G), backHi = Ray(new Vector3(0, hiY, -.25f), Vector3.forward, G); float b6 = Ray(new Vector3(0, -.035f, -.25f), Vector3.forward, G), f6 = Ray(new Vector3(0, -.035f, .30f), Vector3.back, G, .6f); bool stick = b6 > .17f && f6 > 0; float rake = stick && backLo > 0 && backHi > 0 ? Mathf.Atan2(backHi - backLo, hiY - lowY) * Mathf.Rad2Deg : 32; rake = Mathf.Clamp(rake, 5, 42);
            float top = tr.y - .004f; float k = R.size; var tilt = Quaternion.Euler(rake * (stick ? .80f : .40f), 0, 0); var f = tilt * (pistol ? new Vector3(.36f, 0, .93f) : new Vector3(.22f, 0, .97f)); var n = tilt * (pistol ? new Vector3(.93f, .06f, -.36f) : new Vector3(.96f, .06f, -.26f));      // 手首を銃の真後ろへ置き、親指の股を握りの背に当てる
            float best = 1e9f; Vector3 bestAt = default;
            // 手のひらの面がどこにも食い込まず、最も近い位置を探す
            for (float x = .012f; x < .050f; x += .002f) for (float z = -.030f; z < .060f; z += .003f)
            {
                var at = new Vector3(x, top - .020f * k, z); R.Set(0, 0, 0, 0); Place(R, f, n, at); float gap = 0, bite = 0; var palm = -R.wrist.TransformDirection(R.ln); foreach (var (u, v, w0) in PalmPoints) { var p = R.wrist.position + (R.wrist.TransformDirection(R.lf) * u + R.wrist.TransformDirection(R.la) * v) * k; float d = Ray(p - palm * .03f, palm, G, .12f); d = d < 0 ? .05f : d - .03f - w0 * k; if (d < 0) bite += -d; gap += Mathf.Max(0, d); } float reach = Vector3.Distance(R.B(1, 0).position, tr), cost = gap + bite * 14 + Mathf.Max(0, reach - .058f * k) * 8; if (cost < best) { best = cost; bestAt = at; }
            }
            if (pistol)
            {
                var picks = new List<(float c, Vector3 at, Vector3 f, Vector3 n)>(); Vector3 bf = f, bn = n; foreach (float yaw in new[] { -5f, 0, 5, 10 }) foreach (float lean in new[] { -.50f, -.30f, -.05f, .25f })
                {
                    best = 1e9f;
                    var t0 = Quaternion.Euler(rake * lean, 0, 0) * Quaternion.Euler(0, yaw, 0); var f1 = t0 * Vector3.forward; var n1 = t0 * new Vector3(.985f, .06f, -.10f); for (float x = .012f; x < .048f; x += .003f) for (float z = -.030f; z < .046f; z += .004f) for (float y = -.020f; y > -.030f; y -= .004f)
                    {
                        var at = new Vector3(x, top + y * k, z); R.Set(0, 0, 0, 0); Place(R, f1, n1, at); float bend = Vector3.Angle(f1, Fore(sR, R.wrist.position, l1, l2, 1)), cost = Mathf.Max(0, bend - 22) * .0035f + Mathf.Max(0, tr.y + .006f - R.B(1, 0).position.y) * 3 + Mathf.Max(0, R.B(0, 1).position.x + .003f) * 6 + Inside(R, G, k) * .020f + Mathf.Max(0, Vector3.Distance(R.B(1, 0).position, tr) - .058f * k) * 8 + (y + .020f) * -1.2f; if (cost > best) continue; for (int i = 2; i < 5; i++) if (Touch(Vector3.Lerp(R.B(i, 0).position, R.End(i, 0), .5f), R.End(i, 1), Radius[i] * k * .9f, G)) cost += .008f; if (cost > best) continue;
                        float gap = 0, bite = 0; var palm = -R.wrist.TransformDirection(R.ln); foreach (var (u, v, w0) in PalmPoints) { var p = R.wrist.position + (R.wrist.TransformDirection(R.lf) * u + R.wrist.TransformDirection(R.la) * v) * k; float d = Ray(p - palm * .03f, palm, G, .12f); d = d < 0 ? .05f : d - .03f - w0 * k; if (d < 0) bite += -d; gap += Mathf.Max(0, d); } cost += gap * .8f + bite * 12; if (cost < best) { best = cost; bestAt = at; bf = f1; bn = n1; }
                    }
                    if (best < 1e8f) picks.Add((best, bestAt, bf, bn));
                }
                best = 1e9f; (float c, Vector3 at, Vector3 f, Vector3 n) won = default; foreach (var c in picks)
                {
                    R.Set(0, 0, 0, 0); R.Set(1, 0, 0, 0); Place(R, c.f, c.n, c.at); float cost = c.c; for (int i = 2; i < 5; i++) cost += Loose(Close(R, i, G, new Vector3(88, 105, 70), (i - 3) * -2.5f, 8), 130); cost += Wrap(R, 2, G, k) + Trigger(R, G, tr, k) * 2.5f; if (cost < best) { best = cost; won = c; }
                }
                f = won.f; n = won.n; bestAt = won.at;
            }
            else
            {
                var picks = new List<(float c, Vector3 at, Vector3 f, Vector3 n)>(); Vector3 bf = f, bn = n; foreach (float yaw in new[] { -48f, -36, -24, -12 }) foreach (float lift in new[] { -34f, -22, -10, 2 }) foreach (float roll in new[] { -25f, 0, 25, 45 })
                {
                    best = 1e9f;
                    var t0 = Quaternion.Euler(lift, yaw, 0) * Quaternion.Euler(0, 0, roll); var f1 = t0 * Vector3.forward; var n1 = t0 * Vector3.right; for (float x = .010f; x < .048f; x += .004f) for (float z = -.030f; z < .056f; z += .005f) for (float y = -.022f; y < .038f; y += .010f)
                    {
                        var at = new Vector3(x, top + y * k, z); R.Set(0, 0, 0, 0); Place(R, f1, n1, at); float bend = Vector3.Angle(f1, Fore(sR, R.wrist.position, l1, l2, 1.25f, -.47f)), cost = Mathf.Max(0, bend - 28) * .0036f + Mathf.Max(0, Vector3.Distance(R.B(1, 0).position, tr) - .057f * k) * 10; if (cost > best) continue; cost += Inside(R, G, k) * .012f; if (cost > best) continue; for (int i = 2; i < 5; i++) if (Touch(Vector3.Lerp(R.B(i, 0).position, R.End(i, 0), .4f), R.End(i, 0), Radius[i] * k * .9f, G)) cost += .008f; if (cost > best) continue;
                        float gap = 0, bite = 0; var palm = -R.wrist.TransformDirection(R.ln); foreach (var (u, v, w0) in PalmPoints) { var p = R.wrist.position + (R.wrist.TransformDirection(R.lf) * u + R.wrist.TransformDirection(R.la) * v) * k; float d = Ray(p - palm * .03f, palm, G, .12f); d = d < 0 ? .035f : d - .03f - w0 * k; if (d < 0) bite += -d; gap += Mathf.Min(.035f, Mathf.Max(0, d)); } cost += gap * 1.3f + bite * 10; if (cost < best) { best = cost; bestAt = at; bf = f1; bn = n1; }
                    }
                    if (best < 1e8f) picks.Add((best, bestAt, bf, bn));
                }
                // 良い順に、実際に指を閉じてみて、巻き付き・引き金・親指まで含めて決める
                best = 1e9f; (float c, Vector3 at, Vector3 f, Vector3 n) won = default; foreach (var c in picks.OrderBy(q => q.c).Take(40))
                {
                    R.Set(0, 0, 0, 0); R.Set(1, 0, 0, 0); Place(R, c.f, c.n, c.at); for (int i = 2; i < 5; i++) Close(R, i, G, new Vector3(88, 105, 70), (i - 3) * -2.5f, 8); float cost = c.c + Wrap(R, 2, G, k) + Trigger(R, G, tr, k) * 2.2f + Thumb(R, G, new Vector3(-1, .012f, .022f), new Vector3(-.25f, -.45f, .85f)) * .8f; if (cost < best) { best = cost; won = c; }
                }
                Debug.Log($"[握り] {who.name} {prefab.name} 右手 候補 {picks.Count}、点 {best:F3}、手の甲の向き {won.n:F2}、指の向き {won.f:F2}"); f = won.f; n = won.n; bestAt = won.at;
            }
            Place(R, f, n, bestAt); var grr = new float[5][]; for (int i = 2; i < 5; i++) grr[i] = Close(R, i, G, new Vector3(88, 105, 70), (i - 3) * -2.5f * (R.right ? 1 : -1), 8);
            // 人差し指：引き金の前の面へ指先の腹。構えていない時は枠に沿わせて伸ばす
            float bestT = 9; (float a, float b, float c, float s) ti = default, sa = default; float bestS = 9; var side = new Vector3(0, tr.y + (pistol ? .020f : .022f), tr.z + .030f); float wide = Ray(new Vector3(.2f, side.y, side.z), Vector3.left, G); side.x = wide > 0 ? .2f - wide + Radius[1] * k : .018f;
            for (float a = -8; a < 62; a += 4) for (float b = 0; b < 84; b += 6) for (float c = 4; c < 48; c += 11) for (float s = -14; s <= 14; s += 7)
            {
                R.Set(1, a, b, c, s); var pad = Vector3.Lerp(R.B(1, 2).position, R.End(1, 2), .60f); float r = Radius[1] * k; bool hit = Touch(Vector3.Lerp(R.B(1, 0).position, R.End(1, 0), .5f), R.End(1, 0), r * .8f, G) || Touch(R.End(1, 0), R.End(1, 1), r * .8f, G); float d1 = Vector3.Distance(pad, tr + new Vector3(.002f, .001f, r + .0035f)) + (hit ? .012f : 0); if (d1 < bestT) { bestT = d1; ti = (a, b, c, s); }
                float d2 = Vector3.Distance(R.End(1, 2), side) + (hit || Touch(R.B(1, 2).position, R.End(1, 2), r * .8f, G) ? .02f : 0); if (d2 < bestS) { bestS = d2; sa = (a, b, c, s); }
            }
            {
                float Pull(float a, float b, float c, float s)
                {
                    R.Set(1, a, b, c, s); float r = Radius[1] * k; var pad = Vector3.Lerp(R.B(1, 2).position, R.End(1, 2), .60f); var way = (R.End(1, 2) - R.B(1, 2).position).normalized; float cost = Vector3.Distance(pad, tr + new Vector3(.002f, 0, r * .9f + .0035f)) + .010f * (1 - Vector3.Dot(way, new Vector3(-.90f, -.05f, .42f).normalized));
                    if (Touch(Vector3.Lerp(R.B(1, 0).position, R.End(1, 0), .5f), R.End(1, 0), r * .75f, G)) cost += .006f; if (Touch(R.End(1, 0), R.End(1, 1), r * .55f, G)) cost += .008f; if (Touch(R.B(1, 2).position, R.End(1, 2), r * .55f, G)) cost += .004f; return cost;
                }
                float best1 = 9; for (float a = -20; a < 70; a += 6) for (float b = 0; b < 96; b += 6) for (float c = 4; c < 60; c += 8) for (float s = -24; s <= 24; s += 6) { float q = Pull(a, b, c, s); if (q < best1) { best1 = q; ti = (a, b, c, s); } }
                for (float step = 3; step > .4f; step *= .5f) for (int again = 0; again < 6; again++) { var o = ti; for (int d = 0; d < 8; d++) { float e = d % 2 == 0 ? step : -step; var t = (o.a + (d / 2 == 0 ? e : 0), o.b + (d / 2 == 1 ? e : 0), o.c + (d / 2 == 2 ? e : 0), o.s + (d / 2 == 3 ? e : 0)); if (t.Item2 < 0 || t.Item3 < 0) continue; float q = Pull(t.Item1, t.Item2, t.Item3, t.Item4); if (q < best1) { best1 = q; ti = t; } } }
                R.Set(1, ti.a, ti.b, ti.c, ti.s); bestT = Vector3.Distance(Vector3.Lerp(R.B(1, 2).position, R.End(1, 2), .60f), tr + new Vector3(.002f, 0, Radius[1] * k * .9f + .0035f));
            }
            // 親指：左の面に沿って前へ（長物は反対側へ回す）。拳銃では、後で来る左の親指の上に重なる高さ
            Thumb(R, G, pistol ? new Vector3(-1, tr.y + .021f, tr.z + .006f) : new Vector3(-1, .012f, .022f), pistol ? new Vector3(.05f, .03f, 1) : new Vector3(-.25f, -.45f, .85f));
            R.Set(1, sa.a, sa.b, sa.c, sa.s); var safe = R.bone.Skip(3).Take(3).Select(b => b.localRotation).ToArray(); R.Set(1, ti.a, ti.b, ti.c, ti.s); var g = new GunHands.Grip { id = prefab.name, right = Get(R, Vector3.zero), safe = safe };

            // ---- 左手 ---- 拳銃は右手の指の上から包む。長物は前の木を下から支える
            var solid = Bake(who, "_R"); Physics.SyncTransforms();
            if (pistol)
            {
                var lt = Quaternion.Euler(rake * .55f + 16, 0, 0); f = lt * new Vector3(.02f, -.05f, .998f); n = lt * new Vector3(-.95f, .16f, -.20f); best = 1e9f; for (float x = -.078f; x < -.018f; x += .003f) for (float z = -.012f; z < .050f; z += .003f) for (float y = -.054f; y < -.036f; y += .005f)
                {
                    var at = new Vector3(x, top + y * k, z); Place(L, f, n, at); float gap = 0, bite = 0; var palm = -L.wrist.TransformDirection(L.ln); foreach (var (u, v, w0) in PalmPoints) { var p = L.wrist.position + (L.wrist.TransformDirection(L.lf) * u + L.wrist.TransformDirection(L.la) * v) * k; float d = Ray(p - palm * .03f, palm, both, .12f); d = d < 0 ? .05f : d - .03f - w0 * k; if (d < 0) bite += -d; gap += Mathf.Max(0, d); } float cost = gap + bite * 14 + Mathf.Abs(z - .024f) * 1.2f; for (int i = 1; i < 5; i++) { L.Set(i, -22, 0, 0, 0); if (Touch(L.B(i, 0).position, Vector3.Lerp(L.B(i, 0).position, L.End(i, 0), .6f), Radius[i] * k * .95f, both)) cost += .012f; } if (cost < best) { best = cost; bestAt = at; }
                }
                var picks = new List<(float c, Vector3 at, Vector3 f, Vector3 n)>(); Vector3 lf = f, ln = n; foreach (float yaw in new[] { -4f, 6, 16, 26 }) foreach (float lean in new[] { -10f, 0, 10, 20 })
                {
                    best = 1e9f;
                    var t0 = Quaternion.Euler(lean, 0, 0) * Quaternion.Euler(0, yaw, 0); var f1 = t0 * Vector3.forward; var n1 = t0 * new Vector3(-.97f, .16f, -.12f); for (float x = -.078f; x < -.018f; x += .004f) for (float z = -.012f; z < .050f; z += .005f) for (float y = -.058f; y < -.038f; y += .005f)
                    {
                        var at = new Vector3(x, top + y * k, z); for (int i = 1; i < 5; i++) L.Set(i, -22, 0, 0, 0); Place(L, f1, n1, at); float bend = Vector3.Angle(f1, Fore(sL, L.wrist.position, l1, l2, -1)), cost = Mathf.Max(0, bend - 20) * .0030f + Mathf.Abs(z - .024f) * 1.2f; if (cost > best) continue; cost += Inside(L, both, k) * .016f; for (int i = 1; i < 5; i++) if (Touch(L.B(i, 0).position, L.End(i, 0), Radius[i] * k * .95f, both)) cost += .010f; if (cost > best) continue;
                        float gap = 0, bite = 0; var palm = -L.wrist.TransformDirection(L.ln); foreach (var (u, v, w0) in PalmPoints) { var p = L.wrist.position + (L.wrist.TransformDirection(L.lf) * u + L.wrist.TransformDirection(L.la) * v) * k; float d = Ray(p - palm * .03f, palm, both, .12f); d = d < 0 ? .05f : d - .03f - w0 * k; if (d < 0) bite += -d; gap += Mathf.Max(0, d); } cost += gap * .8f + bite * 12; if (cost < best) { best = cost; bestAt = at; lf = f1; ln = n1; }
                    }
                    if (best < 1e8f) picks.Add((best, bestAt, lf, ln));
                }
                best = 1e9f; (float c, Vector3 at, Vector3 f, Vector3 n) won = default; foreach (var c in picks)
                {
                    L.Set(0, 0, 0, 0); Place(L, c.f, c.n, c.at); float cost = c.c; for (int i = 1; i < 5; i++) cost += Loose(Close(L, i, both, new Vector3(88, 100, 62), (i - 2.5f) * 1.0f, -22), 95); cost += Wrap(L, 1, both, k); if (cost < best) { best = cost; won = c; }
                }
                f = won.f; n = won.n; bestAt = won.at; Place(L, f, n, bestAt); for (int i = 1; i < 5; i++) Close(L, i, both, new Vector3(88, 100, 62), (i - 2.5f) * 1.0f, -22); Thumb(L, both, new Vector3(-1, tr.y + .002f, tr.z + .030f), new Vector3(.06f, .04f, 1));
            }
            else
            {
                float under = sup.y; { float d = Ray(new Vector3(0, sup.y - .15f, sup.z), Vector3.up, G); if (d > 0) under = sup.y - .15f + d; }
                f = new Vector3(.66f, .16f, .74f).normalized; n = new Vector3(-.12f, -.98f, .10f); best = 1e9f; for (float y = -.056f; y < -.010f; y += .0015f) for (float x = -.012f; x < .034f; x += .003f)
                {
                    var at = new Vector3(x, under + y, sup.z + .020f); Place(L, f, n, at); float gap = 0, bite = 0; var palm = -L.wrist.TransformDirection(L.ln); foreach (var (u, v, w0) in PalmPoints) { var p = L.wrist.position + (L.wrist.TransformDirection(L.lf) * u + L.wrist.TransformDirection(L.la) * v) * k; float d = Ray(p - palm * .03f, palm, G, .12f); d = d < 0 ? .02f : d - .03f - w0 * k; if (d < 0) bite += -d; gap += Mathf.Min(.02f, Mathf.Max(0, d)); } float cost = gap + bite * 9 + Mathf.Abs(x - .012f) * .5f; if (cost < best) { best = cost; bestAt = at; }
                }
                var picks = new List<(float c, Vector3 at, Vector3 f, Vector3 n)>(); Vector3 lf = f, ln = n; foreach (float yaw in new[] { 34f, 46, 58 }) foreach (float lift in new[] { -8f, -22, -36, -50 }) foreach (float roll in new[] { -10f, 0, 10 })
                {
                    best = 1e9f;
                    var t0 = Quaternion.Euler(lift, yaw, 0); var f1 = t0 * Vector3.forward; var n1 = Quaternion.AngleAxis(roll, f1) * Vector3.down; n1 = (n1 - f1 * Vector3.Dot(n1, f1)).normalized; for (float y = -.060f; y < -.004f; y += .003f) for (float x = -.014f; x < .046f; x += .004f)
                    {
                        var at = new Vector3(x, under + y, sup.z + .020f); for (int i = 1; i < 5; i++) L.Set(i, 0, 0, 0, 0); Place(L, f1, n1, at); float bend = Vector3.Angle(f1, Fore(sL, L.wrist.position, l1, l2, -.45f)), cost = Mathf.Max(0, bend - 24) * .0020f + Mathf.Max(0, -.034f - L.B(0, 1).position.x) * 4; if (cost > best) continue; cost += Inside(L, G, k) * .012f; for (int i = 1; i < 5; i++) if (Touch(L.B(i, 0).position, L.End(i, 0), Radius[i] * k * .9f, G)) cost += .006f; if (cost > best) continue;
                        float gap = 0, bite = 0; var palm = -L.wrist.TransformDirection(L.ln); foreach (var (u, v, w0) in PalmPoints) { var p = L.wrist.position + (L.wrist.TransformDirection(L.lf) * u + L.wrist.TransformDirection(L.la) * v) * k; float d = Ray(p - palm * .03f, palm, G, .12f); d = d < 0 ? .02f : d - .03f - w0 * k; if (d < 0) bite += -d; gap += Mathf.Min(.02f, Mathf.Max(0, d)); } cost += gap * 1.5f + bite * 10; if (cost < best) { best = cost; bestAt = at; lf = f1; ln = n1; }
                    }
                    if (best < 1e8f) picks.Add((best, bestAt, lf, ln));
                }
                best = 1e9f; (float c, Vector3 at, Vector3 f, Vector3 n) won = default; foreach (var c in picks.OrderBy(q => q.c).Take(40))
                {
                    L.Set(0, 0, 0, 0); Place(L, c.f, c.n, c.at); float cost = c.c; for (int i = 1; i < 5; i++) cost += Loose(Close(L, i, G, new Vector3(80, 90, 60), (i - 2.5f) * -2f, 0), 80); cost += Wrap(L, 1, G, k) + Thumb(L, G, new Vector3(-1, under + .022f, sup.z + .030f), new Vector3(0, .40f, .92f), .03f) * .8f; if (cost < best) { best = cost; won = c; }
                }
                Debug.Log($"[握り] {who.name} {prefab.name} 左手 候補 {picks.Count}、点 {best:F3}、手の甲の向き {won.n:F2}、指の向き {won.f:F2}"); f = won.f; n = won.n; bestAt = won.at; Place(L, f, n, bestAt); for (int i = 1; i < 5; i++) Close(L, i, G, new Vector3(80, 90, 60), (i - 2.5f) * -2f, 0); Thumb(L, G, new Vector3(-1, under + .022f, sup.z + .030f), new Vector3(0, .40f, .92f), .03f);
            }
            g.left = Get(L, Vector3.zero); g.leftAt = sup; g.ownLeft = true; g.push = push;
            g.butt = butt; g.buttHalf = half; if (!pistol) Debug.Log($"[握り] {who.name} {prefab.name} 銃床の板 {butt:F3} 高さ {half * 200:F0}cm、支える手 {sup.z * 100:F0}cm 前"); float worst = Bury(R, G), worstL = Bury(L, both); Debug.Log($"[握り] {who.name} {prefab.name} 傾き {rake:F0}度、引き金まで {bestT * 1000:F0}mm、食い込み 右 {worst * 1000:F1} 左 {worstL * 1000:F1}mm");
            foreach (var (t, p, q) in all) { t.localPosition = p; t.localRotation = q; } Object.DestroyImmediate(gun); Object.DestroyImmediate(solid); return g;
        }
        // 手のひらの当たる点：手首から 指の向き・小指の向き・厚み（m）
        static readonly (float, float, float)[] PalmPoints = { (.090f, -.020f, .0125f), (.092f, .000f, .0130f), (.088f, .020f, .0120f), (.055f, -.020f, .0190f), (.050f, .018f, .0170f), (.030f, .000f, .0170f), (.070f, .000f, .0110f) };

        /// <summary>指の曲がりの合計が足りない分の点。伸びきった指を選ばないため。</summary>
        static float Loose(float[] a, float want) => Mathf.Max(0, want - a[0] - a[1] - a[2]) * .0003f;
        /// <summary>閉じた指の先の2節が、面から離れている分の点。0 なら全部の指が巻き付いている。</summary>
        static float Wrap(Hand q, int from, int mask, float k) { float c = 0; for (int i = from; i < 5; i++) for (int j = 0; j < 3; j++) { var a = Vector3.Lerp(q.B(i, j).position, q.End(i, j), .4f); float r = Radius[i] * k; if (!Touch(a, q.End(i, j), r + .004f, mask)) c += .007f; if (!Touch(a, q.End(i, j), r + .014f, mask)) c += .009f; } return c; }
        /// <summary>人差し指の腹が、引き金の前の面からどれだけ離れるか（粗い探し方）。</summary>
        static float Trigger(Hand q, int mask, Vector3 tr, float k)
        {
            float best = 9, r = Radius[1] * k; for (float a = -20; a < 70; a += 12) for (float b = 0; b < 96; b += 12) for (float c = 4; c < 60; c += 18) for (float s = -20; s <= 20; s += 10) { q.Set(1, a, b, c, s); float d = Vector3.Distance(Vector3.Lerp(q.B(1, 2).position, q.End(1, 2), .6f), tr + new Vector3(.002f, 0, r * .9f + .0035f)); if (d >= best) continue; if (Touch(Vector3.Lerp(q.B(1, 0).position, q.End(1, 0), .5f), q.End(1, 0), r * .75f, mask)) d += .006f; if (Touch(q.End(1, 0), q.End(1, 1), r * .55f, mask)) d += .008f; if (d < best) best = d; } q.Set(1, 0, 0, 0); return best;
        }

        static float Thumb(Hand q, int mask, Vector3 want, Vector3 dir, float near = 0)
        {
            float r = Radius[0] * q.size, wall = Ray(new Vector3(-.2f, want.y, want.z), Vector3.right, mask); var goal = new Vector3(wall > 0 ? -.2f + wall - r : -.018f, want.y, want.z); dir.Normalize(); float best = 1e9f; (float, float, float, float) b = default;
            for (float s = -50; s <= 50; s += 10) for (float a = -20; a <= 60; a += 10) for (float c = -8; c <= 50; c += 10) for (float d = -8; d <= 50; d += 14)
            {
                q.Set(0, a, c, d, s); var tip = q.End(0, 2); var way = (tip - q.B(0, 1).position).normalized; float cost = Vector3.Distance(tip, goal) + (1 - Vector3.Dot(way, dir)) * .075f + Mathf.Max(0, tip.y - goal.y - .004f) * 2.5f; if (Touch(Vector3.Lerp(q.B(0, 1).position, q.B(0, 2).position, .3f), q.B(0, 2).position, r * .82f, mask)) cost += .020f; if (Touch(q.B(0, 2).position, tip, r * .82f, mask)) cost += .020f; if (near > 0 && cost < best && !Touch(q.B(0, 2).position, tip, r + .004f, mask)) cost += near; if (cost < best) { best = cost; b = (a, c, d, s); }
            }
            q.Set(0, b.Item1, b.Item2, b.Item3, b.Item4); return best;
        }
        static float Bury(Hand q, int mask) { float w = 0; for (int i = 0; i < 5; i++) for (int j = i == 0 ? 1 : 0; j < 3; j++) { var a = Vector3.Lerp(q.B(i, j).position, q.End(i, j), .35f); var e = q.End(i, j); for (float r = Radius[i] * q.size; r > .001f; r -= .0005f) if (!Touch(a, e, r, mask)) { w = Mathf.Max(w, Radius[i] * q.size - r); break; } } return w; }
        static GunHands.Hold Get(Hand q, Vector3 at) => new GunHands.Hold { pos = q.wrist.position - at, rot = q.wrist.rotation, fingers = q.bone.Select(b => b.localRotation).ToArray() };
        static GameObject Bake(GameObject who, string end)
        {
            var o = new GameObject("solid") { layer = HandLayer }; foreach (var s in who.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.name == "Close_Skin" + end) { var m = new Mesh(); s.BakeMesh(m, true); o.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation); o.AddComponent<MeshCollider>().sharedMesh = m; } return o;
        }

        // ---------- 確認 ----------
        static readonly string Folder = Path.GetFullPath("Preview/characters/unity/close/");
        public static void BuildAndRun() { foreach (var n in (Environment.GetEnvironmentVariable("CHARS") ?? "SurvivorM SurvivorF").Split(' ', StringSplitOptions.RemoveEmptyEntries)) CharacterBuilder.Build(n); AssetDatabase.SaveAssets(); Check(); EditorApplication.Exit(0); }
        public static void Run() { Check(); EditorApplication.Exit(0); }
        static void Check()
        {
            Directory.CreateDirectory(Folder); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); CharacterPreview.Stage(false); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.transform.position.y > 1) r.enabled = false; RenderSettings.fog = false; var cam = CharacterPreview.Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.58f, .63f, .66f); if (AssetDatabase.IsValidFolder(CharacterPostprocessor.Root + "Weapons/Try")) AssetDatabase.DeleteAsset(CharacterPostprocessor.Root + "Weapons/Try");      // 自分で置いた試験用の仮の銃
            var guns = AssetDatabase.FindAssets("t:Prefab", new[] { WeaponSetup.Guns }).Select(x => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(x))).ToArray();
            foreach (var n in (Environment.GetEnvironmentVariable("CHARS") ?? "SurvivorM SurvivorF").Split(' ', StringSplitOptions.RemoveEmptyEntries)) foreach (var gun in guns)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var h = g.GetComponent<GunHands>(); var o = g.GetComponent<Outfit>();  var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); bool pistol = gun.name.StartsWith("pistol") || gun.name == "revolver"; an.SetInteger("Weapon", pistol ? 3 : 4); an.SetInteger("WeaponKind", pistol ? 1 : 6); an.SetBool("Aim", true); h.Look = Quaternion.identity;
                foreach (var (dress, clothes) in new[] { ("素手", 0), ("手袋", Outfit.Bit("work_gloves")), ("毛織り", Outfit.Bit("wool_coat")), ("防水", Outfit.Bit("oilskin") | Outfit.Bit("work_gloves")) })
                {
                    o.Show(gun.name, null, null, null, clothes); for (float t = 0; t < 1.4f; t += 1 / 60f) { an.Update(1 / 60f); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(1 / 60f); if (g.TryGetComponent<ForearmTwist>(out var tw)) tw.Solve(); if (g.TryGetComponent<ShoulderTwist>(out var sh)) sh.Solve(); } o.ShowCloseHands(true); foreach (var p in o.parts) if (p.shape != null) p.shape.enabled = false;
                    var eye = h.Gun.GetComponentsInChildren<Transform>().First(x => x.name == "eye"); var still = Freeze(g); cam.nearClipPlane = .015f; cam.fieldOfView = 2 * Mathf.Atan(pistol ? .182f : .287f) * Mathf.Rad2Deg; cam.transform.SetPositionAndRotation(eye.position - h.Gun.forward * (pistol ? .19f : .04f), Quaternion.LookRotation(h.Gun.forward, h.Gun.up)); CharacterPreview.Save(cam, $"{Folder}{n}_{gun.name}_{dress}_eye.png", 1748, 804);
                    if (dress is "素手" or "手袋") { int k = 0; var at = pistol ? h.Gun.position + h.Gun.forward * .03f : h.Gun.position + h.Gun.forward * .16f; foreach (var d in new[] { new Vector3(1, .25f, .35f), new Vector3(-1, .25f, .35f), new Vector3(-.15f, -.35f, 1), new Vector3(.1f, 1, -.35f) }) { cam.fieldOfView = pistol ? 26 : 44; cam.transform.position = at + d.normalized * .55f; cam.transform.LookAt(at); CharacterPreview.Save(cam, $"{Folder}{n}_{gun.name}_{dress}_{k++}.png", 900, 800); } }
                    Object.DestroyImmediate(still); o.ShowCloseHands(false);
                }
                Debug.Log($"[握り] {n} {gun.name} 届かない距離 {h.Miss * 1000:F0}mm、手首の曲がり 右 {Bend(h.right, h.rightFingers):F0} 左 {Bend(h.left, h.leftFingers):F0} 度、前腕の傾き 右 {Slope(h.right):F0} 左 {Slope(h.left):F0} 度"); Object.DestroyImmediate(g);
            }
            Body(cam, guns); Debug.Log("[握り] 検査 完了"); TwistCheck.Check();
        }
        /// <summary>頭から足までの構えを4方向から撮り、体の角度と、銃床・頬・目の距離を表にする。GUNS で銃を絞れる。</summary>
        static void Body(Camera cam, GameObject[] guns)
        {
            string dir = Path.GetFullPath("Preview/characters/unity/stance/"); Directory.CreateDirectory(dir); var only = (Environment.GetEnvironmentVariable("GUNS") ?? "pistol rifle").Split(' '); var csv = new System.Text.StringBuilder("人物,銃,場面,ひじの内角 右,左,手首の曲がり 右,左,前腕の傾き 右,左,胴の前傾,銃床と肩mm,頬と銃床mm,目と照門cm,右手の届かないmm,左手mm\n");
            foreach (var n in (Environment.GetEnvironmentVariable("CHARS") ?? "SurvivorM SurvivorF").Split(' ', StringSplitOptions.RemoveEmptyEntries)) foreach (var gun in guns.Where(x => only.Contains(x.name))) foreach (var (label, speed, crouch, pitch, fire) in new[] { ("立つ", 0f, false, 0f, false), ("歩く", 1.5f, false, 0f, false), ("しゃがむ", 0f, true, 0f, false), ("上", 0f, false, -35f, false), ("下", 0f, false, 30f, false), ("撃つ", 0f, false, 0f, true) })
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var h = g.GetComponent<GunHands>(); g.GetComponent<Outfit>().Show(gun.name, null, null); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); bool pistol = gun.name.StartsWith("pistol") || gun.name == "revolver"; an.SetInteger("Weapon", pistol ? 3 : 4); an.SetInteger("WeaponKind", pistol ? 1 : gun.name == "assault_ak" ? 5 : 6); an.SetBool("Aim", true); an.SetFloat("Speed", speed); an.SetBool("Crouch", crouch); h.Look = Quaternion.Euler(pitch, 0, 0);
                void Step(float s) { for (float t = 0; t < s; t += 1 / 60f) { an.Update(1 / 60f); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(1 / 60f); if (g.TryGetComponent<ForearmTwist>(out var tw)) tw.Solve(); if (g.TryGetComponent<ShoulderTwist>(out var sh)) sh.Solve(); } } Step(1.5f); if (fire) { an.SetTrigger("Fire"); Step(.05f); }
                float In(Transform[] a) => Vector3.Angle(a[0].position - a[1].position, a[2].position - a[1].position); var ribs = h.chest.rotation * Quaternion.Inverse(h.chestRest); var back = h.chest.position - h.pelvis.position; float lean = Mathf.Atan2(back.z, back.y) * Mathf.Rad2Deg; var rear = Find(h.Gun, "sight_rear"); float see = rear != null ? Vector3.Distance(rear.position, h.eye.position) * 100 : 0; float cheek = 9; if (!pistol) { var c = h.head.position + h.head.rotation * Quaternion.Inverse(h.headRest) * new Vector3(.055f, .015f, .055f); foreach (var m in h.Gun.GetComponentsInChildren<MeshFilter>()) foreach (var v in m.sharedMesh.vertices) cheek = Mathf.Min(cheek, Vector3.Distance(m.transform.TransformPoint(v), c)); }
                if (!pistol) Debug.Log($"[構え] {n} {gun.name} {label} 銃床から肩のくぼみへ {h.ButtMiss * 1000:F0}mm、肩から見た右手首 {h.right[2].position - h.right[0].position:F2}");
                csv.AppendLine($"{n},{gun.name},{label},{In(h.right):F0},{In(h.left):F0},{Bend(h.right, h.rightFingers):F0},{Bend(h.left, h.leftFingers):F0},{Slope(h.right):F0},{Slope(h.left):F0},{lean:F0},{h.ButtGap * 1000:F0},{(pistol ? 0 : cheek * 1000):F0},{see:F0},{h.Miss.x * 1000:F0},{h.Miss.y * 1000:F0}");
                var still = CharacterPreview.Freeze(g); if (!pistol && label == "立つ")
                {
                    int me = Array.FindIndex(h.grips, x => x.id == gun.name); var b0 = h.grips[me].butt; float hf = h.grips[me].buttHalf; var gp = Find(h.Gun, "grip").position; var skins = still.GetComponentsInChildren<MeshFilter>().Where(x => !x.name.StartsWith("Close_") && x.sharedMesh != null && x.sharedMesh.vertexCount > 0 && x.GetComponent<MeshRenderer>() is { enabled: true } && x.transform.root == still.transform && !x.GetComponentInParent<LODGroup>()).ToList(); foreach (var x in skins) { x.gameObject.layer = HandLayer; x.gameObject.AddComponent<MeshCollider>().sharedMesh = x.sharedMesh; } Physics.queriesHitBackfaces = false; Physics.SyncTransforms();
                    var said = ""; foreach (float u in new[] { -.9f, -.6f, -.3f, 0, .3f, .6f }) { var from = gp + h.Gun.rotation * (b0 + new Vector3(0, hf * u, .16f)); said += Physics.Raycast(from, -h.Gun.forward, out var hit, .40f, 1 << HandLayer) ? $" {u:F1}:{(hit.distance - .16f) * 1000:F0}({hit.collider.name})" : $" {u:F1}:なし"; } Debug.Log($"[構え] {n} {gun.name} 板の高さごとの、体の表面までのすき間mm（負は食い込み）{said}");
                }
                var at = new Vector3(0, .92f, .12f); int i = 0; foreach (var d in new[] { new Vector3(1, .02f, 0), new Vector3(-.75f, .15f, .8f), new Vector3(0, .02f, 1), new Vector3(0, 1, -.02f) }) { if (label != "立つ" && i > 0) break; cam.nearClipPlane = .05f; cam.fieldOfView = 30; cam.transform.position = at + d.normalized * 3.9f; cam.transform.rotation = i == 3 ? Quaternion.LookRotation(Vector3.down, Vector3.forward) : Quaternion.LookRotation(at - cam.transform.position); CharacterPreview.Save(cam, $"{dir}{n}_{gun.name}_{label}_{i++}.png", 960, 1100); }
                Object.DestroyImmediate(still); Object.DestroyImmediate(g);
            }
            File.WriteAllText(dir + "stance.csv", csv.ToString());
        }
        static float Bend(Transform[] arm, Transform[] f) => Vector3.Angle(arm[2].position - arm[1].position, f[6].position - arm[2].position);
        static float Slope(Transform[] arm) { var d = arm[2].position - arm[1].position; return Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; }
        static GameObject Freeze(GameObject g)
        {
            var o = new GameObject("still"); foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { bool on = r.enabled && r.name.StartsWith("Close_"); r.enabled = false; if (!on) continue; var m = new Mesh(); r.BakeMesh(m, true); m.RecalculateTangents(); var q = new GameObject(r.name); q.transform.SetParent(o.transform); q.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); q.AddComponent<MeshFilter>().sharedMesh = m; q.AddComponent<MeshRenderer>().sharedMaterial = r.sharedMaterial; } return o;
        }
    }
}
