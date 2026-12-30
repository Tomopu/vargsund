using System;
using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.Game
{
    /// <summary>当たった場所を示す。感染者の骨に付けた当たり判定に置く。</summary>
    public sealed class HitZone : MonoBehaviour { public BodyPart Part; public InfectedActor Owner; }

    /// <summary>
    /// 進行役。操作 → 移動 → 体 → 武器 → 感染者の順に進める。
    /// 画面と音はここの event を聞くだけにして、遊びの決まりを持たせない。
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        const float AutoSaveSeconds = 20;
        public const float Backstab = 3;          // 気づいていない相手の背後から殴った時の倍率

        public PlayerMotor Player;
        public LayerMask Shootable = ~0;
        public Func<Vector3, Surroundings> Climate = _ => new Surroundings { AirCelsius = 8 };
        public Func<int, (Vector3 position, float heading)> ShoreStart = _ => (Vector3.zero, 0);
        /// <summary>狙う線。三人称ではカメラの中央から出す。無ければ目の高さから正面。</summary>
        public Func<Ray> AimRay;
        public float DayMinutes = 48;           // 1日の長さ（実時間の分）
        public readonly List<InfectedActor> Infected = new List<InfectedActor>();

        public Chronicle Book { get; private set; }
        public Life Life => Book?.Current;
        public WeaponUse Weapon { get; private set; } = new WeaponUse();
        /// <summary>銃を込める段が変わった時（WeaponUse.Staged と同じ）。Weapon は人生ごとに作り直すので、こちらを聞く。</summary>
        public event Action<int> Staged;
        public readonly ItemUse Using = new ItemUse();
        public bool Lit;                          // 懐中電灯を点けている。暗くても遠くから見つかる
        /// <summary>この人が生きてきた、ゲーム内の時間。</summary>
        public float HoursAlive => Life == null ? 0 : Life.Body.SecondsAlive * 24 / (DayMinutes * 60);
        public bool Night => Life != null && (Life.ClockHours < 5.5f || Life.ClockHours > 20);
        public LifeRecord LastRecord { get; private set; }
        /// <summary>true の間は、体・時計・感染者が進まない。開始画面と一時停止で使う。</summary>
        public bool Paused { get => paused; set { if (paused == value) return; paused = value; foreach (var i in Infected) i.Hold(value); if (value) Save(); } }       // 止めたままアプリを終えても、続きが残るように
        bool paused;
        /// <summary>開いた時に、前回の続きがあったか。開始画面の「続きから」を出すかどうかに使う。</summary>
        public bool Continued { get; private set; }

        public event Action<LifeRecord> Died;
        public event Action<Life> Began;
        public event Action<TriggerResult> Fired;
        public event Action<RaycastHit> Impact;
        public event Action Hurt;
        public event Action<InfectedActor> Silent;      // 気づかれる前に、背後から当てた
        public event Action<InfectedActor> Joined;

        SaveFile file;
        System.Random dice;
        float saveIn = AutoSaveSeconds;

        public void Open(string directory, int seed)
        {
            file = new SaveFile(directory);
            Book = file.Read();
            Book.Bury();
            Player.Landed += h => { if (Life != null) Life.Body.Fall(h); };
            Continued = Life != null;
            if (Life == null) StartNew(seed); else Enter(new Vector3(Life.X, Life.Y, Life.Z), Life.Heading);
        }

        public void StartNew(int seed)
        {
            Book.Begin(seed);
            var (p, h) = ShoreStart(seed);
            Enter(p, h);
            Save();
        }

        /// <summary>今の生存者を終えて、新しい生存者で始める。終えた人は「途中で終えた」として記録に残る。</summary>
        public void StartOver(int seed) { Using.Cancel(); LastRecord = Book.Leave(); Continued = false; StartNew(seed); }

        void Enter(Vector3 p, float heading)
        {
            dice = new System.Random(Life.Seed ^ (int)Life.Body.SecondsAlive);
            strikeIn = -1; Weapon = new WeaponUse(); Weapon.Staged += s => Staged?.Invoke(s); Using.Cancel();
            Player.Place(p, heading);
            Began?.Invoke(Life);
        }

        public void Add(InfectedActor a) { Infected.Add(a); a.Struck += OnStruck; Joined?.Invoke(a); }
        public void Remove(InfectedActor a) { Infected.Remove(a); a.Struck -= OnStruck; }

        public void Tick(in ControlFrame c, float dt)
        {
            if (Life == null || Paused) return;
            var life = Life; var body = life.Body;
            Vector3 before = Player.transform.position;
            Player.Tick(c, body, dt);
            Vector3 walked = Player.transform.position - before; walked.y = 0;
            life.MetresWalked += walked.magnitude;
            life.ClockHours = (life.ClockHours + dt * 24 / (DayMinutes * 60)) % 24;

            var around = Climate(Player.transform.position);
            around.Insulation = life.Pack.Insulation;
            around.Sprinting = Player.Sprinting;
            around.Resting = Player.Crouching && Player.PlanarSpeed < 0.1f;
            body.Tick(dt, around);

            // 持ち替え。再装填の途中でも替えられるが、込めかけの弾は入らない
            if (c.Hit(Act.NextWeapon) && life.Pack.Swap(Slot.Back) || c.Hit(Act.PreviousWeapon) && life.Pack.Swap(Slot.Hip))
            { Weapon.Cancel(); Weapon.Cooldown = 0.45f; }
            // 食べる・手当てする間は、歩けるが走れない。走る・攻撃する・持ち替える・込めるとやめる
            const Act stop = Act.Attack | Act.Reload | Act.NextWeapon | Act.PreviousWeapon | Act.Vault;
            if (Using.Busy && (Player.Sprinting || (c.Pressed & stop) != 0)) Using.Cancel();
            Using.Tick(dt, life.Pack, body, dice);
            Weapon.Tick(dt, life.Pack);
            if (c.Hit(Act.Reload)) Weapon.StartReload(life.Pack);
            var result = Weapon.Pull(life.Pack, body, c.Hit(Act.Attack), c.Has(Act.Attack));
            if (result != TriggerResult.Nothing) Resolve(result, c.Has(Act.Aim));
            if (strikeIn >= 0)
            {   // 拳や刃が届いた時に当たりを決める。持ち替えたら空振り
                strikeIn -= dt; if (life.Pack.Held != striking) strikeIn = -1;
                else if (striking == null && Contact != null && Contact() || strikeIn < 0) { strikeIn = -1; Strike(); }
            }

            float noise = Player.Noise * ((body.Symptoms & Symptom.Limp) != 0 ? 1.3f : 1)
                          * GearNoise.Carry(GearNoise.Step(life.Pack, Player.Sprinting, Player.Crouching));
            foreach (var i in Infected)
            {
                if (noise > 0) i.Hear(Player.transform.position + Vector3.up, noise);
                i.Tick(dt, Player, body.Dead, Night && !Lit);
            }

            if (body.Dead) { Finish(); return; }
            saveIn -= dt;
            if (saveIn <= 0) Save();
        }

        /// <summary>持ち物画面や手当てボタンから呼ぶ。始められたら true。</summary>
        public bool Use(ItemStack s, Region? at = null)
        {
            if (Life == null || Weapon.Reloading > 0 || Player.Sprinting) return false;
            return Using.Begin(s, Life.Pack, Life.Body, at);
        }

        /// <summary>素手の拳が届いた瞬間に true を返す（動きの側が入れる）。無い時は決まった秒数で当たる。</summary>
        public Func<bool> Contact;
        float strikeIn = -1; ItemStack striking;
        /// <summary>振り始めた時に、まだ気づいていなかった相手。届くまでの間に振り向いても、不意打ちとして効く。</summary>
        readonly HashSet<InfectedActor> caught = new HashSet<InfectedActor>();
        /// <summary>振り始めてから届くまでの秒。動きの当たりの時刻（clips.json の hits）と同じ。素手は Contact が来ない時の保険。</summary>
        static float SwingTime(ItemStack held, bool told) => held == null ? told ? 0.5f : 0.18f : held.Id == "bat" ? 0.52f : 0.44f;

        void Strike()
        {
            var type = Life.Pack.Held?.Type; float reach = type?.Reach ?? 1.2f; var ray = AimRay != null ? AimRay() : new Ray(Player.View.position, Player.View.forward);
            bool hit = Physics.SphereCast(ray.origin, 0.18f, ray.direction, out var h, reach, Shootable, QueryTriggerInteraction.Collide);
            if (!hit || h.collider.GetComponent<HitZone>() == null) { if (Sweep(ray.direction, reach, out var near)) { h = near; hit = true; } }
            if (hit) Land(h, TriggerResult.Swing);
            foreach (var i in Infected) i.Hear(ray.origin, hit ? type?.Noise ?? 5 : 3);
        }

        void Resolve(TriggerResult result, bool aiming)
        {
            var type = Life.Pack.Held?.Type;
            float reach = type?.Reach ?? 1.2f;
            var ray = AimRay != null ? AimRay() : new Ray(Player.View.position, Player.View.forward);
            Vector3 origin = ray.origin, dir = ray.direction;
            RaycastHit h; Fired?.Invoke(result);
            if (result == TriggerResult.Swing) { striking = Life.Pack.Held; strikeIn = SwingTime(striking, Contact != null); caught.Clear(); foreach (var i in Infected) if (i.Unaware(Player.transform.position)) caught.Add(i); return; }
            if (result == TriggerResult.Shot)
            {
                float s = Weapon.Spread(Life.Body, aiming, Player.PlanarSpeed > 0.4f, Life.Pack.Held);
                for (int n = 0; n < type.Pellets; n++)
                {
                    float a = (float)dice.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)dice.NextDouble()) * s;
                    Vector3 way = Quaternion.LookRotation(dir) * Quaternion.Euler(Mathf.Sin(a) * r, Mathf.Cos(a) * r, 0) * Vector3.forward;
                    if (Physics.Raycast(origin, way, out h, reach, Shootable, QueryTriggerInteraction.Collide)) Land(h, result);
                }
            }
            float noise = result == TriggerResult.Shot ? type.Noise : 4;
            foreach (var i in Infected) i.Hear(origin, noise);
        }

        /// <summary>弾か振った物が当たった。</summary>
        void Land(RaycastHit h, TriggerResult result)
        {
            Impact?.Invoke(h);
            if (!h.collider.TryGetComponent<HitZone>(out var zone) || zone.Owner.Mind.State == InfectedState.Dead) return;
            float harm = WeaponUse.Damage(Life.Pack, zone.Part, h.distance);
            if (result == TriggerResult.Swing && caught.Contains(zone.Owner)) { harm *= Backstab; Silent?.Invoke(zone.Owner); }
            zone.Owner.Mark(zone.Part, h.point); zone.Owner.TakeHit(harm, Player.transform.position);
            if (zone.Owner.Mind.State == InfectedState.Dead) Life.InfectedKilled++;
        }

        static readonly RaycastHit[] swept = new RaycastHit[24];
        /// <summary>振った物が体の正面を通る分。肩越しのカメラの線は体の右を通るので、これが無いと目の前の相手に当たらない。</summary>
        bool Sweep(Vector3 dir, float reach, out RaycastHit best)
        {
            const float back = 0.45f; best = default; float score = float.MaxValue; Vector3 from = Player.View.position - Vector3.up * 0.42f;
            int n = Physics.SphereCastNonAlloc(from - dir * back, 0.3f, dir, swept, reach + back - 0.3f, Shootable, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (swept[i].distance <= 0 || !swept[i].collider.TryGetComponent<HitZone>(out var z) || z.Owner.Mind.State == InfectedState.Dead) continue;
                float off = Vector3.Cross(dir, swept[i].collider.bounds.center - from).magnitude, s = swept[i].distance + off * 0.5f;      // 近く、振った線に近い部位
                if (s >= score || Physics.Linecast(from, swept[i].point, z.Owner.Walls, QueryTriggerInteraction.Ignore)) continue;
                score = s; best = swept[i];
            }
            return score < float.MaxValue;
        }

        void OnStruck(InfectedActor a)
        {
            if (Life == null || Life.Body.Dead) return;
            bool bleeds = dice.NextDouble() < 0.45 - 0.3 * Life.Pack.Insulation;
            Life.Body.Hurt((11 + 7 * (float)dice.NextDouble()) * a.Power, bleeds, "infected", PickRegion()); Using.Cancel();
            Hurt?.Invoke();
        }

        /// <summary>つかみかかる攻撃なので、腕と胴に当たりやすい。</summary>
        Region PickRegion()
        {
            double d = dice.NextDouble();
            return d < 0.3 ? Region.LeftArm : d < 0.6 ? Region.RightArm : d < 0.86 ? Region.Torso : d < 0.92 ? Region.Head : d < 0.96 ? Region.LeftLeg : Region.RightLeg;
        }

        void Finish()
        {
            Using.Cancel();
            LastRecord = Book.Bury();
            file.Write(Book);         // 閉じても死を取り消せないよう、すぐに書く
            Died?.Invoke(LastRecord);
        }

        public void Save()
        {
            saveIn = AutoSaveSeconds;
            if (file == null || Life == null) return;
            Vector3 p = Player.transform.position;
            Life.X = p.x; Life.Y = p.y; Life.Z = p.z; Life.Heading = Player.transform.eulerAngles.y;
            file.Write(Book);
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() => Save();
    }
}
