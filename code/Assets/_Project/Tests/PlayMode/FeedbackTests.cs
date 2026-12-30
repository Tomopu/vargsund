#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;

/// <summary>実機で遊んで見つかった点。跳ぶ、始まる場所、拾った服を着る、品物の量。</summary>
public partial class WorldRunTests
{
    [UnityTest, Timeout(120000)] public IEnumerator 平らな所で跳べて_着地し_走りながらも跳べる()
    {
        yield return For(0.5f, () => default); Go(new Vector3(2, 8, -45)); yield return For(0.5f, () => default); var p = run.Game.Player; float floor = p.transform.position.y, top = floor; bool air = false; run.Game.Life.Body.Stamina = 100; int jumps = 0; p.Jumped += () => jumps++;
        yield return Press(Act.Vault); for (float t = 0; t < 1.2f; t += Time.deltaTime) { top = Mathf.Max(top, p.transform.position.y); air |= p.Airborne; yield return null; }
        Assert.AreEqual(1, jumps); Assert.IsTrue(air); Assert.That(top - floor, Is.InRange(0.45f, 0.9f), "跳んだ高さ"); Assert.IsFalse(p.Airborne, "着地しない"); Assert.Less(run.Game.Life.Body.Stamina, 100);
        run.Game.Life.Body.Fall(6); yield return Press(Act.Vault); yield return For(0.3f, () => default); Assert.AreEqual(1, jumps, "骨折していても跳べる");
    }

    [UnityTest, Timeout(120000)] public IEnumerator 流れ着く海岸は_離れた所が何か所もあり_毎回変わる()
    {
        yield return null; var all = Coast.All; Debug.Log("[Coast] " + all.Count + " か所 " + string.Join(" ", all.Select(a => $"({a.p.x:F0},{a.p.z:F0})"))); Assert.GreaterOrEqual(all.Count, 6); var seen = new List<Vector3>();
        for (int i = 0; i < 6; i++) { run.Game.StartOver(100 + i * 37); yield return null; var q = run.Game.Player.transform.position; if (seen.Count > 0) Assert.Greater(Vector3.Distance(q, seen[^1]), 120, "前と同じ辺り"); seen.Add(q); }
    }

    [UnityTest, Timeout(120000)] public IEnumerator 拾った服と袋はそのまま着て_すり切れた服は着替える()
    {
        yield return For(0.3f, () => default); var pack = run.Game.Life.Pack; Vector3 at = run.Game.Player.transform.position + run.Game.Player.transform.forward * 0.6f;
        bool Get(string id) { run.Loot.Lay(new ItemStack { Id = id, Condition = 0.8f }, at); var l = new List<NearbyItem>(); run.Loot.Nearby(l); return run.Loot.Collect(l.First(n => n.Item.Id == id)); }
        foreach (var id in new[] { "wool_coat", "wool_cap", "canvas_bag", "thick_trousers", "rubber_boots", "hatchet" }) Assert.IsTrue(Get(id), id);
        Assert.AreEqual("wool_coat", pack.Coat?.Id); Assert.AreEqual("wool_cap", pack.Head?.Id); Assert.AreEqual("canvas_bag", pack.Bag?.Id); Assert.AreEqual("thick_trousers", pack.Trousers?.Id); Assert.AreEqual("rubber_boots", pack.Shoes?.Id); Assert.AreEqual("hatchet", pack.Held?.Id);
        Assert.IsFalse(pack.Items.Any(i => i.Id.StartsWith("worn_")), "古い服が鞄に残る"); Assert.IsTrue(Get("oilskin")); Assert.AreEqual("wool_coat", pack.Coat.Id, "着ている上着が勝手に替わる");
        int full = 0, wear = 0; for (int i = 0; i < run.Loot.Spots; i++) { var s = run.Loot.At(i); if (s == null) continue; full++; if (s.Type.Wears != Slot.None) wear++; } Debug.Log($"[Loot] {full}/{run.Loot.Spots} 服 {wear}"); Assert.Greater(full, 200); Assert.Greater(wear, 20);
    }

    [UnityTest, Timeout(170000)] public IEnumerator どの家も_中の床を歩き回れて_カメラが壁に潰れない()
    {
        yield return For(0.3f, () => default); var game = run.Game; game.Life.Body.SecondsAlive = 0; var bad = new List<string>(); int k = 0; var path = new UnityEngine.AI.NavMeshPath();
        foreach (var m in Vargsund.World.WorldMarker.All.Where(m => m.type == Vargsund.World.MarkerType.Shelter && m.kind is "home" or "shed" or "clinic").OrderBy(m => m.transform.position.x).ThenBy(m => m.transform.position.z).ToArray())
        {
            // 家の中の床を 0.5m ごとに調べ、体が立てる所と、そのうち一続きに歩ける所の広さを測る
            Vector3 c = m.transform.position; if (!UnityEngine.AI.NavMesh.SamplePosition(c, out var h, 2, UnityEngine.AI.NavMesh.AllAreas)) { bad.Add($"{k} {m.kind} ({c.x:F0},{c.z:F0}) 立てない"); k++; continue; }
            int floor = 0, stand = 0; for (float x = -5; x <= 5; x += 0.5f) for (float z = -5; z <= 5; z += 0.5f)
            {
                var q = h.position + new Vector3(x, 0, z); if (!Vargsund.World.WorldEnvironment.Instance.Sample(q + Vector3.up * 0.1f).indoor) continue; floor++;
                if (!Physics.CheckCapsule(q + Vector3.up * 0.42f, q + Vector3.up * 1.5f, 0.25f, WorldLink.Walls, QueryTriggerInteraction.Ignore) && UnityEngine.AI.NavMesh.CalculatePath(h.position, q, UnityEngine.AI.NavMesh.AllAreas, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete) stand++;
            }
            // 実際に体を置き、4つの向きへ1.2秒ずつ歩かせて、進めた長さとカメラの近さを見る
            float moved = 0, near = 9; for (int d = 0; d < 4; d++)
            {
                game.Player.Place(h.position + Vector3.up * 0.05f, d * 90); yield return null; yield return null; var from = game.Player.transform.position; var go = new ControlFrame { MoveY = 1 };
                for (float t = 0; t < 0.9f; t += Time.deltaTime) { run.Override = go; yield return null; } moved += Vector3.Distance(from, game.Player.transform.position); near = Mathf.Min(near, Vector3.Distance(run.Eye.transform.position, game.Player.View.position));
                if (d == 0) Shoot($"home_{k:00}");
            }
            float open = floor > 0 ? (float)stand / floor : 0; string line = $"{k} {m.kind} {m.site} ({c.x:F0},{c.z:F0}) 歩ける床 {stand * 0.25f:F1}m2（{open:P0}） 進めた {moved:F1}m カメラ {near:F2}m"; Debug.Log("[Home] " + line); if (stand * 0.25f < 5 || moved < 2.4f || near < 0.3f) bad.Add(line); k++;
        }
        run.Override = default(ControlFrame); if (bad.Count > 0) Debug.Log("[HomeBad]\n" + string.Join("\n", bad)); Assert.IsEmpty(bad, string.Join("\n", bad));
    }

    [UnityTest, Timeout(120000)] public IEnumerator 感染者の攻撃は_踏み込んで手が届いた時に当たり_横へよけると外れる()
    {
        yield return For(0.5f, () => default); Go(new Vector3(2, 8, -45)); var game = run.Game; game.Life.Body.SecondsAlive = 200; yield return For(1.5f, () => default); Assert.Greater(game.Infected.Count, 0); var foe = game.Infected[0]; var p = game.Player; int hits = 0; float at = 9; foe.Struck += _ => { hits++; at = Vector3.Distance(foe.transform.position, p.transform.position); };
        foreach (var o in game.Infected.ToArray()) if (o != foe) o.TakeHit(999, o.transform.position + o.transform.forward);
        IEnumerator Begin() { game.Life.Body.Health = 100; hits = 0; Vector3 to = p.transform.position + p.transform.forward * 5; if (UnityEngine.AI.NavMesh.SamplePosition(to, out var n, 3, UnityEngine.AI.NavMesh.AllAreas)) foe.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(n.position); foe.transform.rotation = Quaternion.LookRotation(-p.transform.forward); foe.Mind.State = InfectedState.Chase; foe.Mind.Awareness = 1; for (float t = 0; t < 4 && foe.Mind.State != InfectedState.Attack; t += Time.deltaTime) { run.Override = default(ControlFrame); yield return null; } Assert.AreEqual(InfectedState.Attack, foe.Mind.State, "襲ってこない"); }
        yield return Begin(); yield return For(0.8f, () => default); Assert.AreEqual(1, hits, "立ち止まっていて当たらない"); Assert.Less(at, 1.3f, "手が届かない所から当たった");
        yield return For(0.8f, () => default); int dodged = 0; for (int k = 0; k < 3; k++) { yield return Begin(); yield return For(0.75f, () => new ControlFrame { MoveX = k % 2 == 0 ? 1 : -1, Held = Act.Sprint }); if (hits == 0) dodged++; yield return For(0.7f, () => default); } Debug.Log($"[Dodge] よけた {dodged}/3 当たった距離 {at:F2}"); Assert.GreaterOrEqual(dodged, 2, "横へよけられない");
    }

    [UnityTest, Timeout(120000)] public IEnumerator 試し撃ちの版では_5丁とも持って始まり_全部撃てて込められ_弾が足される()
    {
        AudioListener.volume = 0; yield return For(0.3f, () => default); var r = run.gameObject.AddComponent<GunRange>(); r.Begin(run); var pack = run.Game.Life.Pack; yield return For(0.6f, () => default); var all = new[] { "pistol", "assault_ak", "revolver", "rifle", "pistol_45" }; Shoot("range");
        foreach (var s in new[] { "scope_4x", "dot_sight", "scope_8x" }) Assert.AreEqual(1, pack.CountOf(s), s + " が無い");
        foreach (var id in all)
        {
            var gun = pack.Held?.Id == id ? pack.Held : pack.Back?.Id == id ? pack.Back : pack.Hip?.Id == id ? pack.Hip : pack.Items.FirstOrDefault(i => i.Id == id); Assert.NotNull(gun, id + " を持っていない"); Assert.GreaterOrEqual(pack.CountOf(gun.Type.AmmoId), gun.Type.Magazine, id + " の弾");
            if (pack.Held != gun) Assert.IsTrue(pack.Equip(gun, Slot.Hand), id + " を手に持てない"); yield return For(0.6f, () => default); int before = gun.Loaded; Assert.Greater(before, 0); yield return Press(Act.Attack); yield return For(0.2f, () => default); Assert.Less(gun.Loaded, before, id + " が撃てない");
            Assert.IsTrue(run.Game.Weapon.StartReload(pack), id + " を込められない"); for (float t = 0; t < 6 && run.Game.Weapon.Reloading > 0; t += Time.deltaTime) yield return null; Assert.AreEqual(gun.Type.Magazine, gun.Loaded, id + " の込めた数");
        }
        foreach (var id in all) Assert.IsTrue(pack.Items.Any(i => i.Id == id) || pack.Held?.Id == id || pack.Back?.Id == id || pack.Hip?.Id == id, id + " が消えた"); yield return For(1.2f, () => default);
        foreach (var id in all) { var t = Catalog.Get(id); Assert.GreaterOrEqual(pack.CountOf(t.AmmoId), t.Magazine, id + " の弾が足されない"); }
    }
}
#endif
