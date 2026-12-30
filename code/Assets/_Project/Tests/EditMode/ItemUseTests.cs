using System;
using NUnit.Framework;
using Vargsund.Core;

public class ItemUseTests
{
    static (ItemUse u, Inventory v, Survivor s, Random r) New(string id, int n = 1)
    { var v = new Inventory(); v.Add(new ItemStack { Id = id, Count = n, Loaded = 1 }); return (new ItemUse(), v, new Survivor { Food = 20, Water = 20 }, new Random(1)); }

    [Test] public void 食べ終わるまで効果が出ず_時間が来たら1つ減る()
    {
        var (u, v, s, r) = New("bean_can", 2); int began = 0; bool? done = null; u.Began += _ => began++; u.Ended += (_, d) => done = d;
        Assert.IsTrue(u.Begin(v.Items[0], v, s)); Assert.IsFalse(u.Begin(v.Items[0], v, s), "二重に始められる");
        u.Tick(5.9f, v, s, r); Assert.AreEqual(20, s.Food); Assert.AreEqual(2, v.CountOf("bean_can")); Assert.Greater(u.Progress, 0.9f);
        u.Tick(0.2f, v, s, r); Assert.Greater(s.Food, 50); Assert.AreEqual(1, v.CountOf("bean_can")); Assert.IsFalse(u.Busy); Assert.AreEqual(1, began); Assert.AreEqual(true, done);
    }

    [Test] public void 途中でやめると減らない()
    {
        var (u, v, s, r) = New("bean_can"); bool? done = null; u.Ended += (_, d) => done = d;
        u.Begin(v.Items[0], v, s); u.Tick(3, v, s, r); u.Cancel(); u.Tick(10, v, s, r);
        Assert.AreEqual(false, done); Assert.AreEqual(1, v.CountOf("bean_can")); Assert.AreEqual(20, s.Food);
    }

    [Test] public void 使う間に手放すと中断する()
    {
        var (u, v, s, r) = New("bean_can"); var i = v.Items[0]; u.Begin(i, v, s); v.Release(i); u.Tick(10, v, s, r); Assert.IsFalse(u.Busy); Assert.AreEqual(20, s.Food);
    }

    [Test] public void 傷が無ければ包帯は始められない()
    {
        var (u, v, s, r) = New("bandage"); Assert.IsFalse(u.Begin(v.Items[0], v, s)); Assert.IsNull(ItemUse.Care(v, s));
        s.Hurt(10, true, "infected", Region.LeftArm); Assert.AreEqual("bandage", ItemUse.Care(v, s).Id);
        Assert.IsTrue(u.Begin(v.Items[0], v, s)); u.Tick(6, v, s, r); Assert.AreEqual(0, s.OpenWounds); Assert.AreEqual(0, v.CountOf("bandage"));
    }

    [Test] public void 手当ては清潔な包帯を先に使う()
    {
        var (_, v, s, _) = New("rag"); v.Add(new ItemStack { Id = "bandage", Count = 1 }); s.Hurt(10, true, "infected", Region.Torso); Assert.AreEqual("bandage", ItemUse.Care(v, s).Id);
    }

    [Test] public void 始められるかの判定と_実際に効くかが一致する()
    {
        foreach (Medicine m in Enum.GetValues(typeof(Medicine)))
            foreach (bool hurt in new[] { false, true })
            {
                var s = new Survivor { Blood = hurt ? 50 : 100, Water = 100 };
                if (hurt) { s[Region.LeftArm].Open = 1; s[Region.LeftArm].Dirty = 1; s[Region.LeftLeg].Broken = true; }
                bool can = s.CanUse(m); Assert.AreEqual(can, s.Use(m), m + " " + hurt);
            }
    }
}
