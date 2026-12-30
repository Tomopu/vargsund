using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vargsund.Characters
{
    /// <summary>銃の扱い方の種類。Animator の WeaponKind と同じ番号。</summary>
    public enum GunKind { None = 0, Pistol = 1, Revolver = 2, Pump = 3, Double = 4, Magazine = 5, Bolt = 6 }

    /// <summary>再装填と、撃った後の操作の時刻表。手の行き先も、動く部品の量も、ここだけで決める。</summary>
    public static class GunMoves
    {
        /// <summary>手の行き先。at は hold（いつもの持ち方）・belt（腰）・部品の名前。off は銃の右・上・前（belt は体の右・上・前）m。roll は銃の前を軸にした手の回し（右手：0 で手のひらが左、90 で下、-90 で上。左手：0 で上、-90 で右）。curl は指の閉じ具合。</summary>
        public readonly struct Key { public readonly float T; public readonly string At; public readonly Vector3 Off; public readonly float Roll, Curl; public readonly string Shape; public Key(float t, string at, float x = 0, float y = 0, float z = 0, float roll = 0, float curl = .6f, string shape = null) { Shape = shape; T = t; At = at; Off = new Vector3(x, y, z); Roll = roll; Curl = curl; } }
        public sealed class Phase { public float Length; public Key[] Left, Right; public Dictionary<string, Vector2[]> Parts = new(); }
        /// <summary>始め・1発・終わり・撃った後。1発ずつ込めない銃は、始めに全部が入っている。lower は込める間の銃の位置（右肩から右・上・前 m）、turn は向き（下げる・右へ振る・右へ傾ける 度）。</summary>
        public sealed class Set { public Phase Start, One, End, Cycle; public Vector3 Lower, Turn; }

        static Key K(float t, string at, float x = 0, float y = 0, float z = 0, float roll = 0, float curl = .6f) => new Key(t, at, x, y, z, roll, curl);
        /// <summary>届いた手の形（ReloadSetup が銃ごとに入れる）で持つ。x・y・z は、銃から見たずらし。</summary>
        static Key S(float t, string shape, float x = 0, float y = 0, float z = 0) => new Key(t, shape == "belt" ? "belt" : "shape", x, y, z, 0, .6f, shape);
        static Vector2[] C(params float[] q) { var r = new Vector2[q.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(q[2 * i], q[2 * i + 1]); return r; }
        static Phase P(float len, Key[] left, Key[] right, params (string, Vector2[])[] parts) { var p = new Phase { Length = len, Left = left, Right = right }; foreach (var (n, c) in parts) p.Parts[n] = c; return p; }

        static readonly Dictionary<GunKind, Set> All = new()
        {
            // 弾倉を落とし、腰の弾倉を差し、左手でスライドを引く
            [GunKind.Pistol] = new Set { Lower = new Vector3(-.13f, -.02f, .33f), Turn = new Vector3(-12, -8, 24), Start = P(2.1f,
                new[] { K(0, "hold"), K(.12f, "hold"), S(.60f, "belt"), S(.80f, "belt"), S(1.10f, "mag"), S(1.22f, "mag"), S(1.31f, "seat"), S(1.38f, "seat"), S(1.62f, "rack"), S(1.79f, "rack"), K(2.1f, "hold") }, null,
                ("magazine", C(.18f, 0, .36f, 1, 1.12f, 1, 1.31f, 0)), ("slide", C(1.64f, 0, 1.75f, 1, 1.79f, 1, 1.83f, 0))) },
            // 弾倉（輪）を左へ出し、1発ずつ込めて戻す
            [GunKind.Revolver] = new Set { Lower = new Vector3(-.12f, -.12f, .31f), Turn = new Vector3(16, -6, -18),
                Start = P(.5f, new[] { K(0, "hold"), S(.15f, "open"), S(.25f, "open"), S(.33f, "eject"), S(.38f, "eject", 0, 0, -.022f), S(.5f, "round", 0, 0, -.030f) }, null, ("cylinder", C(.15f, 0, .25f, 1))),
                One = P(.45f, new[] { S(0, "round", 0, 0, -.030f), S(.16f, "belt"), S(.20f, "belt"), S(.34f, "round", 0, 0, -.030f), S(.40f, "round"), S(.45f, "round", 0, 0, -.030f) }, null),
                End = P(.4f, new[] { S(0, "round", 0, 0, -.030f), S(.10f, "open"), S(.22f, "open"), K(.4f, "hold") }, null, ("cylinder", C(.10f, 1, .22f, 0))) },
            // 下の口へ1発ずつ押し込み、最後に先台を1往復
            [GunKind.Pump] = new Set { Lower = new Vector3(-.05f, -.17f, .10f), Turn = new Vector3(-14, -16, -26),
                One = P(.55f, new[] { K(0, "hold"), K(.20f, "belt", 0, 0, 0, 0, .6f), K(.25f, "belt", 0, 0, 0, 0, .7f), K(.40f, "port", 0, -.050f, -.02f, 0, .7f), K(.48f, "port", 0, -.030f, .045f, 0, .6f), K(.55f, "hold") }, null, ("port", C(.38f, 0, .42f, 1, .50f, 1, .54f, 0))),
                End = P(.4f, new[] { K(0, "hold"), K(.4f, "hold") }, null, ("pump", C(.06f, 0, .18f, 1, .22f, 1, .34f, 0))),
                Cycle = P(.7f, new[] { K(0, "hold"), K(.7f, "hold") }, null, ("pump", C(.16f, 0, .32f, 1, .37f, 1, .54f, 0))) },
            // 折って抜き、2発込めて閉じる
            [GunKind.Double] = new Set { Lower = new Vector3(-.06f, -.20f, .16f), Turn = new Vector3(6, -12, -6), Start = P(2.6f,
                new[] { K(0, "hold"), K(.50f, "hold"), K(.74f, "breech", -.03f, .03f, -.03f, -90, .55f), K(.92f, "breech", -.05f, .07f, -.09f, -90, .6f), K(1.18f, "belt"), K(1.32f, "belt", 0, 0, 0, 0, .7f), K(1.60f, "breech", -.02f, .055f, -.09f, -120, .7f), K(1.76f, "breech", -.02f, .03f, -.03f, -120, .6f), K(2.02f, "hold"), K(2.6f, "hold") }, null,
                ("barrels", C(.20f, 0, .48f, 1, 2.06f, 1, 2.30f, 0))) },
            // 左手で弾倉を替え、右手で遊底を引く
            [GunKind.Magazine] = new Set { Lower = new Vector3(-.05f, -.11f, .13f), Turn = new Vector3(-10, -14, 20), Start = P(2.6f,
                new[] { K(0, "hold"), S(.32f, "mag"), S(.56f, "mag"), S(.88f, "belt"), S(1.04f, "belt"), S(1.36f, "mag"), S(1.64f, "mag"), K(1.92f, "hold"), K(2.6f, "hold") },
                new[] { K(0, "hold"), K(1.62f, "hold"), S(1.88f, "bolt", .012f, .004f), S(1.94f, "bolt"), S(2.13f, "bolt"), S(2.22f, "bolt", .035f, .010f), K(2.52f, "hold"), K(2.6f, "hold") },
                ("magazine", C(.38f, 0, .56f, 1, 1.36f, 1, 1.56f, 0)), ("bolt", C(1.96f, 0, 2.09f, 1, 2.13f, 1, 2.19f, 0))) },
            // 右手で遊底を引いて開け、上から1発ずつ込めて閉じる
            [GunKind.Bolt] = new Set { Lower = new Vector3(-.06f, -.11f, .13f), Turn = new Vector3(2, -14, -14),
                Start = P(.4f, null, new[] { K(0, "hold"), S(.09f, "bolt"), S(.16f, "lifted"), S(.32f, "drawn"), S(.4f, "round", .03f, .06f, -.05f) }, ("bolt", C(.16f, 0, .32f, 1)), ("bolt_lift", C(.09f, 0, .16f, 1))),
                One = P(.5f, null, new[] { S(0, "round", .03f, .06f, -.05f), S(.18f, "belt"), S(.21f, "belt"), S(.39f, "round", 0, .022f), S(.44f, "round"), S(.5f, "round", .03f, .06f, -.05f) }),
                End = P(.4f, null, new[] { S(0, "round", .03f, .06f, -.05f), S(.08f, "drawn"), S(.18f, "lifted"), S(.23f, "bolt"), K(.4f, "hold") }, ("bolt", C(.08f, 1, .18f, 0)), ("bolt_lift", C(.18f, 1, .23f, 0))),
                Cycle = P(.7f, null, new[] { K(0, "hold"), S(.11f, "bolt"), S(.17f, "lifted"), S(.30f, "drawn"), S(.34f, "drawn"), S(.47f, "lifted"), S(.53f, "bolt"), K(.7f, "hold") }, ("bolt", C(.17f, 0, .30f, 1, .34f, 1, .47f, 0)), ("bolt_lift", C(.11f, 0, .17f, 1, .47f, 1, .53f, 0))) }
        };

        /// <summary>部品が 1 まで動いた時のずれ（銃の右・上・前 m）。barrels と cylinder は回るので下の角度を使う。</summary>
        public static readonly Dictionary<string, Vector3> Travel = new() { ["slide"] = new Vector3(0, 0, -.045f), ["bolt"] = new Vector3(0, 0, -.080f), ["pump"] = new Vector3(0, 0, -.085f), ["magazine"] = new Vector3(0, -.12f, 0), ["cylinder"] = new Vector3(-.025f, -.027f, 0), ["port"] = new Vector3(0, .012f, 0) };
        /// <summary>折れる角度（銃身の付け根の横軸で、先が下がる）と、輪が左へ出る角度（銃の下の前後の軸）。</summary>
        public const float BoltLift = 60, BarrelDrop = 38, CylinderSwing = 95;

        /// <summary>遊底の取っ手を起こす軸（grip から右・上。銃の前まわり）。</summary>
        public static readonly Vector3 BoltAxis = new Vector3(0, .0502f, 0);
        /// <summary>弾をつまんでいる時間（1発ごとの段）。</summary>
        public static bool Pinching(GunKind k, float t) => k == GunKind.Bolt ? t > .18f && t < .45f : k == GunKind.Revolver && t > .18f && t < .41f;
        /// <summary>左手が弾倉を握る時の、弾倉から見た手のひらの位置。</summary>
        public static Vector3 MagazineHand(GunKind k) => k == GunKind.Pistol ? new Vector3(0, -.036f, 0) : new Vector3(0, -.09f, .01f);
        /// <summary>弾倉が手の中にある時間（腰から差し始めまで、抜いてから腰まで）。</summary>
        public static bool Carrying(GunKind k, float t) => k == GunKind.Pistol ? t > .74f && t < 1.14f : k == GunKind.Magazine && (t > .56f && t < .86f || t > .98f && t < 1.37f);

        public static Set Of(GunKind k) => All.TryGetValue(k, out var s) ? s : null;
        public static bool ByOne(GunKind k) => Of(k)?.One != null;
        /// <summary>n 発を込め終わるまでの秒数。</summary>
        public static float Seconds(GunKind k, int n) { var s = Of(k); return s == null ? 0 : (s.Start?.Length ?? 0) + (s.One?.Length ?? 0) * Mathf.Max(0, n) + (s.End?.Length ?? 0); }

        public static float At(Vector2[] c, float t)
        {
            if (t <= c[0].x) return c[0].y; for (int i = 1; i < c.Length; i++) if (t <= c[i].x) { float u = Mathf.InverseLerp(c[i - 1].x, c[i].x, t); return Mathf.Lerp(c[i - 1].y, c[i].y, u * u * (3 - 2 * u)); } return c[^1].y;
        }

        /// <summary>説明文書に載せる、部品の動きの表。</summary>
        public static string Markdown()
        {
            var b = new System.Text.StringBuilder("| 銃の種類 | 場面 | 長さ 秒 | 部品 | 時刻 秒 → 量（0 元の位置、1 動ききった所） |\n|---|---|---|---|---|\n");
            var jp = new Dictionary<GunKind, string> { [GunKind.Pistol] = "1 自動拳銃", [GunKind.Revolver] = "2 回転式", [GunKind.Pump] = "3 先台式の散弾", [GunKind.Double] = "4 水平二連", [GunKind.Magazine] = "5 弾倉の長物", [GunKind.Bolt] = "6 ボルトの狩猟銃" };
            foreach (var (k, s) in All) foreach (var (n, p) in new[] { (s.One == null ? "全体" : "始め", s.Start), ("1発ごと", s.One), ("終わり", s.End), ("撃った後", s.Cycle) })
            {
                if (p == null) continue; if (p.Parts.Count == 0) b.AppendLine($"| {jp[k]} | {n} | {p.Length:0.00} | （なし） | |");
                foreach (var (part, c) in p.Parts) b.AppendLine($"| {jp[k]} | {n} | {p.Length:0.00} | `{part}` | {string.Join("、", Array.ConvertAll(c, q => $"{q.x:0.00} → {q.y:0}"))} |");
            }
            return b.ToString();
        }
    }
}
