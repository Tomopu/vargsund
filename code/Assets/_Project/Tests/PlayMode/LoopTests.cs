using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Vargsund.Core;
using Vargsund.Game;

/// <summary>仮の平らな場所で、遊びの一周を実際に動かす。</summary>
public class LoopTests
{
    string dir; GameObject root; GameSession game;

    [SetUp] public void Up()
    {
        dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        root = new GameObject("root");
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.SetParent(root.transform); ground.transform.localScale = Vector3.one * 8;
        var surface = ground.AddComponent<NavMeshSurface>(); surface.BuildNavMesh();
        var p = new GameObject("player"); p.transform.SetParent(root.transform);
        p.AddComponent<CharacterController>();
        var view = new GameObject("view").transform; view.SetParent(p.transform); view.localPosition = Vector3.up * 1.66f;
        var motor = p.AddComponent<PlayerMotor>(); motor.View = view;
        game = root.AddComponent<GameSession>(); game.Player = motor;
        game.Climate = _ => new Surroundings { AirCelsius = 15 };
        game.ShoreStart = _ => (new Vector3(0, 0.1f, 0), 0);
        game.Open(dir, 11);
        game.Life.ClockHours = 12;
    }

    [TearDown] public void Down() { UnityEngine.Object.Destroy(root); Directory.Delete(dir, true); }

    InfectedActor Spawn(Vector3 at, float heading)
    {
        var o = new GameObject("infected"); o.transform.SetParent(root.transform);
        o.transform.SetPositionAndRotation(at, Quaternion.Euler(0, heading, 0));
        o.AddComponent<NavMeshAgent>();
        var a = o.AddComponent<InfectedActor>();
        a.Eyes = new GameObject("eyes").transform; a.Eyes.SetParent(o.transform); a.Eyes.localPosition = Vector3.up * 1.6f;
        var c = o.AddComponent<CapsuleCollider>(); c.height = 1.8f; c.radius = 0.3f; c.center = Vector3.up * 0.9f; c.isTrigger = true;
        var z = o.AddComponent<HitZone>(); z.Owner = a; z.Part = BodyPart.Torso;
        game.Add(a);
        return a;
    }

    IEnumerator Run(float seconds, Func<ControlFrame> input, Func<bool> until)
    {
        // 重いフレームは 0.05 秒に切り詰めて進めるので、終わりも実際に進めた時間で数える。
        float real = 0, t = 0; int frames = 0;
        while (t < seconds && !until())
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            game.Tick(input(), dt);
            t += dt; real += Time.deltaTime; frames++;
            yield return null;
        }
        Debug.Log($"[Loop] frames={frames} simulated={t:F2} real={real:F2} z={game.Player.transform.position.z:F2}");
    }

    [UnityTest, Timeout(120000)] public IEnumerator 前へ進み_歩いた距離が残る()
    {
        yield return Run(2, () => new ControlFrame { MoveY = 1 }, () => false);
        Assert.Greater(game.Player.transform.position.z, 3); Assert.Greater(game.Life.MetresWalked, 3);
        Assert.Less(Mathf.Abs(game.Player.transform.position.y), 0.2f);
    }

    [UnityTest, Timeout(120000)] public IEnumerator フレームの細かさが違っても同じ距離を歩く()
    {
        yield return null;
        var walked = new System.Collections.Generic.List<float>();
        foreach (int rate in new[] { 30, 60, 1000 })
        {
            game.Player.Place(new Vector3(0, 0.1f, 0), 0);
            for (int i = 0; i < rate * 2; i++) game.Tick(new ControlFrame { MoveY = 1 }, 1f / rate);
            walked.Add(game.Player.transform.position.z);
            yield return null;
        }
        Debug.Log("[Loop] 30/60/1000fps: " + string.Join(" / ", walked));
        foreach (float w in walked) Assert.AreEqual(walked[1], w, walked[1] * 0.04f);
    }

    [UnityTest, Timeout(120000)] public IEnumerator 襲われて死に_別の生存者で始まる()
    {
        Spawn(new Vector3(0, 0, 12), 180);
        LifeRecord record = null; game.Died += r => record = r;
        game.Life.Pack.Add(new ItemStack { Id = "antibiotic" });
        Time.timeScale = 4;
        yield return Run(200, () => default, () => record != null);
        Time.timeScale = 1;
        Assert.NotNull(record); Assert.That(record.CauseOfDeath, Is.EqualTo("infected").Or.EqualTo("bleeding"));
        Assert.IsNull(new SaveFile(dir).Read().Current, "閉じて開き直しても生き返らない");
        game.StartNew(12);
        Assert.AreEqual(2, game.Life.Number); Assert.AreEqual(0, game.Life.Pack.CountOf("antibiotic"));
    }

    [UnityTest, Timeout(120000)] public IEnumerator 狙って撃つと倒せて_数が残る()
    {
        var a = Spawn(new Vector3(0, 0, 8), 0);
        game.Life.Pack.Held = new ItemStack { Id = "rifle", Loaded = 5 };
        yield return Run(0.3f, () => default, () => false);
        game.Player.View.LookAt(a.transform.position + Vector3.up);
        float pitch = -game.Player.View.localEulerAngles.x; if (pitch < -180) pitch += 360;
        bool down = false, aimed = false;
        yield return Run(8, () =>
        {
            down = !down; var f = new ControlFrame { Held = Act.Aim, LookY = aimed ? 0 : pitch }; aimed = true;
            if (down) { f.Held |= Act.Attack; f.Pressed = Act.Attack; }
            return f;
        }, () => a.Mind.State == InfectedState.Dead);
        Assert.AreEqual(InfectedState.Dead, a.Mind.State); Assert.AreEqual(1, game.Life.InfectedKilled);
    }
}
