using UnityEngine;
using UnityEngine.InputSystem;
using Vargsund.Core;

namespace Vargsund.Game
{
    /// <summary>つながっているコントローラーを読む。割り当ては docs/CONTROLS.md と合わせる。</summary>
    public sealed class GamepadReader
    {
        const float BaseDegreesPerSecond = 190;
        public ControlSettings Settings = new ControlSettings();
        public bool Connected => Gamepad.current != null;

        public static bool Down(Gamepad g, PadButton b) => b switch
        {
            PadButton.South => g.buttonSouth.isPressed, PadButton.East => g.buttonEast.isPressed, PadButton.West => g.buttonWest.isPressed, PadButton.North => g.buttonNorth.isPressed,
            PadButton.LeftShoulder => g.leftShoulder.isPressed, PadButton.RightShoulder => g.rightShoulder.isPressed,
            PadButton.LeftTrigger => g.leftTrigger.ReadValue() > 0.35f, PadButton.RightTrigger => g.rightTrigger.ReadValue() > 0.45f,
            PadButton.LeftStick => g.leftStickButton.isPressed, PadButton.RightStick => g.rightStickButton.isPressed,
            PadButton.DpadUp => g.dpad.up.isPressed, PadButton.DpadDown => g.dpad.down.isPressed, PadButton.DpadLeft => g.dpad.left.isPressed, PadButton.DpadRight => g.dpad.right.isPressed,
            PadButton.Menu => g.startButton.isPressed, _ => g.selectButton.isPressed
        };

        public ControlFrame Read(float dt)
        {
            var f = new ControlFrame();
            var g = Gamepad.current;
            if (g == null) return f;
            for (var b = PadButton.South; b <= PadButton.Options; b++) if (Down(g, b)) f.Held |= Settings.Pad[b];

            Vector2 left = g.leftStick.ReadUnprocessedValue(), right = g.rightStick.ReadUnprocessedValue();
            (f.MoveX, f.MoveY) = StickMath.Radial(left.x, left.y, 0.14f, 0.95f);
            (f.LookX, f.LookY) = StickMath.Look(right.x, Settings.InvertY ? -right.y : right.y, BaseDegreesPerSecond * Settings.PadSpeed, f.Has(Act.Aim), dt);

            // 画面の中の操作は固定
            void On(bool down, Act a) { if (down) f.Held |= a; }
            On(g.buttonSouth.isPressed, Act.Confirm);
            On(g.buttonEast.isPressed, Act.Back);
            On(g.dpad.up.isPressed || f.MoveY > 0.6f, Act.Up);
            On(g.dpad.down.isPressed || f.MoveY < -0.6f, Act.Down);
            On(g.dpad.left.isPressed || f.MoveX < -0.6f, Act.Left);
            On(g.dpad.right.isPressed || f.MoveX > 0.6f, Act.Right);
            return f;
        }
    }
}
