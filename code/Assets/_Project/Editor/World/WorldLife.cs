using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using L = Vargsund.World.EditorTools.WorldLayout;
using WA = Vargsund.World.EditorTools.WorldAssets;

namespace Vargsund.World.EditorTools
{
    /// <summary>生きもの。鳥の群れと、とまれる場所を決める。</summary>
    public static class WorldLife
    {
        public static void Birds(Transform root, L lay, ScatterData data)
        {
            var rng = new System.Random(77); float R(float a, float b) => a + (b - a) * (float)rng.NextDouble(); var bird = new GameObject("Birds").AddComponent<Birds>(); bird.transform.SetParent(root); bird.data = data; Mesh Bm(string n) => WA.Get(n)["leaf"]; bird.shade = WA.Contact;
            bird.crow = new World.Birds.Look { perch = Bm("crow_perch"), perchFar = Bm("crow_perch_far"), fly = Bm("crow_fly"), flyFar = Bm("crow_fly_far"), perchMat = WA.BirdMat("CrowPerch", "crow_perch", false, new(.063f, 0), .06f, .04f, .17f, .66f), flyMat = WA.BirdMat("CrowFly", "crow_fly", true, new(-.039f, -.089f), 0, .041f, .17f, .88f), lift = .16f };
            bird.gull = new World.Birds.Look { perch = Bm("gull_perch"), perchFar = Bm("gull_perch_far"), fly = Bm("gull_fly"), flyFar = Bm("gull_fly_far"), perchMat = WA.BirdMat("GullPerch", "gull_perch", false, new(.178f, 0), .10f, .06f, .25f, .88f), flyMat = WA.BirdMat("GullFly", "gull_fly", true, new(-.053f, -.122f), 0, .060f, .25f, .86f), lift = .30f }; var fs = new List<World.Birds.Flock>();
            float Y(float x, float z, float top) { float g = data.Height(x, z); foreach (var h in Physics.RaycastAll(new Vector3(x, g + top, z), Vector3.down, top + .5f, ~0, QueryTriggerInteraction.Ignore)) g = Mathf.Max(g, h.point.y); return g; }
            void Put(string kind, int n, Vector3 c, List<Vector3> s, float height) { if (s.Count < n) { Debug.LogError($"[life] とまる場所が足りない {kind} {c} {s.Count}/{n}"); return; } fs.Add(new World.Birds.Flock { kind = kind, count = n, centre = c, spots = s.ToArray(), radius = kind == "gull" ? 20 : 17, height = height }); }
            void Ground(string kind, int n, float x, float z, float r, float height = 19)
            {
                var s = new List<Vector3>(); for (int i = 0; i < 900 && s.Count < n + 6; i++) { float a = R(0, 6.283f), d = Mathf.Sqrt(R(0, 1)) * r, px = x + Mathf.Cos(a) * d, pz = z + Mathf.Sin(a) * d, y = data.Height(px, pz); if (data.Roof(px, pz) > .3f || y < .30f || lay.Slope(px, pz) > .4f || Mathf.Abs(Y(px, pz, 3) - y) > .15f || (data.Grass(px, pz) & 31) > 8 || s.Any(q => new Vector2(q.x - px, q.z - pz).sqrMagnitude < .40f)) continue; s.Add(new Vector3(px, Y(px, pz, 3), pz)); }
                Put(kind, n, new Vector3(x, data.Height(x, z), z), s, height);
            }
            void Top(string kind, int n, string place, float x, float z)
            {   // 屋根の棟や煙突の上。見える形に光線を当てて一番高い筋を探す
                var t = root.Find("Places").Cast<Transform>().Where(q => q.name.StartsWith(place)).OrderBy(q => new Vector2(q.position.x - x, q.position.z - z).sqrMagnitude).First(); var shell = t.Find("shell"); var mc = shell.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = shell.GetComponent<MeshFilter>().sharedMesh; Physics.SyncTransforms(); var bo = shell.GetComponent<Renderer>().bounds; const float st = .12f; int nx = Mathf.CeilToInt(bo.size.x / st), nz = Mathf.CeilToInt(bo.size.z / st); var h = new float[nx + 1, nz + 1];
                for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) h[i, j] = mc.Raycast(new Ray(new Vector3(bo.min.x + i * st, bo.max.y + 1, bo.min.z + j * st), Vector3.down), out var hit, 40) ? hit.point.y : -99;
                var c = new List<Vector3>(); for (int j = 2; j < nz - 1; j++) for (int i = 2; i < nx - 1; i++) { float y = h[i, j]; if (y < bo.min.y + bo.size.y * .55f) continue; int up = 0, near = 0; for (int q = -2; q <= 2; q++) for (int p = -2; p <= 2; p++) { float o = h[i + p, j + q]; if (o > y + .035f) up++; if (Mathf.Abs(p) < 2 && Mathf.Abs(q) < 2 && y - o < .12f) near++; } if (up == 0 && near >= 5) c.Add(new Vector3(bo.min.x + i * st, y, bo.min.z + j * st)); }
                Object.DestroyImmediate(mc); var s = new List<Vector3>(); foreach (var p in c.OrderBy(_ => rng.Next()).ToList()) if (s.Count < n + 5 && s.All(q => (q - p).sqrMagnitude > .20f)) s.Add(p); Put(kind, n, t.position, s, 21);
            }
            void Soar(int n, float x, float z, float r, float height) => fs.Add(new World.Birds.Flock { kind = "gull", count = n, soar = true, centre = new Vector3(x, 0, z), radius = r, height = height });
            Soar(8, -84, -388, 30, 13); Soar(5, -62, -22, 26, 14); Soar(6, -372, 186, 34, 24);
            Ground("gull", 5, -76, -393, 7, 12); Ground("gull", 4, -44, -36, 8, 13);
            Ground("crow", 4, 22.5f, -124, 2.7f); Top("crow", 3, "cottage_a2", 30, -58); Top("crow", 3, "store", -30, -30); Ground("crow", 3, -60, -94, 6); Top("crow", 3, "cottage_b", 34, 112); Top("crow", 3, "sawmill", 112, 36); Ground("crow", 4, 5, 197, 2.8f); Ground("crow", 4, 54.6f, 438, 3); Ground("crow", 4, 95, 387, 6); Top("crow", 3, "cottage_b2", -322, 206);
            bird.flocks = fs.ToArray(); Debug.Log($"[life] 鳥 {fs.Sum(f => f.count)} 羽 / 群れ {fs.Count}（" + string.Join(" ", fs.Select(f => $"{f.kind}:{f.count}@{f.centre.x:0},{f.centre.z:0},{f.spots.Length}")) + $"） 1羽 {bird.crow.perch.GetIndexCount(0) / 3}/{bird.gull.fly.GetIndexCount(0) / 3} 三角形");
        }
    }
}
