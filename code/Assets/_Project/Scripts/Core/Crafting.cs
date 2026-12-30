using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    /// <summary>作れない理由。画面で言葉にする（tell.*）。</summary>
    public enum Lack { None, Parts, Fire, Water, Nothing }

    /// <summary>その場でできること。世界の側が渡す。</summary>
    public struct Bench { public bool Fire, AshPile; }

    /// <summary>作り方1つ。材料は必ず使い切り、結果は1種類。</summary>
    public sealed class Recipe
    {
        public string Id, Gives, Icon = "take"; public int Count = 1; public float Seconds = 5, Noise;     // Noise は感染者に届く m
        public (string id, int n)[] Needs; public bool Fire, Water;
        public string Word => "make." + Id;
        public bool Uses(string item) { foreach (var (id, _) in Needs) if (id == item) return true; return false; }
    }

    /// <summary>物を作る・直す。Unity に依存しない。足りない時は何も減らさない。</summary>
    public static class Crafting
    {
        public const string Thread = "fishing_line", Cloth = "rag"; public const int ThreadUses = 5; public const float Mended = 0.35f, Worn = 0.9f;

        static readonly Recipe[] all =
        {
            new Recipe { Id = "bandage", Gives = "bandage", Needs = new[] { ("rag", 2) }, Fire = true, Water = true, Seconds = 9, Icon = "boil" },
            new Recipe { Id = "splint", Gives = "splint", Needs = new[] { ("firewood", 1), ("rag", 1) }, Seconds = 6, Icon = "splint", Noise = 8 },
        };
        public static IReadOnlyList<Recipe> All => all;

        /// <summary>水が入った水筒。沸かすので、川の水でもよい。</summary>
        static ItemStack Wet(Inventory p) { foreach (var i in p.Items) if (i.Type.Kind == ItemKind.Drink && i.Type.SealedUses == 0 && i.Loaded > 0) return i; return null; }

        public static Lack Check(Recipe r, Inventory pack, in Bench at)
        {
            foreach (var (id, n) in r.Needs) if (pack.CountOf(id) < n) return Lack.Parts;
            if (r.Fire && !at.Fire) return Lack.Fire;
            return r.Water && Wet(pack) == null ? Lack.Water : Lack.None;
        }

        /// <summary>材料を引いて、できた物を返す。もう作れなければ null で、何も減らない。</summary>
        public static ItemStack Make(Recipe r, Inventory pack, in Bench at)
        {
            if (Check(r, pack, at) != Lack.None) return null;
            foreach (var (id, n) in r.Needs) pack.Take(id, n);
            if (r.Water) Wet(pack).Loaded--;
            return new ItemStack { Id = r.Gives, Count = r.Count };
        }

        /// <summary>裂いて取れる布の枚数。大きい服ほど多い。革・ゴム・帆布の物は裂けないので 0。</summary>
        public static int Strips(ItemStack s)
        {
            if (s == null || s.Type.Kind != ItemKind.Clothing) return 0;
            return s.Id switch { "wool_coat" => 4, "thick_trousers" => 3, "worn_trousers" => 2, "wool_cap" => 1, "work_vest" => 2, _ => 0 };
        }

        /// <summary>裂く。着ている物は裂けない。</summary>
        public static ItemStack Tear(ItemStack s, Inventory pack)
        {
            int n = Strips(s); if (n == 0 || !pack.Items.Remove(s)) return null;
            return new ItemStack { Id = Cloth, Count = n };
        }

        static ItemStack Reel(Inventory p) { foreach (var i in p.Items) if (i.Id == Thread) return i; return null; }

        public static Lack CanMend(ItemStack s, Inventory pack)
            => s == null || s.Type.Kind != ItemKind.Clothing && s.Type.Kind != ItemKind.Bag || s.Condition >= Worn ? Lack.Nothing : pack.CountOf(Cloth) < 1 || Reel(pack) == null ? Lack.Parts : Lack.None;

        /// <summary>縫って直す。糸は5回で無くなる。Loaded に使った回数を入れるので、前の保存の糸も新品として扱える。</summary>
        public static bool Mend(ItemStack s, Inventory pack)
        {
            if (CanMend(s, pack) != Lack.None) return false;
            pack.Take(Cloth, 1); var t = Reel(pack); if (++t.Loaded >= ThreadUses) pack.Items.Remove(t);
            s.Condition = Math.Min(1, s.Condition + Mended); return true;
        }

        /// <summary>燃えつきた火から炭を取る。1つの火で1回だけ。</summary>
        public static bool Cold(Fire f) => f != null && !f.Lit && f.Left <= 0 && f.Total > 0;
        public static ItemStack Rake(Fire f) { if (!Cold(f)) return null; f.Total = 0; return new ItemStack { Id = "charcoal" }; }
    }
}
