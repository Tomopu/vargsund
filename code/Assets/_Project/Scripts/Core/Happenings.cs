using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    public enum HappeningKind { Convoy, Cache }

    /// <summary>島のどこかで起きた大きな出来事1つ。時間は体の経過秒（Survivor.SecondsAlive）で持つので、中断しても続きから進む。</summary>
    [Serializable]
    public sealed class Happening
    {
        public const float Lasts = 1080;            // 煙が消えるまで。18分、ゲーム内で9時間
        public const float Thins = 0.55f;           // この割合を過ぎると煙が細り始める
        const float PerHead = 180; const int First = 3, Most = 9;
        public int Kind, Seed; public float X, Y, Z, Heading, Born;
        public bool Noticed, Opened, Closed;        // 近くまで来た、荷を開けた、終わった
        public int Fallen;                          // ここで倒した数。倒した分は戻らない

        public float Age(float now) => Math.Max(0, now - Born);
        public bool Fresh(float now) => Age(now) < Lasts;
        /// <summary>煙の濃さ 0〜1。細くなることで、残り時間が分かる。</summary>
        public float Smoke(float now)
        {
            float a = Age(now) / Lasts; if (a >= 1) return 0;
            return Math.Min(1, Age(now) / 12) * (a < Thins ? 1 : 0.18f + 0.82f * (1 - a) / (1 - Thins));
        }
        /// <summary>集まっている感染者の数。倒した数も含む。</summary>
        public int Gathered(float now) => Math.Min(Most, First + (int)(Math.Min(Age(now), Lasts) / PerHead));
        public int Standing(float now) => Math.Max(0, Gathered(now) - Fallen);
    }

    /// <summary>大きな出来事の時期と中身。種と回数で決まり、読み直しても変わらない。</summary>
    public static class Happenings
    {
        public const float Near = 180, Far = 300;   // 主人公からの距離 m。煙が見え、歩いて1〜2分で着く

        static Random Dice(int seed, int number, int salt) => new Random(unchecked(seed * 6151 ^ (number + 1) * 92821 ^ salt));

        /// <summary>前の出来事（無ければ漂着）から次までの秒。1回目は8〜13分、その後は25〜40分。</summary>
        public static float Wait(int seed, int number)
        { double r = Dice(seed, number, 17).NextDouble(); return number == 0 ? 480 + 300 * (float)r : 1500 + 900 * (float)r; }

        public static HappeningKind KindOf(int seed, int number) => number == 0 ? HappeningKind.Convoy : Dice(seed, number, 31).NextDouble() < 0.55 ? HappeningKind.Convoy : HappeningKind.Cache;

        /// <summary>荷の中身。煙が消えた後に来ると、感染者に踏み荒らされて、銃は無くなり残りも半分ほどになる。</summary>
        public static List<ItemStack> Load(HappeningKind kind, int seed, bool fresh)
        {
            var r = Dice(seed, 0, 71); var l = new List<ItemStack>();
            void Put(string id, int n = 1, int loaded = 0) { var t = Catalog.Get(id); if (t.Pending) return; l.Add(new ItemStack { Id = id, Count = Math.Min(n, t.Stack), Loaded = loaded, Condition = 0.6f + 0.4f * (float)r.NextDouble() }); }
            if (kind == HappeningKind.Convoy)
            {
                double g = r.NextDouble(); string gun = g < 0.45 ? "pistol" : g < 0.75 ? "pistol_45" : g < 0.88 ? "revolver" : g < 0.95 ? "rifle" : "assault_ak"; var t = Catalog.Get(gun);
                int rounds = gun == "rifle" ? r.Next(6, 11) : gun == "assault_ak" ? r.Next(18, 31) : r.Next(10, 17);
                if (fresh) Put(gun, 1, r.Next(1, Math.Max(2, t.Magazine / 2)));
                Put(t.AmmoId, fresh ? rounds : rounds / 2); Put("bandage", fresh ? 2 : 1);
                if (fresh) { Put(r.NextDouble() < 0.5 ? "saline_shot" : "antibiotic"); if (r.NextDouble() < 0.35) Put("canvas_bag"); if (r.NextDouble() < 0.2) Put("dot_sight"); }
            }
            else
            {
                Put("antibiotic", fresh ? 2 : 1); Put("water_tablet", fresh ? 4 : 2); Put("disinfectant");
                if (fresh) { Put("bandage", 3); Put("antibiotic_shot"); Put("water_bottle", 1, Catalog.Get("water_bottle").SealedUses); Put(r.NextDouble() < 0.5 ? "thick_trousers" : "wool_coat"); if (r.NextDouble() < 0.3) { Put("pistol", 1, 5); Put("pistol_round", 8); } }
            }
            return l;
        }

        /// <summary>集まる感染者の仕事。はじめの3体は検疫隊、後から来るのは辺りの住民。</summary>
        public static string Comer(HappeningKind kind, int index) => index < 2 ? "soldier" : index == 2 ? "medic" : new[] { "wanderer", "resident", "logger", "fisher" }[index % 4];
    }
}
