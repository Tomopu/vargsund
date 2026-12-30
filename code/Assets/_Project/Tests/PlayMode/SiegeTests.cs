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

/// <summary>扉破り、眠り、手紙を、本物の世界で確かめる。</summary>
public partial class WorldRunTests
{
    static bool Reach(Vector3 a, Vector3 b) { var p = new NavMeshPath(); return NavMesh.CalculatePath(a, b, NavMesh.AllAreas, p) && p.status == NavMeshPathStatus.PathComplete; }

    [UnityTest, Timeout(240000)] public IEnumerator 感染者が閉じた扉を叩いて破り_もう閉まらない()
    {
        run.ForcedSky = Sky.Overcast; var life = run.Game.Life; Door door = null; Vector3 inside = default, outside = default;
        foreach (var d in Door.All) if (d.Open) { d.Restore(false, d.Locked); }
        yield return For(1.5f, () => default);          // 経路がふさがるのを待つ
        foreach (var d in Door.All)
        {
            Vector3 c = d.Center - Vector3.up, f = d.transform.forward;
            if (!NavMesh.SamplePosition(c + f * 1.6f, out var a, 0.6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(c - f * 1.6f, out var b, 0.6f, NavMesh.AllAreas) || Reach(a.position, b.position)) continue;
            var w = WorldEnvironment.Instance; bool ia = w.Sample(a.position).indoor, ib = w.Sample(b.position).indoor; if (ia == ib) continue;
            door = d; inside = ia ? a.position : b.position; outside = ia ? b.position : a.position; break;
        }
        Assert.IsNotNull(door, "外と中を分ける扉が無い"); Vector3 look = door.Center - inside; look.y = 0;
        run.Game.Player.Place(inside + Vector3.up * 0.05f, Quaternion.LookRotation(look).eulerAngles.y); life.Body.SecondsAlive = 0;
        float t = 0; InfectedActor a1 = null; while (a1 == null && t < 20) { a1 = run.Game.Infected.FirstOrDefault(i => i.Mind.State != InfectedState.Dead); t += Time.deltaTime; yield return null; }
        Assert.IsNotNull(a1, "感染者がいない"); Assert.IsTrue(a1.GetComponent<NavMeshAgent>().Warp(outside)); a1.Mind.Awareness = 1; a1.Mind.State = InfectedState.Chase;
        int beaten = 0, burst = 0; float least = 1; run.Siege.Beaten += (_, left) => { beaten++; least = Mathf.Min(least, left); }; run.Siege.Burst += _ => burst++;
        float began = 0; string why = ""; while (beaten < 2 && began < 12) { began += Mathf.Min(Time.deltaTime, 0.05f); if ((int)(began * 2) != (int)((began - 0.05f) * 2)) why += $" {began:0.0}:{a1.Mind.State}/{(a1.Barrier.HasValue ? "扉" : "-")}/{Vector3.Distance(a1.transform.position, door.Center - Vector3.up):0.0}"; yield return null; }
        Debug.Log($"叩き始め {began:0.0} 秒"); Assert.Greater(beaten, 1, "叩かない" + why); Assert.IsFalse(door.Open); Assert.IsTrue(a1.Pounding); Shoot("siege"); var claw = a1.GetComponentInChildren<Animator>(); bool pounds = false; for (int i = 0; i < 40 && !pounds; i++) { pounds = Plays(claw, "Pound"); yield return null; } Assert.IsTrue(pounds, "叩く動きが出ない"); yield return For(0.35f, () => default); Vector3 way = (a1.transform.position - door.Center); way.y = 0; ShootFrom("reel_pound", a1.transform.position + way.normalized * 2.2f + Vector3.Cross(way.normalized, Vector3.up) * 1.6f + Vector3.up * 1.5f, a1.transform.position + Vector3.up * 1.1f);
        t = 0; while (burst == 0 && t < 110) { life.Body.Health = 100; if (!a1.Barrier.HasValue && !door.Open) { a1.Mind.Awareness = 1; a1.Mind.State = InfectedState.Chase; } t += Mathf.Min(Time.deltaTime, 0.05f); yield return null; }
        Assert.AreEqual(1, burst, $"破れない 残り{least}"); Assert.IsTrue(door.Open); Assert.Contains(door.Id, life.Broken); Assert.IsTrue(door.Broken, "見た目が壊れていない"); Debug.Log($"破るまで {beaten} 回 {t + 6:0} 秒");
        yield return For(1.2f, () => { life.Body.Health = 100; return default; }); Shoot("siege_burst");
        run.Entries.Use(door); yield return For(0.8f, () => { life.Body.Health = 100; return default; }); Assert.IsTrue(door.Open, "壊れた扉が閉まった");
        run.Game.Save(); Assert.Contains(door.Id, new SaveFile(dir).Read().Current.Broken);
        run.Game.StartOver(9); Assert.IsFalse(run.Entries.IsBroken(door), "次の人でも壊れたまま"); Assert.IsFalse(door.Broken); yield return null;
    }

    [UnityTest, Timeout(180000)] public IEnumerator 寝床で眠ると朝になり_襲われると起きる()
    {
        yield return For(0.5f, () => default); var life = run.Game.Life; run.ForcedSky = Sky.Overcast; run.Game.Infected.ForEach(i => i.Mind.State = InfectedState.Wander);
        var bed = run.Rest.Beds.First(b => b.kind == "home" && b.site == "village" && NavMesh.SamplePosition(b.transform.position, out _, 1.6f, NavMesh.AllAreas)); NavMesh.SamplePosition(bed.transform.position, out var h, 1.6f, NavMesh.AllAreas);
        run.Game.Player.Place(h.position + Vector3.up * 0.05f, 0); life.ClockHours = 22; life.Body.Food = life.Body.Water = 80; life.Body.Health = 50; life.Body.Wetness = 0; life.Body.Temperature = 36.8f; life.Body.SecondsAlive = 0;
        foreach (var n in Enumerable.Range(0, run.Loot.Spots).Where(i => Vector3.Distance(run.Loot.Position(i), h.position) < 4)) run.Loot.PickUp(n);
        for (int turn = 0; turn < 12 && run.Offer.Key != "offer.rest"; turn++) { run.Game.Player.Place(h.position + Vector3.up * 0.05f, turn * 30); yield return For(0.2f, () => default); }
        Assert.AreEqual("offer.rest", run.Offer.Key); string told = null; run.Camp.Told += k => told = k;
        yield return Press(Act.Interact); Assert.IsTrue(run.Rest.Asleep, told); float shut = 0, nap = 0; while (run.Rest.Asleep && nap < 5) { nap += Time.deltaTime; shut = Mathf.Max(shut, run.Rest.Eyelids); yield return null; } if (nap > 2) Assert.Greater(shut, 0.95f, "目が閉じない"); else Assert.AreEqual("tell.woken", told, "すぐ起きた理由");
        float t = 0; while (run.Rest.Asleep && t < 30) { t += Time.deltaTime; yield return null; }
        Debug.Log($"眠り {told} 時刻 {life.ClockHours:0.0} 体力 {life.Body.Health:0} 食 {life.Body.Food:0} 水 {life.Body.Water:0}");
        if (told == "tell.rested") { Assert.That(life.ClockHours, Is.InRange(5.5f, 7f)); Assert.Greater(life.Body.Health, 90); } else Assert.AreEqual("tell.woken", told);
        Assert.IsFalse(life.Body.Dead); life.Body.Hurt(1, true, "infected"); yield return Press(Act.Interact); Assert.IsFalse(run.Rest.Asleep, "血が出ているのに眠れた");
    }

    [UnityTest, Timeout(180000)] public IEnumerator 気づかれる前に背後から殴ると大きく効き_正面では効かない()
    {
        run.ForcedSky = Sky.Overcast; Go(new Vector3(2, 8, -45)); run.Game.Life.Body.SecondsAlive = 200; var pack = run.Game.Life.Pack; pack.Equip(new ItemStack { Id = "bat", Condition = 1 }); if (pack.Held == null) pack.Swap(Slot.Back);
        Assert.AreEqual("bat", pack.Held?.Id); yield return For(1.2f, () => default); float t = 0; InfectedActor a = null;       // 移動前の場所の個体が片づくのを待つ
        while (a == null && t < 30) { a = run.Game.Infected.FirstOrDefault(i => i.Mind.State != InfectedState.Dead); t += Time.deltaTime; yield return null; } Assert.IsNotNull(a, "感染者がいない");
        yield return For(0.8f, () => default); int silent = 0; run.Game.Silent += _ => silent++; var harm = new float[2];
        for (int n = 0; n < 2; n++)
        {
            Vector3 p = run.Game.Player.transform.position, f = run.Game.Player.transform.forward; NavMesh.SamplePosition(p + f * 1.3f, out var h, 1, NavMesh.AllAreas); a.GetComponent<NavMeshAgent>().Warp(h.position); f = h.position - p; f.y = 0; f.Normalize(); run.Game.Player.Place(p + Vector3.up * 0.02f, Quaternion.LookRotation(f).eulerAngles.y); a.Mind.Health = 500; a.Mind.Awareness = 0; a.Mind.State = InfectedState.Wander;
            a.transform.rotation = Quaternion.LookRotation(n == 0 ? f : -f); if (n == 1) { a.Mind.State = InfectedState.Chase; a.Mind.Awareness = 1; }
            Physics.SyncTransforms();        // 瞬間移動の直後は、当たり判定がまだ前の場所にある
            yield return Press(Act.Attack); yield return For(0.65f, () => default); harm[n] = 500 - a.Mind.Health; run.Game.Life.Body.Health = 100; yield return For(1.2f, () => default); run.Game.Life.Body.Health = 100;
        }
        Debug.Log($"背後 {harm[0]:0} 正面 {harm[1]:0}"); Assert.AreEqual(1, silent); Assert.Greater(harm[1], 5, "正面が当たらない"); Assert.Greater(harm[0], 50);
    }

    [UnityTest, Timeout(60000)] public IEnumerator 一時停止すると_その場で保存される()
    {
        yield return For(1, () => default); run.Game.Life.MetresWalked = 123.5f; run.Game.Paused = true; Assert.AreEqual(123.5f, new SaveFile(dir).Read().Current.MetresWalked, 0.01f); run.Game.Paused = false;
    }

    [UnityTest, Timeout(120000)] public IEnumerator 稲妻の後に_遅れて雷が鳴る()
    {
        run.ForcedSky = Sky.Storm; yield return For(1, () => default); var played = run.Sound.Board.Played; int Count(string id) => played.TryGetValue(id, out int n) ? n : 0; int before = Count("thunder_near");
        typeof(Vargsund.App.WorldSound).GetMethod("OnLightning", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(run.Sound, new object[] { 1020f });
        yield return For(1.5f, () => default); Assert.AreEqual(before, Count("thunder_near"), "早すぎる"); yield return For(2.2f, () => default); Assert.Greater(Count("thunder_near"), before);
    }

    [UnityTest, Timeout(180000)] public IEnumerator 手紙を読め_読んだことが残る()
    {
        yield return For(0.5f, () => default); Assert.GreaterOrEqual(run.Rest.Notes.Count, 3); int read = 0;
        foreach (var n in run.Rest.Notes)
        {
            if (!NavMesh.SamplePosition(n.at, out var h, 2f, NavMesh.AllAreas)) { Debug.Log("近づけない紙 " + n.letter.Id); continue; }
            Vector3 to = n.at - h.position; to.y = 0; if (to.sqrMagnitude < 0.01f) to = Vector3.forward; run.Game.Player.Place(h.position + Vector3.up * 0.05f, Quaternion.LookRotation(to).eulerAngles.y);
            foreach (var i in Enumerable.Range(0, run.Loot.Spots).Where(i => Vector3.Distance(run.Loot.Position(i), h.position) < 4)) run.Loot.PickUp(i);
            float down = Mathf.Atan2(run.Game.Player.View.position.y - n.at.y, Mathf.Max(0.2f, to.magnitude)) * Mathf.Rad2Deg; run.Override = new ControlFrame { LookY = -Mathf.Clamp(down, 0, 60) }; yield return null; yield return For(0.3f, () => default);
            Debug.Log($"紙 {n.letter.Id} 距離 {Vector3.Distance(n.at, run.Game.Player.View.position):0.0} 札 {run.Offer.Key}"); if (run.Offer.Key != "offer.read") continue;
            yield return Press(Act.Interact); Assert.AreEqual(n.letter, run.Rest.Reading); run.Rest.Close(); Assert.Contains(n.letter.Id, run.Game.Life.Read); read++;
        }
        Assert.AreEqual(run.Rest.Notes.Count, read, "読めない紙がある");
    }
}
#endif
