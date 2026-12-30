using System;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.Core;

namespace Vargsund.Game
{
    /// <summary>
    /// 感染者の体。判断は InfectedMind、道は NavMesh、見た目は IInfectedLook に任せる。
    /// 遠い個体ほど考える回数を減らして軽くする。
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class InfectedActor : MonoBehaviour
    {
        public const float HitMoment = 0.55f, SwingLength = 1.3f;
        const float Personal = 0.95f;       // 体どうしがめり込まない距離（m）
        /// <summary>手が届く距離（体の中心から m）。踏み込みでここまで詰めてから当てる。</summary>
        public const float Touch = 1.22f;
        const float LungeFrom = 0.12f, LungeMost = 0.85f, Brake = 15;     // 踏み込み始める秒、踏み込める長さ、止まる時の減り方 m/s²

        public readonly InfectedMind Mind = new InfectedMind();
        public LayerMask Walls;
        public Transform Eyes;
        public event Action<InfectedState> StateChanged;
        public event Action Wounded;
        public string Kind;                         // 生前の仕事。落とす物が変わる
        public float Run = 5.1f, Power = 1;         // 個体ごとの追う速さと、攻撃の強さ
        /// <summary>まだ気づいておらず、from が背中側にいる。</summary>
        public bool Unaware(Vector3 from) => Mind.State == InfectedState.Wander && Vector3.Angle(transform.forward, Flat(from - transform.position)) > 105;
        public bool Female;                         // 声の種類
        public event Action<InfectedActor> Struck;   // 攻撃が当たった

        /// <summary>閉じた扉の前。入っている間は、見失っても扉へ向かい、着いたら叩く。App の Siege が決める。</summary>
        public Vector3? Barrier;
        /// <summary>扉を叩いている最中。動きは攻撃と同じ物を使う。</summary>
        public bool Pounding { get; private set; }
        public Vector3 LastKnown => lastKnown;
        /// <summary>最後に当たった所。0頭 1胴 2左腕 3右腕 4左脚 5右脚。動きを選ぶのに使う。</summary>
        public int HitPart { get; private set; } = 1;
        /// <summary>倒れ方。0後ろ 1前 2横 3ひざから 4走った勢いで前へ。</summary>
        public int DeathKind { get; private set; }

        /// <summary>当たった点の左右の寄りから、腕や脚の左右を決める。</summary>
        public void Mark(BodyPart part, Vector3 point)
        {
            float x = transform.InverseTransformPoint(point).x;
            HitPart = part == BodyPart.Head ? 0 : part == BodyPart.Torso ? Mathf.Abs(x) < 0.13f ? 1 : x < 0 ? 2 : 3 : x < 0 ? 4 : 5;
        }

        int Fall(Vector3 from)
        {
            if (agent.enabled && agent.velocity.magnitude > 3.2f && HitPart != 0) return 4;
            if (HitPart >= 4) return 3;
            bool front = Vector3.Angle(transform.forward, Flat(from - transform.position)) < 100;
            if (HitPart is 2 or 3 && UnityEngine.Random.value < 0.7f) return 2;
            return !front ? 1 : HitPart != 0 && UnityEngine.Random.value < 0.35f ? 3 : 0;
        }
        public event Action<InfectedActor> PoundBegan, Pounded;

        NavMeshAgent agent;
        InfectedState last;
        Vector3 home, lastKnown;
        float thinkIn, wanderIn, attackTime, heard, unthought, stagger;
        bool hitDone; float poundTime, pause, lunged; Vector3 glide;       // glide = 倒れた時に残っている勢い

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.acceleration = 14; agent.angularSpeed = 320; agent.stoppingDistance = 0.9f;
            home = lastKnown = transform.position;
            thinkIn = UnityEngine.Random.value * 0.3f;    // 全員が同じフレームで考えないようにずらす
        }

        /// <summary>ゲームを止めている間、その場で待たせる。</summary>
        public void Hold(bool on) { if (agent != null && agent.isOnNavMesh) agent.isStopped = on; }

        /// <summary>音を届ける。壁は多くても3枚まで数える。</summary>
        public void Hear(Vector3 source, float metres)
        {
            if (Mind.State == InfectedState.Dead) return;
            Vector3 d = Eyes.position - source;
            float h = InfectedMind.Heard(metres, d.magnitude, 0);
            if (h < 1) return;
            int walls = 0; Vector3 from = source;
            while (walls < 3 && Physics.Linecast(from, Eyes.position, out var hit, Walls, QueryTriggerInteraction.Ignore))
            { walls++; from = hit.point + d.normalized * 0.35f; }
            h = InfectedMind.Heard(metres, d.magnitude, walls);
            if (h > heard) heard = h;
            if (h >= 1) lastKnown = source;
        }

        public void Tick(float dt, PlayerMotor player, bool playerDead, bool night)
        {
            if (Mind.State == InfectedState.Dead) { Slide(dt); return; }
            Vector3 to = player.transform.position - transform.position;
            float distance = to.magnitude;
            unthought += dt; thinkIn -= dt; stagger -= dt;
            if (thinkIn <= 0)
            {
                Think(player, playerDead, night, to, distance);
                thinkIn = distance < 25 ? 0.1f : distance < 70 ? 0.25f : 0.8f;
            }
            if (Mind.State == InfectedState.Attack) Swing(dt, player, playerDead, to);
            Pound(dt);
            KeepApart(to, dt);
        }

        /// <summary>扉の前に着いたら、向き直って不ぞろいの間で叩き続ける。</summary>
        void Pound(float dt)
        {
            bool near = Barrier != null && Mind.State == InfectedState.Chase && stagger <= 0 && Flat(Barrier.Value - transform.position).magnitude < 1.35f;
            if (!near) { Pounding = false; poundTime = 0; return; }
            agent.isStopped = true;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(Flat(Barrier.Value - transform.position) + transform.forward * 0.001f), 260 * dt);
            if (!Pounding) { Pounding = true; poundTime = 0; pause = UnityEngine.Random.Range(0.05f, 0.5f); PoundBegan?.Invoke(this); }
            float was = poundTime; poundTime += dt;
            if (was < HitMoment && poundTime >= HitMoment) Pounded?.Invoke(this);
            if (poundTime < SwingLength + pause) return;
            poundTime = 0; pause = UnityEngine.Random.Range(0.05f, 0.7f); PoundBegan?.Invoke(this);
        }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        /// <summary>走っている時に倒れたら、勢いの分だけ前へ滑って止まる。</summary>
        void Slide(float dt)
        {
            if (glide.sqrMagnitude < 0.01f) return; Vector3 from = transform.position, next = from + glide * dt;
            if (!NavMesh.Raycast(from, next, out _, NavMesh.AllAreas) && NavMesh.SamplePosition(next, out var h, 0.6f, NavMesh.AllAreas)) transform.position = h.position; else glide = Vector3.zero;
            glide = Vector3.MoveTowards(glide, Vector3.zero, 11 * dt);
        }

        /// <summary>勢いで主人公の体に入り込まないようにする。止まる時は、走ってきた勢いを足で受けて減らす。</summary>
        void KeepApart(Vector3 to, float dt)
        {
            if (!agent.enabled || !agent.isOnNavMesh) return;
            if (agent.isStopped) agent.velocity = Mind.State == InfectedState.Attack || Pounding ? Vector3.zero : Vector3.MoveTowards(agent.velocity, Vector3.zero, Brake * dt);
            if (Mathf.Abs(to.y) > 1.2f) return;
            to.y = 0;
            float d = to.magnitude;
            if (d >= Personal) return;
            Vector3 away = d > 0.01f ? -to / d : -transform.forward;
            agent.Move(away * (Personal - d));
        }

        void Think(PlayerMotor player, bool playerDead, bool night, Vector3 to, float distance)
        {
            if (Barrier != null && Mind.State == InfectedState.Chase) Mind.Awareness = Mathf.Max(Mind.Awareness, 0.8f);      // 扉の向こうにいると分かっている間は、あきらめない
            bool sees = !playerDead && distance < 45 && !Physics.Linecast(Eyes.position, player.View.position, Walls, QueryTriggerInteraction.Ignore);
            var flat = new Vector3(to.x, 0, to.z);
            Mind.Tick(unthought, new Senses
            {
                Distance = distance, AngleFromFacing = Vector3.Angle(transform.forward, flat), LineOfSight = sees,
                PlayerCrouched = player.Crouching, PlayerMoving = player.PlanarSpeed > 0.4f, Night = night, LoudestNoise = heard, NoiseDistance = heard >= 1 ? Vector3.Distance(transform.position, lastKnown) : 0
            });
            unthought = 0; heard = 0;
            if (sees && Mind.State >= InfectedState.Chase) lastKnown = player.transform.position;
            if (Mind.State != last)
            {
                last = Mind.State; attackTime = lunged = 0; hitDone = false; wanderIn = 0;
                StateChanged?.Invoke(last);
            }
            Steer();
        }

        void Steer()
        {
            if (!agent.isOnNavMesh) return;
            bool stop = stagger > 0 || Pounding || Mind.State == InfectedState.Attack || Mind.State == InfectedState.Suspicious;
            agent.isStopped = stop;
            if (stop) return; agent.angularSpeed = Mind.State == InfectedState.Chase ? 260 : Mind.State == InfectedState.Search ? 170 : 95;       // うろつく時は、ゆっくり向きを変える
            if (Mind.State == InfectedState.Chase) { agent.speed = Run; agent.SetDestination(Barrier ?? lastKnown); return; }
            agent.speed = Mind.State == InfectedState.Search ? 1.6f : 0.75f;
            wanderIn -= 0.1f;
            if (wanderIn > 0 && agent.remainingDistance > 1) return;
            wanderIn = UnityEngine.Random.Range(4f, 10f);
            Vector3 centre = Mind.State == InfectedState.Search ? lastKnown : home;
            Vector2 r = UnityEngine.Random.insideUnitCircle * (Mind.State == InfectedState.Search ? 6 : 14);
            if (NavMesh.SamplePosition(centre + new Vector3(r.x, 0, r.y), out var p, 3, NavMesh.AllAreas)) agent.SetDestination(p.position);
        }

        /// <summary>予備動作の後の一瞬だけ当たる。離れるか横へ避ければ当たらない。</summary>
        void Swing(float dt, PlayerMotor player, bool playerDead, Vector3 to)
        {
            to.y = 0;
            attackTime += dt;
            if (attackTime < HitMoment * 0.7f && to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 220 * dt);
            // 走ってきた勢いのまま踏み込み、当たる瞬間に手が届く所まで詰める。横へ避けられると空を切る
            if (attackTime > LungeFrom && attackTime < HitMoment && agent.isOnNavMesh)
            {
                float need = Mathf.Min(LungeMost - lunged, to.magnitude - (Touch - 0.14f)), step = Mathf.Min(need, need * dt / Mathf.Max(dt, HitMoment - attackTime) * 1.35f);
                if (step > 0) { agent.Move(transform.forward * step); lunged += step; }
            }
            if (hitDone || attackTime < HitMoment) return;
            hitDone = true;
            if (!playerDead && to.magnitude <= Touch && Vector3.Angle(transform.forward, to) < 42) Struck?.Invoke(this);
        }

        public void TakeHit(float damage, Vector3 from)
        {
            if (Mind.State == InfectedState.Dead) return;
            Mind.Hit(damage);
            if (Mind.State == InfectedState.Dead) DeathKind = Fall(from);
            lastKnown = from;
            if (Mind.State != InfectedState.Dead) Wounded?.Invoke();
            stagger = damage > 25 ? 0.45f : 0.15f;
            if (Mind.State != last) { last = Mind.State; attackTime = lunged = 0; hitDone = false; StateChanged?.Invoke(last); }
            if (Mind.State == InfectedState.Dead) { glide = agent.enabled ? Flat(agent.velocity) * 0.75f : Vector3.zero; agent.enabled = false; }
        }
    }
}
