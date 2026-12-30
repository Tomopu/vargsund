#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.World;

/// <summary>海の音。入り江と開けた海岸の見分け、距離による弱まり、続けて鳴らしても増えすぎないこと。</summary>
public partial class WorldRunTests
{
    [UnityTest, Timeout(120000)] public IEnumerator 海の音は_入り江と外海で変わり_離れると低い響きだけになる()
    {
        var m = WorldEnvironment.Instance.data; int bay = 0, open = 0, all = 0; var log = new System.Text.StringBuilder("x,z,open\n");
        for (float x = -480; x <= 480; x += 24) for (float z = -480; z <= 480; z += 24)
        {
            if (m.Water(x, z, out _) == 1) continue; Vector3 way = default; for (int i = 0; i < 8 && way == default; i++) { var d = Quaternion.Euler(0, i * 45, 0) * Vector3.forward; if (m.Water(x + d.x * 20, z + d.z * 20, out _) == 1) way = d; }
            if (way == default) continue; float o = SeaSound.Openness(m, new Vector3(x, 0, z) + way * 12, way); log.AppendLine($"{x},{z},{o:0.00}"); all++; if (o < 0.3f) bay++; if (o > 0.7f) open++;
        }
        System.IO.File.WriteAllText("Preview/game/sea_open.csv", log.ToString()); Assert.Greater(bay, all / 20, "入り江が見つからない"); Assert.Greater(open, all / 5, "開けた海岸が見つからない");
        Assert.AreEqual(1, SeaSound.Near(0)); Assert.Less(SeaSound.Near(80), 0.2f); Assert.AreEqual(0, SeaSound.Near(200));
        yield return For(1.5f, () => default); var sea = run.Sound.Waves; Assert.Less(sea.Distance, 200); int before = sea.Waves; for (int i = 0; i < 600; i++) sea.Tick(run.Sound.Board.Bank, 0.1f, run.Game.Player.transform.position, false, 0.2f, 1);
        Assert.That(sea.Waves - before, Is.InRange(1, 10), "波の間隔がおかしい"); Assert.LessOrEqual(sea.GetComponentsInChildren<AudioLowPassFilter>().Length, 4);
    }

    [UnityTest, Timeout(120000)] public IEnumerator 銃声は_どの銃も自分の音が鳴り_連射の終わりに同じ録音の反響が続く()
    {
        AudioListener.volume = 0; yield return For(0.5f, () => default); var sound = run.Sound; var board = sound.Board; var hid = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance; int guns = 0;
        var shot = typeof(WorldSound).GetMethod("Shot", hid); var echo = typeof(WorldSound).GetMethod("Echo", hid);
        int N(string id) => board.Played.TryGetValue(id, out int n) ? n : 0;
        foreach (var name in new[] { "pistol", "pistol_45", "revolver", "smg", "shotgun_pump", "shotgun_double", "rifle", "sniper", "assault_ak", "assault_ar" })
        {
            var gun = Vargsund.Core.Catalog.Get(name); guns++; foreach (var x in board.GetComponentsInChildren<AudioSource>()) x.Stop(); string v = gun.Id == "pistol" ? "pistol9" : gun.Id == "rifle" ? "rifle308" : gun.Id; bool auto = gun.Action == Vargsund.Core.GunAction.Auto; string id = "wpn_" + v + (auto ? "_auto" : "_shot");
            int before = N(id); for (int i = 0; i < 3; i++) shot.Invoke(sound, new object[] { gun, false }); Assert.AreEqual(before + 3, N(id), gun.Id + " の銃声が鳴らない");
            foreach (var c in board.Bank.Get(id).clips) Assert.AreEqual(2, c.channels, id + " の左右の広がりが無い");
            if (auto) { string t = "wpn_" + v + "_tail"; int was = N(t), take = board.Bank.Get(id).last; echo.Invoke(sound, new object[] { 1f }); Assert.AreEqual(was + 1, N(t), t + " が鳴らない"); Assert.AreEqual(take, board.Bank.Get(t).last, "反響の録音が違う"); }
            int inside = 0; foreach (var f in new[] { "pistol", "rifle", "shotgun" }) inside -= N("wpn_indoor_" + f); shot.Invoke(sound, new object[] { gun, true }); foreach (var f in new[] { "pistol", "rifle", "shotgun" }) inside += N("wpn_indoor_" + f); Assert.AreEqual(1, inside, gun.Id + " の屋内の音が鳴らない");
        }
        Assert.AreEqual(10, guns); Assert.AreEqual(0, AudioListener.volume, "試験で音が出る");
    }
}
#endif
