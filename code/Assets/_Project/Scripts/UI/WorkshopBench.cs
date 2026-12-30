using System.Collections.Generic;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>作る画面と Crafting・Workshop の間をつなぐ。始めるのは Workshop.Actions の Do に任せるので、決まりは1か所のまま。</summary>
    public sealed class WorkshopBench : IWorkbench
    {
        readonly WorldRun run; readonly List<ItemAction> acts = new List<ItemAction>();
        public WorkshopBench(WorldRun run) => this.run = run;
        Inventory Pack => run.Game.Life.Pack;

        public void List(List<CraftItem> to)
        {
            var at = run.Workshop.Here; int water = 0; foreach (var i in Pack.Items) if (i.Type.Kind == ItemKind.Drink && i.Type.SealedUses == 0) water += i.Loaded;
            foreach (var r in Crafting.All)
            {
                bool any = false; foreach (var (id, _) in r.Needs) any |= Pack.CountOf(id) > 0; if (!any) continue;
                var c = new CraftItem { Id = r.Id, Gives = r.Gives, Word = r.Word, Count = r.Count, Seconds = r.Seconds, Loud = r.Noise > 0, Why = Say(Crafting.Check(r, Pack, at)) };
                foreach (var (id, n) in r.Needs) c.Parts.Add(new CraftPart { Item = id, Have = Pack.CountOf(id), Need = n });
                if (r.Fire) c.Parts.Add(new CraftPart { Icon = "flame", Word = "craft.fire", Have = at.Fire ? 1 : 0, Need = 1, Kept = true });
                if (r.Water) c.Parts.Add(new CraftPart { Icon = "fill", Word = "craft.water", Have = water, Need = 1 });
                to.Add(c);
            }
            foreach (var i in Pack.Items)
            {
                int n = Crafting.Strips(i); if (n == 0 || to.Exists(c => c.Id == "tear." + i.Id)) continue;
                var c = new CraftItem { Id = "tear." + i.Id, Gives = Crafting.Cloth, Word = "make.tear", Count = n, Seconds = 3.5f }; c.Parts.Add(new CraftPart { Item = i.Id, Have = Pack.CountOf(i.Id), Need = 1 }); to.Add(c);
            }
        }

        static string Say(Lack l) => l switch { Lack.None => null, Lack.Fire => "tell.need_fire", Lack.Water => "tell.need_water", _ => "tell.no_parts" };

        public bool Begin(CraftItem c)
        {
            string with = c.Parts[0].Item; var s = Pack.Items.Find(i => i.Id == with); if (s == null) return false; acts.Clear(); run.Workshop.Actions(s, acts);
            foreach (var a in acts) if (a.Key == c.Word && a.Enabled) { a.Do(); return run.Doing.Busy; } return false;
        }
    }
}
