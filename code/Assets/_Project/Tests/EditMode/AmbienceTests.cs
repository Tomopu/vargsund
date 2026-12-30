using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Vargsund.Core;

public class AmbienceTests
{
    static List<Caller> Callers() => new List<Caller>
    {
        new Caller { Id = "song", Clips = 5, When = DayPart.Dawn | DayPart.Day, Where = Place.Forest, MinGap = 8, MaxGap = 40, MaxReplies = 3 },
        new Caller { Id = "crow", Clips = 4, When = DayPart.Day, Where = Place.Forest | Place.Shore, MinGap = 20, MaxGap = 90 },
        new Caller { Id = "owl", Clips = 4, When = DayPart.Night, Where = Place.Forest, MinGap = 20, MaxGap = 80, MaxReplies = 2 },
    };

    static List<(float t, Call c)> Listen(AmbienceDirector d, float seconds, float hour, float rain = 0)
    {
        var all = new List<(float, Call)>(); var now = new List<Call>();
        for (float t = 0; t < seconds; t += 0.1f) { now.Clear(); d.Tick(0.1f, hour, Place.Forest, rain, now); foreach (var c in now) all.Add((t, c)); }
        return all;
    }

    [Test] public void 昼に鳥が_夜にフクロウが鳴く()
    {
        Assert.IsFalse(Listen(new AmbienceDirector(Callers(), 1), 600, 12).Any(x => x.c.Id == "owl"));
        var night = Listen(new AmbienceDirector(Callers(), 1), 600, 23);
        Assert.IsNotEmpty(night); Assert.IsTrue(night.All(x => x.c.Id == "owl"));
    }

    [Test] public void 同じ録音は続かず_声が重なりすぎない()
    {
        var all = Listen(new AmbienceDirector(Callers(), 3), 3600, 12);
        foreach (var g in all.GroupBy(x => x.c.Id)) { var l = g.Select(x => x.c.Clip).ToList(); for (int i = 1; i < l.Count; i++) Assert.AreNotEqual(l[i - 1], l[i], g.Key); }
        for (int i = 1; i < all.Count; i++) Assert.Greater(all[i].t - all[i - 1].t, 0.7f);
    }

    [Test] public void 一時間聴いても同じ並びが戻らない()
    {
        var all = Listen(new AmbienceDirector(Callers(), 5), 3600, 12);
        var seen = new HashSet<string>();
        for (int i = 0; i + 6 <= all.Count; i++)
            Assert.IsTrue(seen.Add(string.Join("|", all.Skip(i).Take(6).Select((x, n) => $"{x.c.Id}{x.c.Clip}@{(n == 0 ? 0 : x.t - all[i].t):F0}"))));
        Assert.Greater(all.Count, 60);
    }

    [Test] public void 銃声で黙り_雨の日はまばらになる()
    {
        var d = new AmbienceDirector(Callers(), 7); d.Startle(200);
        Assert.IsEmpty(Listen(d, 60, 12)); Assert.IsNotEmpty(Listen(d, 200, 12));
        Assert.Less(Listen(new AmbienceDirector(Callers(), 7), 1800, 12, 1).Count, Listen(new AmbienceDirector(Callers(), 7), 1800, 12).Count / 2);
    }

    [Test] public void 走ると荷物が鳴り_しゃがむと静かになる()
    {
        var v = new Inventory { Bag = new ItemStack { Id = "canvas_bag" } };
        float empty = GearNoise.Step(v, true, false).Rattle;
        for (int i = 0; i < 3; i++) v.Add(new ItemStack { Id = "fish_can", Count = 3 });
        v.Add(new ItemStack { Id = "flask" });
        var run = GearNoise.Step(v, true, false); var sneak = GearNoise.Step(v, false, true);
        Assert.AreEqual(0, empty); Assert.Greater(run.Rattle, 0.3f); Assert.Less(sneak.Rattle, run.Rattle / 3); Assert.Greater(GearNoise.Carry(run), GearNoise.Carry(sneak));
    }
}
