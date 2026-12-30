using NUnit.Framework;
using Vargsund.Core;

public class WeaponTests
{
    static Inventory Gun(int loaded, int spare)
    {
        var v = new Inventory { Held = new ItemStack { Id = "pistol", Loaded = loaded } };
        if (spare > 0) v.Add(new ItemStack { Id = "pistol_round", Count = spare });
        return v;
    }

    [Test] public void 押し続けても一発だけ_間隔が空けばまた撃てる()
    {
        var w = new WeaponUse(); var v = Gun(3, 0); var s = new Survivor();
        Assert.AreEqual(TriggerResult.Shot, w.Pull(v, s, true)); Assert.AreEqual(TriggerResult.Nothing, w.Pull(v, s, true));
        w.Tick(1, v);
        Assert.AreEqual(TriggerResult.Nothing, w.Pull(v, s, false)); Assert.AreEqual(TriggerResult.Shot, w.Pull(v, s, true));
        Assert.AreEqual(1, v.Held.Loaded);
    }

    [Test] public void 弾が無ければ空撃ち_再装填は終わるまで撃てない()
    {
        var w = new WeaponUse(); var v = Gun(0, 5); var s = new Survivor();
        Assert.AreEqual(TriggerResult.DryFire, w.Pull(v, s, true)); w.Tick(1, v);
        Assert.IsTrue(w.StartReload(v)); w.Tick(1, v);
        Assert.AreEqual(TriggerResult.Nothing, w.Pull(v, s, true)); Assert.AreEqual(0, v.Held.Loaded);
        w.Tick(1.2f, v); Assert.AreEqual(5, v.Held.Loaded); Assert.IsFalse(w.StartReload(v));
    }

    [Test] public void 疲れ切ると斧を振れない()
    {
        var w = new WeaponUse(); var v = new Inventory { Held = new ItemStack { Id = "hatchet" } };
        Assert.AreEqual(TriggerResult.Nothing, w.Pull(v, new Survivor { Stamina = 2 }, true));
        Assert.AreEqual(TriggerResult.Swing, w.Pull(v, new Survivor(), true));
    }

    [Test] public void 頭は手足より効き_遠いほど弱まる()
    {
        var v = Gun(8, 0);
        Assert.Greater(WeaponUse.Damage(v, BodyPart.Head, 5), WeaponUse.Damage(v, BodyPart.Leg, 5));
        Assert.Greater(WeaponUse.Damage(v, BodyPart.Torso, 5), WeaponUse.Damage(v, BodyPart.Torso, 55));
    }

    [Test] public void 震えると弾が散る()
    {
        var w = new WeaponUse();
        Assert.Greater(w.Spread(new Survivor { Temperature = 34.5f }, true, false), w.Spread(new Survivor(), true, false));
    }

    static Inventory Armed(string id, int loaded, int spare)
    {
        var v = new Inventory { Held = new ItemStack { Id = id, Loaded = loaded } }; int left = spare; string ammo = Catalog.Get(id).AmmoId;
        while (left > 0) { int n = System.Math.Min(left, Catalog.Get(ammo).Stack); v.Add(new ItemStack { Id = ammo, Count = n }); left -= n; }
        return v;
    }

    [Test] public void 銃は10種類_弾の種類が合い_値がそろっている()
    {
        string[] ids = { "pistol", "pistol_45", "revolver", "smg", "shotgun_pump", "shotgun_double", "rifle", "sniper", "assault_ak", "assault_ar" };
        foreach (string id in ids)
        {
            var t = Catalog.Get(id); Assert.AreEqual(ItemKind.Gun, t.Kind); Assert.AreEqual(ItemKind.Ammo, Catalog.Get(t.AmmoId).Kind, id); Assert.AreNotEqual(GunAction.None, t.Action);
            Assert.Greater(t.Magazine, 0); Assert.Greater(t.Kick, 0); Assert.Greater(t.Interval, 0.05f); Assert.AreNotEqual("item." + id, t.Name); Assert.AreNotEqual("item." + t.AmmoId, Catalog.Get(t.AmmoId).Name);
        }
    }

    [Test] public void 連射銃は押し続けて撃て_単発銃は撃てない()
    {
        int Fired(string id) { var w = new WeaponUse(); var v = Armed(id, 6, 0); var s = new Survivor(); int n = 0; for (int i = 0; i < 100; i++) { if (w.Pull(v, s, i == 0, true) == TriggerResult.Shot) n++; w.Tick(0.02f, v); } return n; }
        Assert.AreEqual(6, Fired("assault_ar")); Assert.AreEqual(6, Fired("smg")); Assert.AreEqual(1, Fired("pistol")); Assert.AreEqual(1, Fired("rifle"));
    }

    [Test] public void 散弾は1発ずつ込め_途中で切り上げると込めた分が残る()
    {
        var w = new WeaponUse(); var v = Armed("shotgun_pump", 0, 9); var s = new Survivor(); int each = 0, ends = 0; w.Staged += n => { if (n == 2) each++; if (n == 3) ends++; };
        Assert.IsTrue(w.StartReload(v)); for (float t = 0; t < 1.4f; t += 0.02f) w.Tick(0.02f, v); Assert.AreEqual(2, v.Held.Loaded);
        Assert.AreEqual(TriggerResult.Nothing, w.Pull(v, s, true)); for (float t = 0; t < 1.2f; t += 0.02f) w.Tick(0.02f, v);
        Assert.AreEqual(3, v.Held.Loaded); Assert.AreEqual(0, w.Reloading); Assert.AreEqual(1, ends); Assert.AreEqual(3, each); Assert.AreEqual(6, v.CountOf("shell_12")); Assert.AreEqual(TriggerResult.Shot, w.Pull(v, s, true));
    }

    [Test] public void 手で送る銃は撃った後に1度だけ送る_最後の弾では送らない()
    {
        var w = new WeaponUse(); var v = Armed("rifle", 2, 0); var s = new Survivor(); int n = 0; w.Cycled += () => n++;
        w.Pull(v, s, true); w.Tick(2, v); Assert.AreEqual(1, n); w.Pull(v, s, true); w.Tick(2, v); Assert.AreEqual(1, n);
    }

    [Test] public void 照準器は載せられる銃だけに付き_替えると前の物が戻る()
    {
        var v = Armed("rifle", 0, 0); v.Add(new ItemStack { Id = "scope_4x" }); v.Add(new ItemStack { Id = "scope_8x" });
        ItemStack Find(string id) => v.Items.Find(i => i.Id == id);
        Assert.IsTrue(v.Mount(Find("scope_4x"), v.Held)); Assert.AreEqual("scope_4x", v.Held.Sight); Assert.IsNull(Find("scope_4x"));
        Assert.IsTrue(v.Mount(Find("scope_8x"), v.Held)); Assert.IsNotNull(Find("scope_4x")); Assert.IsTrue(v.Unmount(v.Held)); Assert.IsNotNull(Find("scope_8x")); Assert.IsEmpty(v.Held.Sight);
        var ak = new ItemStack { Id = "assault_ak" }; Assert.IsFalse(v.Mount(Find("scope_4x"), ak));
    }
}
