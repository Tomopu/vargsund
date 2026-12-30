#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Characters;
using Vargsund.Core;
using Vargsund.World;

/// <summary>本物の世界の中で動かす。</summary>
public partial class WorldRunTests
{
    string dir; WorldRun run; static string Look => Environment.GetEnvironmentVariable("LOOK") ?? "SurvivorM";      // 女性で撮る時は LOOK=SurvivorF

    [UnitySetUp] public IEnumerator Up()
    {
        UnityEditor.ShaderUtil.allowAsyncCompilation = false;        // 描画の準備が終わる前の1枚（ピンクや崩れた模様）を撮らない
        dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>();
        run.PlayerLook = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Characters/{Look}/{Look}.prefab");
        run.Sounds = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Project/Resources/SoundBank.asset");
        run.InfectedLooks = new[] { "Medic", "Fisher", "Woods", "Towns", "Drifter" }.Select(n => UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Characters/Infected{n}/Infected{n}.prefab")).ToArray();
        run.Override = default(ControlFrame); run.Begin(dir, 3);
        yield return null;
    }
    [TearDown] public void Down() { UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    void Shoot(string name)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var rt = new RenderTexture(1748, 804, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        var cam = run.Eye; cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = null;
        File.WriteAllBytes("Preview/game/" + name + ".png", t.EncodeToPNG()); UnityEngine.Object.Destroy(t); rt.Release();
    }

    IEnumerator For(float seconds, Func<ControlFrame> input)
    { for (float t = 0; t < seconds; t += Mathf.Min(Time.deltaTime, 0.05f)) { run.Override = input(); yield return null; } }

    [UnityTest, Timeout(180000)] public IEnumerator 海岸から始まり_歩けて_地面を抜けない()
    {
        Vector3 a = run.Game.Player.transform.position; float best = 0;
        var look = run.Game.Player.GetComponentInChildren<Animator>().transform; Assert.Less(Mathf.Abs(Mathf.DeltaAngle(look.eulerAngles.y, run.Game.Player.transform.eulerAngles.y)), 5, "始めた時に体が横を向いている");
        foreach (var i in run.Game.Infected) Assert.Greater(Vector3.Distance(a, i.transform.position), 55, "始めた直後に近すぎる");
        Assert.IsTrue(Coast.All.Any(c => Vector3.Distance(c.p, a) < 3), "海岸から始まらない"); Assert.Less(a.y, 6, "海岸");
        yield return For(1.5f, () => default); Assert.IsTrue(run.Sound.Playing("bed_sea_low"), "海岸で波が鳴らない");
        for (int k = 0; k < 4 && best < 6; k++)      // 目の前が岩や海のこともあるので、向きを変えて試す
        {
            Vector3 from = run.Game.Player.transform.position; bool turn = k > 0;
            yield return For(3, () => { var f = new ControlFrame { MoveY = 1, LookX = turn ? 90 : 0 }; turn = false; return f; });
            Vector3 d = run.Game.Player.transform.position - from; d.y = 0; best = Mathf.Max(best, d.magnitude);
        }
        Assert.Greater(best, 6); Assert.Greater(run.Game.Player.transform.position.y, -3);
        Shoot("beach");
        Debug.Log($"[Run] start={a} best={best:F1}m infected={run.Infected.Count} loot={run.Loot.Spots}");
    }

    [UnityTest, Timeout(180000)] public IEnumerator 村では感染者が出て_12体を超えず_道の上にいる()
    {
        run.Game.Player.Place(new Vector3(2, 40, -45), 0);
        if (NavMesh.SamplePosition(new Vector3(2, 8, -45), out var h, 30, NavMesh.AllAreas)) run.Game.Player.Place(h.position + Vector3.up * 0.1f, 0);
        run.Game.Life.Body.SecondsAlive = 200;
        yield return For(4, () => default);
        var all = run.Game.Infected;
        Debug.Log($"[Run] village infected={all.Count} at={run.Game.Player.transform.position} hp={run.Game.Life?.Body.Health}");
        if (all.Count > 0)
        {
            var n = all.OrderBy(i => (i.transform.position - run.Game.Player.transform.position).sqrMagnitude).First();
            Vector3 d = n.transform.position - run.Game.Player.transform.position; float turn = Mathf.DeltaAngle(run.Game.Player.transform.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            run.Override = new ControlFrame { LookX = turn }; yield return null; run.Override = default(ControlFrame); yield return null;
            Shoot("village");
        }
        Assert.Greater(all.Count, 0); Assert.LessOrEqual(all.Count, Population.Most);
        Assert.IsTrue(all.All(i => i.GetComponent<NavMeshAgent>().isOnNavMesh));
    }

    [UnityTest, Timeout(180000)] public IEnumerator 物資は種で決まり_拾うと無くなる()
    {
        int seed = run.Game.Life.Seed, full = 0, spot = -1;
        for (int i = 0; i < run.Loot.Spots; i++) { if (run.Loot.At(i) == null) continue; full++; if (spot < 0 && run.Loot.At(i).Type.Size == 1) spot = i; }
        Debug.Log($"[Run] loot {full}/{run.Loot.Spots}");
        Assert.Greater(full, 30); string id = run.Loot.At(spot).Id; run.Loot.Reset(); Assert.AreEqual(id, run.Loot.At(spot).Id);
        Assert.IsTrue(run.Loot.PickUp(spot)); Assert.IsNull(run.Loot.At(spot)); Assert.AreEqual(seed, run.Game.Life.Seed);
        yield return null;
    }

    [UnityTest, Timeout(180000)] public IEnumerator 動きがつながり_襲われ_倒せて_倒れる()
    {
        if (NavMesh.SamplePosition(new Vector3(2, 8, -45), out var h, 30, NavMesh.AllAreas)) run.Game.Player.Place(h.position + Vector3.up * 0.1f, 0);
        run.Game.Life.Body.SecondsAlive = 200; run.Game.Life.Pack.Held = new ItemStack { Id = "rifle", Loaded = 5 };
        yield return For(1.2f, () => new ControlFrame { MoveY = 1, Held = Act.Sprint });
        Shoot("run");
        var outfit = run.Game.Player.GetComponentInChildren<Outfit>(); Assert.NotNull(outfit, "Outfit が無い"); Assert.NotNull(outfit.Held, "銃が手に出ていない"); Assert.IsTrue(outfit.Held.activeInHierarchy);
        var me = run.Game.Player.GetComponentInChildren<Animator>(); Assert.NotNull(me.runtimeAnimatorController); Assert.Greater(me.GetFloat("Speed"), 2);
        yield return For(2, () => default);
        Assert.Greater(run.Game.Infected.Count, 0);
        var foe = run.Game.Infected.OrderBy(i => (i.transform.position - run.Game.Player.transform.position).sqrMagnitude).First();
        // 6m 前に置いて、気づかせる
        Vector3 to = run.Game.Player.transform.position + run.Game.Player.transform.forward * 6; if (NavMesh.SamplePosition(to, out var n, 4, NavMesh.AllAreas)) foe.GetComponent<NavMeshAgent>().Warp(n.position);
        foe.Mind.Awareness = 1; foe.Mind.State = InfectedState.Chase; int hits = 0; run.Game.Hurt += () => hits++;
        float closest = 99; void Watch() => closest = Mathf.Min(closest, Vector3.Distance(foe.transform.position, run.Game.Player.transform.position));
        yield return For(0.7f, () => { Watch(); return default; }); Shoot("chase");
        for (float t = 0; t < 6 && hits == 0; t += Time.deltaTime) { Watch(); run.Override = default(ControlFrame); yield return null; }
        Assert.Greater(closest, 0.8f, "体にめり込んでいる");
        Shoot("attack"); Assert.Greater(hits, 0, "攻撃が当たらない");
        foe.TakeHit(500, run.Game.Player.transform.position); yield return For(2, () => default);
        var a = foe.GetComponentInChildren<Animator>(); Shoot("down");
        Assert.IsTrue(a.GetCurrentAnimatorStateInfo(0).IsName("Die") || a.GetBoneTransform(HumanBodyBones.Head).position.y - foe.transform.position.y < 0.7f, "倒れていない");
        string sex = foe.Female ? "f" : "m";
        var played = run.Sound.Board.Played; Debug.Log("[Run] sounds " + string.Join(" ", played.Select(p => p.Key + "x" + p.Value)));
        foreach (string need in new[] { "foot_", "gear_", $"inf_{sex}_chase", $"inf_{sex}_attack", $"inf_{sex}_death", "body_cloth_tear" }) Assert.IsTrue(played.Keys.Any(k => k.StartsWith(need)), "鳴っていない: " + need);
        Assert.Greater(run.Sound.BedsPlaying, 1);
        Debug.Log($"[Run] closest={closest:F2} hits={hits} head={a.GetBoneTransform(HumanBodyBones.Head).position.y - foe.transform.position.y:F2}");
    }

    [UnityTest, Timeout(180000)] public IEnumerator 置いた物は周囲に出て_中断しても残り_拾える()
    {
        yield return For(0.5f, () => default);
        var pack = run.Game.Life.Pack; var torch = pack.Items.First(i => i.Id == "torch"); var near = new System.Collections.Generic.List<NearbyItem>();
        Assert.IsTrue(run.Loot.Drop(torch)); Assert.AreEqual(0, pack.CountOf("torch"));
        run.Loot.Nearby(near); Assert.IsTrue(near.Any(n => n.Item.Id == "torch"));
        run.Game.Save(); var again = new Vargsund.Game.SaveFile(dir).Read().Current; Assert.IsTrue(again.Dropped.Any(d => d.Item.Id == "torch"));
        Assert.IsTrue(run.Loot.Take(near.First(n => n.Item.Id == "torch"))); Assert.AreEqual(1, pack.CountOf("torch")); Assert.IsEmpty(run.Game.Life.Dropped);
        run.Loot.Nearby(near, 0.1f); Assert.IsEmpty(near);
        // 置いた物を、下を向いて「調べる」で拾える
        Assert.IsTrue(run.Loot.Drop(pack.Items.First(i => i.Id == "torch")));
        yield return For(0.3f, () => new ControlFrame { LookY = -20 });
        Assert.AreEqual("torch", run.InReach.Item?.Id, "置いた物が見つからない");
        run.Override = new ControlFrame { Pressed = Act.Interact, Held = Act.Interact }; yield return null; Assert.AreEqual(1, pack.CountOf("torch"));
    }

    [UnityTest, Timeout(180000)] public IEnumerator 落ちている物が見え_取ると消える()
    {
        yield return For(0.5f, () => default); Assert.NotNull(run.LootSeen, "LootShapes が無い");
        // すべての品物を足もとに並べて撮る
        Vector3 me = run.Game.Player.transform.position, f = run.Game.Player.transform.forward, r = run.Game.Player.transform.right; int k = 0;
        foreach (var t in Catalog.All)
        {
            var p = me + f * (1.6f + (k / 8) * 0.62f) + r * ((k % 8 - 3.5f) * 0.5f); k++;
            if (Physics.Raycast(p + Vector3.up * 2, Vector3.down, out var h, 5, WorldLink.Walls, QueryTriggerInteraction.Ignore)) p = h.point;
            run.Game.Life.Dropped.Add(new DroppedItem { Item = new ItemStack { Id = t.Id, Count = 1, Loaded = 1 }, X = p.x, Y = p.y, Z = p.z });
        }
        yield return For(0.8f, () => default);
        Assert.GreaterOrEqual(run.LootSeen.Shown, Catalog.All.Count()); int before = run.LootSeen.Shown;
        var eye = run.Eye.transform; run.enabled = false; eye.position = me + Vector3.up * 2.3f - f * 0.1f; eye.LookAt(me + f * 2.7f); Shoot("loot"); 
        eye.position = me + f * 1.0f + Vector3.up * 0.75f; eye.LookAt(me + f * 2.2f); Shoot("loot_near"); run.enabled = true;
        Assert.IsTrue(run.Loot.Take(new NearbyItem { Item = run.Game.Life.Dropped[0].Item, Dropped = run.Game.Life.Dropped[0], Spot = -1 }));
        yield return For(0.6f, () => default); Assert.AreEqual(before - 1, run.LootSeen.Shown);
    }

    [UnityTest, Timeout(180000)] public IEnumerator 食べると音が順に鳴り_手当てボタンだけでは使わず_選ぶと血が止まる()
    {
        yield return For(0.5f, () => default);
        var life = run.Game.Life; var pack = life.Pack; var played = run.Sound.Board.Played; life.Body.Food = 30;
        pack.Add(new ItemStack { Id = "chocolate", Count = 1 }); Assert.IsTrue(run.Game.Use(pack.Items.First(i => i.Id == "chocolate")));
        yield return For(3, () => default);
        foreach (string s in new[] { "eat_soft_open", "eat_soft_eat", "eat_end_wrapper" }) Assert.IsTrue(played.ContainsKey(s), "鳴っていない: " + s);
        Assert.Greater(life.Body.Food, 40); Assert.AreEqual(0, pack.CountOf("chocolate"));
        pack.Add(new ItemStack { Id = "bandage", Count = 1 }); int before = pack.CountOf("bandage"); life.Body.Hurt(5, true, "infected", Region.LeftArm); int open = life.Body.OpenWounds; Assert.Greater(open, 0);
        run.Override = new ControlFrame { Pressed = Act.Treat, Held = Act.Treat }; yield return null; run.Override = default(ControlFrame); yield return null; Assert.IsFalse(run.Game.Using.Busy, "押しただけで使った"); Assert.AreEqual(before, pack.CountOf("bandage"));
        Assert.IsTrue(run.Game.Use(pack.Items.First(i => i.Id == "bandage"), Region.LeftArm));
        yield return For(5.3f, () => default);
        Assert.AreEqual(open - 1, life.Body.OpenWounds); Assert.AreEqual(before - 1, pack.CountOf("bandage")); Assert.IsTrue(played.ContainsKey("med_bandage"));
    }

    [UnityTest, Timeout(180000)] public IEnumerator 扉を開け閉めでき_続きでも残り_次の人では元に戻る()
    {
        yield return For(0.5f, () => default);
        var door = Door.All.First(d => !d.Open && !d.Locked && NavMesh.SamplePosition(d.Center + d.transform.forward * 1.2f - Vector3.up, out _, 0.8f, NavMesh.AllAreas)); int id = door.Id, sounds = 0; run.Entries.Moved += _ => sounds++;
        NavMesh.SamplePosition(door.Center + door.transform.forward * 1.2f - Vector3.up, out var h, 0.8f, NavMesh.AllAreas); Vector3 to = door.Center - h.position; to.y = 0;
        run.Game.Player.Place(h.position + Vector3.up * 0.05f, Quaternion.LookRotation(to).eulerAngles.y); run.Game.Life.Body.SecondsAlive = 0;
        foreach (var n in Enumerable.Range(0, run.Loot.Spots).Where(i => Vector3.Distance(run.Loot.Position(i), h.position) < 4)) run.Loot.PickUp(n);
        yield return For(0.4f, () => default); Assert.AreEqual(door, run.DoorInReach, "扉が見つからない");
        run.Override = new ControlFrame { Pressed = Act.Interact, Held = Act.Interact }; yield return null; yield return For(1, () => default);
        Assert.IsTrue(door.Open); Assert.AreEqual(1, sounds); Assert.IsTrue(run.Sound.Board.Played.ContainsKey("obj_door_open")); Assert.Contains(id, run.Game.Life.Doors); Shoot("door");
        run.Game.Save(); Assert.Contains(id, new Vargsund.Game.SaveFile(dir).Read().Current.Doors);
        run.Game.StartOver(5); Assert.IsFalse(door.Open, "次の人でも開いたまま"); yield return null;
    }

    [UnityTest, Timeout(180000)] public IEnumerator 止めている間は何も進まず_やり直すと次の人になる()
    {
        yield return For(0.5f, () => default); Assert.IsFalse(run.Game.Continued);
        run.Game.Paused = true; var b = run.Game.Life.Body; float alive = b.SecondsAlive, food = b.Food, clock = run.Game.Life.ClockHours; Vector3 at = run.Game.Player.transform.position;
        yield return For(1, () => new ControlFrame { MoveY = 1 });
        Assert.AreEqual(alive, b.SecondsAlive); Assert.AreEqual(food, b.Food); Assert.AreEqual(clock, run.Game.Life.ClockHours); Assert.Less(Vector3.Distance(at, run.Game.Player.transform.position), 0.01f);
        run.Game.StartOver(77); Assert.AreEqual(2, run.Game.Life.Number); Assert.AreEqual("left", run.Game.Book.Past[0].CauseOfDeath); run.Game.Paused = false;
        yield return For(0.5f, () => default); Assert.Greater(run.Game.Life.Body.SecondsAlive, 0.3f);
        Assert.AreEqual(2, new Vargsund.Game.SaveFile(dir).Read().Current.Number);
    }

    [UnityTest, Timeout(180000)] public IEnumerator 漂着した薄着でも_最初の10分で凍え死なない()
    {
        var b = run.Game.Life.Body; var here = WorldLink.Climate(run.Game.Player.transform.position); here.Insulation = run.Game.Life.Pack.Insulation;
        b.Tick(600, here);
        Debug.Log($"[Run] air={here.AirCelsius:F1} wind={here.Wind:F2} rain={here.Rain:F2} after10min temp={b.Temperature:F1} hp={b.Health:F0} food={b.Food:F0} water={b.Water:F0}");
        Assert.IsFalse(b.Dead); Assert.Greater(b.Health, 80);
        yield return null;
    }
}
#endif
