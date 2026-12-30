using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Vargsund.Core;

/// <summary>2026-12-30 に足した食べ物12種と、品物の印。</summary>
public class FoodTests
{
    static readonly string[] New = { "peach_can", "meat_can", "oats", "honey", "cured_sausage", "ration_pack", "carrot", "mushroom", "grilled_mushroom", "raw_meat", "grilled_meat", "rehydration_salts" };
    static readonly string[] Made = { "grilled_mushroom", "grilled_meat" };

    static HashSet<string> Found(LootPlace p, int n = 4000) { var r = new Random(5); var s = new HashSet<string>(); for (int i = 0; i < n; i++) s.Add(Catalog.Roll(p, r).Id); return s; }
    static IEnumerable<LootPlace> Places => Enum.GetValues(typeof(LootPlace)).Cast<LootPlace>();

    [Test] public void 足した食べ物は_どこかで拾えるか_火で作れる()
    {
        var all = new HashSet<string>(Places.SelectMany(p => Found(p)));
        foreach (var id in New.Except(Made).Where(i => !Catalog.Get(i).Pending)) Assert.IsTrue(all.Contains(id), id);
        foreach (var id in Made) { Assert.IsFalse(all.Contains(id), id); Assert.IsTrue(New.Any(r => Fire.Cooked(r) == id), id); }
    }

    [Test] public void 絵と立体の無い品物は_どの場所でも出ない()
    { foreach (var p in Places) foreach (var id in Found(p)) Assert.IsFalse(Catalog.Get(id).Pending, p + " " + id); }

    [Test] public void 腐らない物は_傷んで出ない()
    {
        var r = new Random(2); int bad = 0;
        foreach (var p in Places) for (int i = 0; i < 1500; i++) { var s = Catalog.Roll(p, r); if (!s.Spoiled) continue; bad++; Assert.IsFalse(s.Type.Keeps, s.Id); }
        Assert.Greater(bad, 50, "生ものは今までどおり傷む");
    }

    [Test] public void 焼くと_安全になり_腹にたまる()
    {
        foreach (var raw in new[] { "mushroom", "raw_meat" })
        {
            var done = Catalog.Get(Fire.Cooked(raw)); Assert.IsTrue(Catalog.Get(raw).Raw); Assert.IsFalse(done.Raw); Assert.Greater(done.Food, Catalog.Get(raw).Food * 2);
            int ill = 0; for (int i = 0; i < 100; i++) { var b = new Survivor(); var v = new Inventory(); v.Add(new ItemStack { Id = done.Id }); v.Consume(v.Items[0], b, new Random(i)); if (b.Has(Illness.FoodPoisoning)) ill++; } Assert.AreEqual(0, ill);
            for (int i = 0; i < 100; i++) { var b = new Survivor(); var v = new Inventory(); v.Add(new ItemStack { Id = raw }); v.Consume(v.Items[0], b, new Random(i)); if (b.Has(Illness.FoodPoisoning)) ill++; } Assert.That(ill, Is.InRange(30, 70));
        }
    }

    [Test] public void 経口補水の粉は_一回で水を大きく戻し_無くなる()
    {
        var b = new Survivor { Water = 20 }; var v = new Inventory(); v.Add(new ItemStack { Id = "rehydration_salts", Loaded = 1 });
        Assert.IsTrue(v.Consume(v.Items[0], b, new Random(1))); Assert.AreEqual(65, b.Water, 0.01f); Assert.IsEmpty(v.Items); Assert.IsFalse(b.Has(Illness.Cholera));
    }

    [Test] public void 印は_今ある仕組みの値と合っている()
    { Assert.AreEqual(3, Catalog.Get("flask").Holds); Assert.IsTrue(Catalog.Get("matches").Lights); Assert.AreEqual(1, Catalog.Get("torch").Cells); foreach (var t in Catalog.All.Where(t => t.Kind == ItemKind.Melee)) { Assert.Greater(t.SwingSeconds, 0, t.Id); Assert.Less(t.SwingSeconds, t.Interval, t.Id); Assert.IsNotEmpty(t.SwingSound ?? "", t.Id); } }
}
