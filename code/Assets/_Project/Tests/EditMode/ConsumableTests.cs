using System;
using System.Linq;
using NUnit.Framework;
using Vargsund.Core;

public class ConsumableTests
{
    [Test] public void 口にする物と薬には必ず音と時間がある()
    {
        foreach (var t in Catalog.All.Where(t => t.Kind == ItemKind.Food || t.Kind == ItemKind.Drink || t.Kind == ItemKind.Medicine))
        { Assert.IsNotEmpty(t.UseSound ?? "", t.Id); Assert.Greater(t.UseSeconds, 0, t.Id); }
    }

    [Test] public void 未開封の水は安全で_飲み切ると容器も無くなる()
    {
        var v = new Inventory(); var s = new Survivor { Water = 10 }; var r = new Random(1);
        v.Add(new ItemStack { Id = "water_bottle", Loaded = 2 });
        Assert.IsTrue(v.Consume(v.Items[0], s, r)); Assert.AreEqual(1, v.Items.Count);
        Assert.IsTrue(v.Consume(v.Items[0], s, r)); Assert.AreEqual(0, v.Items.Count);
        Assert.AreEqual(70, s.Water, 0.01f); Assert.IsFalse(s.Has(Illness.Cholera));
    }

    [Test] public void 拾った未開封の飲み物は満タンで_処理済み()
    {
        var r = new Random(4);
        for (int i = 0; i < 400; i++) { var d = Catalog.Roll(LootPlace.House, r); if (d.Type.SealedUses == 0) continue; Assert.AreEqual(d.Type.SealedUses, d.Loaded); Assert.IsFalse(d.Untreated); }
    }

    [Test] public void 注射は飲み薬より長く効き_飲み薬で短くならない()
    {
        var s = new Survivor(); s.Use(Medicine.AntibioticShot); s.Use(Medicine.Antibiotic); Assert.AreEqual(1000, s.antibiotic);
    }

    [Test] public void 生理食塩水は血と水を戻し_元気なら使わない()
    {
        Assert.IsFalse(new Survivor { Water = 100 }.Use(Medicine.Saline));
        var s = new Survivor { Blood = 50, Water = 20 }; Assert.IsTrue(s.Use(Medicine.Saline)); Assert.AreEqual(72, s.Blood); Assert.AreEqual(35, s.Water);
    }
}
