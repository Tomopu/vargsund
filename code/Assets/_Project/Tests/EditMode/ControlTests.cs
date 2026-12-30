using NUnit.Framework;
using Vargsund.Core;

public class ControlTests
{
    [Test] public void 遊びの中は動かず_端で最大になる()
    {
        Assert.AreEqual((0f, 0f), StickMath.Radial(0.08f, 0.08f, 0.14f, 0.95f));
        var (x, y) = StickMath.Radial(0.7f, 0.7f, 0.14f, 0.95f);
        Assert.AreEqual(1, x * x + y * y, 0.001f); Assert.AreEqual(x, y, 0.001f);
    }

    [Test] public void 構えると視点は遅くなり_時間に比例する()
    {
        float normal = StickMath.Look(1, 0, 190, false, 0.1f).yaw;
        Assert.AreEqual(19, normal, 0.01f); Assert.Less(StickMath.Look(1, 0, 190, true, 0.1f).yaw, normal / 2);
        Assert.AreEqual(normal, 2 * StickMath.Look(1, 0, 190, false, 0.05f).yaw, 0.01f);
    }

    [Test] public void 押した瞬間は一度だけ()
    {
        var m = new ControlMixer(); var p = new ControlFrame { Held = Act.Attack };
        Assert.IsTrue(m.Mix(default, false, p, true).Hit(Act.Attack));
        var second = m.Mix(default, false, p, true);
        Assert.IsFalse(second.Hit(Act.Attack)); Assert.IsTrue(second.Has(Act.Attack));
    }

    [Test] public void 最後に使った機器に切り替わり_外れるとタッチに戻る()
    {
        var m = new ControlMixer();
        m.Mix(default, false, new ControlFrame { MoveX = 0.05f }, true); Assert.AreEqual(Device.Touch, m.Active);
        m.Mix(default, false, new ControlFrame { MoveX = 0.9f }, true); Assert.AreEqual(Device.Gamepad, m.Active);
        m.Mix(default, false, default, true); Assert.AreEqual(Device.Gamepad, m.Active);
        m.Mix(default, false, default, false); Assert.AreEqual(Device.Touch, m.Active);
    }
}
