using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// タッチのボタンの最初の配置。端からの距離（pt）で決めるので、画面の広さが違っても、親指からの遠さが変わらない。
    /// 撃つは右下の内側、そのまわりに構える・飛び越える・しゃがむ・再装填。走るは移動の上、持ち物は左下、武器は下の中央。
    /// </summary>
    public static class TouchPlan
    {
        /// <summary>w,h は安全領域の pt。leftFire は、左にも撃つボタンを置くか。</summary>
        public static TouchLayout Default(bool tablet, Vector2 area, bool leftFire)
        {
            var l = new TouchLayout(); float w = area.x, h = area.y, m = UiScreen.EdgeOf(tablet), c = w / 2;
            void Left(Act a, float x, float y, float size) => l.Pieces.Add(new TouchPiece { Act = a, X = x / w, Y = y / h, Size = size });
            void Right(Act a, float x, float y, float size) => Left(a, w - x, y, size);
            void Top(Act a, int i, float size) => Right(a, m + size / 2 + i * (size + 12), h - m - size / 2, size);
            float held = HeldSize(tablet).x / 2 + 8;
            if (tablet)
            {
                Left(Act.None, 176, 164, 144); Left(Act.Sprint, 206, 284, 62); Right(Act.Attack, 152, 152, 92);
                Right(Act.Aim, 72, 222, 64); Right(Act.Vault, 64, 146, 60); Right(Act.Crouch, 64, 74, 60); Right(Act.Reload, 240, 86, 60); Right(Act.Interact, 226, 230, 62);
                Top(Act.Pause, 0, 52); Left(Act.Pack, m + 30, m + 30, 60); Top(Act.Treat, 1, 52); Top(Act.Torch, 2, 52);
                Left(Act.NextWeapon, c + held + 32, m + 32, 64); Left(Act.PreviousWeapon, c - held - 32, m + 32, 64); if (leftFire) Left(Act.Attack, 76, 296, 72);
            }
            else
            {
                Left(Act.None, 134, 116, 120); Left(Act.Sprint, 158, 212, 52); Right(Act.Attack, 118, 106, 76);
                Right(Act.Aim, 50, 170, 52); Right(Act.Vault, 46, 110, 50); Right(Act.Crouch, 46, 52, 50); Right(Act.Reload, 186, 52, 50); Right(Act.Interact, 178, 162, 52);
                Top(Act.Pause, 0, 44); Left(Act.Pack, m + 24, m + 24, 48); Top(Act.Treat, 1, 44); Top(Act.Torch, 2, 44);
                Left(Act.NextWeapon, c + held + 24, m + 24, 48); Left(Act.PreviousWeapon, c - held - 24, m + 24, 48); if (leftFire) Left(Act.Attack, 54, 206, 60);
            }
            return l;
        }

        /// <summary>手に持っている武器の札の大きさ。下の中央、左右の武器のボタンの間に置く。</summary>
        public static Vector2 HeldSize(bool tablet) => tablet ? new Vector2(168, 64) : new Vector2(124, 48);
        public static Rect HeldAt(bool tablet, Vector2 area) { var z = HeldSize(tablet); float m = UiScreen.EdgeOf(tablet); return new Rect(area.x / 2 - z.x / 2, m, z.x, z.y); }
        /// <summary>ハートと弧の中心。上の角のうち、ボタンの無い側。</summary>
        public static Vector2 Heart(TouchLayout l, bool tablet, Vector2 area)
        { bool right = AtRight(l); float d = UiScreen.EdgeOf(tablet) + 36; return new Vector2(right ? area.x - d : d, area.y - d); }
        public static bool AtRight(TouchLayout l) { foreach (var p in l.Pieces) if (p.Y > 0.7f && p.X < 0.4f) return true; return false; }

        /// <summary>どの部品も、余白の内側へ入れる。</summary>
        public static void Fit(TouchLayout l, bool tablet, Vector2 area)
        {
            float m = UiScreen.EdgeOf(tablet), most = Mathf.Min(TouchLayout.Largest, Mathf.Min(area.x, area.y) - m * 2); l.Clamp(area.x, area.y);
            foreach (var p in l.Pieces) { p.Size = Mathf.Min(p.Size, most); float rx = (p.Size / 2 + m) / area.x, ry = (p.Size / 2 + m) / area.y; p.X = Mathf.Clamp(p.X, rx, 1 - rx); p.Y = Mathf.Clamp(p.Y, ry, 1 - ry); }
        }

        /// <summary>最初の配置のまま、手を加えていないか。前の版の配置も含める。</summary>
        static bool Untouched(TouchLayout l, bool tablet)
        {
            if (Same(l, TouchLayout.Default(tablet)) || Same(l, TouchLayout.Default(tablet).Mirrored())) return true;
            // この版の最初の配置を、別の広さの画面で作ったままの物。縦に持って開いた時などは、後から広さが変わる
            string key = Key(tablet); if (!PlayerPrefs.HasKey(key + ".w")) return false; var made = new Vector2(PlayerPrefs.GetFloat(key + ".w"), PlayerPrefs.GetFloat(key + ".h"));
            foreach (bool left in new[] { true, false }) { var d = Default(tablet, made, left); Fit(d, tablet, made); if (Same(l, d)) return true; d = Default(tablet, made, left).Mirrored(); Fit(d, tablet, made); if (Same(l, d)) return true; } return false;
        }
        static string Key(bool tablet) => tablet ? "plan.tablet" : "plan.phone";
        static bool Same(TouchLayout a, TouchLayout b)
        {
            if (a.Pieces.Count != b.Pieces.Count) return false;
            for (int i = 0; i < a.Pieces.Count; i++) { var p = a.Pieces[i]; var q = b.Pieces[i]; if (p.Act != q.Act || Mathf.Abs(p.X - q.X) > 0.002f || Mathf.Abs(p.Y - q.Y) > 0.002f || Mathf.Abs(p.Size - q.Size) > 0.5f) return false; }
            return true;
        }

        /// <summary>
        /// この画面で使う配置を整える。手を加えていなければ今の最初の配置に替え、左の撃つボタンを設定に合わせ、余白の内側へ入れる。
        /// 絵と押せる範囲が同じ値を読むよう、c そのものを直す。直したら true。
        /// </summary>
        public static bool Prepare(ControlSettings c, bool tablet, Vector2 area)
        {
            var l = tablet ? c.Tablet : c.Phone; string before = JsonUtility.ToJson(l);
            if (Untouched(l, tablet)) { bool left = l.Pieces.Find(p => p.Act == Act.None).X > 0.5f; l = Default(tablet, area, UserSettings.LeftFire); if (left) l = l.Mirrored(); PlayerPrefs.SetFloat(Key(tablet) + ".w", area.x); PlayerPrefs.SetFloat(Key(tablet) + ".h", area.y); }
            var fires = l.Pieces.FindAll(p => p.Act == Act.Attack); var plan = Default(tablet, area, true); if (l.Pieces.Find(p => p.Act == Act.None).X > 0.5f) plan = plan.Mirrored();
            if (!UserSettings.LeftFire) for (int i = 1; i < fires.Count; i++) l.Pieces.Remove(fires[i]); else if (fires.Count < 2) l.Pieces.Add(Free(l, plan.Pieces.FindLast(p => p.Act == Act.Attack), tablet, area));
            if (!l.Pieces.Exists(p => p.Act == Act.PreviousWeapon)) l.Pieces.Add(Free(l, plan.Pieces.Find(p => p.Act == Act.PreviousWeapon), tablet, area));
            Fit(l, tablet, area); if (tablet) c.Tablet = l; else c.Phone = l; return JsonUtility.ToJson(l) != before;
        }

        /// <summary>足す部品を、ほかに重ならない所へ置く。決めた場所が空いていなければ、近い順に探す。</summary>
        static TouchPiece Free(TouchLayout l, TouchPiece p, bool tablet, Vector2 area)
        {
            float m = UiScreen.EdgeOf(tablet), best = 1e9f; Vector2 want = new Vector2(p.X * area.x, p.Y * area.y), at = want; var heart = Heart(l, tablet, area); var held = HeldAt(tablet, area);
            bool Clear(Vector2 v) { if ((v - heart).magnitude < p.Size / 2 + 40 || Mathf.Abs(v.x - held.center.x) < (held.width + p.Size) / 2 && Mathf.Abs(v.y - held.center.y) < (held.height + p.Size) / 2) return false; foreach (var q in l.Pieces) if ((v - new Vector2(q.X * area.x, q.Y * area.y)).magnitude < (p.Size + q.Size) / 2 + 2) return false; return true; }
            if (!Clear(want)) for (float x = m + p.Size / 2; x <= area.x - m - p.Size / 2; x += 8) for (float y = m + p.Size / 2; y <= area.y - m - p.Size / 2; y += 8) { var v = new Vector2(x, y); float d = (v - want).sqrMagnitude; if (d < best && Clear(v)) { best = d; at = v; } }
            var o = p.Copy(); o.X = at.x / area.x; o.Y = at.y / area.y; return o;
        }
    }
}
