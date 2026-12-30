using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>物を作る・直す。品物を選ぶと、それでできることが並ぶ。時間のかかる間は Camp.Doing を使い、動くとやめて何も減らない。</summary>
    public sealed class Workshop
    {
        readonly WorldRun run; readonly GameSession game;
        public Workshop(WorldRun run) { this.run = run; game = run.Game; }
        Inventory Pack => game.Life.Pack;
        Vector3 Feet => game.Player.transform.position;
        /// <summary>作り終えた。試験と、覚え書きに使う。</summary>
        public event System.Action<string> Made;

        public Bench Here { get { var f = run.Camp.Closest(2.1f); return new Bench { Fire = f != null && f.Lit, AshPile = Crafting.Cold(f) }; } }
        static string Say(Lack l) => l switch { Lack.Fire => "tell.need_fire", Lack.Water => "tell.need_water", Lack.None => null, _ => "tell.no_parts" };

        /// <summary>その品物を材料にする作り方と、裂く・縫うを足す。材料が1種類でも足りない作り方は、材料が半分以上そろった時だけ理由つきで見せる。</summary>
        public void Actions(ItemStack s, List<ItemAction> l)
        {
            bool free = !run.Camp.Doing.Busy; var at = Here;
            foreach (var r in Crafting.All)
            {
                if (!r.Uses(s.Id)) continue; int have = 0; foreach (var (id, _) in r.Needs) if (Pack.CountOf(id) > 0) have++; if (have < r.Needs.Length) continue;
                var why = Crafting.Check(r, Pack, at); var make = r; l.Add(new ItemAction { Key = r.Word, Icon = r.Icon, Enabled = free && why == Lack.None, Why = Say(why), Do = () => Begin(make) });
            }
            if (Crafting.Strips(s) > 0 && Pack.Items.Contains(s)) l.Add(new ItemAction { Key = "make.tear", Icon = "sl_coat", Enabled = free, Do = () => Work("make.tear", "sl_coat", 3.5f, () => Crafting.Tear(s, Pack)) });
            Repairs(s, l);
        }

        /// <summary>持ち物の画面から選べるのは、縫って直すだけ。ほかは「作る」の画面（IWorkbench）が Actions を使う。</summary>
        public void Repairs(ItemStack s, List<ItemAction> l)
        {
            bool free = !run.Camp.Doing.Busy; var mend = Crafting.CanMend(s, Pack);
            if (mend != Lack.Nothing) l.Add(new ItemAction { Key = "make.mend", Icon = "dress", Enabled = free && mend == Lack.None, Why = mend == Lack.None ? null : "tell.need_thread", Do = () => run.Camp.Doing.Begin("make.mend", "dress", 10, () => { if (Crafting.Mend(s, Pack)) Done("make.mend"); }) });
        }

        void Begin(Recipe r)
        {
            if (r.Noise > 0) foreach (var i in game.Infected) i.Hear(Feet + Vector3.up, r.Noise);
            Work(r.Word, r.Icon, r.Seconds, () => Crafting.Make(r, Pack, Here));
        }

        void Work(string key, string icon, float seconds, System.Func<ItemStack> make)
            => run.Camp.Doing.Begin(key, icon, seconds, () => { var got = make(); if (got == null) { run.Camp.Tell("tell.no_parts"); return; } run.Camp.Gain(got); Done(key); });

        void Done(string key) { run.Camp.Tell("tell.made"); Made?.Invoke(key); game.Save(); }

        /// <summary>燃えつきた火から炭を拾う。</summary>
        public Offer Look(out System.Action act)
        {
            act = null; if (game.Life == null || run.Camp.Doing.Busy) return default;
            var f = run.Camp.Closest(2.1f); if (!Crafting.Cold(f)) return default;
            act = () => Work("offer.rake", "take", 3, () => Crafting.Rake(f)); return new Offer { Key = "offer.rake", Icon = "take", Enabled = true };
        }
    }
}
