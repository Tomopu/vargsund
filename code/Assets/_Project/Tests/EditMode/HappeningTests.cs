using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Vargsund.Core;
using Vargsund.Game;

public class HappeningTests
{
    [Test] public void 最初の出来事は8分から13分の間に起き_次は25分から40分あく()
    {
        for (int s = 1; s < 400; s++) { Assert.That(Happenings.Wait(s, 0), Is.InRange(480f, 780f)); Assert.That(Happenings.Wait(s, 3), Is.InRange(1500f, 2400f)); }
        Assert.AreEqual(Happenings.Wait(7, 1), Happenings.Wait(7, 1));
    }

    [Test] public void 時間がたつと煙が細り_感染者が増え_倒した分は戻らない()
    {
        var h = new Happening { Born = 600 }; Assert.AreEqual(3, h.Gathered(600)); Assert.AreEqual(8, h.Gathered(600 + 900)); Assert.LessOrEqual(h.Gathered(9999), 9);
        Assert.Greater(h.Smoke(700), 0.99f); Assert.Less(h.Smoke(600 + 1000), 0.5f); Assert.AreEqual(0, h.Smoke(600 + Happening.Lasts)); Assert.IsFalse(h.Fresh(600 + Happening.Lasts));
        h.Fallen = 3; Assert.AreEqual(0, h.Standing(600));
    }

    [Test] public void 間に合えば銃と合う弾が必ずあり_遅れると銃は無い()
    {
        for (int s = 1; s < 300; s++)
        {
            var on = Happenings.Load(HappeningKind.Convoy, s, true); var gun = on.Single(i => i.Type.Kind == ItemKind.Gun); Assert.IsTrue(on.Any(i => i.Id == gun.Type.AmmoId)); Assert.That(gun.Loaded, Is.InRange(1, gun.Type.Magazine));
            Assert.IsFalse(Happenings.Load(HappeningKind.Convoy, s, false).Any(i => i.Type.Kind == ItemKind.Gun)); Assert.IsNotEmpty(Happenings.Load(HappeningKind.Cache, s, false));
        }
    }

    [Test] public void 出来事は中断しても残り_前の版の保存も読める()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            var c = new Chronicle(); var a = c.Begin(1); a.NextHappening = 900; a.Happened.Add(new Happening { Born = 500, X = 3, Fallen = 2, Opened = true }); new SaveFile(dir).Write(c);
            var r = new SaveFile(dir).Read().Current; Assert.AreEqual(900, r.NextHappening); Assert.AreEqual(2, r.Happened[0].Fallen); Assert.IsTrue(r.Happened[0].Opened);
            string p = Path.Combine(dir, "chronicle.json"), t = File.ReadAllText(p); int from = t.IndexOf(",\"Happened\""), to = t.IndexOf("900", from) + 3; to = t.IndexOf('}', to); string old = t.Remove(from, to - from); Assert.IsFalse(old.Contains("Happen")); File.WriteAllText(p, old); File.Delete(p + ".old");
            var b = new SaveFile(dir).Read().Current; Assert.NotNull(b); Assert.NotNull(b.Happened); Assert.IsEmpty(b.Happened); Assert.AreEqual(0, b.NextHappening);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test] public void 物音がすると_走らずに見に行き_何も無ければ戻る()
    {
        var m = new InfectedMind(); m.Tick(0.1f, new Senses { Distance = 80, LoudestNoise = 1.2f, NoiseDistance = 60 }); Assert.AreEqual(InfectedState.Suspicious, m.State);
        for (int i = 0; i < 20; i++) m.Tick(0.1f, new Senses { Distance = 80 }); Assert.AreEqual(InfectedState.Search, m.State);
        for (int i = 0; i < 400; i++) m.Tick(0.1f, new Senses { Distance = 80 }); Assert.AreEqual(InfectedState.Search, m.State, "60m先に着く前にやめた");
        for (int i = 0; i < 300; i++) m.Tick(0.1f, new Senses { Distance = 80 }); Assert.AreEqual(InfectedState.Wander, m.State);
    }
}

public class CraftingTests
{
    static ItemStack Of(string id, int n = 1, int loaded = 0) => new ItemStack { Id = id, Count = n, Loaded = loaded };
    static Recipe Find(string id) => Crafting.All.First(r => r.Id == id);

    [Test] public void 包帯は_布2枚と火と水で1つでき_足りない時は何も減らない()
    {
        var p = new Inventory(); p.Add(Of("rag", 2)); p.Add(Of("flask", 1, 2)); var r = Find("bandage");
        Assert.AreEqual(Lack.Fire, Crafting.Check(r, p, default)); Assert.IsNull(Crafting.Make(r, p, default)); Assert.AreEqual(2, p.CountOf("rag"));
        var fire = new Bench { Fire = true }; var got = Crafting.Make(r, p, fire); Assert.AreEqual("bandage", got.Id); Assert.AreEqual(0, p.CountOf("rag")); Assert.AreEqual(1, p.Items.Single().Loaded);
        p.Add(Of("rag", 2)); p.Items.First(i => i.Id == "flask").Loaded = 0; Assert.AreEqual(Lack.Water, Crafting.Check(r, p, fire)); p.Take("rag", 1); Assert.AreEqual(Lack.Parts, Crafting.Check(r, p, fire));
    }

    [Test] public void 添え木は_薪と布で作れる()
    {
        var p = new Inventory(); p.Add(Of("firewood")); p.Add(Of("rag")); Assert.AreEqual("splint", Crafting.Make(Find("splint"), p, default).Id); Assert.IsEmpty(p.Items);
    }

    [Test] public void 服を裂くと布になり_着ている物は裂けない()
    {
        var p = new Inventory(); p.Add(Of("wool_cap")); Assert.AreEqual(1, Crafting.Tear(p.Items[0], p).Count); Assert.IsEmpty(p.Items);
        var coat = Of("wool_coat"); p.Equip(coat); Assert.IsNull(Crafting.Tear(coat, p)); Assert.NotNull(p.Coat); Assert.AreEqual(0, Crafting.Strips(Of("oilskin")));
    }

    [Test] public void 縫うと服が直り_糸は5回で無くなる()
    {
        var p = new Inventory(); var coat = Of("wool_coat"); p.Equip(coat); p.Add(Of("fishing_line")); p.Add(Of("rag", 6));
        for (int i = 1; i <= Crafting.ThreadUses; i++) { coat.Condition = 0.2f; Assert.IsTrue(Crafting.Mend(coat, p)); Assert.AreEqual(0.55f, coat.Condition, 0.01f); Assert.AreEqual(i < Crafting.ThreadUses ? 1 : 0, p.CountOf("fishing_line")); }
        Assert.AreEqual(Lack.Parts, Crafting.CanMend(coat, p)); coat.Condition = 0.95f; Assert.AreEqual(Lack.Nothing, Crafting.CanMend(coat, p));
    }

    [Test] public void 炭は_燃えつきた火から1回だけ取れる()
    {
        var f = new Fire(); f.Feed(); f.Lit = true; Assert.IsNull(Crafting.Rake(f)); f.Tick(9999, 0, true); Assert.AreEqual("charcoal", Crafting.Rake(f).Id); Assert.IsNull(Crafting.Rake(f));
    }
}

public class ColdTests
{
    static float ShiverAt(Surroundings a) { var b = new Survivor { Wetness = 0.6f, Food = 80, Water = 80 }; for (int i = 0; i < 3600; i++) { b.Tick(1, a); if (b.Temperature < 35.5f) return i / 60f; } return 99; }

    [Test] public void 漂着の服では冷え_上着で昼は平気になり_夜はまた冷える()
    {
        var day = new Surroundings { AirCelsius = 5, Wind = 0.38f, Insulation = 0.17f }; Assert.That(ShiverAt(day), Is.InRange(7f, 16f)); day.Insulation = 0.6f; Assert.AreEqual(99, ShiverAt(day));
        var night = new Surroundings { AirCelsius = -1, Wind = 0.3f, Insulation = 0.6f }; Assert.That(ShiverAt(night), Is.InRange(8f, 25f)); night.Indoors = true; night.AirCelsius = 3; night.Wind = 0; Assert.AreEqual(99, ShiverAt(night));
    }

    [Test] public void 嵐の中でも最初の10分では死なない()
    { var b = new Survivor { Wetness = 1 }; b.Tick(600, new Surroundings { AirCelsius = -4, Wind = 0.9f, Rain = 1, Insulation = 0.17f }); Assert.IsFalse(b.Dead); Assert.Greater(b.Health, 70); }
}
