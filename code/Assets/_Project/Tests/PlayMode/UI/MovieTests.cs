#if UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Characters;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.UI;
using Vargsund.World;

/// <summary>
/// 制作報告書に添える動画を撮る。1こまずつ進めて描くので、Mac の速さに関係なく滑らかに残る（実機の速さを示す物ではない）。
/// 音は AudioRenderer でファイルへ書き、スピーカーには出さない。出来た物は Preview/movies/ に入る。普段の試験では動かない（MOVIE=1 の時だけ）。
/// </summary>
[DefaultExecutionOrder(2000)] public sealed class MovieCamera : MonoBehaviour
{
    public const int W = 1966, H = 904, Rate = 30; public Camera Eye; public Action Place; public bool Ui = true; public int Frames { get; private set; }
    Process ff; FileStream wav; string name; RenderTexture scene, final; Texture2D read; Camera cam; Canvas behind; long samples; int channels, rate;

    public void Begin(string n)
    {
        name = n; Directory.CreateDirectory("Preview/movies"); RenderTexture Make() => new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); scene = Make(); scene.antiAliasing = 4; final = Make(); read = new Texture2D(W, H, TextureFormat.RGB24, false);
        ff = Process.Start(new ProcessStartInfo("/opt/homebrew/bin/ffmpeg", $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {W}x{H} -r {Rate} -i - -vf vflip -c:v libx264 -crf 23 -preset fast -pix_fmt yuv420p Preview/movies/{n}_v.mp4") { RedirectStandardInput = true, UseShellExecute = false });
        cam = new GameObject("MovieShot").AddComponent<Camera>(); cam.enabled = false; cam.transform.position = Vector3.down * 50; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.cullingMask = 1 << 5; cam.allowHDR = cam.allowMSAA = false; cam.targetTexture = final; cam.nearClipPlane = 0.1f; cam.farClipPlane = 30;
        behind = new GameObject("Behind", typeof(RectTransform)) { layer = 5 }.AddComponent<Canvas>(); behind.renderMode = RenderMode.ScreenSpaceCamera; behind.worldCamera = cam; behind.planeDistance = 20; behind.sortingOrder = -100; var pic = UiKit.Box("Scene", behind.transform).gameObject.AddComponent<RawImage>(); pic.texture = scene; pic.Stretch();
        rate = AudioSettings.outputSampleRate; channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2; wav = File.Create($"Preview/movies/{n}.wav"); wav.Write(new byte[44], 0, 44);
        Time.captureFramerate = Rate; Assert.IsTrue(AudioRenderer.Start()); AudioListener.volume = 1; UnityEditor.SessionState.SetBool("MovieToFile", true); UnityEditor.EditorUtility.audioMasterMute = false;
    }

    void LateUpdate()
    {
        if (ff == null) return; Place?.Invoke();
        var old = Eye.targetTexture; Eye.targetTexture = scene; Eye.Render(); Eye.targetTexture = old;
        var all = Ui ? FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c != behind && c.isRootCanvas && c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray() : new Canvas[0];
        foreach (var c in all) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = 1 + 10f / (2 + Mathf.Max(0, c.sortingOrder)); }
        Canvas.ForceUpdateCanvases(); cam.Render(); foreach (var c in all) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
        RenderTexture.active = final; read.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; var raw = read.GetRawTextureData(); ff.StandardInput.BaseStream.Write(raw, 0, raw.Length); Frames++;
        int n = AudioRenderer.GetSampleCountForCaptureFrame(); if (n <= 0) return; using var b = new NativeArray<float>(n * channels, Allocator.Temp); if (!AudioRenderer.Render(b)) return; var o = new byte[b.Length * 2];
        for (int i = 0; i < b.Length; i++) { short s = (short)(Mathf.Clamp(b[i], -1, 1) * 32767); o[i * 2] = (byte)s; o[i * 2 + 1] = (byte)(s >> 8); } wav.Write(o, 0, o.Length); samples += n;
    }

    static void Hush() { AudioListener.volume = 0; UnityEditor.EditorUtility.audioMasterMute = true; UnityEditor.SessionState.SetBool("MovieToFile", false); }
    void OnDestroy() { if (ff != null) { Hush(); AudioRenderer.Stop(); ff.StandardInput.Close(); } }

    public void End()
    {
        Hush(); AudioRenderer.Stop(); Time.captureFramerate = 0; ff.StandardInput.BaseStream.Flush(); ff.StandardInput.Close(); ff.WaitForExit(); ff = null;
        using (var w = new BinaryWriter(wav)) { int d = (int)(samples * channels * 2); wav.Position = 0; w.Write("RIFF".ToCharArray()); w.Write(36 + d); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(d); }
        var p = Process.Start(new ProcessStartInfo("/opt/homebrew/bin/ffmpeg", $"-y -loglevel error -i Preview/movies/{name}_v.mp4 -i Preview/movies/{name}.wav -c:v copy -c:a aac -b:a 160k -shortest -movflags +faststart Preview/movies/{name}.mp4") { UseShellExecute = false }); p.WaitForExit(); Assert.AreEqual(0, p.ExitCode); File.Delete($"Preview/movies/{name}_v.mp4"); File.Delete($"Preview/movies/{name}.wav");
        Destroy(behind.gameObject); Destroy(cam.gameObject); scene.Release(); final.Release(); UnityEngine.Debug.Log($"[Movie] {name} {Frames / (float)Rate:0.0}秒 音 {samples / (float)rate:0.0}秒");
    }
}

public class MovieTests
{
    const float Track1 = .85f; bool calm; string dir; WorldRun run; Hud hud; MovieCamera film; PlayerPackView P => new PlayerPackView(run);
    readonly struct PlayerPackView { readonly WorldRun r; public PlayerPackView(WorldRun x) => r = x; public Inventory Pack => r.Game.Life.Pack; public Transform Me => r.Game.Player.transform; }

    [UnitySetUp] public IEnumerator Up()
    {
        if (Environment.GetEnvironmentVariable("MOVIE") != "1") Assert.Ignore("動画は MOVIE=1 の時だけ撮る");
        AudioListener.volume = 0; UnityEditor.ShaderUtil.allowAsyncCompilation = false; dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single)); yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>(); GameObject Load(string n) => UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Characters/{n}/{n}.prefab");
        run.PlayerLook = Load("SurvivorM"); run.Sounds = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Project/Resources/SoundBank.asset"); run.InfectedLooks = new[] { "Medic", "Fisher", "Woods", "Towns", "Drifter" }.Select(n => Load("Infected" + n)).ToArray();
        run.Override = default(ControlFrame); run.Begin(dir, 3); hud = Hud.Attach(run); hud.Use(new ControlSettings()); hud.ForcedDevice = Device.Touch; hud.ForcedScreen = new UiScreen { Pixels = new Vector2(MovieCamera.W, MovieCamera.H), Safe = new Rect(139, 45, 1688, 859), PixelsPerPoint = 2.25f };
        film = run.gameObject.AddComponent<MovieCamera>(); film.Eye = run.Eye; yield return null;
    }
    [TearDown] public void Down() { Time.captureFramerate = 0; AudioListener.volume = 0; if (run == null) return; UnityEngine.Object.Destroy(hud.gameObject); UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    void Go(Vector3 near, float yaw = 0) { if (NavMesh.SamplePosition(near, out var h, 30, NavMesh.AllAreas)) run.Game.Player.Place(h.position + Vector3.up * 0.1f, yaw); }
    void Day(float hour, Weather w = Weather.Clear) { run.ForcedSky = (Sky)(int)w; run.Game.Life.ClockHours = hour; WorldEnvironment.Instance.Snap(hour, w); }
    IEnumerator For(float s, Func<ControlFrame> f = null) { for (float t = 0; t < s; t += Mathf.Min(Time.deltaTime, 0.05f)) { run.Override = f?.Invoke() ?? default; run.Game.Life.Body.Health = 100; run.Game.Life.Body.Stamina = 100; if (calm) foreach (var i in run.Game.Infected.ToArray()) if (i.Mind.State != InfectedState.Dead) i.TakeHit(999, i.transform.position + Vector3.forward); yield return null; } }
    IEnumerator Press(Act a, Act held = 0) { run.Override = new ControlFrame { Pressed = a, Held = a | held }; yield return null; run.Override = new ControlFrame { Held = held }; }
    IEnumerator Ready(Vector3 at, float yaw, float hour, Weather w = Weather.Clear) { yield return For(0.5f); run.Game.Life.Body.SecondsAlive = 0; Go(at, yaw); Day(hour, w); yield return For(1.2f); }

    [UnityTest, Timeout(900000)] public IEnumerator 動画_村を歩いて走って跳ぶ()
    {
        yield return Ready(new Vector3(2, 8, -45), 0, 11); film.Begin("01_walk");
        yield return For(5, () => new ControlFrame { MoveY = .7f }); yield return For(4, () => new ControlFrame { MoveY = 1, Held = Act.Sprint, LookX = .4f }); yield return Press(Act.Vault, Act.Sprint); yield return For(1.4f, () => new ControlFrame { MoveY = 1, Held = Act.Sprint }); yield return For(3, () => new ControlFrame { MoveY = .6f, LookX = -.9f }); yield return For(3, () => new ControlFrame { LookX = 1.6f }); film.End();
    }

    [UnityTest, Timeout(900000)] public IEnumerator 動画_五丁を撃って込め直す()
    {
        calm = true;
        yield return Ready(new Vector3(2, 8, -45), 60, 12); film.Begin("02_guns");
        foreach (var id in new[] { "pistol", "pistol_45", "revolver", "rifle", "assault_ak" })
        {
            if (P.Pack.Held != null) P.Pack.Release(P.Pack.Held); var gun = new ItemStack { Id = id, Loaded = Catalog.Get(id).Magazine }; Assert.IsTrue(P.Pack.Equip(gun, Slot.Hand), id); P.Pack.Add(new ItemStack { Id = gun.Type.AmmoId, Count = 12 }); yield return For(1); yield return For(1.1f, () => new ControlFrame { Held = Act.Aim });
            for (int i = 0; i < 3; i++) { yield return Press(Act.Attack, Act.Aim); yield return For(id == "rifle" ? 1.5f : .55f, () => new ControlFrame { Held = Act.Aim }); }
            yield return For(.4f); run.Game.Weapon.StartReload(P.Pack); for (float t = 0; t < 7 && run.Game.Weapon.Reloading > 0; t += Time.deltaTime) yield return For(.03f); yield return For(.5f);
        }
        film.End();
    }

    [UnityTest, Timeout(900000)] public IEnumerator 動画_込め直す手元()
    {
        calm = true;
        yield return Ready(new Vector3(2, 8, -45), 60, 12); var hands = UnityEngine.Object.FindFirstObjectByType<GunHands>(); film.Ui = false; run.Eye.nearClipPlane = .02f;
        film.Place = () => { if (hands.Gun == null) return; var e = run.Eye; var me = P.Me; Vector3 at = me.position + Vector3.up * 1.32f + me.forward * .32f; e.transform.position = at + me.rotation * new Vector3(-.95f, .22f, .62f); e.transform.LookAt(at); e.fieldOfView = 42; };
        film.Begin("03_reload");
        foreach (var id in new[] { "pistol", "pistol_45", "revolver", "rifle", "assault_ak" })
        {
            if (P.Pack.Held != null) P.Pack.Release(P.Pack.Held); var gun = new ItemStack { Id = id, Loaded = 1 }; Assert.IsTrue(P.Pack.Equip(gun, Slot.Hand), id); P.Pack.Add(new ItemStack { Id = gun.Type.AmmoId, Count = 12 }); yield return For(1); run.Game.Weapon.StartReload(P.Pack); for (float t = 0; t < 7 && run.Game.Weapon.Reloading > 0; t += Time.deltaTime) yield return For(.03f); yield return For(.8f);
        }
        film.End();
    }

    [UnityTest, Timeout(900000)] public IEnumerator 動画_感染者に追われて戦う()
    {
        yield return Ready(new Vector3(2, 8, -45), 0, 15, Weather.Overcast); var game = run.Game; game.Life.Body.SecondsAlive = 200; yield return For(2); var foe = game.Infected.First(i => i.Mind.State != InfectedState.Dead); foreach (var o in game.Infected.ToArray()) if (o != foe) o.TakeHit(999, o.transform.position + o.transform.forward);
        void Bring(float far) { if (NavMesh.SamplePosition(P.Me.position + P.Me.forward * far, out var n, 6, NavMesh.AllAreas)) foe.GetComponent<NavMeshAgent>().Warp(n.position); foe.transform.rotation = Quaternion.LookRotation(-P.Me.forward); foe.Mind.State = InfectedState.Chase; foe.Mind.Awareness = 1; }
        ControlFrame Track(ControlFrame f, float high) { if ((f.Held & Act.Aim) != 0) { var v = game.Player.View; Vector3 b = foe.transform.position + Vector3.up * high - v.position; var r = Quaternion.LookRotation(b).eulerAngles; f.LookX = Mathf.DeltaAngle(v.eulerAngles.y, r.y); f.LookY = -Mathf.DeltaAngle(v.eulerAngles.x, r.x); return f; } Vector3 to = foe.transform.position + Vector3.up * high - run.Eye.transform.position; var q = Quaternion.LookRotation(to).eulerAngles; var e = run.Eye.transform.eulerAngles; f.LookX = Mathf.DeltaAngle(e.y, q.y) * Track1; f.LookY = -Mathf.DeltaAngle(e.x, q.x) * Track1; return f; }
        P.Pack.Equip(new ItemStack { Id = "pistol", Loaded = 17 }, Slot.Hand); yield return For(1); Bring(16); film.Begin("04_infected");
        yield return For(3.6f, () => Track(default, 1)); yield return For(1, () => Track(new ControlFrame { MoveX = 1, Held = Act.Sprint }, 1)); yield return For(1.2f, () => Track(new ControlFrame { MoveY = -1 }, 1)); yield return For(1.2f, () => Track(new ControlFrame { MoveX = -1, Held = Act.Sprint }, 1)); yield return For(1.2f, () => Track(new ControlFrame { MoveY = -1, Held = Act.Aim }, 1.2f));
        for (int i = 0; i < 15 && foe.Mind.State != InfectedState.Dead; i++) { run.Override = Track(new ControlFrame { Pressed = Act.Attack, Held = Act.Attack | Act.Aim, MoveY = -.6f }, 1.2f); yield return null; yield return For(.4f, () => Track(new ControlFrame { Held = Act.Aim, MoveY = -.6f }, 1.2f)); }
        yield return For(2.5f); film.End();
    }

    [UnityTest, Timeout(900000)] public IEnumerator 動画_煙の柱を見つけて近づく()
    {
        yield return Ready(new Vector3(2, 8, -45), 0, 11, Weather.Overcast); var life = run.Game.Life; life.Body.SecondsAlive = 200; life.NextHappening = 200; for (float t = 0; t < 15 && run.Events.Now == null; t += Time.deltaTime) yield return null; var h = run.Events.Now; Assert.IsNotNull(h); var at = new Vector3(h.X, h.Y, h.Z); life.Body.SecondsAlive += 30;
        void Face() { var to = at - P.Me.position; run.Game.Player.Place(P.Me.position, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); } Face(); Day(11, Weather.Clear); yield return For(1); film.Begin("05_smoke"); yield return For(5, () => new ControlFrame { MoveY = .6f });
        for (int i = 0; i < 24; i++) { var q = at + Quaternion.Euler(0, h.Heading + 150 + i * 15, 0) * Vector3.forward * 34; if (NavMesh.SamplePosition(q, out var n, 3, NavMesh.AllAreas) && !Physics.Linecast(n.position + Vector3.up * 1.7f, at + Vector3.up * 2.4f, WorldLink.Walls, QueryTriggerInteraction.Ignore)) { run.Game.Player.Place(n.position + Vector3.up * .1f, 0); break; } }
        run.Game.Life.Pack.Equip(new ItemStack { Id = "assault_ak", Loaded = 30 }, Slot.Hand); Face(); yield return For(4.5f, () => new ControlFrame { MoveY = .45f });
        foreach (var i in run.Game.Infected.ToArray()) i.TakeHit(999, P.Me.position); calm = true; var crate = run.Events.CrateAt.Value - Vector3.up * .25f;
        for (int i = 0; i < 16; i++) { var q = crate + Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * 1.5f; if (!NavMesh.SamplePosition(q, out var n, .5f, NavMesh.AllAreas) || Vector3.Distance(n.position, crate) > 1.9f) continue; var to = crate - n.position; run.Game.Player.Place(n.position + Vector3.up * .05f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg); break; }
        yield return For(.6f); yield return Press(Act.Interact); yield return For(6.6f); yield return For(1.2f, () => new ControlFrame { LookY = -.5f }); yield return For(1.5f);
        film.End();
    }

    [UnityTest, Timeout(900000)] public IEnumerator 動画_一日の移り変わりと天気()
    {
        calm = true;
        yield return Ready(new Vector3(2, 8, -45), 20, 5); film.Ui = false; float hour = 4; film.Place = () => { run.Game.Life.ClockHours = hour % 24; WorldEnvironment.Instance.Snap(hour % 24, (Weather)(int)run.ForcedSky.Value); }; film.Begin("06_day");
        yield return For(14, () => { hour += 20f / (14 * MovieCamera.Rate); return default; }); foreach (var w in new[] { Weather.Overcast, Weather.Rain }) { run.ForcedSky = (Sky)(int)w; hour = 14; yield return For(4); } film.End();
    }

    [UnityTest, Timeout(900000)] public IEnumerator 動画_画面をひと通り開く()
    {
        calm = true;
        yield return Ready(new Vector3(2, 8, -45), 0, 11); var pack = P.Pack; foreach (var (id, n) in new[] { ("bandage", 2), ("antibiotics", 2), ("peach_can", 1), ("oats", 1), ("matches", 4), ("firewood", 1), ("rag", 3), ("flask", 1) }) { if (Catalog.All.Any(i => i.Id == id)) pack.Add(new ItemStack { Id = id, Count = n, Condition = 1 }); }
        pack.Equip(new ItemStack { Id = "pistol", Loaded = 12 }, Slot.Hand); yield return For(.6f); film.Begin("07_screens"); yield return For(1.5f);
        hud.Pack.Open(); yield return For(3.5f); hud.Pack.Close(); yield return For(.6f); hud.Body.Open(); yield return For(3.5f); hud.Body.Close(); yield return For(.6f); hud.Map.Open(); yield return For(3.5f); hud.Map.Close(); yield return For(.6f); hud.Bench ??= new WorkshopBench(run); hud.Craft.Show(); yield return For(3.5f); hud.Craft.Close(); yield return For(.6f); hud.Pack.Open(); yield return For(.5f); Assert.IsTrue(ExamineScreen.Can("pistol")); hud.Examine.Show("pistol"); yield return For(4); hud.Examine.Close(); yield return For(.3f); hud.Pack.Close(); yield return For(1); film.End();
    }
}
#endif
