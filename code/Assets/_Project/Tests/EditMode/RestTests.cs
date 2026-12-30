using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Vargsund.Core;

public class RestTests
{
    [TearDown] public void Back() => Words.Current = Language.Japanese;

    [Test] public void 手紙は両方の言語にあり_場所の番号で引ける()
    {
        foreach (var l in Letters.All)
        {
            Words.Current = Language.Japanese; Assert.IsNotEmpty(l.Title); Assert.IsNotEmpty(l.Body);
            Words.Current = Language.English; Assert.IsFalse(Regex.IsMatch(l.Title + l.Body, "[ぁ-んァ-ヶ一-龥]"), l.Id);
        }
        Assert.AreEqual(Letters.All.Count, Letters.All.Select(l => l.Id).Distinct().Count());
        Assert.AreEqual("village2", Letters.At("village", 1).Id); Assert.IsNull(Letters.At("road")); Assert.IsNull(Letters.At(null));
    }

    [Test] public void 扉は1体でも30秒ほどで破れ_破れた知らせは1度だけ()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var d = new DoorHold(); var r = new Random(seed); int blows = 0, burst = 0;
            while (!d.Broken) { blows++; if (d.Blow(r.NextDouble())) burst++; }
            Assert.AreEqual(1, burst); Assert.IsFalse(d.Blow(1)); Assert.That(blows, Is.InRange(14, 23));
        }
    }

    [Test] public void 追われる_出血_寒さ_空腹では眠れない()
    {
        var b = new Survivor(); Assert.IsNull(Sleep.Refuses(b, false)); Assert.AreEqual("tell.rest_hunted", Sleep.Refuses(b, true));
        b.Temperature = 34; Assert.AreEqual("tell.rest_cold", Sleep.Refuses(b, false)); b.Temperature = 36.8f;
        b.Water = 3; Assert.AreEqual("tell.rest_hungry", Sleep.Refuses(b, false)); b.Water = 60;
        b.Hurt(5, true, "infected"); Assert.AreEqual("tell.rest_bleeding", Sleep.Refuses(b, false));
        Assert.Less(Sleep.Disturbed(true, true, true), Sleep.Disturbed(true, false, true)); Assert.Less(Sleep.Disturbed(true, false, true), Sleep.Disturbed(false, true, true));
    }

    [Test] public void 眠ると起きているより早く回復する()
    {
        float Heal(bool sleeping) { var b = new Survivor { Health = 40, Food = 70, Water = 70 }; b.Tick(600, new Surroundings { AirCelsius = 14, Indoors = true, Sleeping = sleeping }); return b.Health; }
        Assert.Greater(Heal(true), Heal(false) + 10);
    }

    [Test] public void 感染者は仕事で強さが違い_全力の主人公より速い個体はいない()
    {
        int slow = 0;
        foreach (string k in new[] { "soldier", "logger", "patient", "medic", "fisher", "resident", null })
            for (int i = 0; i < 100; i++) { var b = InfectedBuild.Of(k, i / 100.0); Assert.LessOrEqual(b.Run, 5.2f); Assert.That(b.Health, Is.InRange(55, 165)); if (b.Run < 3) slow++; }
        Assert.That(slow, Is.InRange(60, 140)); Assert.Greater(InfectedBuild.Of("soldier", 0.5).Health, InfectedBuild.Of("patient", 0.5).Health + 40);
    }
}
