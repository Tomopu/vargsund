using System;

namespace Vargsund.Core
{
    public enum InfectedState { Wander, Suspicious, Chase, Attack, Search, Dead }

    /// <summary>1回の更新で感染者が受け取る情報。距離は m。</summary>
    public struct Senses
    {
        public float Distance, AngleFromFacing;  // 角度は 0〜180
        public bool LineOfSight, PlayerCrouched, PlayerMoving, Night;
        public float LoudestNoise;               // 届いた音の強さ。0 なら無音、1 以上で確実に聞こえる
        public float NoiseDistance;              // その音がした所までの m
    }

    /// <summary>生前の仕事と、その日の体の具合による違い。見た目で強さの見当が付くようにする。</summary>
    public readonly struct InfectedBuild
    {
        public readonly float Health, Run, Power;      // 体力、追う速さ m/s、攻撃の強さの倍率
        InfectedBuild(float health, float run, float power) { Health = health; Run = run; Power = power; }

        /// <summary>roll は 0〜1。同じ仕事でも少し違い、走れない個体も混じる。主人公の全力（約5.4m/s）より速い個体はいない。</summary>
        public static InfectedBuild Of(string kind, double roll)
        {
            (float h, float v, float p) = kind switch
            {
                "soldier" => (140f, 4.9f, 1.15f), "logger" or "ranger" => (125f, 4.8f, 1.2f), "patient" => (70f, 4.3f, 0.8f),
                "medic" => (90f, 5.1f, 0.9f), "fisher" or "keeper" => (110f, 4.7f, 1.05f), _ => (100f, 5.0f, 1f),
            };
            if (roll < 0.14) v = 2.9f;                 // 脚を傷めている。逃げ切れるが、数がいると囲まれる
            float each = (float)(roll * 7 % 1);         // 同じ乱数から、体力の個体差を取り出す
            return new InfectedBuild(h * (0.88f + 0.24f * each), v, p);
        }
    }

    /// <summary>感染者「ウツロ」の判断。すぐには襲わず、気づきが溜まってから走る。</summary>
    [Serializable]
    public sealed class InfectedMind
    {
        public InfectedState State;
        public float Awareness, Health = 100;
        float timer, trip; bool called;           // called は、音のした方をまだ見に行っていない印
        const float Listen = 1.4f, Stroll = 1.5f; // 耳を澄ます秒、見に行く速さの目安 m/s
        /// <summary>音のした所まで歩き、辺りを見て回るのにかける秒。</summary>
        static float Trip(float metres) => Math.Min(95, 12 + metres / Stroll);

        public const float AttackReach = 1.85f;      // ここから踏み込む。手が届くのは InfectedActor.Touch

        /// <summary>音の届き方。source は Noise の値（静かな屋外で届く m）。壁ごとに半分になる。</summary>
        public static float Heard(float noiseMetres, float distance, int walls)
            => noiseMetres <= 0 ? 0 : noiseMetres / (float)Math.Pow(2, walls) / Math.Max(1, distance);

        public static float Visibility(in Senses s)
        {
            if (!s.LineOfSight) return 0;
            float range = (s.Night ? 18f : 42f) * (s.PlayerCrouched ? 0.5f : 1) * (s.PlayerMoving ? 1 : 0.7f);
            float cone = s.AngleFromFacing < 35 ? 1 : s.AngleFromFacing < 80 ? 0.45f : s.Distance < 2.5f ? 0.3f : 0;
            return Math.Max(0, 1 - s.Distance / range) * cone;
        }

        public void Tick(float dt, in Senses s)
        {
            if (State == InfectedState.Dead) return;
            float seen = Visibility(s);
            Awareness += dt * seen * 2.2f;
            if (s.LoudestNoise >= 1)
            {   // 音だけでは走らないが、少し耳を澄ました後、した所まで見に行く
                Awareness = Math.Max(Awareness, 0.6f); called = true;
                if (State == InfectedState.Search) timer = Math.Max(timer, Trip(s.NoiseDistance));
                else if (State == InfectedState.Wander) { State = InfectedState.Suspicious; timer = Listen; }
                if (State <= InfectedState.Suspicious) trip = Trip(s.NoiseDistance);
            }
            if (seen <= 0 && s.LoudestNoise < 1) Awareness -= dt * 0.09f;
            Awareness = Math.Max(0, Math.Min(1, Awareness));
            timer = Math.Max(0, timer - dt);

            switch (State)
            {
                case InfectedState.Wander:
                    called = false; if (Awareness > 0.3f) State = InfectedState.Suspicious;
                    break;
                case InfectedState.Suspicious:
                    if (Awareness >= 1) State = InfectedState.Chase;
                    else if (called && timer <= 0) { State = InfectedState.Search; timer = trip; called = false; }
                    else if (Awareness < 0.1f) State = InfectedState.Wander;
                    break;
                case InfectedState.Chase:
                    if (s.Distance <= AttackReach && s.LineOfSight) { State = InfectedState.Attack; timer = 1.3f; }
                    else if (Awareness < 0.45f) { State = InfectedState.Search; timer = 12; }
                    break;
                case InfectedState.Attack:
                    if (timer <= 0) State = InfectedState.Chase;
                    break;
                case InfectedState.Search:
                    if (Awareness >= 0.9f) State = InfectedState.Chase;
                    else if (timer <= 0) State = InfectedState.Wander;
                    break;
            }
        }

        public void Hit(float damage)
        {
            if (State == InfectedState.Dead) return;
            Health -= damage;
            Awareness = 1;
            State = Health <= 0 ? InfectedState.Dead : InfectedState.Chase;
        }
    }
}
