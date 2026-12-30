#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Characters;
using Vargsund.Core;
using Vargsund.Game;

/// <summary>銃を持つ・撃つ・込める。手の動き・部品・音が、弾の数と合うこと。</summary>
public partial class WorldRunTests
{
    [UnityTest, Timeout(120000)] public IEnumerator 銃は_型ごとの手順で込められ_部品と音がそろう()
    {
        AudioListener.volume = 0; yield return For(0.5f, () => default); var pack = run.Game.Life.Pack; run.ForcedSky = Sky.Clear; Go(new Vector3(2, 8, -45)); run.Game.Life.Body.SecondsAlive = 0; run.Game.Life.ClockHours = 13; var late = run.gameObject.AddComponent<LateShot>(); var hands = Object.FindFirstObjectByType<GunHands>(); var parts = Object.FindFirstObjectByType<GunParts>(); var board = run.Sound.Board; Assert.NotNull(hands); Assert.NotNull(parts, "部品を動かす仕組みが無い");
        int N(string id) => board.Played.TryGetValue(id, out int n) ? n : 0;
        foreach (var (id, ammo, kind, part, sounds) in new[] { ("pistol", "pistol_round", GunKind.Pistol, "slide", new[] { "wpn_pistol9_mag_out", "wpn_pistol9_mag_in", "wpn_pistol9_rack" }), ("pistol_45", "round_45", GunKind.Pistol, "slide", new[] { "wpn_pistol_45_mag_out", "wpn_pistol_45_mag_in", "wpn_pistol_45_rack" }), ("revolver", "round_357", GunKind.Revolver, "cylinder", new[] { "wpn_revolver_open", "wpn_revolver_eject", "wpn_revolver_load", "wpn_revolver_close" }), ("assault_ak", "round_762", GunKind.Magazine, "bolt", new[] { "wpn_assault_ak_mag_out", "wpn_assault_ak_mag_in", "wpn_assault_ak_rack" }), ("rifle", "rifle_round", GunKind.Bolt, "bolt", new[] { "wpn_rifle308_bolt_open", "wpn_rifle308_load", "wpn_rifle308_bolt_close" }) })
        {
            if (pack.Held != null) pack.Release(pack.Held); var gun = new ItemStack { Id = id, Loaded = 1 }; Assert.IsTrue(pack.Equip(gun, Slot.Hand), id); pack.Add(new ItemStack { Id = ammo, Count = 15 }); Assert.GreaterOrEqual(pack.CountOf(ammo), 15, ammo + " を持てない"); yield return For(0.6f, () => default);
            Assert.AreEqual(kind, hands.Kind, id + " の持ち方"); Assert.IsTrue(parts.Now.ContainsKey(part), id + " の動く部品が無い");
            int want = Mathf.Min(gun.Type.Magazine, 1 + pack.CountOf(ammo)); if (id == "assault_ak") { late.Do = () => Shoot("ak_carry"); yield return null; yield return null; var aim = new ControlFrame { Held = Act.Aim }; yield return For(1.2f, () => aim); late.Do = () => Shoot("ak_aim"); yield return null; yield return null; yield return For(0.8f, () => default); }
            float most = 0, half = Time.time + 1.1f; bool shot = false; float limit = Time.time + WeaponUse.ReloadSeconds(gun, 15) + 0.8f; var before = sounds.Select(N).ToArray(); Assert.IsTrue(run.Game.Weapon.StartReload(pack), id);
            Assert.IsTrue(hands.Loading, id + " の手が込め始めない"); while (Time.time < limit && (run.Game.Weapon.Reloading > 0 || hands.Loading)) { parts.Now.TryGetValue(part, out float a); most = Mathf.Max(most, a); if (!shot && id is "assault_ak" or "revolver" && Time.time > half) { shot = true; late.Do = () => { if (id == "revolver") Near(hands.Gun, "revolver_reload"); else Shoot("ak_reload"); }; } yield return null; }
            Assert.AreEqual(want, gun.Loaded, id + " の弾の数"); Assert.IsFalse(hands.Loading, id + " の手が終わらない"); Assert.Greater(most, 0.7f, id + " の部品が動かない"); for (int i = 0; i < sounds.Length; i++) Assert.Greater(N(sounds[i]), before[i], sounds[i] + " が鳴らない");
        }
    }

    /// <summary>手元を、左前と左後ろから寄って撮る。</summary>
    void Near(Transform gun, string name)
    {
        var eye = run.Eye.transform; var (p, q, f, n) = (eye.position, eye.rotation, run.Eye.fieldOfView, run.Eye.nearClipPlane); run.Eye.fieldOfView = 30; run.Eye.nearClipPlane = 0.02f; int i = 0; var at = gun.position + gun.forward * 0.06f;
        foreach (var d in new[] { new Vector3(-1, .45f, .7f), new Vector3(-1, .6f, -.5f) }) { eye.position = at + gun.rotation * d.normalized * 0.75f; eye.LookAt(at); Shoot(name + i++); }
        eye.SetPositionAndRotation(p, q); run.Eye.fieldOfView = f; run.Eye.nearClipPlane = n;
    }

    [UnityTest, Timeout(120000)] public IEnumerator 拳銃の握りを_覗いた目線と左後ろから撮る()
    {
        AudioListener.volume = 0; yield return For(0.5f, () => default); var pack = run.Game.Life.Pack; run.ForcedSky = Sky.Clear; Go(new Vector3(2, 8, -45)); run.Game.Life.Body.SecondsAlive = 0; run.Game.Life.ClockHours = 13; var late = run.gameObject.AddComponent<LateShot>(); var hands = Object.FindFirstObjectByType<GunHands>();
        foreach (var id in new[] { "pistol", "pistol_45", "revolver" })
        {
            if (pack.Held != null) pack.Release(pack.Held); Assert.IsTrue(pack.Equip(new ItemStack { Id = id, Loaded = 5 }, Slot.Hand), id); yield return For(0.8f, () => default); string n = "grip_" + (Look == "SurvivorF" ? "F_" : "M_") + id;
            var aim = new ControlFrame { Held = Act.Aim }; yield return For(1.3f, () => aim); Assert.IsTrue(run.Sights.Through, id + " を覗けない"); bool done = false; late.Do = () => { Shoot(n + "_eye"); Near(hands.Gun, n + "_near"); done = true; }; while (!done) yield return null; yield return For(0.8f, () => default); done = false; late.Do = () => { Near(hands.Gun, n + "_ready"); done = true; }; while (!done) yield return null;
        }
    }

    [UnityTest, Timeout(120000)] public IEnumerator 打撃は_拳や刃が届く瞬間に当たる()
    {
        AudioListener.volume = 0; yield return For(0.5f, () => default); var game = run.Game; var pack = game.Life.Pack; float at = -1, swung = -1; Go(new Vector3(2, 8, -45)); game.Life.Body.SecondsAlive = 0; yield return For(0.8f, () => default);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.localScale = new Vector3(4, 4, .2f); wall.transform.position = game.Player.View.position + game.Player.View.forward * 0.95f; wall.transform.rotation = Quaternion.LookRotation(game.Player.View.forward); Physics.SyncTransforms();
        game.AimRay = () => new Ray(game.Player.View.position, game.Player.View.forward); System.Action<RaycastHit> on = _ => at = Time.time; System.Action<TriggerResult> began = _ => swung = Time.time; game.Impact += on; game.Fired += began;
        foreach (var (id, lo, hi) in new[] { ("", .12f, .34f), ("", .12f, .40f), ("", .12f, .44f), ("hatchet", .40f, .52f), ("bat", .48f, .60f) })
        {
            if (pack.Held != null) pack.Release(pack.Held); if (id != "") { Assert.IsTrue(pack.Equip(new ItemStack { Id = id }, Slot.Hand)); yield return For(0.5f, () => default); } at = swung = -1; game.Life.Body.Stamina = 100;
            float until = Time.time + 1; while (swung < 0 && Time.time < until) yield return Press(Act.Attack); Assert.GreaterOrEqual(swung, 0, id + " 振らない"); while (at < 0 && Time.time < swung + 1) yield return null;
            Assert.GreaterOrEqual(at, 0, id + " 当たらない"); Assert.That(at - swung, Is.InRange(lo, hi), (id == "" ? "素手" : id) + " の当たる時刻"); yield return For(0.15f, () => default);
        }
        game.Impact -= on; game.Fired -= began; Object.Destroy(wall);
    }
}
#endif
