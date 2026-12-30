using System;

namespace Vargsund.Core
{
    /// <summary>たき火1つ。燃え残りの秒数で持ち、中断しても続きから燃える。</summary>
    [Serializable]
    public sealed class Fire
    {
        public const float PerWood = 420, Most = 1500, Warmth = 3.2f;     // 薪1束で7分。暖まる距離 m
        public float X, Y, Z, Left, Total;      // Total は残りの割合を出すための、足した時点の量
        public bool Lit;
        public float Share => Total <= 0 ? 0 : Math.Max(0, Left / Math.Max(PerWood, Total));

        public void Feed() { Left = Math.Min(Most, Left + PerWood); Total = Left; }

        /// <summary>雨ざらしの火は早く消える。どしゃ降りでは約3倍の速さで減る。</summary>
        public void Tick(float dt, float rain, bool roof)
        {
            if (!Lit) return;
            Left -= dt * (roof ? 1 : 1 + 2.2f * rain);
            if (Left <= 0) { Left = 0; Lit = false; }
        }

        public enum Trouble { None, NoMatches, NoWood, TooWet }

        public static Trouble Check(Inventory pack, float rain, bool roof, bool needWood = true)
            => needWood && pack.CountOf("firewood") == 0 ? Trouble.NoWood : pack.CountOf("matches") == 0 ? Trouble.NoMatches : !roof && rain > 0.6f ? Trouble.TooWet : Trouble.None;

        /// <summary>火を付ける。マッチは必ず1本減る。雨ざらしや体が濡れている時は、付かないことがある。</summary>
        public static bool Strike(Inventory pack, float rain, bool roof, float wetness, Random random)
        {
            pack.Take("matches", 1);
            double fail = (roof ? 0 : rain * 0.7) + wetness * 0.25;
            return random.NextDouble() >= fail;
        }

        /// <summary>火で焼ける物と、焼き上がり。</summary>
        public static string Cooked(string id) => id switch { "raw_fish" => "grilled_fish", "potato" => "baked_potato", "mushroom" => "grilled_mushroom", "raw_meat" => "grilled_meat", _ => null };
    }

    /// <summary>汲む・焼く・釣るなど、時間のかかる行動1つ。動くか襲われるとやめる。</summary>
    public sealed class LongAct
    {
        public string Key { get; private set; }
        public string Icon { get; private set; }
        public float Total { get; private set; }
        public float Left { get; private set; }
        public bool Busy => Key != null;
        public float Progress => Busy ? 1 - Left / Total : 0;
        Action done;
        public event Action<string> Began;
        public event Action<string, bool> Ended;

        public bool Begin(string key, string icon, float seconds, Action whenDone)
        {
            if (Busy) return false;
            Key = key; Icon = icon; Total = Left = Math.Max(0.1f, seconds); done = whenDone; Began?.Invoke(key); return true;
        }

        public void Tick(float dt)
        {
            if (!Busy) return;
            Left -= dt; if (Left > 0) return;
            var act = done; string k = Key; Key = null; done = null; act?.Invoke(); Ended?.Invoke(k, true);
        }

        public void Cancel() { if (!Busy) return; string k = Key; Key = null; done = null; Ended?.Invoke(k, false); }
    }

    /// <summary>釣り。朝夕に釣れやすく、荒れた天気では釣れにくい。</summary>
    public static class Fishing
    {
        public static float Seconds(Random random) => 9 + 12 * (float)random.NextDouble();
        public static double Chance(float hour, float wind, bool sea)
        {
            bool prime = hour > 5.5f && hour < 9 || hour > 16 && hour < 19.5f;
            return Math.Max(0.12, (sea ? 0.42 : 0.5) + (prime ? 0.22 : 0) - 0.3 * Math.Min(1, wind));
        }
    }

    public enum Sky { Clear, Overcast, Rain, Fog, Storm }

    /// <summary>
    /// 天気の移り変わり。生存者の種と経過時間だけで決まるので、中断しても同じ空に戻る。
    /// 同じ天気は2〜5時間続き、晴れからいきなり嵐にはならない。
    /// </summary>
    public static class Skies
    {
        public static Sky At(int seed, float startHour, float hoursAlive)
        {
            var random = new Random(unchecked(seed * 48611 + 7));
            Sky now = Sky.Overcast; float until = 1.5f + 1.5f * (float)random.NextDouble();          // 流れ着いた直後は曇り
            while (hoursAlive >= until)
            {
                float hour = (startHour + until) % 24;
                now = Next(now, hour, random.NextDouble());
                until += (now == Sky.Storm ? 1.5f : 2) + (now == Sky.Storm ? 1.5f : 3) * (float)random.NextDouble();
            }
            return now;
        }

        static Sky Next(Sky now, float hour, double roll)
        {
            bool misty = hour < 9 || hour > 20;
            double clear, overcast, rain, fog, storm;
            switch (now)
            {
                case Sky.Clear: (clear, overcast, rain, fog, storm) = (0.2, 0.55, 0.05, misty ? 0.2 : 0.02, 0); break;
                case Sky.Rain: (clear, overcast, rain, fog, storm) = (0.08, 0.42, 0.1, 0.15, 0.25); break;
                case Sky.Fog: (clear, overcast, rain, fog, storm) = (0.3, 0.5, 0.15, 0.05, 0); break;
                case Sky.Storm: (clear, overcast, rain, fog, storm) = (0.1, 0.4, 0.5, 0, 0); break;
                default: (clear, overcast, rain, fog, storm) = (0.3, 0.12, 0.33, misty ? 0.22 : 0.08, 0.05); break;
            }
            roll *= clear + overcast + rain + fog + storm;
            if ((roll -= clear) < 0) return Sky.Clear; if ((roll -= overcast) < 0) return Sky.Overcast; if ((roll -= rain) < 0) return Sky.Rain; if ((roll -= fog) < 0) return Sky.Fog;
            return storm > 0 ? Sky.Storm : Sky.Overcast;
        }
    }

    /// <summary>長く生きるほど、世界が少しずつ厳しくなる。</summary>
    public static class Pressure
    {
        /// <summary>近くに同時に出る感染者の上限。1日目は少なく、4日目から上限いっぱい。</summary>
        public static int Crowd(float hoursAlive, bool night, int most) => Math.Min(most, 6 + (int)(hoursAlive / 24 * 2) + (night ? 2 : 0));
        public const float InfectedBack = 40, LootBack = 60;       // 倒した所に別の個体が来るまで、漁った所に物が戻るまで（ゲーム内の時間）
    }
}
