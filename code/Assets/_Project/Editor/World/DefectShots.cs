using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>不具合を直した所の撮影。出力先は環境変数 VS_SHOT（before / after）。</summary>
    public static class DefectShots
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(WorldBuilder.Scene); var env = Object.FindFirstObjectByType<WorldEnvironment>(); var d = Object.FindFirstObjectByType<WorldScatter>().data; env.Snap(12, Weather.Overcast); var c = WorldShots.Cam(); string o = "defects/" + (System.Environment.GetEnvironmentVariable("VS_SHOT") ?? "after") + "/"; Vector3 E(float x, float z, float h = 1.65f) => new(x, d.Height(x, z) + h, z);
            WorldShots.Shoot(c, o + "lake_outlet", E(148, 180, 2.2f), new Vector3(170, 32.6f, 192)); WorldShots.Shoot(c, o + "lake_side", E(158, 168, 2.2f), new Vector3(166, 32.8f, 186)); WorldShots.Shoot(c, o + "river", E(120, 146, 2.2f), new Vector3(134, d.Height(134, 152), 152));
            var K = d.kinds.First(k => k.name == "cliff"); int n = 0; foreach (var (x, z) in new[] { (177f, -147f), (126f, 175f), (225f, -148f) }) { int b = Enumerable.Range(0, K.data.Length / 5).OrderBy(i => (new Vector2(K.data[i * 5], K.data[i * 5 + 2]) - new Vector2(x, z)).sqrMagnitude).First(); var p = new Vector3(K.data[b * 5], K.data[b * 5 + 1] + 1.4f, K.data[b * 5 + 2]); for (int a = 0; a < 4; a++) { var u = Quaternion.Euler(0, a * 90 + 45, 0) * Vector3.forward * 7; WorldShots.Shoot(c, $"{o}cliff{n}_{a}", E(p.x + u.x, p.z + u.z), p, 45, 800, 520); } n++; }
            WorldShots.Shoot(c, o + "checkpoint", E(56, 462), new Vector3(57, d.Height(57, 480) + 1, 480)); WorldShots.Shoot(c, o + "checkpoint_near", E(57, 471), new Vector3(57, d.Height(57, 484) + 1.2f, 484));
            env.boostOverride = WorldEnvironment.IndoorExposure; env.Snap(12, Weather.Overcast); foreach (var (h, a, b) in new[] { ("cottage_a_village", new Vector3(.5f, 2f, -2.2f), new Vector3(-2.4f, 1.1f, 1.2f)), ("cottage_b_village", new Vector3(-1.4f, 2f, 2.4f), new Vector3(-3.6f, 1f, -.8f)), ("cottage_b_village", new Vector3(-3.4f, 2f, -2.4f), new Vector3(-2.6f, 1.1f, 2f)), ("cabin_cabin", new Vector3(1.4f, 2f, -1.6f), new Vector3(-1.4f, 1f, .9f)), ("clinic_clinic", new Vector3(-7f, 2f, 0), new Vector3(4, 1.4f, 0)), ("lighthouse_lighthouse", new Vector3(0, 2f, -1.9f), new Vector3(0, 1.4f, 1.5f)) })
            { var t = GameObject.Find("Places").transform.Find(h); float k = WorldAssets.MetaOf(h[..h.LastIndexOf('_')]).k; if (k < 1 || System.Environment.GetEnvironmentVariable("VS_SHOT") == "before") k = 1; Vector3 P(Vector3 q) => t.TransformPoint(new Vector3(q.x * k, q.y, q.z * k)); WorldShots.Shoot(c, $"{o}room_{h}_{n++}", P(a), P(b), 68); }
            EditorApplication.Exit(0);
        }
    }
}
