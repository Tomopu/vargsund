using System;
using NUnit.Framework;
using Vargsund.Core;

public class ItemAndInfectedTests
{
    [Test] public void 容量を超える分は残り_袋で広がる()
    {
        var v = new Inventory();
        Assert.AreEqual(0, v.Add(new ItemStack { Id = "bat" }));
        Assert.AreEqual(1, v.Add(new ItemStack { Id = "wool_coat" }));
        v.Bag = new ItemStack { Id = "canvas_bag" };
        Assert.AreEqual(0, v.Add(new ItemStack { Id = "wool_coat" }));
        Assert.LessOrEqual(v.Used, v.Room);
    }

    [Test] public void 弾は重なり_再装填で必要な分だけ減る()
    {
        var v = new Inventory { Held = new ItemStack { Id = "pistol", Loaded = 3 } };
        v.Add(new ItemStack { Id = "pistol_round", Count = 10 }); v.Add(new ItemStack { Id = "pistol_round", Count = 6 });
        Assert.AreEqual(1, v.Items.Count);
        Assert.AreEqual(14, v.Reload()); Assert.AreEqual(17, v.Held.Loaded); Assert.AreEqual(2, v.CountOf("pistol_round"));
    }

    [Test] public void 傷んだ物と普通の物は重ならない()
    {
        var v = new Inventory();
        v.Add(new ItemStack { Id = "fish_can" }); v.Add(new ItemStack { Id = "fish_can", Spoiled = true });
        Assert.AreEqual(2, v.Items.Count);
    }

    [Test] public void 効かない包帯は減らない()
    {
        var v = new Inventory(); v.Add(new ItemStack { Id = "bandage" });
        Assert.IsFalse(v.Consume(v.Items[0], new Survivor(), new Random(1))); Assert.AreEqual(1, v.CountOf("bandage"));
    }

    [Test] public void 空の水筒は飲めず_飲んでも器は残る()
    {
        var v = new Inventory(); v.Add(new ItemStack { Id = "flask", Loaded = 1 }); var s = new Survivor { Water = 10 };
        Assert.IsTrue(v.Consume(v.Items[0], s, new Random(1))); Assert.AreEqual(50, s.Water, 0.01f);
        Assert.IsFalse(v.Consume(v.Items[0], s, new Random(1))); Assert.AreEqual(1, v.Items.Count);
    }

    [Test] public void どの場所の物資も名簿にある()
    {
        var r = new Random(7);
        foreach (LootPlace p in Enum.GetValues(typeof(LootPlace)))
            for (int i = 0; i < 300; i++) Assert.NotNull(Catalog.Roll(p, r).Type);
    }

    [Test] public void 正面の人には気づいて走り_背後の静かな人には気づかない()
    {
        var front = new InfectedMind(); var back = new InfectedMind();
        var f = new Senses { Distance = 10, AngleFromFacing = 5, LineOfSight = true, PlayerMoving = true };
        var b = f; b.AngleFromFacing = 170; b.PlayerCrouched = true;
        for (int i = 0; i < 40; i++) { front.Tick(0.1f, f); back.Tick(0.1f, b); }
        Assert.AreEqual(InfectedState.Chase, front.State); Assert.AreEqual(InfectedState.Wander, back.State);
    }

    [Test] public void 銃声は遠くへ届き_壁で弱まる()
    {
        Assert.GreaterOrEqual(InfectedMind.Heard(120, 100, 0), 1); Assert.Less(InfectedMind.Heard(120, 100, 1), 1);
    }

    [Test] public void 見失うと探し_やがて諦める()
    {
        var m = new InfectedMind { State = InfectedState.Chase, Awareness = 1 };
        var gone = new Senses { Distance = 60 };
        for (int i = 0; i < 80; i++) m.Tick(0.1f, gone);
        Assert.AreEqual(InfectedState.Search, m.State);
        for (int i = 0; i < 200; i++) m.Tick(0.1f, gone);
        Assert.AreEqual(InfectedState.Wander, m.State);
    }
}
