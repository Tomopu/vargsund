using System;
using System.IO;
using NUnit.Framework;
using Vargsund.Core;
using Vargsund.Game;

public class LifeTests
{
    string dir;
    [SetUp] public void Up() { dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); }
    [TearDown] public void Down() => Directory.Delete(dir, true);

    [Test] public void 死ぬと持ち物を失い_記録だけ残る()
    {
        var c = new Chronicle(); var a = c.Begin(1);
        a.Pack.Coat = new ItemStack { Id = "wool_coat" }; a.Pack.Add(new ItemStack { Id = "pistol" });
        Assert.Throws<InvalidOperationException>(() => c.Begin(2));
        a.Body.Hurt(200, false, "infected");
        var b = c.Begin(2);
        Assert.AreEqual(2, b.Number); Assert.AreEqual(0, b.Pack.CountOf("pistol")); Assert.IsNull(b.Pack.Coat);
        Assert.AreEqual("infected", c.Past[0].CauseOfDeath); Assert.AreEqual(1, c.Past.Count);
    }

    [Test] public void 中断から_病気と薬と持ち物が戻る()
    {
        var c = new Chronicle(); var a = c.Begin(3);
        a.Body.Catch(Illness.Cholera, 0); a.Body.Use(Medicine.Antibiotic);
        a.Pack.Held = new ItemStack { Id = "pistol", Loaded = 6 };
        new SaveFile(dir).Write(c);
        var r = new SaveFile(dir).Read().Current;
        Assert.IsFalse(r.Body.Dead); Assert.AreEqual(6, r.Pack.Held.Loaded); Assert.IsNull(r.Pack.Bag);
        var calm = new Surroundings { AirCelsius = 16, Insulation = 0.5f };
        r.Body.Tick(301, calm);
        Assert.IsFalse(r.Body.Has(Illness.Cholera));
    }

    [Test] public void 死んだ後に保存しても生き返らない()
    {
        var c = new Chronicle(); c.Begin(4).Body.Hurt(200, false, "fall"); c.Bury();
        new SaveFile(dir).Write(c);
        var r = new SaveFile(dir).Read();
        Assert.IsNull(r.Current); Assert.AreEqual(1, r.Past.Count);
    }

    [Test] public void 壊れた記録は一つ前に戻る()
    {
        var s = new SaveFile(dir); var c = new Chronicle(); c.Begin(5); s.Write(c); s.Write(c);
        File.WriteAllText(Path.Combine(dir, "chronicle.json"), "{ 壊れた");
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        Assert.NotNull(s.Read().Current);
    }

    [Test] public void 保存先のフォルダーが無くても始められる()
    {
        string deep = Path.Combine(dir, "range", "a"); var c = new Chronicle(); c.Begin(6);
        new SaveFile(deep).Write(c); Assert.NotNull(new SaveFile(deep).Read().Current);
    }

    [Test] public void 保存に失敗しても遊びは止まらない()
    {
        string wall = Path.Combine(dir, "wall"); File.WriteAllText(wall, "フォルダーを作れない場所");
        var c = new Chronicle(); c.Begin(7);
        UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Error, new System.Text.RegularExpressions.Regex("記録を保存できない"));
        Assert.DoesNotThrow(() => new SaveFile(Path.Combine(wall, "in")).Write(c));
    }
}
