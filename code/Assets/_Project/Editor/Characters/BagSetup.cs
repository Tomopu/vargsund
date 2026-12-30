using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Vargsund.Characters;
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>背負い袋を、服ごとの背中の面に合わせる。</summary>
    public static class BagSetup
    {
        /// <summary>モデルに付いている飾りの肩ひもの輪（背中側へ飛び出した部品）を取り除いた形を作る。体に沿う肩ひもは、服の部品として別にある。</summary>
        public static Mesh Trim(Mesh src, Transform at, string path)
        {
            var v = src.vertices; var par = Enumerable.Range(0, v.Length).ToArray(); int F(int i) { while (par[i] != i) i = par[i] = par[par[i]]; return i; } var same = new Dictionary<Vector3Int, int>(); for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(at.TransformPoint(v[i]) * 10000); if (same.TryGetValue(k, out int j)) par[F(i)] = F(j); else same[k] = i; }
            var t = src.triangles; for (int i = 0; i < t.Length; i += 3) { par[F(t[i])] = F(t[i + 1]); par[F(t[i + 1])] = F(t[i + 2]); }
            var z = v.Select(p => at.TransformPoint(p).z).ToArray(); float mid = (z.Min() + z.Max()) / 2; var parts = Enumerable.Range(0, v.Length).GroupBy(F).ToDictionary(g => g.Key, g => (lo: g.Min(i => z[i]), hi: g.Max(i => z[i]), n: g.Count())); int main = parts.OrderByDescending(q => q.Value.n).First().Key; float pad = parts[main].hi; var drop = parts.Where(q => q.Value.lo > pad - .02f && q.Value.hi > pad + .02f).Select(q => q.Key).ToHashSet();
            var keep = new List<int>(); for (int i = 0; i < t.Length; i += 3) if (!drop.Contains(F(t[i]))) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); } var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool made = m == null; if (made) m = new Mesh(); EditorUtility.CopySerialized(src, m); m.name = System.IO.Path.GetFileNameWithoutExtension(path); m.triangles = keep.ToArray(); m.Optimize(); m.RecalculateBounds(); if (made) AssetDatabase.CreateAsset(m, path); EditorUtility.SetDirty(m);
            Debug.Log($"[袋] 飾りの輪 {drop.Count} 個を除いた。三角形 {t.Length / 3} → {keep.Count / 3}"); return m;
        }

        public static void Ride(GameObject g, Dictionary<string, Transform> b, Outfit o)
        {
            var r = g.AddComponent<BagRide>(); r.mark = o.bag; r.low = b["Spine1"]; r.high = b["Spine2"]; r.lowAt = r.low.InverseTransformPoint(o.bag.position); r.highAt = r.high.InverseTransformPoint(o.bag.position); r.lowTurn = Quaternion.Inverse(r.low.rotation) * o.bag.rotation; r.highTurn = Quaternion.Inverse(r.high.rotation) * o.bag.rotation;
        }

        /// <summary>立ち姿で、服の組み合わせごとに、背当てがいちばんよく沿う高さ・奥行き・傾きを探してプレハブへ入れる。</summary>
        public static void Fit(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (asset.GetComponent<Outfit>() == null) return; var list = new List<Outfit.Rest>(); string say = "";
            foreach (int c in BagCheck.Looks.Select(x => x.clothes).Distinct())
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(asset); var o = g.GetComponent<Outfit>(); o.rests = null; var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.runtimeAnimatorController = null; o.Show(null, null, null, "canvas_bag", c);
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/Idle.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); var gr = PlayableGraph.Create(); gr.SetTimeUpdateMode(DirectorUpdateMode.Manual); var q = AnimationClipPlayable.Create(gr, clip); AnimationPlayableOutput.Create(gr, "o", an).SetSourcePlayable(q); q.SetTime(.5); q.SetTime(.5); gr.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); gr.Destroy(); g.GetComponent<BagRide>().Solve();
                var bag = o.bag.Find("canvas_bag"); if (bag == null) { Object.DestroyImmediate(g); continue; } bag.localPosition = Vector3.zero; bag.localRotation = Quaternion.identity; var (face, back) = Fields(o.bag, bag, g); float best = 1e9f; Vector3 at = default; float tilt = 0;
                for (float a = -4; a <= 24; a += 1) for (float y = -.05f; y <= .05f; y += .01f)
                {
                    var turn = Quaternion.Euler(a, 0, 0); var gaps = new List<float>(); foreach (var p in face) { var w = turn * p; w.y += y; if (back.TryGetValue((Mathf.RoundToInt(w.x / .02f), Mathf.RoundToInt(w.y / .02f)), out float z)) gaps.Add(z - w.z); } if (gaps.Count < face.Count * .7f) continue; gaps.Sort(); float press = gaps[(int)(gaps.Count * .34f)];      // 背中の丸みの出た所は、袋の中へ隠れるまで当てる
                    float cost = gaps.Average(x => Mathf.Abs(x - press)) + Mathf.Abs(y) * .10f + Mathf.Max(0, press - gaps[0] - .034f) * 2; if (cost < best) { best = cost; at = new Vector3(0, y, press); tilt = a; }
                }
                list.Add(new Outfit.Rest { clothes = c, strap = Strap(asset, path, c), at = at, turn = Quaternion.Euler(tilt, 0, 0) }); say += $" [{c}] 上下{at.y * 100:F0}cm 奥行き{at.z * 1000:F0}mm 傾き{tilt:F0}度 平均のすき間{best * 1000:F0}mm"; Object.DestroyImmediate(g);
            }
            var e = PrefabUtility.LoadPrefabContents(path); e.GetComponent<Outfit>().rests = list.ToArray(); PrefabUtility.SaveAsPrefabAsset(e, path); PrefabUtility.UnloadPrefabContents(e); Debug.Log($"[袋] {System.IO.Path.GetFileNameWithoutExtension(path)}{say}");
        }

        /// <summary>肩ひもを、その服の面へ載せ直す。ひもの厚みを変えないよう、近くの点で同じだけ動かす。</summary>
        static Mesh Strap(GameObject asset, string path, int clothes)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(asset); var o = g.GetComponent<Outfit>(); o.rests = null; o.Show(null, null, null, "canvas_bag", clothes); var r = o.parts.First(p => p.id == "canvas_bag" && p.shape.enabled).shape; var made = new List<GameObject>(); bool hit = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; var cloth = new List<MeshCollider>();
            foreach (var q in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (!q.enabled || !q.gameObject.activeInHierarchy || q == r || q.name.StartsWith("Close_") || q.name.Contains("_Head_") || q.name.Contains("LOD1") || q.name.Contains("LOD2")) continue; var m = new Mesh(); q.BakeMesh(m, true); var c = new GameObject("c"); c.transform.SetPositionAndRotation(q.transform.position, q.transform.rotation); var k = c.AddComponent<MeshCollider>(); k.sharedMesh = m; made.Add(c); cloth.Add(k); }
            Physics.SyncTransforms(); var bake = new Mesh(); r.BakeMesh(bake, true); var v = bake.vertices.Select(x => r.transform.TransformPoint(x)).ToArray(); var n = bake.normals.Select(x => r.transform.TransformDirection(x).normalized).ToArray(); int N = v.Length; var gap = new float[N]; var way = new Vector3[N]; var near = Enumerable.Range(0, N).Select(i => Enumerable.Range(0, N).Where(j => (v[i] - v[j]).sqrMagnitude < .032f * .032f).ToArray()).ToArray();
            for (int i = 0; i < N; i++) { var a = Vector3.zero; foreach (int j in near[i]) a += n[j]; way[i] = a.normalized; gap[i] = float.NaN; float best = 9; foreach (var c in cloth) if (c.Raycast(new Ray(v[i] + way[i] * .07f, -way[i]), out var h, .20f)) best = Mathf.Min(best, h.distance - .07f); if (best < 8) gap[i] = best; }
            var move = new float[N]; for (int i = 0; i < N; i++) { var q = near[i].Where(j => !float.IsNaN(gap[j])).Select(j => gap[j]).ToArray(); move[i] = q.Length == 0 ? 0 : Mathf.Clamp(q.OrderBy(x => x).ElementAt((int)(q.Length * .22f)) - .0035f, -.05f, .06f); } for (int t = 0; t < 6; t++) { var u = new float[N]; for (int i = 0; i < N; i++) u[i] = near[i].Average(j => move[j]); move = u; }
            string who = System.IO.Path.GetFileNameWithoutExtension(path).Split('_')[0], file = $"{System.IO.Path.GetDirectoryName(path)}/{who}_strap_{clothes}.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file); bool fresh = mesh == null; if (fresh) mesh = new Mesh(); EditorUtility.CopySerialized(r.sharedMesh, mesh); mesh.name = System.IO.Path.GetFileNameWithoutExtension(file);
            // 今の骨の姿勢での動きを、元の形の座標へ戻す
            var bones = r.bones; var bind = r.sharedMesh.bindposes; var w = r.sharedMesh.boneWeights; var src = r.sharedMesh.vertices; for (int i = 0; i < N; i++) { var b = w[i]; var m = new Matrix4x4(); void Add(int k, float x) { if (x <= 0) return; var q = bones[k].localToWorldMatrix * bind[k]; for (int e = 0; e < 16; e++) m[e] += q[e] * x; } Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3); src[i] = m.inverse.MultiplyPoint3x4(v[i] - way[i] * move[i]); }
            mesh.vertices = src; mesh.RecalculateBounds(); if (fresh) AssetDatabase.CreateAsset(mesh, file); EditorUtility.SetDirty(mesh); foreach (var c in made) Object.DestroyImmediate(c); Object.DestroyImmediate(g); Physics.queriesHitBackfaces = hit; return AssetDatabase.LoadAssetAtPath<Mesh>(file);
        }

        /// <summary>袋の背当ての点と、背中の面の奥行き（2cm の升目）。どちらも目印から見た位置。</summary>
        static (List<Vector3> face, Dictionary<(int, int), float> back) Fields(Transform mark, Transform bag, GameObject g)
        {
            var made = new List<GameObject>(); bool hit = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true; MeshCollider Solid(Mesh m, Transform t) { var o = new GameObject("c"); o.transform.SetPositionAndRotation(t.position, t.rotation); var c = o.AddComponent<MeshCollider>(); c.sharedMesh = m; made.Add(o); return c; }
            var cloth = new List<MeshCollider>(); foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (!r.enabled || !r.gameObject.activeInHierarchy || r.name.StartsWith("Close_") || r.name.Contains("_Head_") || r.name.Contains("canvas_bag") || r.name.Contains("LOD1") || r.name.Contains("LOD2")) continue; var m = new Mesh(); r.BakeMesh(m, true); cloth.Add(Solid(m, r.transform)); }
            var sack = bag.GetComponentsInChildren<MeshFilter>().Select(f => { var c = Solid(f.sharedMesh, f.transform); c.transform.localScale = f.transform.lossyScale; return c; }).ToArray(); Physics.SyncTransforms(); var face = new List<Vector3>(); var back = new Dictionary<(int, int), float>();
            for (int i = -6; i <= 6; i++) for (int j = -20; j <= 20; j++)
            {
                Vector3 p = mark.TransformPoint(new Vector3(i * .02f, j * .02f, 0)), f = mark.forward; float d = 9; if (Mathf.Abs(i) <= 5) { foreach (var c in sack) if (c.Raycast(new Ray(p + f * .3f, -f), out var h, .7f)) d = Mathf.Min(d, h.distance); if (d < .42f) face.Add(new Vector3(i * .02f, j * .02f, .3f - d)); }
                d = 9; foreach (var c in cloth) if (c.Raycast(new Ray(p - f * .45f, f), out var h, 1)) d = Mathf.Min(d, h.distance); if (d < 8) back[(i, j)] = d - .45f;
            }
            if (face.Count > 0) { float lo = face.Min(q => q.y), hi = face.Max(q => q.y); face = face.Where(q => q.y > lo + .05f && q.y < hi - .10f).ToList(); }      // 丸めた毛布と底の丸みは数えない
            foreach (var o in made) Object.DestroyImmediate(o); Physics.queriesHitBackfaces = hit; return (face, back);
        }
    }
}
