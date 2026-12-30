using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    /// <summary>
    /// 物入れ1つ分の中身。品物の縦横の大きさどおりにマス目へ詰める。置き場所ごとに1つ持ち、Life と一緒に保存できる。
    /// 持ち物との出し入れは「全部入るか、何も変えないか」のどちらか。中の品物の In は使わない。
    /// </summary>
    [Serializable]
    public sealed class Stash
    {
        public int W = 6, H = 6;
        public List<ItemStack> Items = new List<ItemStack>();

        public Stash() { }
        public Stash(int w, int h) { W = w; H = h; }

        public int Room => W * H;
        public int Used { get { int n = 0; foreach (var i in Items) n += i.Type.Size; return n; } }

        public ItemStack At(int x, int y)
        {
            foreach (var i in Items) if (x >= i.X && x < i.X + i.Wide && y >= i.Y && y < i.Y + i.Tall) return i;
            return null;
        }

        /// <summary>そこに置けるか。ignore は動かしている本人。</summary>
        public bool Fits(ItemType t, int x, int y, bool turned, ItemStack ignore = null)
        {
            int w = turned ? t.H : t.W, h = turned ? t.W : t.H;
            if (x < 0 || y < 0 || x + w > W || y + h > H) return false;
            foreach (var i in Items) if (i != ignore && x < i.X + i.Wide && i.X < x + w && y < i.Y + i.Tall && i.Y < y + h) return false;
            return true;
        }

        /// <summary>重ねられる同じ品物か。Inventory と同じ決まり。</summary>
        public static bool Same(ItemStack a, ItemStack b) => a.Id == b.Id && a.Spoiled == b.Spoiled && a.Untreated == b.Untreated;
        static int Gap(ItemStack i) => Math.Max(0, i.Type.Stack - i.Count);

        /// <summary>選んだマスへ、s の全部が入るか。同じ品物の上なら重ねる。</summary>
        public bool Takes(ItemStack s, int x, int y, bool turned)
        {
            var under = At(x, y);
            return under != null && under != s && Same(under, s) ? Gap(under) >= s.Count : s.Count <= s.Type.Stack && Fits(s.Type, x, y, turned, s);
        }

        /// <summary>外から来た物を、選んだマスへ入れる。全部入らなければ何も変えずに false。</summary>
        public bool Insert(ItemStack s, int x, int y, bool turned)
        {
            if (Items.Contains(s) || !Takes(s, x, y, turned)) return false;
            var under = At(x, y); if (under != null) { under.Count += s.Count; return true; }
            Put(s, x, y, turned); return true;
        }

        /// <summary>外から来た物を、空いている所へ入れる。全部入らなければ何も変えずに false。</summary>
        public bool Insert(ItemStack s)
        {
            if (Items.Contains(s) || !Find(s, out int x, out int y, out bool turned, out int rest)) return false;
            int left = s.Count - rest; foreach (var i in Items) { if (left == 0) break; if (!Same(i, s)) continue; int n = Math.Min(left, Gap(i)); i.Count += n; left -= n; }
            s.Count = rest; if (rest > 0) Put(s, x, y, turned); return true;
        }

        /// <summary>全部入る所があるか。rest は、今ある山に重ねた後に残って、新しいマスが要る数。</summary>
        bool Find(ItemStack s, out int x, out int y, out bool turned, out int rest)
        {
            x = y = 0; turned = false; rest = s.Count; foreach (var i in Items) if (Same(i, s)) rest -= Math.Min(rest, Gap(i));
            if (rest == 0) return true; if (rest > s.Type.Stack) return false;
            for (int n = 0; n < (s.Type.W == s.Type.H ? 1 : 2); n++) for (y = 0; y < H; y++) for (x = 0; x < W; x++) if (Fits(s.Type, x, y, n == 1)) { turned = n == 1; return true; }
            return false;
        }

        void Put(ItemStack s, int x, int y, bool turned) { s.In = Container.Pockets; s.X = x; s.Y = y; s.Turned = turned; Items.Add(s); }

        /// <summary>中で動かす。同じ品物の上なら、入る分だけ重ねる。だめなら何も変えずに false。</summary>
        public bool Move(ItemStack s, int x, int y, bool turned)
        {
            if (!Items.Contains(s)) return false; var under = At(x, y);
            if (under != null && under != s && Same(under, s) && Gap(under) > 0) { int n = Math.Min(s.Count, Gap(under)); under.Count += n; s.Count -= n; if (s.Count == 0) Items.Remove(s); return true; }
            if (!Fits(s.Type, x, y, turned, s)) return false; s.X = x; s.Y = y; s.Turned = turned; return true;
        }

        public bool Remove(ItemStack s) => Items.Remove(s);

        // ---- 持ち物との出し入れ

        /// <summary>持ち物から、選んだマスへしまう。着ている物なら脱ぐ。</summary>
        public bool Store(Inventory pack, ItemStack s, int x, int y, bool turned) => s != null && Takes(s, x, y, turned) && pack.Release(s) && Insert(s, x, y, turned);
        /// <summary>持ち物から、空いている所へしまう。</summary>
        public bool Store(Inventory pack, ItemStack s) => s != null && !Items.Contains(s) && Find(s, out _, out _, out _, out _) && pack.Release(s) && Insert(s);

        /// <summary>持ち物の選んだマスへ、全部が入るか。</summary>
        public static bool Takes(Inventory pack, ItemStack s, Container c, int x, int y, bool turned)
        {
            var under = pack.At(c, x, y); return under != null && under != s && Same(under, s) ? Gap(under) >= s.Count : s.Count <= s.Type.Stack && pack.Fits(s.Type, c, x, y, turned, s);
        }

        /// <summary>持ち物の選んだマスへ出す。</summary>
        public bool Take(Inventory pack, ItemStack s, Container c, int x, int y, bool turned)
        {
            if (!Items.Contains(s) || !Takes(pack, s, c, x, y, turned)) return false; pack.Insert(s, c, x, y, turned); Items.Remove(s); return true;
        }

        /// <summary>持ち物の空いている所へ出す。</summary>
        public bool Take(Inventory pack, ItemStack s)
        {
            if (!Items.Contains(s) || !Holds(pack, s)) return false; pack.Add(s); Items.Remove(s); return true;
        }

        static bool Holds(Inventory pack, ItemStack s)
        {
            int rest = s.Count; foreach (var i in pack.Items) if (Same(i, s)) rest -= Math.Min(rest, Gap(i)); if (rest == 0) return true; if (rest > s.Type.Stack) return false;
            for (var c = Container.Pockets; c <= Container.Trousers; c++) { var (w, h) = pack.GridOf(c); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (pack.Fits(s.Type, c, x, y, false) || pack.Fits(s.Type, c, x, y, true)) return true; }
            return false;
        }

        /// <summary>出してそのまま身に着ける。前の物は持ち物へ戻る。戻しきれなければ何も変えずに false。</summary>
        public bool Wear(Inventory pack, ItemStack s, Slot at)
        {
            if (!Items.Contains(s) || !Inventory.Suits(s.Type, at)) return false; int x = s.X, y = s.Y; bool turned = s.Turned;
            if (!pack.Equip(s, at)) { s.X = x; s.Y = y; s.Turned = turned; return false; }
            Items.Remove(s); return true;
        }
    }
}
