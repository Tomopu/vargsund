using System;
using System.Linq;
using UnityEngine;

namespace Vargsund.Characters
{
    /// <summary>
    /// 銃の目印（grip・support・eye と、部品の名前）に両手を合わせる。体の動きは Animator のまま、銃と両腕だけを毎こま決め直す。
    /// 銃は原点が grip、前 +Z、上 +Y。体をねじる処理（SurvivorMotion）より後に働く。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class GunHands : MonoBehaviour
    {
        /// <summary>手の骨の、基準（grip か support）に対する位置と向き、指15本の向き。</summary>
        [Serializable] public struct Hold { public Vector3 pos; public Quaternion rot; public Quaternion[] fingers; }

        /// <summary>銃ごとの握り。GripSetup が実際の銃の面から作る。safe は構えていない時の人差し指（枠に沿わせる）。left の位置は grip から。</summary>
        [Serializable] public struct Grip { public string id; public Hold right, left; public Quaternion[] safe; public Vector3 leftAt; public bool ownLeft; [Tooltip("拳銃を、目の印からさらに前へ伸ばす距離 m")] public float push; [Tooltip("銃床の後ろの板の中心（grip から）と、板の高さの半分。拳銃は 0")] public Vector3 butt; public float buttHalf; [Tooltip("決まった構え。on の銃は、自動で寄せずにこの形を使う")] public Pose aim, ready; [Tooltip("遊底の丸い取っ手の中心（grip から）。無ければ 0")] public Vector3 knob; [Tooltip("込める時の手の形。ReloadSetup が入れる")] public Shape[] shapes; }
        /// <summary>
        /// 込める時の片手の形。pos と rot は、部品が amount だけ動いた時の銃（grip）から見た手首。fore は銃から見た前腕（ひじ→手首）の向き。
        /// gunAt と gunRot は、その段で手首が折れない銃の置き方（右肩から、込める時の体の向きで）。belt だけは rot が体から見た手の向き。item は弾の底の中心。
        /// </summary>
        [Serializable] public struct Shape { public string id, part; public float amount; public Vector3 pos, fore, item, gunAt; public Quaternion rot, gunRot; public Quaternion[] fingers; }
        /// <summary>
        /// 1つの構えの全身。HoldSetup が SourceAssets の姿勢から作る。向きは、狙う向き（水平）を前とした時の骨の向き。body の順は 骨盤・腰・腹・胸・首・頭・左の鎖骨・右の鎖骨。
        /// neck と clav は胸から見た位置、gunPos と gunRot は胸から見た銃（grip）、elbow は胸から見た、肩と手首を結ぶ線からひじへの向き。pelvis・foot・knee は足もとから見た位置。
        /// </summary>
        [Serializable] public struct Pose { public bool on; public Quaternion[] body; public Vector3 pelvis, neck, clavL, clavR, gunPos, elbowL, elbowR, footL, footR, kneeL, kneeR; public Quaternion gunRot; }
        public Grip[] grips;

        [Tooltip("手につまんで見せる弾")] public GameObject rifleRound, revolverRound;

        [Header("組み立ての時に、構えの動きから写し取る値")]
        public Hold longRight, longLeft, pistolRight, pistolLeft, openRight, openLeft;
        [Tooltip("目の印が無い銃で使う、銃から見た目の位置")] public Vector3 longEye, pistolEye;
        [Tooltip("下げた時の銃の位置（右肩から、胸の向きで）と向き")] public Vector3 readyPos; public Quaternion readyRot = Quaternion.identity;
        [Tooltip("構えの動きが胸をひねっている角度")] public float longYaw, pistolYaw, readyYaw;
        public Transform chest, head, pelvis, eye; public Transform[] spine, right, left, rightFingers, leftFingers; public Quaternion chestRest = Quaternion.identity;
        public Vector3 rightPalm, leftPalm; public Quaternion rightPalmRot = Quaternion.identity, leftPalmRot = Quaternion.identity;

        static readonly int WeaponKindId = Animator.StringToHash("WeaponKind"), AimId = Animator.StringToHash("Aim"), SpeedId = Animator.StringToHash("Speed"), LoadingId = Animator.StringToHash("Loading"), TorchId = Animator.StringToHash("Torch"), CrouchId = Animator.StringToHash("Crouch");

        /// <summary>狙う向き（世界。カメラの向きを渡す）。渡さない間は、体の正面へ水平に構える。</summary>
        public Quaternion? Look { get; set; }
        /// <summary>込めている間 true。</summary>
        public bool Loading => phase is not Step.None and not Step.Cycle;
        public bool Cycling => phase == Step.Cycle;
        /// <summary>1発ごとの区切り（込め終わった数）。弾倉ごと替える銃は、差し終わりに 1 回。</summary>
        public event Action<int> Loaded;
        /// <summary>銃を構えの姿勢で持っている割合。0 の間は、ほかの動き（越える・倒れるなど）が手を使っている。</summary>
        public float Weight { get; private set; }
        /// <summary>手が目印に届かなかった距離（m）。右・左。確認用。</summary>
        public Vector2 Miss { get; private set; }
        public GunKind Kind { get; private set; }
        public Transform Gun { get; private set; }

        /// <summary>構えの全身の値。角度は度、長さは m。</summary>
        const float LeanHand = 10, LeanLong = 11, OpenHand = 4, OpenLong = 34, HeadRoll = 12, FootAhead = .15f, FootBehind = .12f, FootWide = .155f, Drop = .045f;
        /// <summary>右肩のくぼみ（腕の付け根から、胸の向きで右・上・前）。銃床の板が当たる所。</summary>
        public static readonly Vector3 Pocket = new Vector3(-.035f, .000f, .125f);
        /// <summary>銃床の板と肩のくぼみの距離（m）。確認用。拳銃は 0。</summary>
        public float ButtGap { get; private set; }
        /// <summary>銃床の板から肩のくぼみまでの向き（銃から見て m）。確認用。</summary>
        public Vector3 ButtMiss { get; private set; }
        /// <summary>長物で、目を印からさらに後ろへ置く距離（m）。カメラ（Sights の LongBack）と同じ値にする。</summary>
        public const float EyeBack = .04f;
        /// <summary>目の位置。確認用。</summary>
        public Vector3 EyeWorld => eye.position;
        float stance, still; Transform[] legs, chain;

        /// <summary>
        /// 決まった構えを体に当てる。上下の狙いは腰から胸で受け、胸から上（首・頭・肩・両腕・銃）の位置関係は変えない。
        /// 歩いている間は、骨盤と脚は動きのまま。下げて持つ時は、速く動くほど元の動きを残す。
        /// </summary>
        void Stand(in Pose low, in Pose high, float A, float w, Quaternion level, Quaternion aimFlat, float pitch, float speed)
        {
            // 下を狙う時：胸は半分だけ倒し、残りは首で受ける。前へ傾いた構えほど腰を起こし、ひざを落とす
            float dip = Mathf.Max(0, pitch), ease = Mathf.Clamp01(dip / 25), chestShare = Mathf.Lerp(1, .5f, ease), over = pitch * (1 - chestShare); var trunk = high.body[3] * high.neck; float baseLean = Mathf.Atan2(trunk.z, trunk.y) * Mathf.Rad2Deg; float lower = Mathf.Lerp(.30f, -.30f, Mathf.InverseLerp(8, 24, baseLean));
            chain ??= new[] { pelvis, spine[0], spine[1], spine[2], head.parent, head, left[0].parent, right[0].parent }; float st = Ease(still), hold = Mathf.Lerp(Mathf.Lerp(.60f, .25f, Mathf.InverseLerp(1.2f, 3.5f, speed)), 1, st) * w, up = A * w; if (hold <= .001f && up <= .001f) return;
            // 足と骨盤（止まって立っている時だけ）
            if (st * w > .001f && body.isHuman)
            {
                legs ??= new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot }.Select(x => body.GetBoneTransform(x)).ToArray(); float k = st * w; var turn = Quaternion.Slerp(level, aimFlat, A); Vector3 mid = transform.position, lf = legs[2].position, rf = legs[5].position; Quaternion lq = legs[2].rotation, rq = legs[5].rotation; float lift = Mathf.Sin(k * Mathf.PI) * .03f; Vector3 M(Vector3 a, Vector3 b) => Vector3.Lerp(a, b, A);
                Vector3 L = mid + turn * M(low.footL, high.footL), R = mid + turn * M(low.footR, high.footR); L.y = lf.y + lift; R.y = rf.y; var hip = mid + turn * M(low.pelvis, high.pelvis); var kl = turn * M(low.kneeL, high.kneeL); var kr = turn * M(low.kneeR, high.kneeR); hip += Vector3.down * (.045f * ease * A);
                pelvis.position = Vector3.Lerp(pelvis.position, hip, k); pelvis.rotation = Quaternion.Slerp(pelvis.rotation, turn * Quaternion.Slerp(low.body[0], high.body[0], A), k); lf = Vector3.Lerp(lf, L, k); rf = Vector3.Lerp(rf, R, k); Bone(legs, 0, lf, Vector3.Slerp(legs[1].position - legs[0].position, kl, k)); Bone(legs, 3, rf, Vector3.Slerp(legs[4].position - legs[3].position, kr, k)); legs[2].rotation = Quaternion.AngleAxis(-4 * k, Vector3.up) * lq; legs[5].rotation = Quaternion.AngleAxis(24 * k, Vector3.up) * rq;
            }
            for (int i = 1; i < 8; i++)
            {
                float share = i >= 4 ? 1 : dip > 0 ? Mathf.Lerp(i / 3f, i == 3 ? chestShare : lower * (i == 1 ? 1 : .6f), ease) : i >= 3 ? 1 : i / 3f; var b = chain[i]; bool girdle = i >= 6; var a = level * low.body[i]; var z = aimFlat * Quaternion.Euler(pitch * share, 0, 0) * high.body[i]; var q = b.rotation;
                if (girdle) { var c = chest.rotation; a = c * Quaternion.Inverse(low.body[3]) * low.body[i]; z = c * Quaternion.Inverse(high.body[3]) * high.body[i]; }
                b.rotation = Quaternion.Slerp(Quaternion.Slerp(q, a, girdle ? w : hold), z, up);
                if (i == 2 && ease > 0 && up > 0)      // 腰から胸までの傾きが 18 度を超える分は、腰を起こす
                {
                    var trunkNow = Quaternion.Inverse(aimFlat) * (chest.position - pelvis.position); float much = Mathf.Atan2(trunkNow.z, trunkNow.y) * Mathf.Rad2Deg - 18; if (much > 0) spine[0].rotation = Quaternion.AngleAxis(-much * 1.3f * ease * up, aimFlat * Vector3.right) * spine[0].rotation;
                }
                if (i == 4 || girdle) { Vector3 v = i == 4 ? low.neck : i == 6 ? low.clavL : low.clavR, t = i == 4 ? high.neck : i == 6 ? high.clavL : high.clavR; b.position = Vector3.Lerp(b.position, chest.position + chest.rotation * Vector3.Lerp(v, t, A), i == 4 ? Mathf.Max(hold, up) : w); }
                // 首で受けた分だけ銃床も動くので、右肩を付いて行かせる
                if (i == 7 && over > .01f && high.gunPos != Vector3.zero) { var side = aimFlat * Vector3.right; var arm = right[0].position - chain[4].position; b.position += Vector3.ClampMagnitude(Quaternion.AngleAxis(over, side) * arm - arm, .030f) * up; }
            }
        }

        /// <summary>止まって構えている間の足と腰。左足を半歩前、ひざを曲げ、腰を落とす。</summary>
        void Feet(float k, Quaternion level, bool hand)
        {
            if (k <= .001f || !body.isHuman) return; legs ??= new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot }.Select(x => body.GetBoneTransform(x)).ToArray(); if (legs.Any(x => x == null)) return;
            Vector3 lf = legs[2].position, rf = legs[5].position, mid = transform.position; Quaternion lq = legs[2].rotation, rq = legs[5].rotation; float lift = Mathf.Sin(k * Mathf.PI) * .03f;
            Vector3 L = mid + level * new Vector3(-FootWide, 0, FootAhead), R = mid + level * new Vector3(FootWide, 0, -FootBehind); L.y = lf.y + lift; R.y = rf.y; lf = Vector3.Lerp(lf, L, k); rf = Vector3.Lerp(rf, R, k); lq = Quaternion.AngleAxis(-4 * k, Vector3.up) * lq; rq = Quaternion.AngleAxis((hand ? 14 : 28) * k, Vector3.up) * rq;
            pelvis.position += (Vector3.down * Drop + level * Vector3.forward * .035f) * k; pelvis.rotation = Quaternion.AngleAxis(5 * k, level * Vector3.right) * Quaternion.AngleAxis((hand ? 3 : 14) * k, Vector3.up) * pelvis.rotation; Bone(legs, 0, lf, level * new Vector3(-.12f, 0, 1)); Bone(legs, 3, rf, level * new Vector3(.35f, 0, 1)); legs[2].rotation = lq; legs[5].rotation = rq;
        }
        static void Bone(Transform[] t, int i, Vector3 to, Vector3 pole)
        {
            Transform a = t[i], b = t[i + 1], c = t[i + 2]; float l1 = Vector3.Distance(a.position, b.position), l2 = Vector3.Distance(b.position, c.position); var d = to - a.position; float len = Mathf.Clamp(d.magnitude, .1f, (l1 + l2) * .999f); d.Normalize(); pole = (pole - d * Vector3.Dot(pole, d)).normalized; float cos = Mathf.Clamp((l1 * l1 + len * len - l2 * l2) / (2 * l1 * len), -1, 1);
            var knee = a.position + d * (cos * l1) + pole * (Mathf.Sqrt(1 - cos * cos) * l1); a.rotation = Quaternion.FromToRotation(b.position - a.position, knee - a.position) * a.rotation; b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + d * len - b.position) * b.rotation;
        }

        /// <summary>胸を、狙う向きから open だけ右へ開き、lean だけ前へ倒す。腰から胸の3つの骨で分ける。</summary>
        void Torso(float k, Quaternion level, float open, float lean, float bend)
        {
            var side = level * Vector3.right; spine[0].rotation = Quaternion.AngleAxis(lean * 1.15f * k, side) * spine[0].rotation;      // 腰から折って、肩を腰より前へ出す
            for (int i = 1; i < spine.Length; i++) { var now = chest.rotation * Quaternion.Inverse(chestRest); var want = level * Quaternion.Euler(lean + bend, 0, open > 15 ? 7 : 0) * Quaternion.Euler(0, open, 0);      // 長物は右肩を少し上げて銃床を迎える
                var turn = want * Quaternion.Inverse(now); spine[i].rotation = Quaternion.Slerp(Quaternion.identity, turn, k / (spine.Length - i)) * spine[i].rotation; }
        }

        /// <summary>頭を照準へ向けて少し右へ傾け、銃床が肩のくぼみに入るように、首と右の鎖骨を合わせる。</summary>
        void Settle(float k, Quaternion aimRot, Vector3 eyeLocal, Vector3 butt, float half, bool hand)
        {
            var neck = head.parent; var look = aimRot * Quaternion.Euler(hand ? 2 : 13, 0, hand ? -2 : -HeadRoll) * headRest; head.rotation = Quaternion.Slerp(head.rotation, look, k); ButtGap = 0; if (hand || half <= 0) return;
            var from = neck.rotation; var clav = right[0].parent; var clav0 = clav.rotation; Vector3 neckAt = neck.position, clavAt = clav.position;
            for (int n = 0; n < 16; n++)
            {
                var ribs = chest.rotation * Quaternion.Inverse(chestRest); var hole = right[0].position + ribs * Pocket; var gunAt = eye.position - aimRot * eyeLocal; var plate = gunAt + aimRot * butt; float up = Mathf.Clamp(Vector3.Dot(hole - plate, aimRot * Vector3.up), -half * .5f, half * .5f); var miss = hole - (plate + aimRot * Vector3.up * up); ButtGap = miss.magnitude; ButtMiss = Quaternion.Inverse(aimRot) * miss; if (ButtGap < .003f) break;
                // 頭（目）を動かせば銃も同じだけ動く。残りは鎖骨で肩を寄せる
                Turn(neck, eye.position, miss * .55f * k, from, 46); head.rotation = Quaternion.Slerp(head.rotation, look, k); Turn(clav, right[0].position, -miss * .45f * k, clav0, 24);
                // 回すだけで足りない分は、首を前と下へ、肩甲骨を上へ少しずらす
                if (n > 5) { neck.position = neckAt + Vector3.ClampMagnitude(neck.position + miss * .3f * k - neckAt, .035f); clav.position = clavAt + Vector3.ClampMagnitude(clav.position - miss * .3f * k - clavAt, .030f); }
            }
        }
        static void Turn(Transform pivot, Vector3 tip, Vector3 move, Quaternion first, float most) { var d = tip - pivot.position; pivot.rotation = Quaternion.FromToRotation(d, d + move) * pivot.rotation; float a = Quaternion.Angle(first, pivot.rotation); if (a > most) pivot.rotation = Quaternion.Slerp(first, pivot.rotation, most / a); }
        public Quaternion headRest = Quaternion.identity;

        enum Step { None, Start, One, End, Cycle }
        Step phase; float clock, aim, raise, kick, wait, free; int rounds, done; bool stop, wasFire, loadSeen;
        Animator body; Outfit outfit; Transform grip, support, sight; Vector3 supportAt; Vector3 eyeAt;

        void Awake() { body = GetComponent<Animator>(); outfit = GetComponent<Outfit>(); }

        /// <summary>込め始める。1発ずつの銃は n 発ぶん繰り返す。長さは GunMoves.Seconds(Kind, n)。</summary>
        public void Reload(int n = 1) { if (Gun == null || GunMoves.Of(Kind) == null) return; rounds = Mathf.Max(1, n); done = 0; stop = false; clock = 0; fresh = true; phase = Step.Start; if (GunMoves.Of(Kind).Start == null) phase = Step.One; body.SetBool(LoadingId, true); }
        /// <summary>1発ずつの銃で、今の1発を込めたら閉じて終える（途中で撃ちたい時）。</summary>
        public void StopAfterRound() => stop = true;
        /// <summary>すぐにやめる（武器を替えた・倒れた）。</summary>
        public void Cancel() { phase = Step.None; clock = 0; if (body != null) body.SetBool(LoadingId, false); }
        /// <summary>撃った後の、先台・遊底の操作。0.7秒。撃つ動き（Fire）の後は自動で始まるので、ふだんは呼ばなくてよい。</summary>
        public void Cycle() { if (GunMoves.Of(Kind)?.Cycle == null || Loading) return; phase = Step.Cycle; clock = 0; }

        /// <summary>動く部品の今の量（0 元の位置、1 動ききった所）。slide・bolt・pump・magazine・cylinder・barrels・port。</summary>
        public float Part(string name)
        {
            var s = GunMoves.Of(Kind); if (s == null || phase == Step.None) return 0;
            var p = Now(s); if (p != null && p.Parts.TryGetValue(name, out var c)) return GunMoves.At(c, clock);
            if (phase is Step.One && s.Start != null && s.Start.Parts.TryGetValue(name, out var a)) return a[^1].y;      // 開いた所のまま込める
            return 0;
        }

        GunMoves.Phase Now(GunMoves.Set s) => phase switch { Step.Start => s.Start, Step.One => s.One, Step.End => s.End, Step.Cycle => s.Cycle, _ => null };

        void Advance(float dt)
        {
            var s = GunMoves.Of(Kind); if (s == null || phase == Step.None) return; clock += dt;
            for (int guard = 0; guard < 4; guard++)
            {
                var p = Now(s); if (p == null || clock < p.Length) return; clock -= p.Length;
                switch (phase)
                {
                    case Step.Start: if (s.One == null) { Loaded?.Invoke(1); Finish(); return; } phase = Step.One; break;
                    case Step.One: done++; Loaded?.Invoke(done); if (done >= rounds || stop) phase = Step.End; break;
                    default: Finish(); return;
                }
            }
        }
        void Finish() { phase = Step.None; clock = 0; body.SetBool(LoadingId, false); }

        void Take(GameObject held)
        {
            var g = held != null ? held.transform : null; if (g == Gun) return; if (phase != Step.None) Cancel(); Gun = g; grip = support = sight = null; if (g == null) return;
            grip = Find(g, "grip"); support = Find(g, "support"); sight = Find(g, "eye"); if (grip == null) { Gun = null; return; }      // 銃でない物
            supportAt = support != null ? Local(support) : new Vector3(0, .02f, .33f);
            foreach (var n in Moving) { var t = Find(g, n); if (t != null && !rest.ContainsKey(t)) rest[t] = Local(t); }      // 部品の元の場所は、動く前に覚える
        }
        static readonly string[] Moving = { "slide", "magazine", "bolt", "cylinder", "pump", "port", "breech", "barrels" };
        Vector3 Local(Transform t) => Gun.InverseTransformPoint(t.position) - Gun.InverseTransformPoint(grip.position);
        static Transform Find(Transform t, string n) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (string.Equals(c.name, n, StringComparison.OrdinalIgnoreCase)) return c; return null; }

        static float Yaw(Quaternion q) { var f = q * Vector3.forward; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
        static float Ease(float t) => t * t * (3 - 2 * t);

        void LateUpdate() => Solve(Time.deltaTime);

        /// <summary>歩きながら殴る時は、骨盤が前へ傾かない分だけ拳が高く出る。腰から前へ倒して、立って殴る時と同じ高さにする。</summary>
        void Fists(float dt)
        {
            bool on = body.layerCount > FistMoves.Layer && body.GetFloat(SpeedId) > .3f && FistMoves.Now(body, out _) >= 0; lean = Mathf.MoveTowards(lean, on ? 1 : 0, dt * 7); if (lean <= 0) return; float k = Ease(lean) * FistLean; var side = transform.right;
            spine[0].rotation = Quaternion.AngleAxis(k, side) * spine[0].rotation; head.parent.rotation = Quaternion.AngleAxis(-k * .5f, side) * head.parent.rotation; head.rotation = Quaternion.AngleAxis(-k * .4f, side) * head.rotation;
        }
        const float FistLean = 14; float lean;

        /// <summary>1こま分を決める。確認用の撮影からも呼ぶ。</summary>
        public void Solve(float dt)
        {
            step = dt; if (body == null) Awake(); Take(outfit != null ? outfit.Held : null); if (Gun == null) { Weight = 0; Fists(dt); return; }
            Kind = (GunKind)body.GetInteger(WeaponKindId); if (Kind == GunKind.None) Kind = Gun.name == "pistol" ? GunKind.Pistol : GunKind.Bolt; bool hand = Kind is GunKind.Pistol or GunKind.Revolver;

            // 手がほかの動きに使われている間は離す
            bool busy = false, fire = false, load = false; for (int i = 0; i < Mathf.Min(2, body.layerCount); i++) { var a = body.GetCurrentAnimatorStateInfo(i); if (body.IsInTransition(i)) a = body.GetNextAnimatorStateInfo(i); busy |= a.IsTag("Free"); fire |= a.IsTag("Fire"); load |= a.IsTag("Load"); }
            if (fire && !wasFire) { kick = 1; wait = GunMoves.Of(Kind)?.Cycle != null ? .16f : 0; } wasFire = fire; if (wait > 0 && (wait -= dt) <= 0) Cycle(); if (busy && phase != Step.None) Cancel(); if (load && !Loading && !loadSeen) Reload(1); loadSeen = load;      // Reload の合図だけが送られた時
            bool aiming = body.GetBool(AimId) || fire; float speed = body.GetFloat(SpeedId); bool carry = hand && !aiming && phase == Step.None && speed > 3.3f;      // 拳銃を下げて走る時は、片手で振って走る
            Weight = Mathf.MoveTowards(Weight, busy ? 0 : 1, dt * 7); free = Mathf.MoveTowards(free, carry ? 1 : 0, dt * 4); aim = Mathf.MoveTowards(aim, aiming && !Loading ? 1 : 0, dt * 5.5f); raise = Mathf.MoveTowards(raise, Loading ? 1 : 0, dt * 5); kick = Mathf.MoveTowards(kick, 0, dt * 4.5f); Advance(dt);
            float w = Ease(Weight) * (1 - Ease(free)), A = Ease(aim), L = Ease(raise);

            // 体の向き。狙う時は水平、下げている時は胸に付いて動く
            float bend = Look.HasValue ? Mathf.DeltaAngle(0, Look.Value.eulerAngles.x) * A : 0; 
            var ribs = chest.rotation * Quaternion.Inverse(chestRest); float yaw = Yaw(ribs); var level = Quaternion.Euler(0, yaw - Mathf.Lerp(readyYaw, hand ? pistolYaw : longYaw, hand ? 1 : A), 0); if (hand && A < 1) level = Quaternion.Slerp(Quaternion.Euler(0, yaw, 0), level, A);
            int mine = now = grips == null ? -1 : Array.FindIndex(grips, x => x.id == Gun.name); bool posed = mine >= 0 && grips[mine].aim.on && grips[mine].ready.on; if (posed) level = Quaternion.Euler(0, transform.eulerAngles.y, 0);      // 決まった構えは、体の正面を前とする
            Quaternion aimFlat = Look.HasValue ? Quaternion.Slerp(level, Quaternion.Euler(0, Look.Value.eulerAngles.y, 0), A) : level; float body_ = A * w; stance = Mathf.MoveTowards(stance, aiming && !busy && speed < .3f && !body.GetBool(CrouchId) ? 1 : 0, dt * 4.5f);
            still = Mathf.MoveTowards(still, !busy && speed < .3f && !body.GetBool(CrouchId) ? 1 : 0, dt * 4);
            if (posed) { Stand(grips[mine].ready, grips[mine].aim, A, w, level, aimFlat, Look.HasValue ? Mathf.DeltaAngle(0, Look.Value.eulerAngles.x) : 0, speed); ribs = chest.rotation * Quaternion.Inverse(chestRest); }
            else {
            Feet(Ease(stance) * Ease(Weight), aimFlat, hand); Torso(body_, aimFlat, hand ? OpenHand : OpenLong, hand ? LeanHand : LeanLong, bend * .55f); ribs = chest.rotation * Quaternion.Inverse(chestRest); var eyeSpot = sight != null ? Local(sight) : hand ? pistolEye : longEye; if (!hand) eyeSpot.z -= EyeBack; Settle(body_, Look ?? level, eyeSpot, mine >= 0 ? grips[mine].butt : default, mine >= 0 ? grips[mine].buttHalf : 0, hand); }
            if (L > 0) { var side = level * Vector3.right; head.parent.rotation = Quaternion.AngleAxis(9 * L * w, side) * head.parent.rotation; head.rotation = Quaternion.AngleAxis(15 * L * w, side) * Quaternion.AngleAxis(6 * L * w, Vector3.up) * head.rotation; }      // 込める手元を見る
            var shoulder = right[0].position; var low = level; low = Quaternion.Slerp(low, Quaternion.Euler(0, Yaw(low), 0) * (Quaternion.Inverse(Quaternion.Euler(0, yaw, 0)) * ribs), .6f);

            // 銃の置き場所：下げる → 狙う、込める間は胸の前
            Quaternion rot; Vector3 at;
            if (posed) { var r = grips[mine].ready; rot = chest.rotation * r.gunRot; at = chest.position + chest.rotation * r.gunPos; }
            else if (hand) { rot = low * Quaternion.Euler(38, -10, 0); at = shoulder + low * new Vector3(-.135f, -.215f, .27f); } else { rot = ribs * readyRot; at = shoulder + ribs * readyPos; }
            var sightRot = Look ?? level; eyeAt = sight != null ? Local(sight) : hand ? pistolEye : longEye; if (hand && mine >= 0) eyeAt.z -= grips[mine].push; if (!hand) eyeAt.z -= EyeBack; var sightPos = eye.position - sightRot * eyeAt;
            at = Vector3.Lerp(at, sightPos, A); rot = Quaternion.Slerp(rot, sightRot, A);
            var set = GunMoves.Of(Kind); if (L > 0) { at = Vector3.Lerp(at, shoulder + low * set.Lower, L); rot = Quaternion.Slerp(rot, low * Quaternion.Euler(set.Turn.x, set.Turn.y, -set.Turn.z), L); LoadFrame = (shoulder, low); var (da, dr) = Place(set); at += low * da * L; rot = Quaternion.Slerp(rot, low * dr, L); if (!hand) at += low * new Vector3(.09f, 0, 0) * (4 * L * (1 - L)); }      // 銃床が胸を通らないよう、体の外側を回して下ろす
            if (kick > 0) { float k = kick * kick * (kick > .9f ? (1 - kick) * 10 : 1); at -= rot * Vector3.forward * (k * (hand ? .035f : .030f)); rot *= Quaternion.Euler(-k * (hand ? 9 : 3.5f), 0, 0); }

            // 拳銃は両腕を前へ伸ばす。肩を前へ出し、それでも届かない分だけ銃を手前へ戻す（手が銃から離れないように）
            if (hand && mine >= 0 && !posed && A * w > 0)
            {
                Forward(right[0], A * w); Forward(left[0], A * w); float far = 0; var g0 = grips[mine]; for (int i = 0; i < 2; i++) { var arm = i == 0 ? right : left; float len = Vector3.Distance(arm[0].position, arm[1].position) + Vector3.Distance(arm[1].position, arm[2].position); far = Mathf.Max(far, Vector3.Distance(arm[0].position, at + rot * (i == 0 ? g0.right.pos : g0.left.pos)) - len * .985f); } if (far > 0) at -= rot * Vector3.forward * (far * 1.15f * A);
            }

            // 手を離している間は、持っている手に付いて動く
            var hr = hand ? pistolRight : longRight; var hl = hand ? pistolLeft : longLeft; int own = grips == null ? -1 : Array.FindIndex(grips, x => x.id == Gun.name); Quaternion[] safe = null; if (own >= 0) { var q = grips[own]; hr = q.right; hl = q.left; if (!hand) hl.pos -= supportAt; safe = q.safe; } else hr = Rake(hr, hand);
            Quaternion fr; Vector3 fa; if (hand) { fr = right[2].rotation * Quaternion.Inverse(hr.rot); fa = right[2].position - fr * hr.pos; } else { fr = left[2].rotation * Quaternion.Inverse(hl.rot); fa = left[2].position - fr * (hl.pos + supportAt); }
            var gr = Quaternion.Slerp(fr, rot, w); var gp = Vector3.Lerp(fa, at, w);

            // 両手
            var phaseNow = set != null ? Now(set) : null; float missR, missL;
            var (rp, rr, rc) = Goal(phaseNow?.Right, true, hr, Vector3.zero, gp, gr, level); var rs = mix; var (lp, lr, lc) = Goal(phaseNow?.Left, false, hl, hand ? Vector3.zero : supportAt + Shift("pump"), gp, gr, level); var ls = mix;
            float wr = w, wl = w * (hand && !Loading && body.GetInteger(TorchId) == 2 ? 0 : 1); float open = hand ? A : 0; Vector3? er = null, el = null; if (posed) { er = chest.rotation * Vector3.Slerp(grips[mine].ready.elbowR, grips[mine].aim.elbowR, A); el = chest.rotation * Vector3.Slerp(grips[mine].ready.elbowL, grips[mine].aim.elbowL, A); } float kr = 1 - L, kl = 1 - L; Vector3 Elbow(in Mix m, Transform[] arm, Vector3 wrist) => wrist - gr * m.fore.normalized * Vector3.Distance(arm[1].position, arm[2].position) - arm[0].position; if (rs.f > .001f) { er = er.HasValue ? Vector3.Slerp(er.Value, Elbow(rs, right, rp).normalized, rs.f) : Elbow(rs, right, rp).normalized; kr = Mathf.Max(kr, rs.f); } if (ls.f > .001f) { el = el.HasValue ? Vector3.Slerp(el.Value, Elbow(ls, left, lp).normalized, ls.f) : Elbow(ls, left, lp).normalized; kl = Mathf.Max(kl, ls.f); }
            missR = Reach(right, rp, rr, wr, hand ? A : A * 1.5f, er, kr, L, ElbowDrop(Kind));      // 長物の右ひじは下〜外へ張る
            missL = Reach(left, lp, lr, wl, open, el, kl, L, ElbowDrop(Kind)); Miss = new Vector2(missR, missL);
            Curl(rightFingers, hr.fingers, openRight.fingers, rc, hand ? Ease(Weight) : w, !aiming, safe); Curl(leftFingers, hl.fingers, openLeft.fingers, lc, wl, false); Pinch(rightFingers, rs, wr); Pinch(leftFingers, ls, wl);
            Gun.rotation = gr; Gun.position += gp - grip.position; Carry(gr); Round();
        }

        /// <summary>込める間の、右肩の位置と体の向き。確認用。</summary>
        public (Vector3, Quaternion) LoadFrame { get; private set; }
        struct Mix { public Quaternion[] a, b; public float u, f; public Vector3 fore; }
        Mix mix;
        bool Form(string id, out Shape s) { s = default; if (now < 0 || grips[now].shapes == null) return false; foreach (var x in grips[now].shapes) if (x.id == id) { s = x; return true; } return false; }
        /// <summary>部品が動いた分だけ、手の形も動かす。</summary>
        Vector3 Follow(in Shape s) => string.IsNullOrEmpty(s.part) ? Vector3.zero : Shift(s.part) - GunMoves.Travel[s.part] * s.amount;

        /// <summary>今の段の、銃の置き方（いつもの置き方からのずれと、向き）。左右の時刻表のうち、形を使っている方に合わせる。</summary>
        (Vector3, Quaternion) Place(GunMoves.Set set)
        {
            var home = Quaternion.Euler(set.Turn.x, set.Turn.y, -set.Turn.z); (Vector3, Quaternion) rest_ = Form("hold", out var hs) ? (hs.gunAt - set.Lower, hs.gunRot) : (Vector3.zero, home); var d = rest_.Item1; var q = rest_.Item2; var p = Now(set); if (p == null) return (placed, turned);
            foreach (var keys in new[] { p.Left, p.Right })
            {
                if (keys == null) continue; bool any = false; foreach (var k in keys) any |= k.Shape != null && k.At != "belt"; if (!any) continue;
                // 形を使っていない間と腰に手がある間は、いちばん近い段の置き方のまま
                (Vector3, Quaternion) One(in GunMoves.Key k) { int best = -1; float far = 9; for (int i = 0; i < keys.Length; i++) if (keys[i].Shape != null && keys[i].At != "belt" && Mathf.Abs(keys[i].T - k.T) < far) { far = Mathf.Abs(keys[i].T - k.T); best = i; } if (k.At == "hold") return rest_; return best >= 0 && Form(keys[best].Shape, out var s) ? (s.gunAt - set.Lower, s.gunRot) : (Vector3.zero, home); }
                 var r = One(keys[^1]); if (clock <= keys[0].T) r = One(keys[0]);
                else for (int i = 1; i < keys.Length; i++) if (clock <= keys[i].T) { var a = One(keys[i - 1]); var b = One(keys[i]); float u = Ease(Mathf.InverseLerp(keys[i - 1].T, keys[i].T, clock)); r = (Vector3.Lerp(a.Item1, b.Item1, u), Quaternion.Slerp(a.Item2, b.Item2, u)); break; }
                d += r.Item1 - rest_.Item1; q = r.Item2 * Quaternion.Inverse(rest_.Item2) * q;
            }
            if (fresh) { fresh = false; placed = d; placeSpeed = Vector3.zero; turned = q; return (d, q); }      // 下ろし始めは、最初の段の置き方へまっすぐ向かう
            placed = Vector3.SmoothDamp(placed, d, ref placeSpeed, .035f, 9, Mathf.Max(step, 1e-4f)); turned = Quaternion.Slerp(turned, q, 1 - Mathf.Exp(-step * 28)); return (placed, turned);
        }
        Vector3 placed, placeSpeed; Quaternion turned = Quaternion.identity; float step; bool fresh;

        static void Pinch(Transform[] f, in Mix m, float w)
        {
            if (f == null || w <= 0 || m.a == null && m.b == null) return; for (int i = 0; i < f.Length; i++) { if (f[i] == null) continue; var q = f[i].localRotation; var r = m.a != null && m.b != null ? Quaternion.Slerp(m.a[i], m.b[i], m.u) : m.a != null ? Quaternion.Slerp(q, m.a[i], 1 - m.u) : Quaternion.Slerp(q, m.b[i], m.u); f[i].localRotation = Quaternion.Slerp(q, r, w); }
        }

        GameObject round; GameObject roundOf;
        /// <summary>つまんだ弾を見せる。込めたら消す。</summary>
        void Round()
        {
            var want = Kind == GunKind.Bolt ? rifleRound : Kind == GunKind.Revolver ? revolverRound : null; bool on = want != null && phase == Step.One && GunMoves.Pinching(Kind, clock) && Form("round", out _); if (!on) { if (round != null) round.SetActive(false); return; }
            Form("round", out var s); if (round == null || roundOf != want) { if (round != null) { if (Application.isPlaying) Destroy(round); else DestroyImmediate(round); } round = Instantiate(want, Gun.parent); round.name = "round_in_hand"; roundOf = want; foreach (var t in round.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Gun.gameObject.layer; }
            round.SetActive(true); var hand = Kind == GunKind.Bolt ? right[2] : left[2]; var back = Quaternion.Inverse(s.rot); round.transform.SetPositionAndRotation(hand.position + hand.rotation * (back * (s.item - s.pos)), hand.rotation * back);
        }

        GameObject spare; Transform spareOf; int now = -1;
        /// <summary>銃から外れている間の弾倉を、左手の中に見せる。銃の側の弾倉は、その間は隠れている（GunParts）。</summary>
        void Carry(Quaternion gr)
        {
            bool on = phase == Step.Start && GunMoves.Carrying(Kind, clock); if (!on) { if (spare != null) spare.SetActive(false); return; }
            var mag = Find(Gun, "magazine"); if (mag == null) return; if (spare == null || spareOf != mag) { if (spare != null) { if (Application.isPlaying) Destroy(spare); else DestroyImmediate(spare); } spare = new GameObject("spare_magazine"); spareOf = mag; spare.transform.SetParent(Gun.parent, false); foreach (var m in mag.GetComponentsInChildren<MeshFilter>(true)) { var c = new GameObject("part") { layer = Gun.gameObject.layer }; c.transform.SetParent(spare.transform, false); c.transform.localPosition = mag.InverseTransformPoint(m.transform.position); c.transform.localRotation = Quaternion.Inverse(mag.rotation) * m.transform.rotation; c.AddComponent<MeshFilter>().sharedMesh = m.sharedMesh; c.AddComponent<MeshRenderer>().sharedMaterials = m.GetComponent<MeshRenderer>().sharedMaterials; } spare.transform.localScale = Vector3.one; var s = mag.lossyScale; var q = spare.transform.lossyScale; spare.transform.localScale = new Vector3(s.x / q.x, s.y / q.y, s.z / q.z); }
            spare.SetActive(true); var hand = left[2]; if (Form("mag", out var ms)) { var back = Quaternion.Inverse(ms.rot); spare.transform.SetPositionAndRotation(hand.position + hand.rotation * (back * (Spot("magazine") + GunMoves.Travel["magazine"] - ms.pos)), hand.rotation * back * (Quaternion.Inverse(Gun.rotation) * mag.rotation)); return; } var frame = hand.rotation * leftPalmRot; spare.transform.SetPositionAndRotation(hand.position + hand.rotation * leftPalm - frame * GunMoves.MagazineHand(Kind), frame * Quaternion.Inverse(gr) * mag.rotation);
        }
        void OnDisable() { if (spare != null) spare.SetActive(false); if (round != null) round.SetActive(false); }

        /// <summary>鎖骨を回して、肩を約3cm前へ出す。</summary>
        void Forward(Transform upper, float k) { var c = upper.parent; if (c == null || c == chest) return; var d = upper.position - c.position; float turn = Mathf.Asin(Mathf.Clamp(.030f / Mathf.Max(.05f, d.magnitude), 0, .5f)) * Mathf.Rad2Deg; c.rotation = Quaternion.AngleAxis(turn * k * (Vector3.Dot(d, transform.right) > 0 ? -1 : 1), Vector3.up) * c.rotation; }

        /// <summary>grip の目印が傾いていればそれに、無ければ銃の種類に合わせて、右手を握りの角度へ回す。</summary>
        Hold Rake(Hold h, bool hand)
        {
            if (hand) return h; var up = Quaternion.Inverse(Gun.rotation) * grip.up; float tilt = Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg; if (Mathf.Abs(tilt) < 1) tilt = Kind == GunKind.Magazine ? 18 : 38;
            var q = Quaternion.Euler(tilt - 38, 0, 0); h.pos = q * h.pos; h.rot = q * h.rot; return h;
        }

        Vector3 Shift(string part) => GunMoves.Travel.TryGetValue(part, out var v) ? v * Part(part) : Vector3.zero;

        /// <summary>部品の場所（銃から見た位置）。目印が無ければ、種類ごとの普通の場所を使う。</summary>
        Vector3 Spot(string n)
        {
            if (n == "bolt" && Kind == GunKind.Bolt && now >= 0 && grips[now].knob != Vector3.zero) return grips[now].knob; var t = Find(Gun, n); if (t == null) return n switch { "slide" => new Vector3(0, .055f, -.01f), "magazine" => new Vector3(0, Kind == GunKind.Pistol ? -.05f : -.01f, Kind == GunKind.Pistol ? -.01f : .15f), "bolt" => new Vector3(.045f, .055f, .05f), "cylinder" => new Vector3(0, .035f, .065f), "port" => new Vector3(0, .01f, .15f), "breech" => new Vector3(0, .05f, .12f), "pump" => supportAt, _ => supportAt };
            if (!rest.TryGetValue(t, out var p)) rest[t] = p = Local(t); return p;
        }
        readonly System.Collections.Generic.Dictionary<Transform, Vector3> rest = new();

        (Vector3, Quaternion, float) Goal(GunMoves.Key[] keys, bool isRight, Hold h, Vector3 from, Vector3 gp, Quaternion gr, Quaternion level)
        {
            (Vector3 p, Quaternion q, float c) One(GunMoves.Key k)
            {
                if (k.Shape != null && k.At != "belt" && Form(k.Shape, out var sh)) return (gp + gr * (sh.pos + Follow(sh) + k.Off), gr * sh.rot, .6f);
                if (k.At == "hold")
                {
                    var o = from; var turn = Quaternion.identity; float b = Part("barrels"); if (b > 0 && !isRight) { var pivot = Spot("barrels"); turn = Quaternion.Euler(GunMoves.BarrelDrop * b, 0, 0); o = pivot + turn * (from - pivot); }      // 折れた銃身に手を添えたまま下げる
                    return (gp + gr * (o + turn * h.pos), gr * turn * h.rot, -1);
                }
                bool belt = k.At == "belt"; var palm = isRight ? rightPalm : leftPalm; var palmRot = isRight ? rightPalmRot : leftPalmRot; Quaternion q;
                Vector3 at; if (belt) { q = level * Quaternion.Euler(isRight ? 95 : 60, 0, isRight ? 0 : -60); at = pelvis.position + level * (new Vector3(isRight ? .20f : -.20f, .07f, .12f) + k.Off); } else { q = gr * Quaternion.Euler(0, 0, k.Roll); at = gp + gr * (Spot(k.At) + Shift(k.At) + k.Off); }
                if (belt && k.Shape != null && Form("belt", out var bs)) { q = level * bs.rot; return (at + level * bs.gunAt - q * palm, q, .6f); }
                q *= Quaternion.Inverse(palmRot); return (at - q * palm, q, k.Curl);
            }
            mix = default; if (keys == null) return One(new GunMoves.Key(0, "hold"));
            (Quaternion[], Vector3, float) F(in GunMoves.Key k) { if (k.Shape == null || !Form(k.Shape, out var s)) return (null, Vector3.zero, 0); return (s.fingers, k.At == "belt" ? Quaternion.Inverse(gr) * (level * s.fore) : s.fore, 1); }
            if (clock <= keys[0].T) { var f0 = F(keys[0]); mix = new Mix { a = f0.Item1, fore = f0.Item2, f = f0.Item3 }; return One(keys[0]); } for (int i = 1; i < keys.Length; i++) if (clock <= keys[i].T)
            {
                var a = One(keys[i - 1]); var b = One(keys[i]); float u = Ease(Mathf.InverseLerp(keys[i - 1].T, keys[i].T, clock)); var fa = F(keys[i - 1]); var fb = F(keys[i]); mix = new Mix { a = fa.Item1, b = fb.Item1, u = u, f = Mathf.Lerp(fa.Item3, fb.Item3, u), fore = fa.Item1 == null ? fb.Item2 : fb.Item1 == null ? fa.Item2 : Vector3.Slerp(fa.Item2, fb.Item2, u) }; var way = Vector3.Lerp(a.p, b.p, u);
                if (isRight && Kind == GunKind.Bolt && (keys[i - 1].At == "belt") != (keys[i].At == "belt"))
                {
                    // 腰と装填口の間は、銃の右を先に上がってから上へかぶせる（銃床を突き抜けないように）
                    bool up = keys[i - 1].At == "belt"; float s = up ? u : 1 - u; var back = Quaternion.Inverse(gr); Vector3 lowAt = back * ((up ? a.p : b.p) - gp), top = back * ((up ? b.p : a.p) - gp);
                    way = gp + gr * new Vector3(Mathf.Lerp(lowAt.x, top.x, Ease(Mathf.Clamp01((s - .35f) / .65f))) + .30f * s * (1 - s), Mathf.Lerp(lowAt.y, top.y, Ease(Mathf.Clamp01(s / .9f))) + .16f * s * s * (1 - s), Mathf.Lerp(lowAt.z, top.z, s));
                }
                else if ((keys[i - 1].At == "belt") != (keys[i].At == "belt")) way += level * Vector3.right * ((isRight ? .06f : -.06f) * 4 * u * (1 - u));      // 前腕が上着の脇をこすらないよう、少し外を回す
                return (way, Quaternion.Slerp(a.q, b.q, u), a.c < 0 && b.c < 0 ? -1 : Mathf.Lerp(a.c < 0 ? 1 : a.c, b.c < 0 ? 1 : b.c, u));
            }
            { var fe = F(keys[^1]); mix = new Mix { a = fe.Item1, fore = fe.Item2, f = fe.Item3 }; } return One(keys[^1]);
        }

        /// <summary>肩・ひじ・手首の3点で手を目標へ。ひじの向きは元の動きに合わせ、手首のねじれの半分を前腕に逃がす。</summary>
        static float Reach(Transform[] arm, Vector3 to, Quaternion turn, float w, float open = 0, Vector3? want = null, float keep = 0, float under = 0, float drop = 0)
        {
            if (w <= .001f) return 0; Transform a = arm[0], b = arm[1], c = arm[2]; to = Vector3.Lerp(c.position, to, w); turn = Quaternion.Slerp(c.rotation, turn, w);
            float l1 = Vector3.Distance(a.position, b.position), l2 = Vector3.Distance(b.position, c.position); var d = to - a.position; float full = d.magnitude, len = Mathf.Clamp(full, Mathf.Abs(l1 - l2) + .01f, (l1 + l2) * .998f); d = d.normalized;
            // 外から来る手でひじが体に入らないよう、ひじは下と外へ
            var pole = b.position - a.position; pole -= d * Vector3.Dot(pole, d); var fall = Vector3.down * Mathf.LerpUnclamped(1, .65f, open); float outward = Mathf.Sign(a.root.InverseTransformPoint(a.position).x); fall += a.root.right * (outward * Mathf.LerpUnclamped(.40f, .80f, open)); pole = Vector3.Slerp(pole.normalized, (fall - d * Vector3.Dot(fall, d)).normalized, Mathf.Lerp(.92f, 1, open) * w);      // ひじは下と外へ逃がし、手首が折れないようにする
            if (want.HasValue) { var p = want.Value; p = (p - d * Vector3.Dot(p, d)).normalized; pole = Vector3.Slerp(pole, p, keep * w); }      // 決まった構えのひじの向き
            pole = (pole - d * Vector3.Dot(pole, d)).normalized;
            float cos = Mathf.Clamp((l1 * l1 + len * len - l2 * l2) / (2 * l1 * len), -1, 1); var elbow = a.position + d * (cos * l1) + pole * (Mathf.Sqrt(1 - cos * cos) * l1);
            if (under > 0) { float r = Mathf.Sqrt(1 - cos * cos) * l1; var mid = a.position + d * (cos * l1); elbow = mid + Vector3.Slerp(pole, Clear(mid, d, r, pole, a.position, drop, a.root.right * outward), under * w) * r; }
            var bind = Quaternion.Inverse(b.rotation) * c.rotation; a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation; b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + d * len - b.position) * b.rotation;
            var axis = (c.position - b.position).normalized; var rel = turn * Quaternion.Inverse(b.rotation * bind); rel.ToAngleAxis(out float ang, out var ax); if (ang > 180) ang -= 360; b.rotation = Quaternion.AngleAxis(Mathf.Clamp(ang * Vector3.Dot(ax, axis), -120, 120) * .5f, axis) * b.rotation;
            c.rotation = turn; return Mathf.Max(0, full - len);
        }

        /// <summary>込める間、ひじを肩よりどれだけ下に保つか。</summary>
        public static float ElbowDrop(GunKind k) => k == GunKind.Revolver ? .13f : k == GunKind.Bolt ? .01f : .06f;
        /// <summary>ひじが top より上へ行かない向き。肩と手首を結ぶ線のまわりで、いちばん近い所まで下げる。</summary>
        public static Vector3 Clear(Vector3 mid, Vector3 d, float r, Vector3 pole, Vector3 shoulder, float drop, Vector3 outward)
        {
            pole = Under(mid, d, r, pole, Vector3.up, shoulder.y - drop, outward);
            // 胴の横では、ひじを肩の付け根より外に置く。体の前へ十分に出ていれば、内へ寄ってよい
            float ahead = Vector3.Dot(mid + pole * r - shoulder, Vector3.Cross(outward, Vector3.up) * Mathf.Sign(Vector3.Dot(Vector3.Cross(outward, Vector3.up), d))); float inside = Mathf.SmoothStep(.005f, .22f, Mathf.InverseLerp(.15f, .27f, ahead));
            return Under(mid, d, r, pole, -outward, Vector3.Dot(shoulder, -outward) + inside, Vector3.down);
        }
        /// <summary>axis の向きに top を越えない、いちばん近いひじの向き。</summary>
        static Vector3 Under(Vector3 mid, Vector3 d, float r, Vector3 pole, Vector3 axis, float top, Vector3 outward)
        {
            var u = axis - d * Vector3.Dot(axis, d); float m = u.magnitude; if (m < .05f || r < .01f) return pole; u /= m; float most = (top - Vector3.Dot(mid, axis)) / (r * m), c = Vector3.Dot(pole, u); if (c <= most) return pole; c = Mathf.Clamp(most, -1, 1); var v = Vector3.Cross(d, u); float side = Vector3.Dot(pole, v) + .35f * Vector3.Dot(outward, v) >= 0 ? 1 : -1; return u * c + v * (side * Mathf.Sqrt(1 - c * c));
        }

        /// <summary>指。c が負なら持ち方のまま、そうでなければ開いた手との間。構えていない時は、人差し指を引き金から外して伸ばす。</summary>
        static void Curl(Transform[] f, Quaternion[] shut, Quaternion[] open, float c, float w, bool safe, Quaternion[] idle = null)
        {
            if (f == null || shut == null || open == null || w <= 0) return; for (int i = 0; i < f.Length; i++) { if (f[i] == null) continue; float k = c < 0 ? (safe && i is >= 3 and < 6 ? .35f : 1) : c; f[i].localRotation = Quaternion.Slerp(f[i].localRotation, safe && c < 0 && idle != null && i is >= 3 and < 6 ? idle[i - 3] : Quaternion.Slerp(open[i], shut[i], k), w); }
        }
    }
}
