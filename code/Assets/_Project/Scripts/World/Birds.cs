using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Vargsund.World
{
    /// <summary>浜を回るカモメと、道や屋根にとまるカラス。近づく者や大きな音で飛び立ち、静かになると戻る。とまる姿と飛ぶ姿、近い形と遠い形を持ち、画面にある組だけを描く。</summary>
    public sealed class Birds : MonoBehaviour
    {
        [Serializable] public class Flock
        {
            [Tooltip("crow / gull")] public string kind; public int count; [Tooltip("true = いつも空を回る")] public bool soar; public Vector3 centre; [Tooltip("回る円の半径と、中心からの高さ")] public float radius = 20, height = 18; [Tooltip("とまれる場所。鳥の数より多く用意する")] public Vector3[] spots = new Vector3[0];
            [NonSerialized] public float quiet, wait = 30; [NonSerialized] public bool ready; [NonSerialized] public Bird[] birds;
        }
        public enum Mode { Perch, Fly, Land }
        [Serializable] public class Look { public Mesh perch, perchFar, fly, flyFar; public Material perchMat, flyMat; [Tooltip("とまっている時の体の中心の高さ。飛ぶ形との継ぎ目を合わせる")] public float lift; }
        public sealed class Bird { public Mode mode; public int spot = -1; public Vector3 pos, vel; public float yaw, pitch, bank, open, phase, amp, rate, head, headTo, next, delay = -1, scare, r, h, seed; public bool peck; [Tooltip("歩いて動いた分")] public Vector3 off, goal; public float step, walk, legs; }

        /// <summary>とまっていた群れが飛び立った。場所と種類（"crow" / "gull"）。同じ群れでは1回だけ。</summary>
        public static event Action<Vector3, string> Flew;
        public static Birds Instance { get; private set; }
        public Flock[] flocks = new Flock[0]; public ScatterData data; public Look crow, gull; public Material shade;
        public int DrawCalls { get; private set; }
        public int Triangles { get; private set; }

        const float Active = 230, Seen = 210; const float Near = 22; const int Max = 64; static readonly int BId = Shader.PropertyToID("_B"), SId = Shader.PropertyToID("_Strength");
        readonly Matrix4x4[] ms = new Matrix4x4[Max]; sealed class Set { public readonly Matrix4x4[] m = new Matrix4x4[Max]; public readonly Vector4[] v = new Vector4[Max]; public MaterialPropertyBlock b; public int n; } readonly Set[] sets = { new(), new(), new(), new(), new(), new(), new(), new() }; MaterialPropertyBlock ps; static Mesh disc; readonly Plane[] planes = new Plane[6];
        NavMeshAgent[] agents = new NavMeshAgent[0]; CharacterController player; Vector3 was; float scan, look, pace; readonly System.Random rng = new(11); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clean() { Flew = null; Instance = null; }
        void OnEnable() { Instance = this; foreach (var f in flocks) f.ready = false; RenderPipelineManager.beginCameraRendering += Before; }
        void OnDisable() { if (Instance == this) Instance = null; RenderPipelineManager.beginCameraRendering -= Before; }

        /// <summary>大きな音。半径の中でとまっている鳥が飛び立ち、空の鳥も散る。</summary>
        public static void Startle(Vector3 at, float radius)
        {
            var b = Instance; if (!b) return; foreach (var f in b.flocks)
            {
                if (!f.ready || Flat(f.centre - at).sqrMagnitude > (radius + f.radius + 30) * (radius + f.radius + 30)) continue; bool any = false; float r2 = radius * radius;
                foreach (var q in f.birds) if (Flat(q.pos - at).sqrMagnitude < r2) { if (q.mode == Mode.Fly) q.scare = 5; else any = true; } if (any) b.Raise(f, at, .25f);
            }
        }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void Raise(Flock f, Vector3 from, float spread)
        {
            var c = Vector3.zero; int n = 0; foreach (var q in f.birds) { if (q.mode == Mode.Fly || q.delay >= 0) continue; q.delay = .02f + R(0, spread) + Mathf.Min(.5f, Flat(q.pos - from).magnitude * .01f); c += q.pos; n++; } f.quiet = 0; f.wait = R(40, 80); if (n > 0) Flew?.Invoke(c / n, f.kind);
        }
        void Begin(Flock f)
        {
            f.ready = true; f.quiet = 0; f.birds = new Bird[f.count]; f.wait = R(40, 80); bool alarm = Threat(f, f.centre, 1.2f, out _);
            for (int i = 0; i < f.count; i++)
            {
                var q = f.birds[i] = new Bird { phase = R(0, 6), seed = R(0, 100), r = f.radius * R(.65f, 1.3f), h = f.height * R(.7f, 1.35f), yaw = R(0, 360), next = R(0, 3) };
                if (f.soar || alarm || f.spots.Length == 0) { float a = i * 6.283f / f.count + R(-.4f, .4f), sg = q.seed > 50 ? 1 : -1; q.mode = Mode.Fly; q.open = 1; q.pos = f.centre + new Vector3(Mathf.Cos(a) * q.r, q.h, Mathf.Sin(a) * q.r); q.vel = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * 7 * sg; q.pos.y = Mathf.Max(q.pos.y, data.Height(q.pos.x, q.pos.z) + 7); } // 近くに誰かいる時に始まったら、最初から空にいる
                else { q.spot = i % f.spots.Length; q.pos = f.spots[q.spot]; }
            }
        }
        // 近づく速さで気づかれる距離が変わる。しのび足なら近くまで寄れる
        static float Reach(float speed) => speed < .4f ? 4 : speed < 1.7f ? 6.5f : speed < 3.2f ? 11 : 19;
        bool Threat(Flock f, Vector3 at, float k, out Vector3 from)
        {
            if (f.kind == "gull") k *= 1.25f; if (player && player.enabled) { var d = player.transform.position - at; float r = Reach(pace) * k; if (d.sqrMagnitude < r * r) { from = player.transform.position; return true; } }
            foreach (var a in agents) { if (!a || !a.isActiveAndEnabled) continue; float v = a.velocity.magnitude; if (v < .2f) continue; var d = a.transform.position - at; float r = Reach(v) * k * .85f; if (d.sqrMagnitude < r * r) { from = a.transform.position; return true; } }
            from = default; return false;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); if (dt <= 0 || !data) return; var cam = Camera.main; if (!cam) return; var c = cam.transform.position;
            if ((scan -= Time.deltaTime) <= 0) { scan = 1.5f; agents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None); if (!player) player = FindFirstObjectByType<CharacterController>(); }
            bool check = (look -= Time.deltaTime) <= 0; if (check) { if (player) { var p = player.transform.position; float v = Flat(p - was).magnitude / (.2f - look); was = p; pace = v > 40 ? 0 : v; } look = .2f; } // CharacterController.velocity は最後の Move だけの値なので、位置から測る
            foreach (var f in flocks)
            {
                if (Flat(f.centre - c).sqrMagnitude > Active * Active) { f.ready = false; continue; } // 遠い群れは止め、戻ったら始めから
                if (!f.ready) Begin(f); f.quiet += dt;
                if (check && !f.soar) foreach (var q in f.birds) if (q.mode != Mode.Fly && q.delay < 0 && Threat(f, q.pos, 1, out var from)) { Raise(f, from, .5f); break; }
                if (!f.soar && f.quiet > f.wait) { f.quiet = f.wait - 2.5f; foreach (var q in f.birds) if (q.mode == Mode.Fly) { int s = Free(f); if (s >= 0) { q.spot = s; q.mode = Mode.Land; q.delay = -1; } break; } } // 1羽ずつ戻る
                foreach (var q in f.birds) Step(f, q, dt);
            }
        }
        bool Low(Vector3 s) => s.y < data.Height(s.x, s.z) + .10f;
        /// <summary>とまっている場所から 1.3m 以内の、空いた平らな地面へ歩く。</summary>
        void Stroll(Flock f, Bird q)
        {
            var s = f.spots[q.spot]; var g = Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward * R(.35f, 1.3f); var p = s + g; float h = data.Height(p.x, p.z); if (Mathf.Abs(h - s.y) > .12f || h < .25f || data.Roof(p.x, p.z) > .3f || (data.Grass(p.x, p.z) & 31) > 8) return;
            foreach (var o in f.birds) if (o != q && Flat(o.pos - p).sqrMagnitude < .30f) return; if (Physics.CheckSphere(p + Vector3.up * .28f, .16f, ~0, QueryTriggerInteraction.Ignore)) return; g.y = 0; q.goal = g; q.next = R(2.5f, 5);
        }
        int Free(Flock f)
        {
            int o = rng.Next(Mathf.Max(1, f.spots.Length)); for (int i = 0; i < f.spots.Length; i++) { int s = (o + i) % f.spots.Length; bool used = false; foreach (var q in f.birds) if (q.mode != Mode.Fly && q.spot == s) used = true; if (!used && !Threat(f, f.spots[s], 1.6f, out _)) return s; } return -1;
        }
        void Step(Flock f, Bird q, float dt)
        {
            bool gu = f.kind == "gull"; float cruise = gu ? 7.5f : 8.5f;
            if (q.delay >= 0 && (q.delay -= dt) < 0)
            {   // 飛び立ち: 脅威と反対の上へ
                q.delay = -1; q.mode = Mode.Fly; q.spot = -1; q.pos.y += (gu ? gull : crow).lift; q.open = .15f; q.amp = .9f; q.legs = 1; q.walk = 0; q.scare = 3; var away = Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward; if (Threat(f, q.pos, 3, out var from)) away = Flat(q.pos - from).normalized + away * .5f; q.vel = Flat(away).normalized * 2.6f + Vector3.up * 2.9f; q.yaw = Mathf.Atan2(q.vel.x, q.vel.z) * Mathf.Rad2Deg; q.peck = false;
            }
            if (q.mode == Mode.Perch)
            {
                q.open = .15f; q.legs = 0; q.amp = Mathf.MoveTowards(q.amp, 0, dt * 3); q.bank = Mathf.MoveTowards(q.bank, 0, dt * 120); q.head = Mathf.MoveTowards(q.head, q.headTo, dt * 7); // 首は素早く動いて止まる
                float want = q.peck ? 38 + 12 * Mathf.Sin(Time.time * 9 + q.seed) : 0; q.pitch = Mathf.MoveTowards(q.pitch, want, dt * 260);
                if ((q.next -= dt) <= 0) { bool ground = Low(f.spots[q.spot]); q.peck = ground && !q.peck && R(0, 1) < (gu ? .18f : .42f); if (ground && !q.peck && R(0, 1) < .40f) Stroll(f, q); q.next = q.peck ? R(.7f, 1.6f) : R(.5f, 2.8f); q.headTo = q.peck ? 0 : R(-1.1f, 1.1f); if (!q.peck && R(0, 1) < .15f) q.yaw += R(-50, 50); }
                var left = q.goal - q.off; float dist = left.magnitude; bool go = !q.peck && dist > .02f; q.walk = Mathf.MoveTowards(q.walk, go ? 1 : 0, dt * 5); // 歩く: 少し先まで、体の向きを変えてから進む
                if (go) { float want2 = Mathf.Atan2(left.x, left.z) * Mathf.Rad2Deg, dy = Mathf.DeltaAngle(q.yaw, want2); q.yaw += Mathf.Clamp(dy, -240 * dt, 240 * dt); float v = (gu ? .42f : .34f) * q.walk * Mathf.Clamp01(1 - Mathf.Abs(dy) / 70); q.off += left / dist * Mathf.Min(dist, v * dt); q.step = Mathf.Repeat(q.step + (v / (gu ? .145f : .058f) + .6f * q.walk) * dt, 6.28318f); q.headTo = 0; }
                q.pos = f.spots[q.spot] + q.off; if (q.off.sqrMagnitude > .0004f) q.pos.y = data.Height(q.pos.x, q.pos.z) + q.off.y; return;
            }
            q.open = Mathf.MoveTowards(q.open, 1, dt * 6); q.legs = Mathf.MoveTowards(q.legs, q.mode == Mode.Land && (f.spots[q.spot] - q.pos).sqrMagnitude < 16 ? 1 : 0, dt * 2.2f); q.pitch = Mathf.MoveTowards(q.pitch, 0, dt * 160); q.scare = Mathf.Max(0, q.scare - dt); Vector3 to; float speed = cruise + (q.scare > 0 ? 3.5f : 0), turn = gu ? 4.5f : 7;
            if (q.mode == Mode.Land)
            {
                var g = f.spots[q.spot] + Vector3.up * (gu ? gull : crow).lift; var d = g - q.pos; float l = d.magnitude; if (l < .16f) { q.mode = Mode.Perch; q.off = q.goal = Vector3.zero; q.walk = 0; q.pos = f.spots[q.spot]; q.vel = Vector3.zero; q.next = R(.5f, 2); return; }
                speed = Mathf.Clamp(l * .75f, 1.0f, cruise); to = Flat(d).magnitude > 9 ? (d + Vector3.up * 3.5f).normalized : l > 1.5f ? (d + Vector3.up * .5f).normalized : d.normalized; turn = 20;
            }
            else
            {
                var o = Flat(q.pos - f.centre); float r = Mathf.Max(.5f, o.magnitude), sg = q.seed > 50 ? 1 : -1; var tan = new Vector3(-o.z, 0, o.x) / r * sg; float wob = Mathf.Sin(Time.time * .23f + q.seed) * .35f; to = tan + o / r * Mathf.Clamp((q.r - r) / 12 + wob, -1.2f, 1.2f);
                float floor = Mathf.Max(0, data.Height(q.pos.x, q.pos.z)), goal = Mathf.Max(f.centre.y + q.h + Mathf.Sin(Time.time * .31f + q.seed * 2) * 2.5f, floor + 7) + (q.scare > 0 ? 5 : 0); to.y = Mathf.Clamp((goal - q.pos.y) * .16f, -.35f, .75f); to.Normalize();
            }
            var before = q.vel; q.vel = Vector3.MoveTowards(q.vel, to * speed, turn * dt); q.pos += q.vel * dt; var fl = Flat(q.vel);
            if (fl.sqrMagnitude > .1f) { float y = Mathf.Atan2(fl.x, fl.z) * Mathf.Rad2Deg, dy = Mathf.DeltaAngle(q.yaw, y); q.yaw += dy * Mathf.Min(1, dt * 7); float side = Vector3.Dot((q.vel - before) / dt, Quaternion.Euler(0, q.yaw, 0) * Vector3.right); q.bank = Mathf.Lerp(q.bank, Mathf.Clamp(-side * 7, -48, 48), dt * 3); }
            // 羽ばたき: 登る時と着く前は大きく速く。カモメは長く滑空し、時々だけ羽ばたく
            bool hard = q.scare > 0 || q.vel.y > 1.2f || q.mode == Mode.Land && (f.spots[q.spot] - q.pos).sqrMagnitude < 60; bool beat = hard || (gu ? Mathf.Sin(Time.time * .55f + q.seed * 3) > .62f : Mathf.Sin(Time.time * .8f + q.seed * 3) > -.72f);
            q.amp = Mathf.MoveTowards(q.amp, hard ? .85f : beat ? (gu ? .42f : .55f) : .03f, dt * 1.8f); q.rate = Mathf.MoveTowards(q.rate, hard ? (gu ? 26 : 34) : gu ? 17 : 24, dt * 50); q.phase = Mathf.Repeat(q.phase + q.rate * dt, 6.28318f); q.head = Mathf.MoveTowards(q.head, 0, dt * 4);
        }

        void Before(ScriptableRenderContext _, Camera cam)
        {
            if (cam.cameraType != CameraType.Game || (cam.cullingMask & 1 << gameObject.layer) == 0) return; DrawCalls = Triangles = 0; var env = WorldEnvironment.Instance; if (env && env.Daylight < .12f) return; // 夜はねぐらにいて見えない
            int ns = 0; var c = cam.transform.position; GeometryUtility.CalculateFrustumPlanes(cam, planes); ps ??= new(); foreach (var q in sets) q.n = 0; float zoom = Mathf.Clamp(Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) / .577f, .3f, 1.2f), far = Near / zoom; far *= far;
            foreach (var f in flocks)
            {
                if (!f.ready) continue; bool gu = f.kind == "gull"; foreach (var q in f.birds)
                {
                    float d = (q.pos - c).sqrMagnitude; if (d > Seen * Seen || !Inside(q.pos, .8f)) continue; bool sit = q.mode == Mode.Perch; var t = sets[(gu ? 4 : 0) + (sit ? 0 : 2) + (d > far ? 1 : 0)]; if (t.n >= Max) continue; float tilt = sit ? q.pitch : -Mathf.Clamp(q.vel.y * 5, -22, 34) * q.open; if (q.mode == Mode.Land) tilt = Mathf.Lerp(tilt, -34, q.legs);
                    t.m[t.n] = Matrix4x4.TRS(q.pos, Quaternion.Euler(tilt, q.yaw, sit ? 0 : q.bank), Vector3.one); t.v[t.n++] = sit ? new Vector4(q.step, q.walk, 0, q.head) : new Vector4(q.phase, q.amp, q.open, q.legs);
                    if (sit && d < 40 * 40 && ns < Max) { var n = q.pos.y < data.Height(q.pos.x, q.pos.z) + .3f ? data.Normal(q.pos.x, q.pos.z) : Vector3.up; float w = gu ? .40f : .32f; ms[ns++] = Matrix4x4.TRS(q.pos + n * .012f, Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, q.yaw, 0), new Vector3(w * .7f, 1, w * 1.2f)); }
                }
            }
            for (int i = 0; i < 8; i++) { var t = sets[i]; var k = i > 3 ? gull : crow; t.b ??= new(); Put(cam, (i & 3) switch { 0 => k.perch, 1 => k.perchFar, 2 => k.fly, _ => k.flyFar }, (i & 2) == 0 ? k.perchMat : k.flyMat, t.b, t.m, t.v, t.n); }
            if (ns > 0 && shade) { if (!disc) disc = new Mesh { vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) }, uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; ps.SetFloat(SId, .7f); Put(cam, disc, shade, ps, ms, null, ns); }
        }
        void Put(Camera cam, Mesh m, Material mat, MaterialPropertyBlock b, Matrix4x4[] t, Vector4[] v, int n)
        {
            if (n == 0 || !m || !mat) return; if (v != null) b.SetVectorArray(BId, v); Graphics.RenderMeshInstanced(new RenderParams(mat) { camera = cam, matProps = b, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(cam.transform.position, Vector3.one * 600), layer = gameObject.layer }, m, 0, t, n); DrawCalls++; Triangles += n * (int)m.GetIndexCount(0) / 3;
        }
        bool Inside(Vector3 p, float r) { for (int i = 0; i < 6; i++) if (planes[i].GetDistanceToPoint(p) < -r) return false; return true; }
    }
}
