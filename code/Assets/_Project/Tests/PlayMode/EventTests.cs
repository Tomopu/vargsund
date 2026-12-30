#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

/// <summary>大きな出来事と物作りを、本物の世界で確かめる。</summary>
public partial class WorldRunTests
{
    void Face(Vector3 at, float above = 0)
    {
        var p = run.Game.Player.transform.position; Vector3 to = at - p; float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; run.Game.Player.Place(p, yaw);
    }
    static Vector3 Spot(Happening h) => new Vector3(h.X, h.Y, h.Z);

    [UnityTest, Timeout(240000)] public IEnumerator 出来事が起き_煙が見え_感染者が集まり_箱を開けると銃が出る()
    {
        AudioListener.volume = 0; run.ForcedSky = Sky.Overcast; Go(new Vector3(2, 8, -45)); var life = run.Game.Life; life.ClockHours = 11; WorldEnvironment.Instance.Snap(11, Weather.Overcast); life.Body.SecondsAlive = 200; yield return For(0.5f, () => default);
        int began = 0; run.Events.Began += _ => began++; Assert.IsNull(run.Events.Now); life.NextHappening = life.Body.SecondsAlive;
        for (float t = 0; t < 12 && run.Events.Now == null; t += Time.deltaTime) yield return null;
        var h = run.Events.Now; Assert.IsNotNull(h, "場所が見つからない"); Assert.AreEqual(1, began); float far = Vector3.Distance(Spot(h), run.Game.Player.transform.position); Assert.That(far, Is.InRange(170f, 460f));
        Assert.IsTrue(run.Sound.Board.Played.ContainsKey("thunder_near")); Debug.Log($"[Event] {(HappeningKind)h.Kind} 距離 {far:0}m 場所 {Spot(h)}");
        // 煙が育つまで進め、遠くから見る
        life.Body.SecondsAlive += 30; Face(Spot(h)); yield return For(1f, () => default); Shoot("event_far"); bool clear = !Physics.Linecast(run.Eye.transform.position, Spot(h) + Vector3.up * 45, WorldLink.Walls, QueryTriggerInteraction.Ignore); Debug.Log("[Event] 煙の上が見える " + clear);
        // 300m 先からの見え方も、天気ごとに
        foreach (var s in new[] { Sky.Clear, Sky.Rain }) { run.ForcedSky = s; WorldEnvironment.Instance.Snap(11, (Weather)(int)s); yield return For(0.4f, () => default); Shoot("event_far_" + s.ToString().ToLower()); }
        run.ForcedSky = Sky.Overcast; WorldEnvironment.Instance.Snap(11, Weather.Overcast);
        // 中断して続きから: 同じ所に残る
        run.Game.Save(); var again = new SaveFile(dir).Read().Current; Assert.AreEqual(h.X, again.Happened.Last().X, 0.01f);
        // 近づく
        Vector3 back = default; for (int i = 0; i < 24; i++) { var q = Spot(h) + Quaternion.Euler(0, h.Heading + 150 + i * 15, 0) * Vector3.forward * 34; if (NavMesh.SamplePosition(q, out var n, 3, NavMesh.AllAreas) && !Physics.Linecast(n.position + Vector3.up * 1.7f, Spot(h) + Vector3.up * 2.4f, WorldLink.Walls, QueryTriggerInteraction.Ignore)) { back = n.position; break; } }
        if (back == default) { NavMesh.SamplePosition(Spot(h) + Vector3.back * 30, out var n, 12, NavMesh.AllAreas); back = n.position; }
        var guests = 0; run.Game.Joined += _ => guests++; Vector3 off = (back - Spot(h)).normalized; NavMesh.SamplePosition(Spot(h) + off * 75, out var mid, 12, NavMesh.AllAreas); run.Game.Player.Place(mid.position + Vector3.up * 0.1f, 0); Face(Spot(h)); yield return For(6, () => { life.Body.Health = 100; return default; });
        int near = run.Game.Infected.Count(i => i.Mind.State != InfectedState.Dead && Vector3.Distance(i.transform.position, Spot(h)) < 40); Debug.Log($"[Event] 集まった {near} 現れた {guests}"); Assert.GreaterOrEqual(near, 3); Assert.LessOrEqual(run.Infected.Standing, Population.Most);
        run.Game.Player.Place(back + Vector3.up * 0.1f, 0); Face(Spot(h)); yield return For(0.6f, () => { life.Body.Health = 100; return default; }); Shoot("event_near"); Assert.IsTrue(h.Noticed);
        // 箱を開ける。邪魔が入らないように倒しておく
        foreach (var i in run.Game.Infected.ToArray()) i.TakeHit(999, back); Assert.GreaterOrEqual(h.Fallen, 3); Opening(h); yield return For(0.5f, () => default);
        Assert.AreEqual("offer.pry", run.Offer.Key); yield return Press(Act.Interact); Assert.IsTrue(run.Doing.Busy); yield return For(2.5f, () => default); Shoot("event_pry");
        life.Body.Health = 100; yield return For(4, () => { life.Body.Health = 100; return default; }); Assert.IsTrue(h.Opened, "開かない"); var got = life.Dropped.Select(d => d.Item).ToArray(); var gun = got.First(i => i.Type.Kind == ItemKind.Gun); Assert.IsTrue(got.Any(i => i.Id == gun.Type.AmmoId)); yield return For(0.6f, () => new ControlFrame { LookY = -0.4f }); Shoot("event_open");
        Debug.Log("[Event] 中身 " + string.Join(" ", got.Select(i => i.Id + "x" + i.Count)));
        // 煙が消え、離れると終わる
        life.Body.SecondsAlive = h.Born + Happening.Lasts + 1; Go(new Vector3(-70, 3, -345)); yield return For(1, () => default); Assert.IsNull(run.Events.Now); Assert.IsTrue(h.Closed);
    }

    System.Collections.Generic.List<ItemAction> Craft(ItemStack s) { var l = new System.Collections.Generic.List<ItemAction>(); run.Workshop.Actions(s, l); return l; }

    void Opening(Happening h)
    {
        var crate = run.Events.CrateAt.Value - Vector3.up * 0.25f; for (int i = 0; i < 16; i++) { var q = crate + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * 1.5f; if (!NavMesh.SamplePosition(q, out var n, 0.5f, NavMesh.AllAreas) || Vector3.Distance(n.position, crate) > 1.9f) continue; run.Game.Player.Place(n.position + Vector3.up * 0.05f, 0); Face(crate); return; }
        Assert.Fail("箱のそばに立てない");
    }

    [UnityTest, Timeout(180000)] public IEnumerator 物音の方へ感染者が歩いて来る()
    {
        AudioListener.volume = 0; run.ForcedSky = Sky.Overcast; Go(new Vector3(2, 8, -45)); run.Game.Life.Body.SecondsAlive = 200; run.Game.Life.ClockHours = 23; yield return For(2, () => default); InfectedActor a = null; float t = 0;
        Vector3 at = default;       // 閉じた家の中の個体は出られないので、歩いて行ける所のある個体を選ぶ
        while (at == default && t < 20)
        {
            foreach (var o in run.Game.Infected.Where(i => i.Mind.State == InfectedState.Wander && Vector3.Distance(i.transform.position, run.Game.Player.transform.position) > 25))
                for (int i = 0; i < 16 && at == default; i++) if (NavMesh.SamplePosition(o.transform.position + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * 22, out var n, 2, NavMesh.AllAreas) && Reach(o.transform.position, n.position)) { at = n.position; a = o; }
            t += Time.deltaTime; yield return null;
        }
        Assert.IsNotNull(a);
        a.Hear(at + Vector3.up, 200); float first = Vector3.Distance(a.transform.position, at), best = first; for (t = 0; t < 22; t += Mathf.Min(Time.deltaTime, 0.05f)) { best = Mathf.Min(best, Vector3.Distance(a.transform.position, at)); run.Game.Life.Body.Health = 100; yield return null; }
        Debug.Log($"[Event] 物音まで {first:0.0} → {best:0.0}m"); Assert.Less(best, 9);
    }

    [UnityTest, Timeout(180000)] public IEnumerator 選んだ品物から_布を裂き_煮て包帯にし_縫って直せる()
    {
        AudioListener.volume = 0; Go(new Vector3(2, 8, -45)); run.ForcedSky = Sky.Overcast; run.Game.Life.Body.SecondsAlive = 0; run.Game.Life.Body.Wetness = 0; yield return For(0.5f, () => default); var pack = run.Game.Life.Pack; pack.Equip(new ItemStack { Id = "canvas_bag", Condition = 0.4f });
        Give("thick_trousers"); var old = pack.Items.First(i => i.Id == "thick_trousers"); int rags = pack.CountOf("rag"); Craft(old).Single(a => a.Key == "make.tear").Do(); yield return For(3.8f, () => default); Assert.AreEqual(rags + 3, pack.CountOf("rag"));
        var rag = pack.Items.First(i => i.Id == "rag"); var boil = Craft(rag).Single(a => a.Key == "make.bandage"); Assert.IsFalse(boil.Enabled); Assert.AreEqual("tell.need_fire", boil.Why); Assert.IsFalse(run.Actions(rag).Any(a => a.Key.StartsWith("make.")), "持ち物の並びに割り込んでいる");
        Give("matches", 5); Give("firewood", 1); Give("flask", 1, 2, true); for (int k = 0; k < 4 && run.Camp.Lit == 0; k++) { run.Actions(pack.Items.First(i => i.Id == "firewood")).Single(a => a.Key == "act.fire").Do(); yield return For(4.3f, () => default); } Assert.AreEqual(1, run.Camp.Lit);
        Craft(rag).Single(a => a.Key == "make.bandage").Do(); yield return For(9.3f, () => default); Assert.AreEqual(1, pack.CountOf("bandage")); Assert.AreEqual(rags + 1, pack.CountOf("rag"));
        Give("fishing_line"); run.Actions(pack.Bag).Single(a => a.Key == "make.mend").Do(); yield return For(10.3f, () => default); Assert.AreEqual(0.75f, pack.Bag.Condition, 0.01f);
        run.Game.Life.Fires[0].Left = 0.01f; Give("rag"); foreach (var i in pack.Items.Where(i => i.Id == "firewood" || i.Id == "flask").ToArray()) pack.Items.Remove(i); yield return For(0.4f, () => default); Assert.AreEqual("offer.rake", run.Offer.Key); yield return Press(Act.Interact); yield return For(3.3f, () => default); Assert.AreEqual(1, pack.CountOf("charcoal")); Assert.AreNotEqual("offer.rake", run.Offer.Key);
    }
}
#endif
