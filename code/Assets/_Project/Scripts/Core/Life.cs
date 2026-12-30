using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    /// <summary>終わった一人分の記録。死んだ後に残るのはこれだけ。</summary>
    [Serializable]
    public sealed class LifeRecord
    {
        public int Number, InfectedKilled;
        public float SecondsAlive, MetresWalked;
        public string CauseOfDeath;      // Words の cause.* の key
    }

    /// <summary>地面に置いた物。中断しても残る。</summary>
    [Serializable]
    public sealed class DroppedItem { public ItemStack Item; public float X, Y, Z; }

    /// <summary>地図に自分で付けた印。場所は世界の x, z（m）。Kind は 0 丸、1 ×。</summary>
    [Serializable]
    public sealed class MapMark { public string Memo = "";       /* 自分で書いた短いメモ */ public const int Most = 30; public float X, Z; public int Kind; }

    /// <summary>地図に定規で引いた線。両端は世界の x, z（m）。</summary>
    [Serializable]
    public sealed class MapLine { public const int Most = 12; public float X1, Z1, X2, Z2; }

    /// <summary>今生きている一人。中断した時に丸ごと保存する。</summary>
    [Serializable]
    public sealed class Life
    {
        public int Number, Seed, InfectedKilled;
        public float X, Y, Z, Heading, ClockHours, MetresWalked;
        public Survivor Body = new Survivor();
        public Inventory Pack = new Inventory();
        public List<string> SearchedPlaces = new List<string>();
        public List<DroppedItem> Dropped = new List<DroppedItem>();
        public List<Fire> Fires = new List<Fire>();
        public List<int> KilledHomes = new List<int>(); public List<float> KilledAt = new List<float>();       // 倒した感染者の持ち場と、その時の経過時間
        public List<float> SearchedAt = new List<float>(); public List<int> Refills = new List<int>();          // 漁った時の経過時間と、物が戻った場所
        public List<int> Doors = new List<int>();      // 初めの状態から変えた扉の番号
        public List<int> Broken = new List<int>();     // 破られて、もう閉まらない扉
        public List<string> Read = new List<string>(); // 読んだ手紙
        public List<MapMark> Marks = new List<MapMark>(); // 地図に付けた印
        public List<MapLine> Lines = new List<MapLine>(); // 地図に引いた線
        public List<Happening> Happened = new List<Happening>(); // 島で起きた大きな出来事。最後の1つだけが続いている
        public float NextHappening;                    // 次が起きる経過秒。0 ならまだ決めていない
    }

    [Serializable]
    public sealed class Chronicle
    {
        public const int CurrentVersion = 5;
        public int Version = CurrentVersion;
        public Life Current;
        public List<LifeRecord> Past = new List<LifeRecord>();

        /// <summary>新しい生存者で始める。前の人の持ち物や体の状態は引き継がない。</summary>
        public Life Begin(int seed)
        {
            if (Current != null && !Current.Body.Dead) throw new InvalidOperationException("まだ生きている");
            Bury();
            var random = new Random(seed);
            Current = new Life { Number = Past.Count + 1, Seed = seed, ClockHours = 7 + 4 * (float)random.NextDouble() };
            Current.Body.Food = random.Next(45, 66);
            Current.Body.Water = random.Next(45, 66);
            Current.Body.Wetness = 0.6f;              // 海から上がったばかり
            Current.Pack.Equip(new ItemStack { Id = "worn_trousers", Condition = 0.5f });
            Current.Pack.Equip(new ItemStack { Id = "worn_shoes", Condition = 0.5f });
            Current.Pack.Add(new ItemStack { Id = "rag" });
            Current.Pack.Add(new ItemStack { Id = "torch" });
            return Current;
        }

        /// <summary>死んだ人を記録に移す。二度呼んでも記録は増えない。</summary>
        public LifeRecord Bury()
        {
            return Current != null && Current.Body.Dead ? Close(Current.Body.CauseOfDeath) : null;
        }

        /// <summary>生きているうちに、本人が新しく始めることを選んだ。人数が合うように記録には残す。</summary>
        public LifeRecord Leave() => Current == null ? null : Current.Body.Dead ? Bury() : Close("left");

        LifeRecord Close(string cause)
        {
            var r = new LifeRecord
            {
                Number = Current.Number, InfectedKilled = Current.InfectedKilled, SecondsAlive = Current.Body.SecondsAlive,
                MetresWalked = Current.MetresWalked, CauseOfDeath = cause
            };
            Past.Add(r);
            Current = null;
            return r;
        }
    }
}
