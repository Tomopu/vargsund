using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;

public class GridAndBindingTests
{
    static void NoOverlap(Inventory v)
    {
        foreach (var i in v.Items) Assert.IsTrue(v.Fits(i.Type, i.In, i.X, i.Y, i.Turned, i), i.Id);
        Assert.AreEqual(v.Items.Count, v.Items.Distinct().Count());
    }

    [Test] public void 長い物は回して入り_重なる所と外には置けない()
    {
        var v = new Inventory(); v.Add(new ItemStack { Id = "bat" }); var bat = v.Items[0];
        Assert.IsTrue(bat.Turned); Assert.AreEqual((3, 1), (bat.Wide, bat.Tall));
        v.Add(new ItemStack { Id = "torch" }); var torch = v.Items[1];
        Assert.IsFalse(v.Move(torch, Container.Pockets, 1, 0, false)); Assert.IsFalse(v.Move(torch, Container.Pockets, 4, 0, false)); Assert.IsFalse(v.Move(torch, Container.Bag, 0, 0, false));
        Assert.IsTrue(v.Move(bat, Container.Pockets, 1, 1, true)); NoOverlap(v);
    }

    [Test] public void 同じ品物の上に動かすと重なり_あふれた分は残る()
    {
        var v = new Inventory(); v.Add(new ItemStack { Id = "fish_can", Count = 3 }); v.Add(new ItemStack { Id = "fish_can", Count = 2 });
        v.Items[0].Count = 2; var b = v.Items[1];
        Assert.IsTrue(v.Move(b, Container.Pockets, v.Items[0].X, v.Items[0].Y, false)); Assert.AreEqual(3, v.Items[0].Count); Assert.AreEqual(1, b.Count);
    }

    [Test] public void 猟銃はポケットに入らず_手か袋に持つ()
    {
        var v = new Inventory(); var gun = new ItemStack { Id = "rifle" };
        Assert.AreEqual(1, v.Add(gun)); Assert.IsTrue(v.Equip(gun)); Assert.AreSame(gun, v.Held);
        v.Bag = new ItemStack { Id = "canvas_bag" }; Assert.AreEqual(0, v.Add(new ItemStack { Id = "rifle" }));
    }

    [Test] public void 小さい服への着替えで入りきらなければ_何も失わず元のまま()
    {
        var v = new Inventory { Coat = new ItemStack { Id = "oilskin" } };
        for (int i = 0; i < 14; i++) Assert.AreEqual(0, v.Add(new ItemStack { Id = "torch" }));
        var before = v.Items.Select(i => (i, i.In, i.X, i.Y)).ToList(); var old = v.Coat;
        Assert.IsFalse(v.Equip(new ItemStack { Id = "wool_coat" }));
        Assert.AreSame(old, v.Coat); CollectionAssert.AreEqual(before, v.Items.Select(i => (i, i.In, i.X, i.Y)).ToList());
    }

    [Test] public void でたらめに動かしても重ならず_数が変わらない()
    {
        var r = new System.Random(9); var v = new Inventory { Coat = new ItemStack { Id = "oilskin" }, Bag = new ItemStack { Id = "canvas_bag" } };
        foreach (string id in new[] { "hatchet", "flask", "pistol", "torch", "splint", "bandage", "bat" }) v.Add(new ItemStack { Id = id });
        int n = v.Items.Count;
        for (int k = 0; k < 4000; k++) v.Move(v.Items[r.Next(v.Items.Count)], (Container)r.Next(3), r.Next(-1, 6), r.Next(-1, 6), r.Next(2) == 0);
        NoOverlap(v); Assert.AreEqual(n, v.Items.Count); v.Tidy(); NoOverlap(v); Assert.AreEqual(n, v.Items.Count);
    }

    [Test] public void ボタンを入れ替えても_どの操作も失わない()
    {
        var m = new PadMap(); var r = new System.Random(2); var acts = PadMap.Default().Where(a => a != Act.None).ToArray();
        for (int i = 0; i < 2000; i++) { m.Assign((PadButton)r.Next(16), acts[r.Next(acts.Length)]); Assert.IsTrue(m.Complete, i.ToString()); }
        Assert.AreEqual(Act.Pause, m[PadButton.Menu]);
    }

    [TestCase(false, 667, 375)] [TestCase(false, 712, 354)] [TestCase(false, 750, 381)] [TestCase(true, 1376, 1007)] [TestCase(true, 1133, 719)]
    public void 最初の配置は_重ならず画面に収まる(bool tablet, float w, float h)
    {
        foreach (var l in new[] { TouchLayout.Default(tablet), TouchLayout.Default(tablet).Mirrored() })
        {
            var before = l.Copy(); l.Clamp(w, h);
            Assert.IsEmpty(l.Overlaps(w, h).Select(p => p.Item1.Act + "/" + p.Item2.Act)); Assert.IsTrue(l.HasEverything);
            Assert.IsTrue(l.Pieces.All(p => p.Size >= 44));
        }
    }

    [Test] public void 変えた配置が効き_壊れた設定は元に戻る()
    {
        var c = new ControlSettings(); c.Phone = c.Phone.Mirrored(); c.HoldToAim = true;
        var t = new TouchReader(); t.Apply(c, false, new Rect(100, 50, 2200, 1150), 3);
        Assert.Greater(t.StickCentre.x, 1200); Assert.IsTrue(t.LookOnLeft); Assert.IsFalse(t.Buttons.First(b => b.Act == Act.Aim).Toggle);
        var back = JsonUtility.FromJson<ControlSettings>(JsonUtility.ToJson(c)); back.Repair(); Assert.AreEqual(c.Phone.Pieces[0].X, back.Phone.Pieces[0].X, 0.001f);
        back.Phone.Pieces.RemoveAt(3); back.Pad.Acts = new Act[3]; back.Repair(); Assert.IsTrue(back.Phone.HasEverything && back.Pad.Complete);
    }
}
