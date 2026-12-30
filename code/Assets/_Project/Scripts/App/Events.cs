using System;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>
    /// 大きな出来事。遠くで音がして、煙が立つ。荷を狙うか、いつ行くか、行かないかは遊ぶ人が決める。印や矢印は出さない。
    /// 特許の条件: 物が空から降りてくる途中は見せない。軌道も計算しない（docs/DESIGN.md 権利の確認）。
    /// </summary>
    public sealed class Events
    {
        const float Hand = 2.3f, Wake = 115, Seen = 45, PryNoise = 30, Pry = 6;
        readonly WorldRun run; readonly GameSession game; readonly NavMeshPath path = new NavMeshPath(); System.Random dice = new System.Random();
        EventScene scene; float callIn, burnIn; int tries;

        /// <summary>今続いている出来事。無ければ null。</summary>
        public Happening Now { get; private set; }
        /// <summary>荷の箱の場所。現場が無ければ null。</summary>
        public Vector3? CrateAt => scene != null ? scene.CrateAt : null;
        public event Action<Happening> Began, Noticed, Opened, Ended;

        public Events(WorldRun run) { this.run = run; game = run.Game; }
        Life Life => game.Life;
        float Time => Life.Body.SecondsAlive;
        Vector3 Feet => game.Player.transform.position;
        static Vector3 At(Happening h) => new Vector3(h.X, h.Y, h.Z);
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public void Reset()
        {
            if (scene != null) UnityEngine.Object.Destroy(scene.gameObject); scene = null; Now = null; tries = 0; dice = new System.Random(Life.Seed * 13 + Life.Happened.Count);
            if (Life.NextHappening <= 0) Life.NextHappening = Time + Happenings.Wait(Life.Seed, Life.Happened.Count);
            if (Life.Happened.Count == 0) return; var last = Life.Happened[Life.Happened.Count - 1]; if (!last.Closed) Stage(last);
        }

        void Stage(Happening h) { Now = h; scene = EventScene.Make(h, run.transform, WorldLink.Walls); scene.Show(h.Smoke(Time)); }

        public void Tick(float dt)
        {
            if (Life == null) return;
            if (Now == null) { if (Time >= Life.NextHappening && !run.Rest.Asleep) Seek(); return; }      // 眠っている間には始めない
            var h = Now; float far = Flat(Feet, At(h)); scene.Show(h.Smoke(Time));
            if (!h.Noticed && far < Seen) { h.Noticed = true; Noticed?.Invoke(h); }
            Gather(h, far, dt);
            // 燃える音は近くの感染者を引き留める
            if (h.Fresh(Time) && far < Wake && (burnIn -= dt) <= 0) { burnIn = 7; foreach (var i in game.Infected) if (Flat(i.transform.position, At(h)) > 12) i.Hear(At(h) + Vector3.up, 24); }
            if (!h.Fresh(Time) && far > Wake) Close(h);
        }

        void Close(Happening h) { h.Closed = true; if (scene != null) UnityEngine.Object.Destroy(scene.gameObject); scene = null; Now = null; Ended?.Invoke(h); }

        /// <summary>近づくと、その時刻に集まっているはずの数だけ、現場のまわりに出す。0.4秒に1体。</summary>
        void Gather(Happening h, float far, float dt)
        {
            if (far > Wake || (callIn -= dt) > 0) return; callIn = 0.4f; int here = 0; foreach (var i in game.Infected) if (i.Mind.State != InfectedState.Dead && Flat(i.transform.position, At(h)) < 40) here++;
            int want = h.Standing(Time); if (here >= want) return;
            float a = (float)dice.NextDouble() * Mathf.PI * 2, r = 5 + 11 * (float)dice.NextDouble(); var p = At(h) + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            var one = run.Infected.Call(Happenings.Comer((HappeningKind)h.Kind, h.Fallen + here), p); if (one == null) return;
            one.StateChanged += s => { if (s == InfectedState.Dead) h.Fallen++; };
        }

        /// <summary>場所を1フレームに1か所ずつ調べる。平らで、開けていて、歩いて行ける屋外。だんだん条件を緩める。</summary>
        void Seek()
        {
            tries++; float near = Happenings.Near, far = Happenings.Far + (tries > 120 ? 150 : 0);
            float a = (float)dice.NextDouble() * Mathf.PI * 2, r = near + (far - near) * (float)dice.NextDouble(); var p = Feet + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            if (Good(ref p)) { Begin(Happenings.KindOf(Life.Seed, Life.Happened.Count), p, (float)dice.NextDouble() * 360); return; }
            if (tries > 400) { tries = 0; Life.NextHappening = Time + 60; }      // 見つからない所にいる。1分後にまた探す
        }

        bool Good(ref Vector3 p)
        {
            var w = WorldEnvironment.Instance; if (w == null || w.data == null || Mathf.Abs(p.x) > 490 || Mathf.Abs(p.z) > 490) return false; p.y = w.data.Height(p.x, p.z);
            if (p.y < 1.5f || !NavMesh.SamplePosition(p, out var hit, 2, NavMesh.AllAreas)) return false; p = hit.position; var e = w.Sample(p + Vector3.up * 0.2f); if (e.indoor || e.water != WaterKind.None) return false;
            for (int i = 0; i < 8; i++) { var q = p + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 3.2f; if (Mathf.Abs(w.data.Height(q.x, q.z) - p.y) > 0.75f) return false; }
            foreach (var o in Life.Happened) if (Flat(At(o), p) < 120) return false;
            if (Physics.CheckBox(p + Vector3.up * 1.7f, new Vector3(3.2f, 1.1f, 3.2f), Quaternion.identity, WorldLink.Walls, QueryTriggerInteraction.Ignore)) return false;
            return NavMesh.SamplePosition(Feet, out var me, 3, NavMesh.AllAreas) && NavMesh.CalculatePath(me.position, p, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>始める。試験からも呼ぶ。</summary>
        public Happening Begin(HappeningKind kind, Vector3 p, float heading)
        {
            var h = new Happening { Kind = (int)kind, Seed = unchecked(Life.Seed * 397 ^ (Life.Happened.Count + 1) * 7919), X = p.x, Y = p.y, Z = p.z, Heading = heading, Born = Time };
            Life.Happened.Add(h); Life.NextHappening = Time + Happenings.Wait(Life.Seed, Life.Happened.Count); tries = 0; Stage(h); Boom(h); Began?.Invoke(h); game.Save(); return h;
        }

        /// <summary>音のした向きが耳で分かるように、主人公から見た方角の近くで鳴らす。</summary>
        void Boom(Happening h)
        {
            Vector3 way = At(h) - Feet; way.y = 0; var near = Feet + way.normalized * 7 + Vector3.up * 2;
            if (run.Sound != null) { run.Sound.Board.Play("thunder_near", near, 9, 0.9f); run.Sound.Board.Play("wpn_far_rifle_300", near, 8, 1); }
            foreach (var i in game.Infected) i.Hear(At(h) + Vector3.up, 260); Birds.Startle(At(h), 120); run.Camp.Tell("tell.boom");
        }

        public Offer Look(out Action act)
        {
            act = null; var h = Now; if (h == null || h.Opened || Life == null || run.Camp.Doing.Busy || (scene.CrateAt - Feet).sqrMagnitude > Hand * Hand) return default;
            act = () => { Bang(h); run.Camp.Doing.Begin("offer.pry", "take", Pry, () => Loot(h)); }; return new Offer { Key = "offer.pry", Icon = "take", Enabled = true };
        }

        void Bang(Happening h) { if (run.Sound != null) run.Sound.Board.Play("wpn_axe_hit_wood", scene.CrateAt, 7, 1); foreach (var i in game.Infected) i.Hear(scene.CrateAt, PryNoise); }

        void Loot(Happening h)
        {
            Bang(h); h.Opened = true; scene.Open(true); int n = 0;
            foreach (var s in Happenings.Load((HappeningKind)h.Kind, h.Seed, h.Fresh(Time)))
            { float a = (h.Heading + 40 + n * 47) * Mathf.Deg2Rad, r = 0.95f + 0.25f * (n % 2); n++; run.Loot.Lay(s, scene.CrateAt + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)); }
            Opened?.Invoke(h); game.Save();
        }
    }
}
