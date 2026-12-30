using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    public enum PadButton { South, East, West, North, LeftShoulder, RightShoulder, LeftTrigger, RightTrigger, LeftStick, RightStick, DpadUp, DpadDown, DpadLeft, DpadRight, Menu, Options }

    /// <summary>コントローラーの割り当て。決定・戻る・選ぶは、操作不能にならないよう固定で、ここでは変えない。</summary>
    [Serializable]
    public sealed class PadMap
    {
        public Act[] Acts = Default();

        public static Act[] Default()
        {
            var a = new Act[16];
            a[(int)PadButton.South] = Act.Vault; a[(int)PadButton.East] = Act.Crouch; a[(int)PadButton.West] = Act.Interact; a[(int)PadButton.North] = Act.Reload;
            a[(int)PadButton.LeftShoulder] = Act.PreviousWeapon; a[(int)PadButton.RightShoulder] = Act.NextWeapon;
            a[(int)PadButton.LeftTrigger] = Act.Aim; a[(int)PadButton.RightTrigger] = Act.Attack; a[(int)PadButton.LeftStick] = Act.Sprint;
            a[(int)PadButton.DpadUp] = Act.Pack; a[(int)PadButton.DpadDown] = Act.Treat; a[(int)PadButton.DpadRight] = Act.Torch;
            a[(int)PadButton.Menu] = Act.Pause; a[(int)PadButton.Options] = Act.Pack;
            return a;
        }

        public Act this[PadButton b] => Acts[(int)b];

        /// <summary>割り当てる。別のボタンにあった操作は入れ替え、どの操作も失わない。一時停止のボタンは変えられない。</summary>
        public bool Assign(PadButton b, Act act)
        {
            if (b == PadButton.Menu || act == Act.Pause || act == Act.None) return false;
            int old = Array.IndexOf(Acts, act);
            Act displaced = Acts[(int)b];
            if (displaced == act) return true;
            bool elsewhere = false;
            for (int i = 0; i < Acts.Length; i++) if (i != (int)b && Acts[i] == displaced) elsewhere = true;
            Acts[(int)b] = act;
            if (old >= 0 && !elsewhere) Acts[old] = displaced;
            return true;
        }

        public bool Complete { get { foreach (var a in Default()) if (a != Act.None && Array.IndexOf(Acts, a) < 0) return false; return true; } }
    }

    /// <summary>タッチの部品1つ。位置は安全領域の左下を (0,0)、右上を (1,1) とし、大きさは pt の直径。</summary>
    [Serializable]
    public sealed class TouchPiece
    {
        public Act Act;          // None は移動スティック
        public float X, Y, Size, Opacity = 1;
        public TouchPiece Copy() => (TouchPiece)MemberwiseClone();
    }

    [Serializable]
    public sealed class TouchLayout
    {
        public const float SmallestButton = 44, SmallestStick = 96, Largest = 180;
        public List<TouchPiece> Pieces = new List<TouchPiece>();

        public static TouchLayout Default(bool tablet)
        {
            var l = new TouchLayout();
            float k = tablet ? 1.15f : 1, y = tablet ? 0.62f : 1;       // iPad は親指の届く下側へ寄せる
            void Add(Act a, float x, float yy, float size) => l.Pieces.Add(new TouchPiece { Act = a, X = x, Y = yy, Size = size * k });
            Add(Act.None, tablet ? 0.09f : 0.1f, 0.26f * y, 120);
            Add(Act.Sprint, 0.235f, 0.14f * y, 52);
            Add(Act.Attack, 0.92f, 0.2f * y, 72);
            Add(Act.Aim, 0.82f, 0.16f * y, 52); Add(Act.Reload, 0.735f, 0.16f * y, 52);
            Add(Act.Crouch, 0.93f, 0.46f * y, 52); Add(Act.Vault, 0.845f, 0.42f * y, 52);
            Add(Act.Interact, 0.75f, 0.42f * y, 52);
            Add(Act.Pause, 0.96f, 0.92f, 44); Add(Act.Pack, 0.885f, 0.92f, 44); Add(Act.Treat, 0.81f, 0.92f, 44); Add(Act.Torch, 0.735f, 0.92f, 44);
            Add(Act.NextWeapon, 0.65f, 0.16f * y, 52);
            return l;
        }

        /// <summary>左利き用。左右だけを裏返す。</summary>
        public TouchLayout Mirrored() { var l = Copy(); foreach (var p in l.Pieces) p.X = 1 - p.X; return l; }
        public TouchLayout Copy() { var l = new TouchLayout(); foreach (var p in Pieces) l.Pieces.Add(p.Copy()); return l; }

        /// <summary>画面の外に出ず、小さすぎも大きすぎもしない範囲へ直す。width と height は安全領域の pt。</summary>
        public void Clamp(float width, float height)
        {
            foreach (var p in Pieces)
            {
                p.Size = Math.Max(p.Act == Act.None ? SmallestStick : SmallestButton, Math.Min(Largest, p.Size));
                p.Opacity = Math.Max(0.25f, Math.Min(1, p.Opacity));
                float rx = p.Size / 2 / width, ry = p.Size / 2 / height;
                p.X = Math.Max(rx, Math.Min(1 - rx, p.X)); p.Y = Math.Max(ry, Math.Min(1 - ry, p.Y));
            }
        }

        /// <summary>重なっている組。空なら保存してよい。</summary>
        public List<(TouchPiece, TouchPiece)> Overlaps(float width, float height)
        {
            var bad = new List<(TouchPiece, TouchPiece)>();
            for (int i = 0; i < Pieces.Count; i++)
                for (int k = i + 1; k < Pieces.Count; k++)
                {
                    var (a, b) = (Pieces[i], Pieces[k]);
                    float dx = (a.X - b.X) * width, dy = (a.Y - b.Y) * height, r = (a.Size + b.Size) / 2;
                    if (dx * dx + dy * dy < r * r) bad.Add((a, b));
                }
            return bad;
        }

        public bool HasEverything { get { foreach (var p in Default(false).Pieces) if (!Pieces.Exists(q => q.Act == p.Act)) return false; return true; } }
    }

    [Serializable]
    public sealed class ControlSettings
    {
        public PadMap Pad = new PadMap();
        public TouchLayout Phone = TouchLayout.Default(false), Tablet = TouchLayout.Default(true);
        public bool InvertY, HoldToAim, HoldToSprint;
        public float TouchSpeed = 1, PadSpeed = 1;      // 0.2〜3 倍

        /// <summary>壊れた設定や古い設定を読んでも、必ず操作できる状態にする。</summary>
        public void Repair()
        {
            if (Pad?.Acts == null || Pad.Acts.Length != 16 || !Pad.Complete) Pad = new PadMap();
            if (Phone == null || !Phone.HasEverything) Phone = TouchLayout.Default(false);
            if (Tablet == null || !Tablet.HasEverything) Tablet = TouchLayout.Default(true);
            TouchSpeed = Math.Max(0.2f, Math.Min(3, TouchSpeed)); PadSpeed = Math.Max(0.2f, Math.Min(3, PadSpeed));
        }
    }
}
