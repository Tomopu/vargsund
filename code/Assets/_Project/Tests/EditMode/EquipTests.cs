using System;
using System.Linq;
using NUnit.Framework;
using Vargsund.Core;

public class EquipTests
{
    static ItemStack New(string id) => new ItemStack { Id = id };

    [Test] public void 服は合う場所にだけ着けられ_暖かくなる()
    {
        var v = new Inventory(); float cold = v.Insulation; var cap = New("wool_cap"); v.Add(cap); cap = v.Items[0];
        Assert.IsFalse(v.Equip(cap, Slot.Shoes)); Assert.IsTrue(v.Equip(cap)); Assert.AreSame(cap, v.Head); Assert.IsEmpty(v.Items);
        Assert.Greater(v.Insulation, cold);
    }

    [Test] public void 着替えると前の服は持ち物に戻る()
    {
        var v = new Inventory(); v.Equip(New("worn_trousers")); var old = v.Trousers;
        Assert.IsTrue(v.Equip(New("thick_trousers"))); Assert.IsTrue(v.Items.Contains(old)); Assert.AreEqual("thick_trousers", v.Trousers.Id);
    }

    [Test] public void 中身が入りきらないと脱げず_何も失わない()
    {
        var v = new Inventory(); v.Equip(New("work_vest")); while (v.Add(New("torch")) == 0) { }
        int n = v.Items.Count; Assert.AreEqual(12, n);
        Assert.IsFalse(v.TakeOff(Slot.Vest)); Assert.NotNull(v.Vest); Assert.AreEqual(n, v.Items.Count);
        while (v.Items.Count > 4) v.Items.RemoveAt(v.Items.Count - 1);
        Assert.IsTrue(v.TakeOff(Slot.Vest)); Assert.AreEqual(5, v.Items.Count); Assert.IsTrue(v.Items.All(i => i.In == Container.Pockets));
    }

    [Test] public void 武器は背中と腰から持ち替えられる()
    {
        var v = new Inventory(); var gun = New("rifle"); var pistol = New("pistol");
        Assert.IsFalse(v.Equip(gun, Slot.Hip)); Assert.IsFalse(v.Equip(pistol, Slot.Back));
        Assert.IsTrue(v.Equip(gun, Slot.Back)); Assert.IsTrue(v.Equip(pistol, Slot.Hip));
        Assert.IsTrue(v.Swap(Slot.Back)); Assert.AreSame(gun, v.Held); Assert.IsNull(v.Back);
        Assert.IsFalse(v.Swap(Slot.Hip)); Assert.IsTrue(v.Swap(Slot.Back)); Assert.IsTrue(v.Swap(Slot.Hip)); Assert.AreSame(pistol, v.Held);
    }

    [Test] public void 着ける物には必ず場所があり_名前が両方の言語にある()
    {
        foreach (var t in Catalog.All.Where(t => t.Kind == ItemKind.Clothing || t.Kind == ItemKind.Bag)) Assert.AreNotEqual(Slot.None, t.Wears, t.Id);
        foreach (Slot s in Enum.GetValues(typeof(Slot))) if (s != Slot.None) foreach (Language l in Enum.GetValues(typeof(Language))) Assert.AreNotEqual("slot." + s, Words.Get("slot." + s, l));
    }

    [Test] public void 新しい生存者は古いズボンと靴を身に着けている()
    {
        var a = new Chronicle().Begin(1); Assert.NotNull(a.Pack.Trousers); Assert.NotNull(a.Pack.Shoes); Assert.IsNull(a.Pack.Coat);
    }

    [Test] public void 選んだマスへ拾え_重なる分だけ減る()
    {
        var v = new Inventory(); var can = new ItemStack { Id = "fish_can", Count = 2 };
        Assert.AreEqual(2, v.Insert(can, Container.Pockets, 3, 1, false)); Assert.AreEqual(0, can.Count); Assert.AreEqual((3, 1), (v.Items[0].X, v.Items[0].Y));
        var more = new ItemStack { Id = "fish_can", Count = 2 }; Assert.AreEqual(1, v.Insert(more, Container.Pockets, 3, 1, false)); Assert.AreEqual(1, more.Count);
        Assert.AreEqual(0, v.Insert(New("torch"), Container.Pockets, 3, 1, false)); Assert.AreEqual(1, v.Items.Count);
    }

    [Test] public void 着ている服を手放せるのは_中身が入りきる時だけ()
    {
        var v = new Inventory(); v.Equip(New("work_vest")); while (v.Add(New("torch")) == 0) { }
        var vest = v.Vest; Assert.IsFalse(v.Release(vest)); Assert.AreSame(vest, v.Vest); Assert.AreEqual(12, v.Items.Count);
        v.Items.RemoveRange(8, 4); Assert.IsTrue(v.Release(vest)); Assert.IsNull(v.Vest); Assert.AreEqual(8, v.Items.Count);
    }
}
