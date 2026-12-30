#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.UI;

/// <summary>後から足した品物の、地面の形・持ち物の絵・「調べる」の形・言葉がそろっているか。画像は Preview/items に出す。</summary>
public class ItemArtTests
{
    static readonly string[] All = { "peach_can", "meat_can", "oats", "honey", "cured_sausage", "ration_pack", "carrot", "mushroom", "grilled_mushroom", "raw_meat", "grilled_meat", "rehydration_salts" };
    static readonly string[] New = All.Where(i => !Catalog.Get(i).Pending).ToArray();      // 直し待ちの品物は、出せるようになった時に対象へ入る
    static readonly UiScreen Size = new UiScreen { Pixels = new Vector2(2622, 1206), Safe = new Rect(186, 60, 2250, 1146), PixelsPerPoint = 3 };
    string dir; WorldRun run; Hud hud;
    static bool Blind => SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;

    [UnitySetUp] public IEnumerator Up()
    {
        dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); Directory.CreateDirectory("Preview/items"); Words.Current = Language.Japanese;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single)); yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>(); run.PlayerLook = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/SurvivorM/SurvivorM.prefab"); run.Override = default(ControlFrame); run.ForcedSky = Sky.Overcast; run.Begin(dir, 3);
        hud = Hud.Attach(run); hud.Use(new ControlSettings()); hud.ForcedDevice = Device.Touch; hud.ForcedScreen = Size; yield return null;
    }
    [TearDown] public void Down() { UnityEngine.Object.Destroy(hud.gameObject); UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    void Shoot(string name, int w = 2400, int h = 1350)
    {
        if (Blind) return; var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; var cam = run.Eye; cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        Keep(name, rt); rt.Release();
    }
    static void Keep(string name, RenderTexture rt) { RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = null; File.WriteAllBytes("Preview/items/" + name + ".png", t.EncodeToPNG()); UnityEngine.Object.Destroy(t); }

    [UnityTest, Timeout(300000)] public IEnumerator 足した品物に_形と絵と言葉がそろい_地面と手元で写る()
    {
        var shapes = Resources.Load<LootShapes>("LootShapes"); hud.Pack.Pointer.Fake = new List<Finger>(); hud.Examine.Pointer.Fake = new List<Finger>();
        foreach (var id in New)
        {
            var m = shapes.Get(id); Assert.IsNotNull(m, "地面の形 " + id); Assert.That(m.GetIndexCount(0) / 3, Is.InRange(300, 3000), id); Assert.That(m.bounds.min.y, Is.InRange(-0.003f, 0.003f), id + " が床から離れている"); Assert.Less(m.bounds.size.magnitude, 0.45f, id); 
            Assert.IsTrue(UiArt.Has("item/" + id), "絵 " + id); Assert.IsTrue(ExamineScreen.Can(id), "調べる " + id);
            foreach (Language l in Enum.GetValues(typeof(Language))) { Assert.AreNotEqual("item." + id, Words.Get("item." + id, l)); Assert.AreNotEqual("desc." + id, UiWords.Get("desc." + id)); }
        }
        // 地面：4つずつ3列
        Vector3 me = run.Game.Player.transform.position, f = run.Game.Player.transform.forward, r = run.Game.Player.transform.right; run.Game.Life.Dropped.Clear();
        for (int k = 0; k < New.Length; k++) { var p = me + f * (1.5f + k / 4 * 0.34f) + r * ((k % 4 - 1.5f) * 0.36f); if (Physics.Raycast(p + Vector3.up * 2, Vector3.down, out var h, 5, WorldLink.Walls, QueryTriggerInteraction.Ignore)) p = h.point; run.Game.Life.Dropped.Add(new DroppedItem { Item = new ItemStack { Id = New[k], Count = 1, Loaded = 1 }, X = p.x, Y = p.y, Z = p.z }); }
        for (float t = 0; t < 0.9f; t += Time.deltaTime) yield return null; run.enabled = false; hud.gameObject.SetActive(false); var eye = run.Eye.transform; float fov = run.Eye.fieldOfView; run.Eye.fieldOfView = 34; Vector3 mid = me + f * 1.84f; if (Physics.Raycast(mid + Vector3.up * 2, Vector3.down, out var g, 5, WorldLink.Walls)) mid = g.point;
        eye.position = mid - f * 1.35f + Vector3.up * 1.5f; eye.LookAt(mid); Shoot("ground"); eye.position = mid + r * 1.2f - f * 0.9f + Vector3.up * 0.75f; eye.LookAt(mid); Shoot("ground_low");
        foreach (var d in run.Game.Life.Dropped) { if (Blind) break; var p = new Vector3(d.X, d.Y, d.Z); run.Eye.fieldOfView = 20; eye.position = p - f * 0.75f + Vector3.up * 0.62f; eye.LookAt(p + Vector3.up * 0.04f); Shoot("near_" + d.Item.Id, 800, 600); }
        run.Eye.fieldOfView = fov; run.enabled = true; hud.gameObject.SetActive(true); run.Game.Life.Dropped.Clear(); yield return null;
        // 手元
        hud.Pack.Open(); yield return null; Assert.IsTrue(hud.Pack.IsOpen);
        foreach (var id in New) { var ex = hud.Examine; ex.Show(id); for (int i = 0; i < 4; i++) { ex.Refresh(0.02f); yield return null; } Assert.IsTrue(ex.IsOpen, id); if (!Blind) { UiShot.Take("exam_" + id, Size, run.Eye, ex.Canvas); ex.Turn(new Vector2(150, 30)); ex.Refresh(0.02f); UiShot.Take("exam_" + id + "_back", Size, run.Eye, ex.Canvas); } ex.Taps.First(k => k.Id == "close").Do(); yield return null; }
        // 持ち物
        hud.Pack.Close(); yield return null; var pack = run.Game.Life.Pack = new Inventory(); pack.Equip(new ItemStack { Id = "canvas_bag" }); pack.Equip(new ItemStack { Id = "wool_coat" }); foreach (var id in New) Assert.AreEqual(0, pack.Add(new ItemStack { Id = id, Loaded = 1 }), id);
        hud.Pack.Open(); for (int i = 0; i < 4; i++) { hud.Pack.Refresh(0.02f); yield return null; } if (!Blind) UiShot.Take("pack_food", Size, run.Eye, hud.Pack.Canvas);
    }
}
#endif
