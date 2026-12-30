using System;
using System.Linq;
using NUnit.Framework;
using Vargsund.Core;

public class HearthTests
{
    static Inventory Pack(params (string id, int n)[] items) { var v = new Inventory(); foreach (var (id, n) in items) v.Add(new ItemStack { Id = id, Count = n }); return v; }

    [Test] public void 薪1束で7分燃え_雨ざらしでは早く消える()
    {
        var dry = new Fire { Lit = true }; dry.Feed(); dry.Tick(419, 0, false); Assert.IsTrue(dry.Lit); dry.Tick(2, 0, false); Assert.IsFalse(dry.Lit);
        var wet = new Fire { Lit = true }; wet.Feed(); wet.Tick(140, 1, false); Assert.IsFalse(wet.Lit);
        var roof = new Fire { Lit = true }; roof.Feed(); roof.Tick(400, 1, true); Assert.IsTrue(roof.Lit);
        for (int i = 0; i < 9; i++) roof.Feed(); Assert.LessOrEqual(roof.Left, Fire.Most); Assert.LessOrEqual(roof.Share, 1);
    }

    [Test] public void 足りない物があると火を起こせない()
    {
        Assert.AreEqual(Fire.Trouble.NoWood, Fire.Check(Pack(("matches", 3)), 0, false)); Assert.AreEqual(Fire.Trouble.NoMatches, Fire.Check(Pack(("firewood", 1)), 0, false));
        Assert.AreEqual(Fire.Trouble.TooWet, Fire.Check(Pack(("firewood", 1), ("matches", 2)), 0.9f, false)); Assert.AreEqual(Fire.Trouble.None, Fire.Check(Pack(("firewood", 1), ("matches", 2)), 0.9f, true));
        var v = Pack(("matches", 5)); int lit = 0; for (int i = 0; i < 200; i++) { v = Pack(("matches", 5)); if (Fire.Strike(v, 0.5f, false, 0.6f, new Random(i))) lit++; Assert.AreEqual(4, v.CountOf("matches")); }
        Assert.That(lit, Is.InRange(70, 130)); Assert.IsTrue(Fire.Strike(Pack(("matches", 1)), 0, true, 0, new Random(1)));
    }

    [Test] public void 生の魚は当たることがあり_焼けば当たらない()
    {
        int raw = 0, cooked = 0;
        for (int i = 0; i < 200; i++)
        {
            var a = new Survivor(); var v = Pack(("raw_fish", 1)); v.Consume(v.Items[0], a, new Random(i)); if (a.Has(Illness.FoodPoisoning)) raw++;
            var b = new Survivor(); v = Pack((Fire.Cooked("raw_fish"), 1)); v.Consume(v.Items[0], b, new Random(i)); if (b.Has(Illness.FoodPoisoning)) cooked++;
        }
        Assert.Greater(raw, 60); Assert.AreEqual(0, cooked); foreach (string id in new[] { "raw_fish", "potato" }) Assert.NotNull(Catalog.Get(Fire.Cooked(id))); Assert.IsNull(Fire.Cooked("apple"));
    }

    [Test] public void 火のそばでは_濡れた体が乾いて暖まる()
    {
        var cold = new Survivor { Wetness = 1, Temperature = 34.5f }; var near = new Survivor { Wetness = 1, Temperature = 34.5f }; var air = new Surroundings { AirCelsius = 1, Wind = 0.3f, Insulation = 0.1f };
        cold.Tick(120, air); air.NearFire = true; near.Tick(120, air); Assert.AreEqual(0, near.Wetness, 0.01f); Assert.Greater(near.Temperature, 35.2f); Assert.Less(cold.Temperature, 34.6f);
    }

    [Test] public void 天気は種と時間だけで決まり_晴れから嵐へ飛ばず_どの空も出る()
    {
        var seen = new System.Collections.Generic.HashSet<Sky>();
        for (int seed = 1; seed < 40; seed++)
        {
            Assert.AreEqual(Sky.Overcast, Skies.At(seed, 8, 0.5f)); Sky before = Sky.Overcast; int changes = 0;
            for (float h = 0; h < 96; h += 0.25f)
            { var s = Skies.At(seed, 8, h); Assert.AreEqual(s, Skies.At(seed, 8, h)); seen.Add(s); if (s != before) { changes++; Assert.IsFalse(before == Sky.Clear && s == Sky.Storm); before = s; } }
            Assert.That(changes, Is.InRange(8, 48), "種 " + seed);
        }
        Assert.AreEqual(5, seen.Count);
    }

    [Test] public void 長い行動は終わった時だけ効き_やめると何も起きない()
    {
        var a = new LongAct(); int n = 0; Assert.IsTrue(a.Begin("offer.fill", "water", 2, () => n++)); Assert.IsFalse(a.Begin("x", "", 1, null)); a.Tick(1.9f); Assert.AreEqual(0, n); Assert.Greater(a.Progress, 0.9f); a.Tick(0.2f); Assert.AreEqual(1, n); Assert.IsFalse(a.Busy);
        a.Begin("offer.fill", "water", 2, () => n++); a.Cancel(); a.Tick(5); Assert.AreEqual(1, n);
    }

    [Test] public void 日がたつほど感染者が増え_上限は超えない()
    {
        Assert.Less(Pressure.Crowd(1, false, 12), Pressure.Crowd(50, false, 12)); Assert.Greater(Pressure.Crowd(1, true, 12), Pressure.Crowd(1, false, 12)); Assert.AreEqual(12, Pressure.Crowd(500, true, 12));
        Assert.Greater(Fishing.Chance(7, 0, false), Fishing.Chance(12, 0, false)); Assert.Greater(Fishing.Chance(12, 1, true), 0.1);
    }
}
