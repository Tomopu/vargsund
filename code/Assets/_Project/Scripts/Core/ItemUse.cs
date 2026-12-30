using System;

namespace Vargsund.Core
{
    /// <summary>食べる・飲む・手当てする間の時間。終わるまで効果は出ず、途中でやめれば減らない。</summary>
    public sealed class ItemUse
    {
        public ItemStack Item { get; private set; }
        public Region? At { get; private set; }           // 選んだ部位。null なら一番ひどい所
        public float Total { get; private set; }
        public float Left { get; private set; }
        public bool Busy => Item != null;
        public float Progress => Item == null ? 0 : 1 - Left / Total;

        public event Action<ItemStack> Began;
        public event Action<ItemStack, bool> Ended;       // true は使い終わり、false は中断

        public static bool Possible(ItemStack s, Inventory pack, Survivor body, Region? at = null)
        {
            if (s == null || body.Dead || !pack.Items.Contains(s)) return false;
            return s.Type.Kind switch
            {
                ItemKind.Food => true,
                ItemKind.Drink => s.Loaded > 0,
                ItemKind.Medicine => body.CanUse(s.Type.Heals.Value, at),
                _ => false,
            };
        }

        public bool Begin(ItemStack s, Inventory pack, Survivor body, Region? at = null)
        {
            if (Busy || !Possible(s, pack, body, at)) return false;
            Item = s; At = at; Total = Left = Math.Max(0.1f, s.Type.UseSeconds);
            Began?.Invoke(s);
            return true;
        }

        public void Cancel() { if (Busy) End(false); }

        public void Tick(float dt, Inventory pack, Survivor body, Random random)
        {
            if (!Busy) return;
            if (!Possible(Item, pack, body, At)) { End(false); return; }     // 途中で置いた、血が自然に止まった
            Left -= dt;
            if (Left <= 0) End(pack.Consume(Item, body, random, At));
        }

        void End(bool done) { var s = Item; Item = null; Left = 0; Ended?.Invoke(s, done); }

        /// <summary>手当てボタンで使う物。出血、骨折、汚れた傷の順。清潔な包帯を布きれより先に使う。</summary>
        public static ItemStack Care(Inventory pack, Survivor body)
        {
            foreach (string id in new[] { "bandage", "rag", "splint", "disinfectant" })
                foreach (var s in pack.Items) if (s.Id == id && Possible(s, pack, body)) return s;
            return null;
        }
    }
}
