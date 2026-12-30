using System.Collections.Generic;
using UnityEngine;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>持ち物の画面のための計算。遊びの決まりは Inventory が持ち、ここは並べ方と比べ方だけ。</summary>
    public static class PackModel
    {
        public struct Laid
        {
            public NearbyItem Near; public int X, Y; public bool Turned;
            public int W => Turned ? Near.Item.Type.H : Near.Item.Type.W;
            public int H => Turned ? Near.Item.Type.W : Near.Item.Type.H;
        }

        /// <summary>周囲の物を横4マスに詰める。横に入らない長い物は縦にする。戻り値は要る行の数。</summary>
        public static int Lay(List<NearbyItem> from, bool dropped, List<Laid> to)
        {
            to.Clear(); int rows = 0;
            foreach (var n in from)
            {
                if ((n.Dropped != null) != dropped) continue;
                var l = new Laid { Near = n, Turned = n.Item.Type.W > 4 }; bool ok = false;
                for (l.Y = 0; !ok; l.Y++) for (l.X = 0; l.X + l.W <= 4; l.X++) if (Free(l, to)) { ok = true; break; }
                l.Y--; to.Add(l); rows = Mathf.Max(rows, l.Y + l.H);
            }
            return rows;
        }

        static bool Free(Laid a, List<Laid> all)
        { foreach (var b in all) if (a.X < b.X + b.W && b.X < a.X + a.W && a.Y < b.Y + b.H && b.Y < a.Y + a.H) return false; return true; }

        public static int Warmth(ItemStack s) => s == null ? 0 : Mathf.RoundToInt(100 * s.Type.Insulation * (0.5f + 0.5f * s.Condition));
        public static int Room(ItemStack s) => s == null ? 0 : s.Type.RoomW * s.Type.RoomH;

        /// <summary>その場所の物を外すか替えた時に、詰め直しても入りきらない物。</summary>
        public static void Overflow(Inventory p, Slot off, ItemStack incoming, List<ItemStack> spill)
        {
            spill.Clear();
            ItemStack Stay(Slot k) => k == off ? incoming : p[k];
            var t = new Inventory { Coat = Stay(Slot.Coat), Bag = Stay(Slot.Bag), Vest = Stay(Slot.Vest), Trousers = Stay(Slot.Trousers) };
            var all = new List<ItemStack>(p.Items);
            if (incoming != null) all.Remove(incoming);
            if (p[off] != null) all.Add(p[off]);
            all.Sort((a, b) => b.Type.Size.CompareTo(a.Type.Size));
            foreach (var s in all) if (t.Add(new ItemStack { Id = s.Id, Count = s.Count, Spoiled = s.Spoiled, Untreated = s.Untreated }) > 0) spill.Add(s);
        }
    }
}
