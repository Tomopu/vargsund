using System;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.Game
{
    /// <summary>生存者の移動。体の状態（骨折、スタミナ、空腹）で速さが変わる。</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour
    {
        const float Standing = 1.8f, Crouched = 1.15f, Gravity = 18;

        public Transform View;          // 目の高さの支点。上下の向きはここだけを回す
        public LayerMask Solid = ~0;
        public bool Crouching { get; private set; }
        public bool Sprinting { get; private set; }
        public float PlanarSpeed { get; private set; }
        public Vector3 PlanarVelocity { get; private set; }      // 実際に動いた向きと速さ
        /// <summary>true の間は、足音を体の動きの側（FootDown）から鳴らす。</summary>
        public bool StepsFromBody;
        public float Pitch { get; private set; }
        /// <summary>足音などの届く距離（m）。感染者の耳に渡す。</summary>
        public float Noise { get; private set; }
        public event Action<float> Landed;   // 落ちた高さ m
        public event Action Stepped;
        public event Action Placed;              // 別の場所へ移された（始まり・やり直し）
        /// <summary>乗り越え始めた。true は越えて向こうへ、false は段の上へ。</summary>
        public event Action<bool> Vaulted;
        public bool Vaulting => climb >= 0;
        /// <summary>踏み切った。</summary>
        public event Action Jumped;
        public bool Airborne { get; private set; }
        /// <summary>踏み切りの速さ。約0.65m 上がる。</summary>
        const float Leap = 4.85f, LeapCost = 7; float grounded;
        Vector3 climbFrom, climbTo; float climb = -1, climbTop, climbSeconds;

        CharacterController body;
        Vector3 velocity;
        float peak, stride;
        bool wasGrounded = true;

        void Awake() { body = GetComponent<CharacterController>(); body.minMoveDistance = 0; /* 初期値 1mm だと、細かいフレームの移動が捨てられる */ body.height = Standing; body.center = Vector3.up * (Standing / 2); peak = transform.position.y; }

        public static float Speed(Survivor s, bool crouch, bool sprint, bool aim)
        {
            float v = crouch ? 1.2f : sprint ? 5.6f : 2.9f;
            if (aim) v = Mathf.Min(v, 1.6f);
            v *= 1 - 0.3f * s.LegTrouble;
            if (s.BrokenLeg) v *= s.Splinted ? 0.75f : 0.4f;
            if (s.Food <= 0 || s.Water <= 0 || s.Temperature < 34) v *= 0.8f;
            return v;
        }

        public void Tick(in ControlFrame c, Survivor s, float dt)
        {
            if (s.Dead) { Noise = 0; Sprinting = false; climb = -1; return; }
            if (climb >= 0) { Climb(dt); return; }
            transform.Rotate(0, c.LookX, 0);
            Pitch = Mathf.Clamp(Pitch - c.LookY, -82, 78);
            if (View) View.localRotation = Quaternion.Euler(Pitch, 0, 0);

            if (c.Hit(Act.Crouch)) { if (!Crouching) Crouching = true; else if (HeadRoom()) Crouching = false; }
            if (c.Hit(Act.Vault) && !s.BrokenLeg && s.Stamina > 8 && body.isGrounded && Ahead()) { s.Stamina -= 8; return; }
            grounded = body.isGrounded ? 0.1f : grounded - dt; bool leap = false;       // 段差を下りた直後の一瞬も、踏み切れる
            if (c.Hit(Act.Vault) && !s.BrokenLeg && s.Stamina > LeapCost && grounded > 0 && !Airborne && (!Crouching || HeadRoom())) { Crouching = false; s.Stamina -= LeapCost; grounded = 0; leap = true; }
            var input = Tilt(new Vector2(c.MoveX, c.MoveY));
            Sprinting = c.Has(Act.Sprint) && !c.Has(Act.Aim) && input.magnitude > 0.6f && input.y > -0.3f && s.CanSprint;
            if (Sprinting && Crouching) { if (HeadRoom()) Crouching = false; else Sprinting = false; }
            Resize(dt);

            Vector3 wanted = (transform.right * input.x + transform.forward * input.y) * Speed(s, Crouching, Sprinting, c.Has(Act.Aim));
            float grip = body.isGrounded ? (input.sqrMagnitude > 0.01f ? 7 : 11) : 1.5f;
            var flat = Vector3.Lerp(new Vector3(velocity.x, 0, velocity.z), wanted, 1 - Mathf.Exp(-grip * dt));
            float fall = body.isGrounded && velocity.y <= 0 ? -2 : velocity.y - Gravity * dt;
            if (leap) fall = Leap * (1 - 0.35f * s.LegTrouble);
            velocity = new Vector3(flat.x, fall, flat.z);

            Vector3 before = transform.position;
            body.Move(velocity * dt);
            if (leap) { Airborne = true; Jumped?.Invoke(); } else if (Airborne && body.isGrounded) Airborne = false;
            if ((body.collisionFlags & CollisionFlags.Above) != 0 && velocity.y > 0) velocity.y = 0;       // 天井に頭が付いたら落ちる
            Vector3 moved = transform.position - before; moved.y = 0;
            PlanarVelocity = dt > 0 ? moved / dt : Vector3.zero;
            PlanarSpeed = dt > 0 ? moved.magnitude / dt : 0;   // 壁に当たって進めない分は数えない

            if (body.isGrounded)
            {
                if (!wasGrounded && peak - transform.position.y > 0.5f) Landed?.Invoke(peak - transform.position.y);
                peak = transform.position.y;
                stride += moved.magnitude;
                if (stride > (Sprinting ? 1.25f : Crouching ? 0.75f : 0.8f)) { stride = 0; if (!StepsFromBody) Stepped?.Invoke(); }
            }
            else peak = Mathf.Max(peak, transform.position.y);
            wasGrounded = body.isGrounded;
            Noise = PlanarSpeed < 0.3f ? 0 : Sprinting ? 22 : Crouching ? 2.5f : 8; if (Airborne) Noise = Mathf.Max(Noise, 10);
        }

        /// <summary>正面に、手をついて越えられる高さ（0.45〜1.25m）の物があるか。あれば動き始める。</summary>
        bool Ahead() => Ahead(false);
        /// <summary>目の前に、越えられるか登れる物があるか。動き始めはしない。</summary>
        public bool CanVault() => !Vaulting && !Airborne && body.isGrounded && Ahead(true);
        bool Ahead(bool ask)
        {
            Vector3 feet = transform.position, f = transform.forward; float r = body.radius;
            if (!Physics.SphereCast(feet + Vector3.up * 0.75f, 0.22f, f, out var wall, 1.25f, Solid, QueryTriggerInteraction.Ignore) && !Physics.SphereCast(feet + Vector3.up * 0.5f, 0.18f, f, out wall, 1.25f, Solid, QueryTriggerInteraction.Ignore)) return false;
            f = Vector3.ProjectOnPlane(-wall.normal, Vector3.up); if (f.sqrMagnitude < 0.2f || Vector3.Dot(f.normalized, transform.forward) < 0.5f) return false; f.Normalize();
            Vector3 over = new Vector3(wall.point.x, feet.y + 1.6f, wall.point.z) + f * 0.12f;
            if (!Physics.Raycast(over, Vector3.down, out var top, 1.6f, Solid, QueryTriggerInteraction.Ignore)) return false;
            float high = top.point.y - feet.y; if (high < 0.45f || high > 1.25f) return false;
            // 上の空間が空いているか
            if (Physics.CheckSphere(top.point + Vector3.up * 0.5f, 0.24f, Solid, QueryTriggerInteraction.Ignore)) return false;
            // 向こう側へ下りられるなら越え、奥行きがあれば上に立つ
            for (float d = 0.55f; d < 1.7f; d += 0.2f)
            {
                Vector3 p = over + f * d; if (!Physics.Raycast(p, Vector3.down, out var land, 3.4f, Solid, QueryTriggerInteraction.Ignore)) continue;
                float y = land.point.y - feet.y; if (y > high - 0.3f || y < -1.7f || land.normal.y < 0.6f) continue;
                if (Free(land.point, r)) return ask || Go(land.point, top.point.y, true, 0.85f);
            }
            Vector3 stand = top.point + f * (r + 0.12f);
            if (Physics.Raycast(stand + Vector3.up * 0.4f, Vector3.down, out var s, 0.7f, Solid, QueryTriggerInteraction.Ignore) && s.normal.y > 0.6f && Free(s.point, r)) return ask || Go(s.point, top.point.y, false, 0.75f);
            return false;
        }

        bool Free(Vector3 at, float r) => !Physics.CheckCapsule(at + Vector3.up * (r + 0.06f), at + Vector3.up * (Standing - r), r * 0.85f, Solid, QueryTriggerInteraction.Ignore);

        bool Go(Vector3 to, float top, bool over, float seconds)
        {
            climbFrom = transform.position; climbTo = to; climbTop = top; climbSeconds = seconds; climb = 0; body.enabled = false; velocity = Vector3.zero; Crouching = false; Sprinting = false; Vaulted?.Invoke(over); return true;
        }

        void Climb(float dt)
        {
            climb = Mathf.Min(1, climb + dt / climbSeconds); float t = climb;
            Vector3 p = Vector3.Lerp(climbFrom, climbTo, Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.12f) / 0.88f)));
            float peakY = climbTop - 0.42f, up = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 0.45f)), down = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 0.55f) / 0.45f));       // 腰が台の上を通る高さ
            p.y = Mathf.Lerp(Mathf.Lerp(climbFrom.y, Mathf.Max(peakY, Mathf.Max(climbFrom.y, climbTo.y - 0.2f)), up), climbTo.y, down);
            transform.position = p; PlanarSpeed = 0; PlanarVelocity = Vector3.zero; Noise = 9; Resize(dt);
            if (climb < 1) return;
            climb = -1; body.enabled = true; peak = climbTo.y; wasGrounded = true;
        }

        public void FootDown() { if (body.isGrounded) Stepped?.Invoke(); }

        /// <summary>スティックを7割まで倒すと歩き、倒しきると小走り。間の速さは歩きにも走りにも見えないので、幅を狭くする。</summary>
        public static Vector2 Tilt(Vector2 v)
        {
            float m = Mathf.Min(1, v.magnitude); if (m < 0.01f) return Vector2.zero;
            const float walk = 0.52f;       // 小走り 2.9 に対する歩き 1.5
            float r = m < 0.7f ? walk * m / 0.7f : Mathf.Lerp(walk, 1, (m - 0.7f) / 0.2f);
            return v / v.magnitude * r;
        }

        public void Place(Vector3 p, float heading)
        {
            body.enabled = false; climb = -1; Airborne = false; grounded = 0;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, heading, 0));
            body.enabled = true;
            velocity = Vector3.zero; peak = p.y; wasGrounded = true; Placed?.Invoke();
        }

        bool HeadRoom()
        {
            float r = body.radius * 0.9f;
            Vector3 low = transform.position + Vector3.up * (Crouched - r), high = transform.position + Vector3.up * (Standing - r);
            foreach (var hit in Physics.OverlapCapsule(low, high, r, Solid, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform)) return false;
            return true;
        }

        void Resize(float dt)
        {
            float h = Mathf.MoveTowards(body.height, Crouching ? Crouched : Standing, dt * 3.5f);
            body.height = h; body.center = Vector3.up * (h / 2);
            if (View) View.localPosition = new Vector3(0, h - 0.14f, 0);
        }
    }
}
