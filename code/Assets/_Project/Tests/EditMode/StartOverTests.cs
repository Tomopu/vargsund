using System;
using NUnit.Framework;
using Vargsund.Core;

public class StartOverTests
{
    [Test] public void 途中で終えた人も記録に残り_番号が続く()
    {
        var c = new Chronicle(); c.Begin(1); c.Current.Body.SecondsAlive = 300; var r = c.Leave();
        Assert.AreEqual("left", r.CauseOfDeath); Assert.AreEqual(300, r.SecondsAlive); Assert.IsNull(c.Current); Assert.AreNotEqual("cause.left", Words.Get("cause.left"));
        Assert.AreEqual(2, c.Begin(2).Number); Assert.AreEqual(1, c.Past.Count); Assert.IsNull(new Chronicle().Leave());
    }

    [Test] public void 選んだ部位だけに手当てが効く()
    {
        var v = new Inventory(); v.Add(new ItemStack { Id = "bandage", Count = 2 }); var s = new Survivor(); var u = new ItemUse(); var r = new Random(1);
        s[Region.LeftArm].Open = 2; s[Region.RightLeg].Open = 1;
        Assert.IsFalse(u.Begin(v.Items[0], v, s, Region.Head)); Assert.IsTrue(u.Begin(v.Items[0], v, s, Region.RightLeg)); u.Tick(6, v, s, r);
        Assert.AreEqual(0, s[Region.RightLeg].Open); Assert.AreEqual(2, s[Region.LeftArm].Open); Assert.AreEqual(1, v.CountOf("bandage"));
    }
}
