using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>流れ着く場所。半島をめぐる海岸から、村まで歩いて行けて、感染者の持ち場から離れた所を選ぶ。前の人生で始まった辺りは避ける。</summary>
    public static class Coast
    {
        const float Step = 10, Apart = 110, FromInfected = 42, FromLast = 260;
        const string Key = "coast.last";
        static ScatterData map; static readonly List<(Vector3 p, float turn)> all = new List<(Vector3, float)>();
        public static IReadOnlyList<(Vector3 p, float turn)> All => all;

        public static (Vector3, float)? Pick(List<WorldMarker> marked, IReadOnlyList<WorldMarker> homes, int seed)
        {
            var scatter = Object.FindFirstObjectByType<WorldScatter>(); if (scatter == null || scatter.data == null) return null;
            if (map != scatter.data) { map = scatter.data; Find(marked, homes); } if (all.Count == 0) return null;
            var last = new Vector3(PlayerPrefs.GetFloat(Key + "x", 9999), 0, PlayerPrefs.GetFloat(Key + "z", 9999)); var dice = new System.Random(seed); (Vector3 p, float turn) best = all[dice.Next(all.Count)];
            for (int i = 0; i < 24 && Flat(best.p, last) < FromLast; i++) best = all[dice.Next(all.Count)];
            PlayerPrefs.SetFloat(Key + "x", best.p.x); PlayerPrefs.SetFloat(Key + "z", best.p.z); return best;
        }

        static void Find(List<WorldMarker> marked, IReadOnlyList<WorldMarker> homes)
        {
            all.Clear(); var path = new NavMeshPath(); Vector3 goal = marked.Count > 0 ? marked[0].transform.position : new Vector3(2, 8, -45);
            foreach (var m in WorldMarker.All) if (m.type == MarkerType.Site && m.kind == "village") goal = m.transform.position;
            if (!NavMesh.SamplePosition(goal, out var g, 30, NavMesh.AllAreas)) return;
            // 元からの浜も1か所として数える
            if (marked.Count > 0) { var m = marked[marked.Count / 2]; if (NavMesh.SamplePosition(m.transform.position, out var b, 3, NavMesh.AllAreas)) all.Add((b.position + Vector3.up * 0.05f, m.transform.eulerAngles.y)); }
            for (float x = -500; x <= 500; x += Step) for (float z = -500; z <= 500; z += Step)
            {
                if (map.Water(x, z, out _) == (int)WaterKind.Sea) continue; Vector3 sea = Vector3.zero; int n = 0;
                for (int a = 0; a < 12; a++) { var d = Quaternion.Euler(0, a * 30, 0) * Vector3.forward; if (map.Water(x + d.x * 14, z + d.z * 14, out _) == (int)WaterKind.Sea) { sea += d; n++; } }
                if (n < 2 || n > 9) continue; float y = map.Height(x, z); if (y < 0.3f || y > 4.5f || !NavMesh.SamplePosition(new Vector3(x, y, z), out var h, 4, NavMesh.AllAreas)) continue;
                bool ok = true; foreach (var o in all) if (Flat(o.p, h.position) < Apart) { ok = false; break; }
                if (ok && homes != null) foreach (var m in homes) if (Flat(m.transform.position, h.position) < FromInfected) { ok = false; break; }
                if (!ok || !NavMesh.CalculatePath(h.position, g.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                all.Add((h.position + Vector3.up * 0.05f, Quaternion.LookRotation(-sea.normalized).eulerAngles.y));
            }
        }
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
