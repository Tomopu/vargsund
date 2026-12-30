#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.World;

/// <summary>火、水、釣り、灯り、乗り越え、天気、手応えを、本物の世界で確かめる。</summary>
public partial class WorldRunTests
{
    void Go(Vector3 near, float heading = 0) { if (NavMesh.SamplePosition(near, out var h, 30, NavMesh.AllAreas)) run.Game.Player.Place(h.position + Vector3.up * 0.1f, heading); }
    IEnumerator Press(Act a) { run.Override = new ControlFrame { Pressed = a, Held = a }; yield return null; run.Override = default(ControlFrame); }
    void Give(string id, int n = 1, int loaded = 0, bool foul = false) => run.Game.Life.Pack.Add(new ItemStack { Id = id, Count = n, Loaded = loaded, Untreated = foul, Condition = 1 });

    [UnityTest, Timeout(180000)] public IEnumerator 火を起こし_沸かし_焼き_暖まり_続きでも燃えている()
    {
        Go(new Vector3(2, 8, -45)); run.ForcedSky = Sky.Overcast; run.Game.Life.Body.SecondsAlive = 0; run.Game.Life.Body.Wetness = 0; yield return For(0.5f, () => default); var pack = run.Game.Life.Pack;
        pack.Items.RemoveAll(i => i.Id == "rag"); Give("matches", 5); Give("firewood", 2); var wood = pack.Items.First(i => i.Id == "firewood");
        var light = run.Actions(wood).Single(); Assert.AreEqual("act.fire", light.Key); Assert.IsTrue(light.Enabled); light.Do(); Assert.IsTrue(run.Doing.Busy); yield return For(4.3f, () => default);
        Assert.AreEqual(1, run.Camp.Lit); Assert.AreEqual(1, pack.CountOf("firewood")); Assert.AreEqual(4, pack.CountOf("matches")); Assert.IsTrue(run.Game.Climate(run.Game.Player.transform.position).NearFire);
        Give("flask", 1, 3, true); yield return For(0.2f, () => default); Assert.AreEqual("offer.boil", run.Offer.Key); yield return Press(Act.Interact); yield return For(8.3f, () => default); Assert.IsFalse(pack.Items.First(i => i.Id == "flask").Untreated);
        Give("potato"); yield return For(0.2f, () => default); Assert.AreEqual("offer.cook", run.Offer.Key); yield return Press(Act.Interact); yield return For(9.3f, () => default); Assert.AreEqual(1, pack.CountOf("baked_potato")); Assert.AreEqual(0, pack.CountOf("potato"));
        Assert.AreEqual("offer.fire_add", run.Offer.Key); float left = run.Game.Life.Fires[0].Left; yield return Press(Act.Interact); yield return For(1.4f, () => default); Assert.Greater(run.Game.Life.Fires[0].Left, left + 300);
        run.Game.Life.ClockHours = 21.5f; yield return For(1, () => default); Shoot("fire_night");
        run.Game.Save(); var f = new Vargsund.Game.SaveFile(dir).Read().Current.Fires; Assert.AreEqual(1, f.Count); Assert.IsTrue(f[0].Lit); Assert.IsTrue(run.Sound.Playing("amb_campfire"));
        // 動くとやめて、何も減らない
        Give("raw_fish"); yield return For(0.2f, () => default); Assert.AreEqual("offer.cook", run.Offer.Key); yield return Press(Act.Interact); yield return For(1, () => new ControlFrame { MoveY = 1 }); Assert.IsFalse(run.Doing.Busy); Assert.AreEqual(1, pack.CountOf("raw_fish"));
    }

    [UnityTest, Timeout(180000)] public IEnumerator 川で水を汲め_釣りの札が出る()
    {
        run.ForcedSky = Sky.Overcast; var river = WorldMarker.All.First(m => m.type == MarkerType.Water && m.kind == "river").transform.position; run.Game.Life.Body.SecondsAlive = 0; Give("flask", 1, 0);
        bool found = false; string key = null;
        for (int a = 0; a < 16 && !found; a++) for (float r = 1; r < 9 && !found; r += 1)
        {
            var p = river + Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward * r; if (!NavMesh.SamplePosition(p, out var h, 1, NavMesh.AllAreas)) continue; Vector3 to = river - h.position; run.Game.Player.Place(h.position + Vector3.up * 0.05f, Quaternion.LookRotation(new Vector3(to.x, 0.001f, to.z)).eulerAngles.y);
            yield return For(0.12f, () => default); key = run.Offer.Key; found = key == "offer.fill";
        }
        Assert.IsTrue(found, "水場が見つからない: " + key); yield return Press(Act.Interact); yield return For(2.9f, () => default); var flask = run.Game.Life.Pack.Items.First(i => i.Id == "flask"); Assert.AreEqual(3, flask.Loaded); Assert.IsTrue(flask.Untreated);
        Assert.AreEqual("offer.drink", run.Offer.Key); Give("fishing_line"); yield return For(0.2f, () => default); Assert.AreEqual("offer.fish", run.Offer.Key); Give("water_tablet"); var pure = run.Actions(flask).Single(); Assert.IsTrue(pure.Enabled); pure.Do(); yield return For(2.2f, () => default); Assert.IsFalse(flask.Untreated); Shoot("river");
    }

    [UnityTest, Timeout(180000)] public IEnumerator 柵を越え_段に上がり_高すぎる壁は越えない()
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, 299.5f, 0); floor.transform.localScale = new Vector3(60, 1, 60);
        GameObject Wall(float high, float deep) { var w = GameObject.CreatePrimitive(PrimitiveType.Cube); w.transform.localScale = new Vector3(4, high, deep); w.transform.position = new Vector3(0, 300 + high / 2, 1 + deep / 2); return w; }
        foreach (var (high, deep, want) in new[] { (0.9f, 0.2f, 1), (1.15f, 0.15f, 1), (0.8f, 3f, 2), (1.8f, 0.2f, 0), (0.2f, 0.2f, 0) })
        {
            var w = Wall(high, deep); run.Game.Player.Place(new Vector3(0, 300.05f, 0.2f), 0); run.Game.Life.Body.Stamina = 100; yield return For(0.2f, () => default); yield return Press(Act.Vault); Assert.AreEqual(want > 0, run.Game.Player.Vaulting, $"高さ{high} 奥行き{deep}");
            yield return For(1.1f, () => default); var p = run.Game.Player.transform.position; Assert.IsFalse(run.Game.Player.Vaulting);
            if (want == 1) { Assert.Greater(p.z, 1 + deep); Assert.Less(p.y, 300.15f); } else if (want == 2) { Assert.Greater(p.z, 1); Assert.AreEqual(300.8f, p.y, 0.12f); } else Assert.Less(p.z, 1);
            Object.DestroyImmediate(w);
        }
        Object.Destroy(floor);
    }

    [UnityTest, Timeout(240000)] public IEnumerator 天気と夜の灯りを撮り_撃つと血の跡が残る()
    {
        Go(new Vector3(2, 8, -45), 20); run.Game.Life.Body.SecondsAlive = 200; yield return For(3, () => default);
        foreach (var s in new[] { Sky.Clear, Sky.Rain, Sky.Fog, Sky.Storm }) { run.ForcedSky = s; run.Game.Life.ClockHours = 11; WorldEnvironment.Instance.Snap(11, (Weather)(int)s); yield return For(1.2f, () => default); Shoot("sky_" + s.ToString().ToLower()); }
        run.ForcedSky = Sky.Overcast; run.Game.Life.ClockHours = 23; WorldEnvironment.Instance.Snap(23, Weather.Overcast); yield return For(0.5f, () => default); Shoot("night_dark"); yield return Press(Act.Torch); Assert.IsTrue(run.Lamp.On); Assert.IsTrue(run.Game.Lit); yield return For(0.6f, () => default); Shoot("night_lamp"); yield return Press(Act.Torch); Assert.IsFalse(run.Lamp.On);
        run.Game.Life.ClockHours = 12; WorldEnvironment.Instance.Snap(12, Weather.Overcast); run.Game.Life.Pack.Held = new ItemStack { Id = "rifle", Loaded = 5, Condition = 1 };
        var foe = run.Game.Infected.Where(i => i.Mind.State != InfectedState.Dead).OrderBy(i => (i.transform.position - run.Game.Player.transform.position).sqrMagnitude).First(); var me = run.Game.Player.transform; if (NavMesh.SamplePosition(me.position + me.forward * 5, out var n, 4, NavMesh.AllAreas)) foe.GetComponent<NavMeshAgent>().Warp(n.position); foe.Mind.Health = 400;
        for (int k = 0; k < 40; k++) { var at = run.Sights.Final; Vector3 to = foe.transform.position + Vector3.up * 1.15f - at.position; float yaw = Mathf.DeltaAngle(at.rotation.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), pitch = Mathf.DeltaAngle(-Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg, at.rotation.eulerAngles.x); run.Override = new ControlFrame { LookX = yaw * 0.5f, LookY = pitch * 0.5f, Held = Act.Aim }; yield return null; }
        run.Override = new ControlFrame { Held = Act.Aim | Act.Attack, Pressed = Act.Attack }; yield return null; run.Override = new ControlFrame { Held = Act.Aim }; yield return null; Shoot("shot"); yield return For(0.5f, () => new ControlFrame { Held = Act.Aim });
        Assert.Less(foe.Mind.Health, 400, "弾が当たっていない"); Assert.Greater(run.Feel.StainCount, 0); Shoot("shot_after");
        run.Game.Life.Body.Hurt(70, true, "infected", Region.Torso); run.Game.Life.Body.Blood = 40; yield return For(0.3f, () => default); Debug.Log("[Feel] " + run.Feel.State); Shoot("wounded");
    }
}
#endif
