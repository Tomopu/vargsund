using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>5つの天気と夜を、村・浜・森で、遊ぶカメラと同じ位置（後ろ 3.5m・肩越し）から撮る。切り替わりと稲妻も見る。-quit は付けない。</summary>
    [InitializeOnLoad]
    public static class WorldWeatherCheck
    {
        const string Key = "VargsundWeatherCheck"; static IEnumerator<float> run; static float until; static int bad; static readonly StringBuilder log = new();
        static WorldWeatherCheck() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }
        public static void Run() { EditorSceneManager.OpenScene(WorldBuilder.Scene); SessionState.SetBool(Key, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode(); }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return; run ??= Steps(); if (Time.time < until) return; try { if (run.MoveNext()) { until = Time.time + run.Current; return; } } catch (System.Exception e) { bad++; log.AppendLine(e.ToString()); Debug.LogException(e); }
            SessionState.SetBool(Key, false); EditorApplication.update -= Tick; File.WriteAllText("Preview/world/checks/weather.txt", log.ToString()); Debug.Log("[weather]\n" + log); EditorApplication.Exit(bad == 0 ? 0 : 7);
        }
        static IEnumerator<float> Steps()
        {
            yield return .3f; var env = Object.FindFirstObjectByType<WorldEnvironment>(); env.run = false; var d = Object.FindFirstObjectByType<WorldScatter>().data; var cam = WorldShots.Cam(); cam.tag = "MainCamera";
            var man = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(man.GetComponent<Collider>()); man.transform.localScale = new Vector3(.45f, .88f, .45f); var cc = man.AddComponent<CharacterController>(); cc.radius = .3f; cc.height = 1.75f; cc.center = Vector3.zero;
            var spots = new (string n, float x, float z, float yaw)[] { ("village", 14, -112, -13), ("beach", -146, -369, 99), ("forest", 130, -160, 35), ("field", 24, -72, 20) };
            void Put((string n, float x, float z, float yaw) v, float pitch, out Vector3 a, out Vector3 l) { cc.enabled = false; man.transform.position = new Vector3(v.x, d.Height(v.x, v.z) + .9f, v.z); cc.enabled = true; var q = Quaternion.Euler(pitch, v.yaw, 0); a = man.transform.position + Vector3.up * .76f + q * new Vector3(.72f, 0, -3.5f); a.y = Mathf.Max(a.y, d.Height(a.x, a.z) + .35f); l = a + q * Vector3.forward * 10; }
            foreach (var (k, h, w) in new[] { ("clear", 12f, Weather.Clear), ("overcast", 11.5f, Weather.Overcast), ("rain", 13f, Weather.Rain), ("fog", 9f, Weather.Fog), ("storm", 15f, Weather.Storm), ("night", 23f, Weather.Clear), ("dusk", 17.2f, Weather.Clear) })
                foreach (var v in spots) { env.Snap(h, w); Put(v, 3, out var a, out var l); cam.transform.position = a; yield return 1.2f; WorldShots.Shoot(cam, $"weather/{v.n}_{k}", a, l, 58); }
            // 空だけ、雨の足もと
            foreach (var (k, h, w) in new[] { ("clear", 12f, Weather.Clear), ("overcast", 11.5f, Weather.Overcast), ("storm", 15f, Weather.Storm) }) { env.Snap(h, w); Put(spots[1], -22, out var a, out var l); yield return .5f; WorldShots.Shoot(cam, "weather/sky_" + k, a, l, 58); }
            { env.Snap(13, Weather.Rain); Put(spots[0], 28, out var a, out var l); yield return 1; WorldShots.Shoot(cam, "weather/ground_rain", a, l, 58); }
            // 稲妻: 出来事と光り方
            float heard = -1; env.Lightning += m => heard = m; env.Snap(22, Weather.Storm); Put(spots[1], -4, out var a2, out var l2); yield return .3f; env.Strike(1500, spots[1].yaw + 8); yield return .03f; WorldShots.Shoot(cam, "weather/flash", a2, l2, 58); bool one = Mathf.Approximately(heard, 1500); if (!one) bad++; log.AppendLine($"{(one ? "合格" : "不合格")} 稲妻の知らせ {heard}m");
            heard = -1; float t0 = Time.time; Time.timeScale = 8; while (heard < 0 && Time.time - t0 < 60) yield return .1f; Time.timeScale = 1; bool auto = heard >= 700; if (!auto) bad++; log.AppendLine($"{(auto ? "合格" : "不合格")} 嵐の間は自動で光る（{Time.time - t0:0} 秒後、{heard:0}m）");
            // 切り替わり: 曇りから雨へ 45 秒
            env.Snap(11.5f, Weather.Overcast); env.weather = Weather.Rain; Put(spots[0], 3, out var a3, out var l3); for (int i = 1; i <= 4; i++) { yield return 11.2f; WorldShots.Shoot(cam, $"weather/turn_{i * 11}s", a3, l3, 58); log.AppendLine($"{i * 11} 秒: 雨 {env.RainAmount:0.00} 濡れ {env.Wetness:0.00}"); }
        }
    }
}
