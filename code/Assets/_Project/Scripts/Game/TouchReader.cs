using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using Vargsund.Core;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Vargsund.Game
{
    /// <summary>
    /// タッチを操作に直す。座標は左下が原点の画素。
    /// 特許の確認（docs/CONTROLS.md）で決めた仕様: スティックの中心は固定で、指の位置へ動かさない。
    /// 枠の外まで倒している間だけ走る。離す・戻すと歩きに戻り、走り続ける固定や自動移動は付けない。
    /// 視点は前フレームからの移動量だけで回す。ボタンの上で始めた指は、なぞっても視点を回さない。
    /// </summary>
    public sealed class TouchReader
    {
        public struct Button { public Vector2 Centre; public float Radius; public Act Act; public bool Toggle; }

        enum Role { Stick, Look, Button, Ignored }
        struct Finger { public Role Role; public Act Act; public Vector2 Last; }

        public Vector2 StickCentre;
        public float StickRadius = 1, DegreesPerPoint = 0.22f, PointsPerPixel = 1;
        public bool InvertY, LookOnLeft;     // 左利き配置では、左側をなぞって視点を回す
        public readonly List<Button> Buttons = new List<Button>();
        public Act Latched { get; private set; }
        public bool Touching => fingers.Count > 0;

        readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
        /// <summary>走り出す深さと、歩きに戻る深さ（スティックの半径の何倍か）。間を空けて、境目でのちらつきを防ぐ。</summary>
        public const float PushIn = 1.3f, PushOut = 1.12f;
        /// <summary>スティックを枠の外まで倒している。</summary>
        public bool Pushed { get; private set; }

        Vector2 stick;
        float still; bool ran;
        float yaw, pitch;

        /// <summary>設定の配置を画面の画素へ直す。遊んでいる間に配置は動かない。</summary>
        public void Apply(ControlSettings c, bool tablet, Rect safe, float pixelsPerPoint)
        {
            Clear();
            Buttons.Clear();
            var layout = (tablet ? c.Tablet : c.Phone).Copy();
            layout.Clamp(safe.width / pixelsPerPoint, safe.height / pixelsPerPoint);
            foreach (var p in layout.Pieces)
            {
                var centre = new Vector2(safe.x + p.X * safe.width, safe.y + p.Y * safe.height);
                float radius = p.Size * pixelsPerPoint / 2;
                if (p.Act == Act.None) { StickCentre = centre; StickRadius = radius; continue; }
                bool toggle = p.Act == Act.Aim && !c.HoldToAim || p.Act == Act.Sprint && !c.HoldToSprint;
                Buttons.Add(new Button { Centre = centre, Radius = radius, Act = p.Act, Toggle = toggle });
            }
            LookOnLeft = StickCentre.x > safe.center.x;
            PointsPerPixel = 1 / pixelsPerPoint; DegreesPerPoint = 0.22f * c.TouchSpeed; InvertY = c.InvertY;
        }

        public void Begin(int id, Vector2 p)
        {
            var f = new Finger { Role = Role.Ignored, Last = p };
            foreach (var b in Buttons)
            {
                if ((p - b.Centre).sqrMagnitude > b.Radius * b.Radius) continue;
                f.Role = Role.Button;
                if (b.Toggle) Latched ^= b.Act; else f.Act = b.Act;
                fingers[id] = f;
                return;
            }
            if ((p - StickCentre).magnitude <= StickRadius * 1.6f && !Any(Role.Stick)) { f.Role = Role.Stick; stick = Offset(p); Pushed = false; }
            else if ((LookOnLeft ? p.x < Screen.width * 0.58f : p.x > Screen.width * 0.42f) && !Any(Role.Look)) f.Role = Role.Look;
            fingers[id] = f;
        }

        public void Move(int id, Vector2 p, bool aiming)
        {
            if (!fingers.TryGetValue(id, out var f)) return;
            if (f.Role == Role.Stick) { stick = Offset(p); Pushed = (p - StickCentre).magnitude > StickRadius * (Pushed ? PushOut : PushIn); }
            else if (f.Role == Role.Look)
            {
                Vector2 d = (p - f.Last) * (PointsPerPixel * DegreesPerPoint * (aiming ? 0.45f : 1));
                yaw += d.x;
                pitch += InvertY ? -d.y : d.y;
            }
            f.Last = p;
            fingers[id] = f;
        }

        public void End(int id)
        {
            if (fingers.TryGetValue(id, out var f) && f.Role == Role.Stick) { stick = Vector2.zero; Pushed = false; }
            fingers.Remove(id);
        }

        /// <summary>電話の着信や一時停止で、押しっぱなしが残らないようにする。</summary>
        public void Clear() { fingers.Clear(); stick = Vector2.zero; Pushed = false; Latched = Act.None; ran = false; still = 0; yaw = pitch = 0; }

        /// <summary>
        /// 走るボタンは1回押すと入り、止まると切れる。先にボタンを押してから、同じ親指でスティックを倒してもよい。
        /// 息が切れた時（canSprint が false）も切れる。
        /// </summary>
        public void Settle(float dt, bool canSprint)
        {
            if ((Latched & Act.Sprint) == 0) { ran = false; still = 0; return; }
            if (stick.magnitude > 0.3f) { ran = true; still = 0; } else still += dt;
            if (!canSprint || ran && still > 0.5f || still > 6) { Latched &= ~Act.Sprint; ran = false; still = 0; }
        }

        public ControlFrame Take()
        {
            var f = new ControlFrame { LookX = yaw, LookY = pitch, Held = Latched };
            (f.MoveX, f.MoveY) = StickMath.Radial(stick.x, stick.y, 0.12f, 0.95f);
            foreach (var g in fingers.Values) f.Held |= g.Act;
            if (Pushed) f.Held |= Act.Sprint;
            yaw = pitch = 0;
            return f;
        }

        public void PollScreen()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
            bool aiming = (Latched & Act.Aim) != 0;
            foreach (var t in Touch.activeTouches)
            {
                if (t.began) Begin(t.touchId, t.screenPosition);
                else if (t.ended) End(t.touchId);
                else Move(t.touchId, t.screenPosition, aiming);
            }
        }

        Vector2 Offset(Vector2 p) => Vector2.ClampMagnitude((p - StickCentre) / StickRadius, 1);
        bool Any(Role r) { foreach (var f in fingers.Values) if (f.Role == r) return true; return false; }
    }
}
