using System;

namespace Vargsund.Core
{
    [Flags]
    public enum Act
    {
        None = 0, Sprint = 1, Crouch = 2, Interact = 4, Aim = 8, Attack = 16, Reload = 32, Vault = 64, Pack = 128,
        Treat = 256, NextWeapon = 512, PreviousWeapon = 1024, Torch = 2048, Pause = 4096,
        Confirm = 8192, Back = 16384, Up = 32768, Down = 65536, Left = 131072, Right = 262144
    }

    public enum Device { Touch, Gamepad }

    /// <summary>1フレーム分の操作。Look はこのフレームで回す角度（度）。</summary>
    public struct ControlFrame
    {
        public float MoveX, MoveY, LookX, LookY;
        public Act Held, Pressed;
        public bool Has(Act a) => (Held & a) != 0;
        public bool Hit(Act a) => (Pressed & a) != 0;
    }

    public static class StickMath
    {
        /// <summary>円形の遊びを除き、残りを 0〜1 に伸ばす。斜めでも向きが変わらない。</summary>
        public static (float x, float y) Radial(float x, float y, float inner, float outer)
        {
            float m = (float)Math.Sqrt(x * x + y * y);
            if (m <= inner) return (0, 0);
            float k = Math.Min(1, (m - inner) / (outer - inner)) / m;
            return (x * k, y * k);
        }

        /// <summary>視点用。小さく倒すと細かく、大きく倒すと速い。戻り値は度。</summary>
        public static (float yaw, float pitch) Look(float x, float y, float degreesPerSecond, bool aiming, float dt)
        {
            (x, y) = Radial(x, y, 0.12f, 0.96f);
            float m = (float)Math.Sqrt(x * x + y * y);
            float k = m * degreesPerSecond * (aiming ? 0.42f : 1) * dt;
            return (x * k, y * k * 0.7f);
        }
    }

    /// <summary>
    /// 押した瞬間を取り出し、最後に使った機器を覚える。スティックの微妙なずれでは切り替えない。
    /// 切り替えたフレームでも操作は捨てない。
    /// </summary>
    public sealed class ControlMixer
    {
        public Device Active { get; private set; } = Device.Touch;
        public event Action<Device> Changed;
        Act before;

        public ControlFrame Mix(ControlFrame touch, bool touching, ControlFrame pad, bool padConnected)
        {
            bool padUsed = padConnected && (pad.Held != 0 || Math.Abs(pad.MoveX) + Math.Abs(pad.MoveY) > 0.25f
                                                          || Math.Abs(pad.LookX) + Math.Abs(pad.LookY) > 0.2f);
            if (touching || !padConnected) Switch(Device.Touch);
            else if (padUsed) Switch(Device.Gamepad);

            var f = Active == Device.Gamepad ? pad : touch;
            f.Pressed = f.Held & ~before;
            before = f.Held;
            return f;
        }

        void Switch(Device d) { if (d == Active) return; Active = d; Changed?.Invoke(d); }
    }
}
