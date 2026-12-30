#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Vargsund.Core;

/// <summary>体と目の位置が決まった後に1度だけ呼ぶ。</summary>
[DefaultExecutionOrder(1000)] public sealed class LateShot : MonoBehaviour { public System.Action Do; void LateUpdate() { var d = Do; Do = null; d?.Invoke(); } }

/// <summary>構えて覗く。照準の線が画面の中央に来て、拡大するのはレンズの中だけ。</summary>
public partial class WorldRunTests
{
    [UnityTest, Timeout(180000)] public IEnumerator 構えると照準を覗き_中央に狙いが合い_離すと戻る()
    {
        run.ForcedSky = Sky.Clear; Go(new Vector3(2, 8, -45)); var life = run.Game.Life; life.Body.SecondsAlive = 0; life.ClockHours = 13; var eye = run.Eye; var late = run.gameObject.AddComponent<LateShot>();
        foreach (string id in new[] { "pistol", "rifle" })
        {
            if (life.Pack.Held != null) life.Pack.Release(life.Pack.Held); Assert.IsTrue(life.Pack.Equip(new ItemStack { Id = id, Condition = 1, Loaded = 3 })); yield return For(0.8f, () => default); float away = Vector3.Distance(eye.transform.position, run.Game.Player.View.position);
            var aim = new ControlFrame { Held = Act.Aim }; yield return For(1.2f, () => aim); bool done = false; float near = 9, turn = 9; string shot = "aim_" + id; late.Do = () => { near = Vector3.Distance(eye.transform.position, run.Game.Player.View.position); turn = Quaternion.Angle(eye.transform.rotation, run.Game.Player.View.rotation); Shoot(shot); done = true; }; while (!done) yield return null; Assert.IsTrue(run.Sights.Through, id + " 覗けない"); Assert.Less(near, 0.75f); Assert.Less(turn, 3);
            yield return For(0.8f, () => default); Assert.AreEqual(0, run.Sights.Blend); Assert.Greater(away, 1.5f); Assert.Greater(Vector3.Distance(eye.transform.position, run.Game.Player.View.position), 1.2f);
        }
    }

    [UnityTest, Timeout(180000)] public IEnumerator スコープはレンズの中だけ拡大し_外は等倍のまま()
    {
        run.ForcedSky = Sky.Clear; Go(new Vector3(2, 8, -45)); var life = run.Game.Life; life.Body.SecondsAlive = 0; life.ClockHours = 13; var late = run.gameObject.AddComponent<LateShot>(); float plain = 0;
        foreach (var (sight, zoom) in new[] { ("dot_sight", 1f), ("scope_4x", 4f), ("scope_8x", 8f) })
        {
            if (life.Pack.Held != null) life.Pack.Release(life.Pack.Held); Assert.IsTrue(life.Pack.Equip(new ItemStack { Id = "rifle", Condition = 1, Loaded = 3, Sight = sight })); yield return For(0.8f, () => default);
            var aim = new ControlFrame { Held = Act.Aim }; yield return For(1.2f, () => aim); bool done = false, pink = false, black = false; late.Do = () => { Shoot("scope_" + sight); var t = new Texture2D(2, 2); t.LoadImage(System.IO.File.ReadAllBytes("Preview/game/scope_" + sight + ".png")); var c = t.GetPixel(t.width / 2 + 40, t.height / 2 + 40); pink = c.r > 0.8f && c.b > 0.7f && c.g < 0.45f; done = true; }; while (!done) yield return null;
            Assert.IsNotNull(Resources.Load<GameObject>("Sights/" + sight), sight + ": 形が無い"); Assert.Greater(run.Sights.Grow, 1.5f, "手前だけ別の画角になっていない"); Assert.IsFalse(pink, sight + ": レンズの描画が壊れている（ピンク）"); foreach (var w in run.Sights.GetComponentsInChildren<MeshRenderer>(true).Concat(Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)).Where(q => q.sharedMaterials.Any(m => m != null && m.name.StartsWith("tube_inside")))) { black = true; break; } Assert.IsTrue(black, sight + ": 筒の内側が黒くない"); Assert.IsTrue(run.Sights.Through); Assert.AreEqual(zoom, run.Sights.Zoom); Assert.AreEqual(zoom > 1, run.Sights.ScopeOn); if (plain == 0) plain = run.Eye.fieldOfView; Assert.AreEqual(plain, run.Eye.fieldOfView, 0.5f, "外側まで拡大している");
            yield return For(0.6f, () => default); Assert.IsFalse(run.Sights.ScopeOn, "覗いていないのに2台目のカメラが動いている");
        }
    }
}
#endif
