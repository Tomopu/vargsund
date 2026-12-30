using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.Characters;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.App
{
    /// <summary>主人公の動き。仕組みの値を Animator に渡すだけで、遊びの結果は変えない。</summary>
    public sealed class SurvivorMotion : MonoBehaviour
    {
        // AnimationSetup.cs の Weapon の番号
        public const int Bare = 0, OneHand = 1, TwoHands = 2, Pistol = 3, Rifle = 4;
        static readonly int Speed = Animator.StringToHash("Speed"), Crouch = Animator.StringToHash("Crouch"), Aim = Animator.StringToHash("Aim"), Weapon = Animator.StringToHash("Weapon"),
            Attack = Animator.StringToHash("Attack"), Hit = Animator.StringToHash("Hit"), Fire = Animator.StringToHash("Fire"), Reload = Animator.StringToHash("Reload"), Die = Animator.StringToHash("Die"), Revive = Animator.StringToHash("Revive"),
            Drink = Animator.StringToHash("Drink"), Bandage = Animator.StringToHash("Bandage"), PickUp = Animator.StringToHash("PickUp"), Vault = Animator.StringToHash("Vault"), StepUp = Animator.StringToHash("StepUp"), Leap = Animator.StringToHash("Jump"), InAir = Animator.StringToHash("Airborne");
        bool leaps;      // 跳ぶ動きが Animator に入っているか

        Animator body; WorldRun run; GameSession game; Outfit outfit; GunHands hands; bool reloading, fallen; float over;
        static readonly int Rate = Animator.StringToHash("Rate"), KindOf = Animator.StringToHash("WeaponKind");
        // 各動きの本来の速さ（m/s）と1周の秒数。Animations/clips.json と同じ値
        static readonly (float speed, float sec)[] Upright = { (1.05f, 1.20f), (1.55f, 1.07f), (2.99f, 0.73f), (6.05f, 0.60f) }, Low = { (0.85f, 1.47f) };
        GroundFit ground;
        Transform look; Transform[] spine, toes; readonly bool[] raised = new bool[2]; float facing, turnSpeed, twist, face, toeRest; bool backward;

        public void Bind(WorldRun r)
        {
            run = r; game = r.Game; body = GetComponentInChildren<Animator>(); outfit = GetComponentInChildren<Outfit>(); hands = GetComponentInChildren<GunHands>();
            if (body == null) { enabled = false; return; }
            body.applyRootMotion = false; leaps = body.parameters.Any(q => q.nameHash == Leap) && body.parameters.Any(q => q.nameHash == InAir);
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;      // 足音を骨の動きから鳴らすので、映っていない時も動かす
            look = body.transform; facing = game.Player.transform.eulerAngles.y;
            spine = new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }.Select(b => body.GetBoneTransform(b)).Where(t => t != null).ToArray();
            toes = new[] { body.GetBoneTransform(HumanBodyBones.LeftToes), body.GetBoneTransform(HumanBodyBones.RightToes) };
            if (toes[0] != null && toes[1] != null) { toeRest = Mathf.Min(toes[0].position.y, toes[1].position.y) - look.position.y; game.Player.StepsFromBody = true; }
            game.Fired += OnFired; game.Hurt += OnHurt; game.Died += OnDied; game.Began += OnBegan; game.Player.Placed += OnPlaced; game.Using.Began += OnUse; game.Player.Vaulted += OnVault; game.Player.Jumped += OnJump; run.Loot.Picked += OnPicked; game.Staged += OnStaged; game.Contact = Landed;
            if (hands != null) (hands.GetComponent<GunParts>() ?? hands.gameObject.AddComponent<GunParts>()).Bind(game, hands);
        }

        void OnDestroy()
        {
            if (game == null) return;
            game.Fired -= OnFired; game.Hurt -= OnHurt; game.Died -= OnDied; game.Began -= OnBegan; game.Player.Placed -= OnPlaced; game.Using.Began -= OnUse; game.Player.Vaulted -= OnVault; game.Player.Jumped -= OnJump; run.Loot.Picked -= OnPicked; game.Staged -= OnStaged; if (game.Contact == Landed) game.Contact = null;
        }

        void OnFired(TriggerResult r) { face = 0.9f; if (r == TriggerResult.Shot) body.SetTrigger(Fire); else if (r == TriggerResult.Swing) { body.SetTrigger(Attack); punch = FistMoves.Now(body, out punchAt); fresh = false; } }

        int punch = -1; float punchAt; bool fresh;
        /// <summary>今度の1発の拳が届いたか。前の1発の終わりを、次の当たりと取り違えない。</summary>
        bool Landed() { int i = FistMoves.Now(body, out float t); if (i < 0) return false; if (i != punch || t < punchAt - 0.05f) fresh = true; punch = i; punchAt = t; return fresh && t >= FistMoves.All[i].Hit; }
        void OnUse(ItemStack s) => body.SetTrigger(s.Type.UseSound is "med_bandage" or "med_splint" or "med_injection" or "med_disinfect" ? Bandage : Drink);
        void OnPicked(ItemStack _) { if (game.Player.PlanarSpeed < 0.4f) body.SetTrigger(PickUp); }       // 歩きながらだと足が滑る
        void OnVault(bool over) { body.SetTrigger(over ? Vault : StepUp); facing = game.Player.transform.eulerAngles.y; }
        void OnJump() { if (leaps) body.SetTrigger(Leap); }
        void OnHurt() => body.SetTrigger(Hit);
        void OnDied(LifeRecord _) { fallen = true; body.ResetTrigger(Revive); body.SetTrigger(Die); ground.Begin(look, game.Player.transform.position); }
        void OnPlaced() { facing = game.Player.transform.eulerAngles.y; turnSpeed = 0; }
        void OnBegan(Life _) { ground.Stop(); look.localPosition = Vector3.zero; facing = game.Player.transform.eulerAngles.y; turnSpeed = twist = face = 0; backward = false; body.ResetTrigger(Die); if (fallen) body.SetTrigger(Revive); fallen = false; }       // 倒れていない時に送ると合図が残り、次に倒れた瞬間に立ち上がる

        /// <summary>銃の込め方。手の動きと部品の動きを選ぶ。</summary>
        public static GunKind Hold(ItemStack held) => held == null || held.Type.Kind != ItemKind.Gun ? GunKind.None : held.Type.Action switch
        { GunAction.Revolver => GunKind.Revolver, GunAction.Pump => GunKind.Pump, GunAction.Break => GunKind.Double, GunAction.Auto or GunAction.BoltMagazine => GunKind.Magazine, GunAction.Bolt => GunKind.Bolt, _ => GunKind.Pistol };

        /// <summary>込める手を、弾が入る時刻に合わせて始める。1発ずつの銃は残りの数だけ繰り返し、切り上げたら閉じる。</summary>
        void OnStaged(int stage)
        {
            if (hands == null) return; var h = game.Life.Pack.Held; if (h == null) return;
            if (stage == 3) { hands.StopAfterRound(); return; }
            if (!hands.Loading) { body.SetInteger(KindOf, (int)Hold(h)); hands.Reload(h.Type.OneByOne ? Mathf.Max(1, Mathf.Min(h.Type.Magazine - h.Loaded, game.Life.Pack.CountOf(h.Type.AmmoId))) : 1); }
        }

        public static int Kind(ItemStack held)
        {
            if (held == null) return Bare;
            if (held.Type.Kind == ItemKind.Gun) return held.Type.Size > 2 ? Rifle : Pistol;
            return held.Id == "bat" ? TwoHands : OneHand;
        }

        /// <summary>動き1周で進む距離と秒数を混ぜて、その速さで実際に足が進む量を出す。</summary>
        static float Natural((float speed, float sec)[] set, float v)
        {
            if (v <= set[0].speed) return set[0].speed;
            for (int i = 1; i < set.Length; i++)
                if (v <= set[i].speed)
                {
                    var (a, b) = (set[i - 1], set[i]); float t = (v - a.speed) / (b.speed - a.speed);
                    return Mathf.Lerp(a.speed * a.sec, b.speed * b.sec, t) / Mathf.Lerp(a.sec, b.sec, t);
                }
            return set[set.Length - 1].speed;
        }

        /// <summary>
        /// 体を進む方へ向け、足の運びを実際の速さに合わせる。構えている間と攻撃の直後は、上半身だけ画面の正面を向く。
        /// 止まっている間は、見回しても足もとを回さない。
        /// </summary>
        void Walk(float dt)
        {
            var p = game.Player; float v = p.PlanarSpeed, ahead = p.transform.eulerAngles.y; bool moving = v > 0.25f;
            face -= dt; bool front = run.Aiming || face > 0; float target = facing;
            if (moving)
            {
                float way = Mathf.Atan2(p.PlanarVelocity.x, p.PlanarVelocity.z) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(ahead, way);
                backward = front && Mathf.Abs(off) > (backward ? 85 : 100);
                target = backward ? way + 180 : way;
            }
            else { backward = false; if (front) target = ahead; }
            facing = Mathf.SmoothDampAngle(facing, target, ref turnSpeed, 0.09f, 900, dt);
            look.rotation = Quaternion.Euler(0, facing, 0);

            twist = Mathf.MoveTowards(twist, front ? 1 : 0, dt * 6);
            if (twist > 0 && spine.Length > 0)
            {
                float turn = Mathf.Clamp(Mathf.DeltaAngle(facing, ahead), -95, 95) * twist / spine.Length;
                foreach (var s in spine) s.rotation = Quaternion.AngleAxis(turn, Vector3.up) * s.rotation;
            }

            var set = p.Crouching ? Low : Upright;
            if (p.Vaulting) moving = false; if (leaps) body.SetBool(InAir, p.Airborne);
            float pace = moving ? Mathf.Clamp(v, set[0].speed, set[set.Length - 1].speed) : 0;
            body.SetFloat(Speed, pace, 0.08f, dt);
            float shown = body.GetFloat(Speed);
            float rate = !moving ? 1 : shown < set[0].speed * 0.98f ? v / set[0].speed : v / Natural(set, shown);
            body.SetFloat(Rate, Mathf.Clamp(rate, 0.45f, 1.7f) * (backward ? -1 : 1));

            if (!p.StepsFromBody) return;
            for (int i = 0; i < 2; i++)
            {
                float h = toes[i].position.y - look.position.y - toeRest;
                if (h > 0.05f) raised[i] = true;
                else if (raised[i] && h < 0.025f) { raised[i] = false; if (moving) p.FootDown(); }
            }
        }

        void LateUpdate()
        {
            if (game == null) return;
            if (game.Life == null) { ground.Tick(look, body.GetBoneTransform(HumanBodyBones.Hips), Time.deltaTime); return; }
            Walk(Time.deltaTime);
            body.SetBool(Crouch, game.Player.Crouching);
            body.SetBool(Aim, run.Aiming);
            body.SetInteger(Weapon, Kind(game.Life.Pack.Held)); body.SetInteger(KindOf, (int)Hold(game.Life.Pack.Held));
            if (outfit != null) { outfit.Stowed = game.Player.Vaulting; outfit.Show(game.Life.Pack); }           // 変わった時だけ付け替わる
            bool now = game.Weapon.Reloading > 0;
            if (now && !reloading) body.SetTrigger(Reload);
            reloading = now;
            over = hands != null && hands.Loading && !now ? over + Time.deltaTime : 0; if (over > 0.2f) hands.Cancel();      // 途中でやめた時
        }
    }

    /// <summary>感染者の動き。State は InfectedState の番号と同じ。</summary>
    public sealed class InfectedMotion : MonoBehaviour
    {
        static readonly int Speed = Animator.StringToHash("Speed"), State = Animator.StringToHash("State"), Variant = Animator.StringToHash("Variant"), Hit = Animator.StringToHash("Hit"), HitPart = Animator.StringToHash("HitPart"), DeathKind = Animator.StringToHash("DeathKind"), Pound = Animator.StringToHash("Pound"), PoundKind = Animator.StringToHash("PoundKind"), Idle = Animator.StringToHash("Idle"), Phase = Animator.StringToHash("Phase"), Die = Animator.StringToHash("Die");
        static readonly int Rate = Animator.StringToHash("Rate");
        int variant; float bend, sink; bool stood;
        /// <summary>足の運びを移動の速さに合わせる倍率。測った値は docs/CHARACTERS.md。</summary>
        static float Pace(InfectedState s, int variant) => s switch { InfectedState.Chase => 1.01f, InfectedState.Search => variant == 0 ? 1.05f : 1.16f, InfectedState.Attack or InfectedState.Suspicious => 1, _ => variant == 0 ? 1.24f : 0.96f };

        /// <summary>立ち姿。しゃがんで食べる姿と、急に顔を上げる姿は時々だけ。</summary>
        static int Pose() { float r = Random.value; return r < 0.36f ? 0 : r < 0.68f ? 1 : r < 0.84f ? 2 : 3; }

        Animator body; InfectedActor actor; NavMeshAgent agent; GroundFit ground; Transform hips; float health; bool dead;

        void Start()
        {
            actor = GetComponentInParent<InfectedActor>(); agent = GetComponentInParent<NavMeshAgent>(); body = GetComponentInChildren<Animator>();
            if (actor == null || body == null) { enabled = false; return; }
            body.applyRootMotion = false;
            body.cullingMode = AnimatorCullingMode.CullUpdateTransforms;     // 見えない個体は骨を動かさない
            variant = Random.Range(0, 2); body.SetInteger(Variant, variant); body.SetFloat(Phase, Random.value); body.SetInteger(Idle, Pose());
            body.Update(Random.value * 2);                                   // 全員の歩調がそろわないようにずらす
            health = actor.Mind.Health; actor.PoundBegan += _ => { if (body == null) return; body.SetInteger(PoundKind, Random.value < 0.7f ? 0 : 1); body.SetTrigger(Pound); };
        }

        void LateUpdate()
        {
            if (dead) { ground.Move(actor.transform.position); ground.Tick(body.transform, hips, Time.deltaTime); return; }
            if (actor.Mind.State == InfectedState.Dead) { dead = true; body.SetInteger(DeathKind, actor.DeathKind); body.SetTrigger(Die); hips = body.GetBoneTransform(HumanBodyBones.Hips); ground.Begin(body.transform, actor.transform.position); return; }
            body.SetInteger(State, (int)actor.Mind.State); body.SetFloat(Rate, Pace(actor.Mind.State, variant));
            // 曲がる時、当たり判定の向きは進む向きに遅れる。見た目の体だけを実際に進む向きへ合わせる
            Vector3 v = agent.enabled ? agent.velocity : Vector3.zero; v.y = 0;
            float lean = v.sqrMagnitude > 0.1f && actor.Mind.State != InfectedState.Attack ? Mathf.Clamp(Vector3.SignedAngle(actor.transform.forward, v, Vector3.up), -40, 40) : 0;
            bend = Mathf.Lerp(bend, lean, 1 - Mathf.Exp(-14 * Time.deltaTime)); if (body.transform != actor.transform) body.transform.rotation = Quaternion.Euler(0, actor.transform.eulerAngles.y + bend, 0);
            bool still = v.sqrMagnitude < 0.015f; if (still && !stood) body.SetInteger(Idle, Pose()); stood = still;         // 立ち止まるたびに、姿を選び直す
            body.SetFloat(Speed, agent.enabled ? agent.velocity.magnitude : 0, 0.15f, Time.deltaTime);
            // 経路の面は実際の地面より数cm高い。見た目の体だけを、足もとの地面まで下ろす
            if (body.transform != actor.transform)
            {
                float want = 0; Vector3 at = actor.transform.position;
                if (Physics.Raycast(at + Vector3.up * 0.4f, Vector3.down, out var hit, 0.8f, WorldLink.Walls, QueryTriggerInteraction.Ignore)) want = hit.point.y - at.y;
                sink = Mathf.Lerp(sink, want, 1 - Mathf.Exp(-12 * Time.deltaTime)); body.transform.position = at + Vector3.up * sink;
            }
            if (actor.Mind.Health < health - 0.01f) { body.SetInteger(HitPart, actor.HitPart); body.SetTrigger(Hit); }
            health = actor.Mind.Health;
        }
    }
}
