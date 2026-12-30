using NUnit.Framework;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;

public class TouchAndMotorTests
{
    static TouchReader Runner() { var t = new TouchReader { StickCentre = new Vector2(150, 150), StickRadius = 100 }; t.Buttons.Add(new TouchReader.Button { Centre = new Vector2(400, 100), Radius = 40, Act = Act.Sprint, Toggle = true }); return t; }

    [Test] public void 走るボタンは_同じ親指で押してから倒しても効き_止まると切れる()
    {
        var t = Runner(); t.Begin(1, new Vector2(400, 100)); t.End(1); t.Settle(1.5f, true); Assert.IsTrue(t.Take().Has(Act.Sprint), "指を移す間に切れた");
        t.Begin(2, new Vector2(150, 150)); t.Move(2, new Vector2(150, 260), false); t.Settle(3, true); Assert.IsTrue(t.Take().Has(Act.Sprint));
        t.End(2); t.Settle(0.3f, true); Assert.IsTrue(t.Take().Has(Act.Sprint)); t.Settle(0.3f, true); Assert.IsFalse(t.Take().Has(Act.Sprint), "止まっても走る状態のまま");
    }

    [Test] public void 息が切れると_走る状態が切れる()
    {
        var t = Runner(); t.Begin(1, new Vector2(400, 100)); t.End(1); t.Settle(0.1f, false); Assert.IsFalse(t.Take().Has(Act.Sprint));
    }

    static TouchReader Reader()
    {
        var t = new TouchReader { StickCentre = new Vector2(150, 150), StickRadius = 80 };
        t.Buttons.Add(new TouchReader.Button { Centre = new Vector2(5000, 200), Radius = 60, Act = Act.Attack });
        t.Buttons.Add(new TouchReader.Button { Centre = new Vector2(5000, 400), Radius = 60, Act = Act.Aim, Toggle = true });
        return t;
    }

    [Test] public void スティックの中心は指の位置に動かない()
    {
        var t = Reader(); t.Begin(1, new Vector2(230, 150));
        Assert.AreEqual(1, t.Take().MoveX, 0.01f); Assert.AreEqual(new Vector2(150, 150), t.StickCentre);
        t.End(1); Assert.AreEqual(0, t.Take().MoveX);
    }

    [Test] public void スティックを外まで倒している間だけ走り_戻すか離すと歩く()
    {
        foreach (var way in new[] { Vector2.up, Vector2.right, new Vector2(-0.6f, 0.8f) })
        {
            var t = Reader(); var c = t.StickCentre; t.Begin(1, c); t.Move(1, c + way * 80, false); Assert.IsFalse(t.Take().Has(Act.Sprint), "枠の縁で走った");
            t.Move(1, c + way * 110, false); var f = t.Take(); Assert.IsTrue(f.Has(Act.Sprint)); Assert.AreEqual(1, new Vector2(f.MoveX, f.MoveY).magnitude, 0.01f); Assert.AreEqual(0, f.LookX); Assert.AreEqual(c, t.StickCentre, "中心が動いた");
            t.Move(1, c + way * 95, false); Assert.IsTrue(t.Take().Has(Act.Sprint), "境目でちらつく"); t.Move(1, c + way * 80, false); Assert.IsFalse(t.Take().Has(Act.Sprint));
            t.Move(1, c + way * 200, false); Assert.IsTrue(t.Take().Has(Act.Sprint)); t.End(1); f = t.Take(); Assert.IsFalse(f.Has(Act.Sprint), "離しても走り続けた"); Assert.AreEqual(0, f.MoveY);
            t.Begin(2, c + way * 120); Assert.IsFalse(t.Take().Has(Act.Sprint), "触れただけで走った");
        }
    }

    [Test] public void 撃つボタンの上でなぞっても視点は動かない()
    {
        var t = Reader(); t.Begin(1, new Vector2(5000, 200)); t.Move(1, new Vector2(4700, 260), false);
        var f = t.Take(); Assert.IsTrue(f.Has(Act.Attack)); Assert.AreEqual(0, f.LookX);
    }

    [Test] public void 移動と視点と射撃を同時に使え_視点は止めれば止まる()
    {
        var t = Reader();
        t.Begin(1, new Vector2(150, 230)); t.Begin(2, new Vector2(4000, 600)); t.Begin(3, new Vector2(5000, 200));
        t.Move(2, new Vector2(4100, 600), false);
        var f = t.Take();
        Assert.Greater(f.MoveY, 0.9f); Assert.AreEqual(22, f.LookX, 0.01f); Assert.IsTrue(f.Has(Act.Attack));
        Assert.AreEqual(0, t.Take().LookX);
    }

    [Test] public void 切り替えボタンは離しても続き_中断で消える()
    {
        var t = Reader(); t.Begin(1, new Vector2(5000, 400)); t.End(1);
        Assert.IsTrue(t.Take().Has(Act.Aim)); t.Clear(); Assert.IsFalse(t.Take().Has(Act.Aim));
    }

    [Test] public void 骨折すると遅く_添え木で少し戻る()
    {
        var s = new Survivor(); float well = PlayerMotor.Speed(s, false, false, false);
        s.Break(Region.LeftLeg); float broken = PlayerMotor.Speed(s, false, false, false);
        s.Use(Medicine.Splint); float splinted = PlayerMotor.Speed(s, false, false, false);
        Assert.Less(broken, splinted); Assert.Less(splinted, well);
    }
}
