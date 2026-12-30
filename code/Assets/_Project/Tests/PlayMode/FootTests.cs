#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;

/// <summary>着いている足が地面の上を滑らないかを測る。</summary>
public class FootTests
{
    string dir; WorldRun run;
    [UnitySetUp] public IEnumerator Up()
    {
        dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single)); yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>();
        run.PlayerLook = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/SurvivorM/SurvivorM.prefab");
        run.InfectedLooks = new GameObject[0]; run.Override = default(ControlFrame); run.Begin(dir, 3);
        // 平らな床の上で測る
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, 299.5f, 0); floor.transform.localScale = new Vector3(200, 1, 200);
        run.Game.Player.Place(new Vector3(0, 300.05f, 0), 0); Time.captureDeltaTime = 1 / 60f; yield return null;
    }
    [TearDown] public void Down() { Time.captureDeltaTime = 0; UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    [UnityTest, Timeout(180000)] public IEnumerator 着いた足が滑らない()
    {
        var cases = new (string name, float x, float y, Act held)[]
        { ("ゆっくり", 0, .35f, 0), ("歩き", 0, .55f, 0), ("中間", 0, .75f, 0), ("前へ全開", 0, 1, 0), ("右", 1, 0, 0), ("左前", -.7f, .7f, 0), ("後ろ", 0, -1, 0), ("全力", 0, 1, Act.Sprint), ("構え前", 0, 1, Act.Aim), ("構え右", 1, 0, Act.Aim), ("構え後ろ", 0, -1, Act.Aim), ("しゃがみ", 0, 1, Act.Crouch) };
        var body = run.Game.Player.GetComponentInChildren<Animator>(); var bones = new[] { body.GetBoneTransform(HumanBodyBones.LeftToes), body.GetBoneTransform(HumanBodyBones.RightToes) }; var bad = new List<string>();
        foreach (var c in cases)
        {
            run.Game.Player.Place(new Vector3(0, 300.05f, 0), 0); run.Game.Life.Body.Stamina = 100; bool low = (c.held & Act.Crouch) != 0;
            for (int i = 0; i < 70; i++) { run.Override = new ControlFrame { MoveX = c.x, MoveY = c.y, Held = c.held, Pressed = i == 0 && low ? Act.Crouch : 0 }; yield return null; }
            var rows = new List<(Vector3 l, Vector3 r)>(); int steps = 0; void Step() => steps++; run.Game.Player.Stepped += Step; Vector3 from = run.Game.Player.transform.position;
            for (int i = 0; i < 180; i++) { run.Override = new ControlFrame { MoveX = c.x, MoveY = c.y, Held = c.held }; yield return new WaitForEndOfFrameOrNull(); rows.Add((bones[0].position, bones[1].position)); }
            run.Game.Player.Stepped -= Step; float speed = Vector3.Distance(from, run.Game.Player.transform.position) / 3; float slip = 0; int n = 0, plants = 0;
            for (int f = 0; f < 2; f++)
            {
                Vector3 P(int i) => f == 0 ? rows[i].l : rows[i].r; float min = Enumerable.Range(0, rows.Count).Min(i => P(i).y); bool was = true;
                for (int i = 1; i < rows.Count; i++) { bool on = P(i).y < min + .018f && P(i - 1).y < min + .018f; if (on) { var d = P(i) - P(i - 1); d.y = 0; slip += d.magnitude * 60; n++; } if (on && !was) plants++; was = on; }
            }
            slip /= Mathf.Max(1, n); float ratio = slip / Mathf.Max(.1f, speed);
            Debug.Log($"[Foot] {c.name} 速さ={speed:F2} 滑り={slip:F2}m/s 割合={ratio:P0} 接地={plants} 足音={steps} 接地率={n / 358f:P0}");
            if (ratio > .3f) bad.Add($"{c.name} {ratio:P0}"); if (Mathf.Abs(plants - steps) > 1) bad.Add($"{c.name} 足音{steps}≠接地{plants}");
            if (low) { run.Override = new ControlFrame { Held = Act.Crouch, Pressed = Act.Crouch }; yield return null; }
        }
        Assert.IsEmpty(bad, string.Join("、", bad));
    }
    /// <summary>横から固定カメラで撮った連続画像。地面の目盛りは 50cm ごと。前へ全開・横・全力・構え横。</summary>
    [UnityTest, Timeout(180000)] public IEnumerator 横から見た連続画像を撮る()
    {
        for (int i = -4; i < 40; i++) { var m = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.Destroy(m.GetComponent<Collider>()); m.transform.position = new Vector3(0, 300.0f, i * .5f); m.transform.localScale = new Vector3(1.2f, .01f, i % 2 == 0 ? .05f : .02f); m.GetComponent<Renderer>().material.color = i % 2 == 0 ? Color.red : Color.black; }
        run.enabled = false; var shots = new (string n, float x, float y, Act h)[] { ("walk", 0, .7f, 0), ("jog", 0, 1, 0), ("back", 0, -1, 0), ("sprint", 0, 1, Act.Sprint), ("aimside", 1, 0, Act.Aim) }; var eye = run.Eye; const int W = 260, H = 330, N = 8;
        foreach (var s in shots)
        {
            run.enabled = true; run.Game.Player.Place(new Vector3(0, 300.05f, 0), s.n == "back" ? 180 : s.n == "aimside" ? -90 : 0); if (s.n == "aimside") run.Game.Life.Pack.Held = new ItemStack { Id = "rifle", Loaded = 5 };
            for (int i = 0; i < 60; i++) { run.Override = new ControlFrame { MoveX = s.x, MoveY = s.y, Held = s.h }; yield return null; }
            var sheet = new Texture2D(W * N, H, TextureFormat.RGB24, false);
            for (int k = 0; k < N; k++)
            {
                run.Override = new ControlFrame { MoveX = s.x, MoveY = s.y, Held = s.h }; for (int i = 0; i < 5; i++) yield return null;
                var at = run.Game.Player.transform.position; var o = (eye.transform.position, eye.transform.rotation, eye.fieldOfView); eye.transform.position = at + new Vector3(4.2f, 1.1f, 0); eye.transform.LookAt(at + Vector3.up * .9f); eye.fieldOfView = 30;
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; eye.targetTexture = rt; eye.Render(); eye.targetTexture = null; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), k * W, 0); RenderTexture.active = null; rt.Release(); (eye.transform.position, eye.transform.rotation, eye.fieldOfView) = o;
            }
            sheet.Apply(); Directory.CreateDirectory("Preview/game/foot"); File.WriteAllBytes($"Preview/game/foot/{s.n}.png", sheet.EncodeToPNG());
        }
    }
    sealed class WaitForEndOfFrameOrNull : CustomYieldInstruction { public override bool keepWaiting => false; }
}
#endif
