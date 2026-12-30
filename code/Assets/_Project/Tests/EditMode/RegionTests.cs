using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;

public class RegionTests
{
    [Test] public void 傷は受けた部位に残り_選んだ部位だけ手当てする()
    {
        var s = new Survivor();
        s.Hurt(8, true, "x", Region.LeftArm); s.Hurt(8, true, "x", Region.RightLeg);
        Assert.IsFalse(s.Use(Medicine.CleanBandage, Region.Head));
        Assert.IsTrue(s.Use(Medicine.CleanBandage, Region.RightLeg));
        Assert.AreEqual(0, s[Region.RightLeg].Open); Assert.AreEqual(1, s[Region.LeftArm].Open); Assert.AreEqual(1, s.OpenWounds);
    }

    [Test] public void 部位を選ばなければ一番ひどい所を手当てする()
    {
        var s = new Survivor(); s.Hurt(4, true, "x", Region.Torso); s.Hurt(20, true, "x", Region.RightArm);
        s.Use(Medicine.CleanBandage); Assert.AreEqual(0, s[Region.RightArm].Open); Assert.AreEqual(1, s[Region.Torso].Open);
    }

    [Test] public void 腕の傷は狙いを乱し_脚の傷は遅くする()
    {
        var w = new WeaponUse(); var well = new Survivor(); var hurt = new Survivor();
        hurt.Hurt(25, false, "x", Region.RightArm); hurt.Hurt(25, false, "x", Region.LeftLeg);
        Assert.Greater(w.Spread(hurt, true, false), w.Spread(well, true, false));
        Assert.Less(PlayerMotor.Speed(hurt, false, false, false), PlayerMotor.Speed(well, false, false, false));
    }

    [Test] public void 両脚が折れたら片方の添え木では走れない()
    {
        var s = new Survivor(); s.Break(Region.LeftLeg); s.Break(Region.RightLeg);
        s.Use(Medicine.Splint); Assert.IsFalse(s.CanSprint); s.Use(Medicine.Splint); Assert.IsTrue(s.CanSprint);
    }

    [Test] public void 覚え書きは水が安全かどうかを明かさない()
    {
        var a = new Survivor(); var b = new Survivor(); a.Drink(5, true, 1); b.Drink(5, false, 0);
        Assert.AreEqual(a.Notes.Last().Text, b.Notes.Last().Text);
        for (int i = 0; i < 40; i++) a.Drink(1, true, 1);
        Assert.LessOrEqual(a.Notes.Count, 16);
    }

    [Test] public void 部位の傷と覚え書きは保存で戻る()
    {
        var s = new Survivor(); s.Hurt(8, true, "x", Region.LeftArm);
        var r = JsonUtility.FromJson<Survivor>(JsonUtility.ToJson(s));
        Assert.AreEqual(6, r.Regions.Length); Assert.AreEqual(1, r[Region.LeftArm].Open); Assert.AreEqual(s.Notes.Count, r.Notes.Count);
    }
}
