#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.UI;

/// <summary>「作る」の画面と、本物の仕組み（Workshop・Crafting）がつながっていることを確かめる。</summary>
public class BenchTests
{
    static readonly UiScreen Phone = new UiScreen { Pixels = new Vector2(2622, 1206), Safe = new Rect(186, 60, 2250, 1146), PixelsPerPoint = 3 };
    string dir; WorldRun run; Hud hud; Language was; readonly List<string> problems = new List<string>();
    [UnitySetUp] public IEnumerator Up()
    {
        problems.Clear(); was = Words.Current; Words.Current = Language.Japanese; dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single)); yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>(); run.PlayerLook = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/SurvivorM/SurvivorM.prefab");
        run.Override = default(ControlFrame); run.Begin(dir, 3); hud = Hud.Attach(run); hud.Use(new ControlSettings()); hud.ForcedDevice = Device.Touch; hud.ForcedScreen = Phone;
        hud.Body.Pointer.Fake = new List<Finger>(); hud.Records.Pointer.Fake = new List<Finger>(); hud.Pack.Pointer.Fake = new List<Finger>(); hud.Menu.Pointer.Fake = new List<Finger>(); hud.Settings.Pointer.Fake = new List<Finger>(); hud.Layout.Pointer.Fake = new List<Finger>(); hud.Bind.Pointer.Fake = new List<Finger>(); yield return null; yield return null;
    }
    [TearDown] public void Down() { Words.Current = was; UnityEngine.Object.Destroy(hud.gameObject); UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    [UnityTest, Timeout(120000)] public IEnumerator 作る画面から_本物の仕組みで添え木ができる()
    {
        hud.Bench = new WorkshopBench(run); var pack = run.Game.Life.Pack; foreach (var i in pack.Items.ToArray()) pack.Items.Remove(i); pack.Add(new ItemStack { Id = "firewood", Count = 1 }); pack.Add(new ItemStack { Id = "rag", Count = 3 });
        var b = hud.Craft; b.Pointer.Fake = new List<Finger>(); b.Show(); for (int i = 0; i < 3; i++) b.Refresh(0.02f); Assert.IsTrue(b.IsOpen); var splint = b.Items.First(i => i.Id == "splint"); Assert.IsTrue(splint.Ready); Assert.AreEqual("tell.need_fire", b.Items.First(i => i.Id == "bandage").Why);
        UiShot.Take("craft_real_iphone_ja", Phone, run.Eye, b.Canvas); Assert.IsTrue(hud.Bench.Begin(splint)); for (float t = 0; t < 9 && run.Doing.Busy; t += Mathf.Min(Time.deltaTime, 0.05f)) yield return null;
        Assert.AreEqual(1, pack.CountOf("splint")); Assert.AreEqual(0, pack.CountOf("firewood")); Assert.AreEqual(2, pack.CountOf("rag")); b.Close();
    }

    /// <summary>時間のかかる動作は、どれも画面に出す言葉がある。無いと「doing.pry」のような内部の名前が出る。</summary>
    [Test] public void 時間のかかる動作には_日英の言葉がある()
    {
        var keys = System.IO.Directory.GetFiles("Assets/_Project/Scripts/App", "*.cs").SelectMany(f => System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(f), "(?:Doing\\.Begin|Work)\\(\"[a-z]+\\.([a-z_]+)\"").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value)).Concat(Crafting.All.Select(r => r.Id)).Distinct().ToArray();
        Assert.Greater(keys.Length, 10); foreach (var l in new[] { Language.Japanese, Language.English }) { Words.Current = l; foreach (var k in keys) Assert.AreNotEqual("doing." + k, UiWords.Get("doing." + k), k + " の言葉が無い"); }
    }
}
#endif
