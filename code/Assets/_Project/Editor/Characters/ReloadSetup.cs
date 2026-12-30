using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Vargsund.Characters;
using Object = UnityEngine.Object;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>込める時の手の形（Tools/characters/work/reload.json。reload_export.py が作る）を握りの値へ移し、段ごとに、両手首が折れない銃の置き方を探す。</summary>
    public static class ReloadSetup
    {
        [Serializable] class Entry { public string who, gun, shape, part; public float amount; public bool right; public Vector3 pos, item, fore; public Quaternion rot, itemRot, worldRot; public Quaternion[] fingers; }
        [Serializable] class Book { public Entry[] shapes; }
        const string Rounds = CharacterPostprocessor.Root + "Rounds/";

        public static void Apply(GunHands h, string path)
        {
            string file = Path.GetFullPath("Tools/characters/work/reload.json"); if (!File.Exists(file)) return; string who = Path.GetFileNameWithoutExtension(path).StartsWith("SurvivorF") ? "SurvivorF" : "SurvivorM"; var all = JsonUtility.FromJson<Book>(File.ReadAllText(file)).shapes.Where(x => x.who == who).ToArray(); var belt = all.First(x => x.shape == "belt"); h.rifleRound = Round("round_308"); h.revolverRound = Round("round_357");
            for (int i = 0; i < h.grips.Length; i++)
            {
                var g = h.grips[i]; var mine = all.Where(x => x.gun == g.id).ToArray(); if (mine.Length == 0) continue; var list = new List<GunHands.Shape>(); bool wheel = g.id == "revolver", bolt = g.id == "rifle";
                foreach (var e in mine)
                {
                    var s = new GunHands.Shape { id = e.shape, part = e.part, amount = e.amount, pos = e.pos, rot = e.rot.normalized, item = e.item, fore = (e.itemRot * e.fore).normalized, fingers = e.fingers.Select(q => q.normalized).ToArray() };
                    if (e.shape is "lifted" or "drawn") s.fore = e.fore.normalized;      // 前腕の向きは銃の軸で書かれている
                    if (wheel)
                    {
                        // 弾倉の開き方が、作った時（左へ34・下へ12mm）から、腕の軸まわりの95度に変わった分
                        var was = new Vector3(-.034f, -.012f, 0); var now = GunMoves.Travel["cylinder"]; if (e.shape == "round") { s = Mirror(h, s, e.item.x); var centre = new Vector3(e.item.x, -.007f, e.item.z); var turned = centre + Quaternion.AngleAxis(-25, Vector3.forward) * (e.item - centre); s.pos += turned - e.item; s.item = turned; } s.pos += now - was; s.item += now - was;
                    }
                    list.Add(s);
                }
                // 腰：弾倉を握る（または弾をつまむ）指のまま、腰の袋へ
                { bool right = bolt; var b = new GunHands.Shape { id = "belt", part = "", rot = (belt.worldRot * belt.rot).normalized, fore = (belt.worldRot * belt.fore).normalized, fingers = list.First(x => x.id == (bolt || wheel ? "round" : "mag")).fingers }; if (right) { b.rot = Flip(h, b.rot, false); b.fore.x = -b.fore.x; } list.Add(b); }
                list.Add(new GunHands.Shape { id = "hold", part = "", pos = g.left.pos, rot = g.left.rot, fore = Vector3.forward, fingers = new Quaternion[0] });      // 両手で持ったまま、込める高さにある時
                g.shapes = list.ToArray(); h.grips[i] = g;
            }
            Tune(h, path);
        }

        static Quaternion M(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
        /// <summary>手首の向きを、体の左右で鏡写しにする。toLeft は右手から左手へ。基準の姿勢の左右の骨の向きから求める。</summary>
        static Quaternion Flip(GunHands h, Quaternion q, bool toLeft) { var (from, to) = toLeft ? (h.right[2], h.left[2]) : (h.left[2], h.right[2]); return (M(q * Quaternion.Inverse(from.rotation)) * to.rotation).normalized; }
        static GunHands.Shape Mirror(GunHands h, GunHands.Shape s, float x)
        {
            var r = s; r.pos = new Vector3(2 * x - s.pos.x, s.pos.y, s.pos.z); r.item = new Vector3(2 * x - s.item.x, s.item.y, s.item.z); r.fore = new Vector3(-s.fore.x, s.fore.y, s.fore.z); r.rot = Flip(h, s.rot, true); r.fingers = new Quaternion[15]; var world = new Quaternion[15]; var flipped = new Quaternion[15];
            for (int i = 0; i < 15; i++) { world[i] = (i % 3 == 0 ? s.rot : world[i - 1]) * s.fingers[i]; flipped[i] = M(world[i] * Quaternion.Inverse(h.rightFingers[i].rotation)) * h.leftFingers[i].rotation; r.fingers[i] = (Quaternion.Inverse(i % 3 == 0 ? r.rot : flipped[i - 1]) * flipped[i]).normalized; }
            return r;
        }

        static GameObject Round(string n)
        {
            string from = Path.GetFullPath($"SourceAssets/anim_astra_hold/out/reload/{n}.fbx"), to = Rounds + n + ".fbx", pre = Rounds + n + ".prefab", mt = Rounds + "Round.mat"; Directory.CreateDirectory(Rounds); if (File.Exists(from) && (!File.Exists(to) || File.GetLastWriteTimeUtc(from) > File.GetLastWriteTimeUtc(to))) { File.Copy(from, to, true); AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport); }
            var m = AssetDatabase.LoadAssetAtPath<Material>(mt); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit")); AssetDatabase.CreateAsset(m, mt); } m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", .62f); m.SetColor("_SpecColor", new Color(.55f, .48f, .36f)); m.EnableKeyword("_SPECULAR_COLOR"); EditorUtility.SetDirty(m);
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(to)); foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterials = r.sharedMaterials.Select(_ => m).ToArray(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; } var p = PrefabUtility.SaveAsPrefabAsset(g, pre); Object.DestroyImmediate(g); return p;
        }

        /// <summary>胴（腰と背骨に付く面）の点。今の姿勢のまま。</summary>
        static List<Vector3> Skin(GameObject g)
        {
            var all = new List<Vector3>(); foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.enabled || r.name.StartsWith("Close_") || r.name.Contains("Head") || !r.gameObject.activeInHierarchy) continue; var w = r.sharedMesh.boneWeights; if (w.Length == 0) continue; var trunk = r.bones.Select(b => b != null && (b.name.Contains("Pelvis") || b.name.Contains("Spine"))).ToArray(); var m = new Mesh(); r.BakeMesh(m, true); var v = m.vertices; for (int i = 0; i < v.Length; i++) if (trunk[w[i].boneIndex0]) all.Add(r.transform.TransformPoint(v[i])); Object.DestroyImmediate(m);
            }
            return all;
        }

        /// <summary>2つの線分のいちばん近い距離。</summary>
        public static float Gap(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { float best = 9; for (int i = 0; i <= 8; i++) { var p = Vector3.Lerp(a, b, i / 8f); var v = d - c; best = Mathf.Min(best, Vector3.Distance(p, c + v * Mathf.Clamp01(Vector3.Dot(p - c, v) / Mathf.Max(1e-6f, v.sqrMagnitude)))); } return best; }
        public const float ShoulderRound = .105f, ArmRound = .075f, NeckRound = .085f, HeadRound = .135f;      // 銃床の太さの半分を足した、よける距離
        /// <summary>頭の中心。</summary>
        public static Vector3 Skull(GunHands h) => h.head.position + (h.head.position - h.head.parent.position).normalized * .09f;

        /// <summary>銃床の後ろの端の中央（grip から見た位置）。モデルの後端 1cm の点から求める。</summary>
        public static Vector3 Butt(Transform gun)
        {
            var grip = gun.GetComponentsInChildren<Transform>().First(x => x.name == "grip").position; var back = Quaternion.Inverse(gun.rotation); var all = gun.GetComponentsInChildren<MeshFilter>().SelectMany(m => m.sharedMesh.vertices.Select(v => back * (m.transform.TransformPoint(v) - grip))).ToArray(); float end = all.Min(v => v.z); var plate = all.Where(v => v.z < end + .01f).ToArray(); return new Vector3(plate.Average(v => v.x), (plate.Min(v => v.y) + plate.Max(v => v.y)) / 2, end);
        }

        /// <summary>込める時の体で、両手首の曲がりと届き方を計算し、段ごとの銃の置き方を決める。</summary>
        static void Tune(GunHands to, string path)
        {
            foreach (var kind in new[] { ("pistol", GunKind.Pistol), ("pistol_45", GunKind.Pistol), ("revolver", GunKind.Revolver), ("assault_ak", GunKind.Magazine), ("rifle", GunKind.Bolt) })
            {
                int at = Array.FindIndex(to.grips, x => x.id == kind.Item1); if (at < 0 || to.grips[at].shapes == null) continue; bool hand = kind.Item2 is GunKind.Pistol or GunKind.Revolver; var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)); var h = g.GetComponent<GunHands>(); (h.longRight, h.longLeft, h.pistolRight, h.pistolLeft, h.openRight, h.openLeft, h.longEye, h.pistolEye, h.readyPos, h.readyRot, h.longYaw, h.pistolYaw, h.readyYaw) = (to.longRight, to.longLeft, to.pistolRight, to.pistolLeft, to.openRight, to.openLeft, to.longEye, to.pistolEye, to.readyPos, to.readyRot, to.longYaw, to.pistolYaw, to.readyYaw); h.grips = to.grips.Select(x => { x.shapes = null; return x; }).ToArray(); g.GetComponent<Outfit>().Show(kind.Item1, null, null); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.Rebind(); an.SetInteger("Weapon", hand ? 3 : 4); an.SetInteger("WeaponKind", (int)kind.Item2); an.SetBool("Aim", true); h.Look = Quaternion.identity;
                void Step(float s) { for (float t = 0; t < s; t += 1 / 60f) { an.Update(1 / 60f); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); h.Solve(1 / 60f); } } Step(1.2f); h.Reload(3); Step(.38f); var (sh, low) = h.LoadFrame; var set = GunMoves.Of(kind.Item2); var home = Quaternion.Euler(set.Turn.x, set.Turn.y, -set.Turn.z); var grip = to.grips[at]; var chest = h.chest;
                var slices = new Dictionary<int, (float x, float z, float a, float b)>(); foreach (var cut in Skin(g).GroupBy(v => Mathf.RoundToInt(v.y / .04f))) { if (cut.Count() < 6) continue; float x0 = cut.Min(v => v.x), x1 = cut.Max(v => v.x), z0 = cut.Min(v => v.z), z1 = cut.Max(v => v.z); slices[cut.Key] = ((x0 + x1) / 2, (z0 + z1) / 2, (x1 - x0) / 2, (z1 - z0) / 2); }
                float Inside(Vector3 v, float round) { if (!slices.TryGetValue(Mathf.RoundToInt(v.y / .04f), out var c)) return 0; float a = c.a + round, b = c.b + round, x = (v.x - c.x) / a, z = (v.z - c.z) / b; return Mathf.Max(0, 1 - Mathf.Sqrt(x * x + z * z)) * Mathf.Min(a, b); }      // 入った深さ m
                Vector3 Palm(Transform[] arm, Transform[] f) => arm[2].InverseTransformPoint(f[6].position).normalized; Vector3 pr = Palm(h.right, h.rightFingers), pl = Palm(h.left, h.leftFingers);
                float Arm(Transform[] arm, Vector3 wrist, Quaternion rot, Vector3 pole, Vector3 palm, out Vector3 elbow)
                {
                    Vector3 s = arm[0].position, d = wrist - s; float l1 = Vector3.Distance(arm[0].position, arm[1].position), l2 = Vector3.Distance(arm[1].position, arm[2].position), full = d.magnitude, len = Mathf.Clamp(full, Mathf.Abs(l1 - l2) + .01f, (l1 + l2) * .998f); d.Normalize(); pole = (pole - d * Vector3.Dot(pole, d)).normalized; float c = Mathf.Clamp((l1 * l1 + len * len - l2 * l2) / (2 * l1 * len), -1, 1); pole = GunHands.Clear(s + d * (c * l1), d, Mathf.Sqrt(1 - c * c) * l1, pole, s, GunHands.ElbowDrop(kind.Item2), g.transform.right * (arm == h.right ? 1 : -1)); elbow = s + d * (c * l1) + pole * (Mathf.Sqrt(1 - c * c) * l1);
                    float into = Inside(elbow, .055f) + Inside((elbow + wrist) * .5f, .05f); return Vector3.Angle(wrist - elbow, rot * palm) + Mathf.Max(0, full - len) * 4000 + into * 700 + Mathf.Max(0, .23f - full) * 700;      // 手が肩に近すぎると腕が畳まれ、ひじの向きが定まらない
                }
                var butt = hand ? Vector3.zero : Butt(h.Gun); 
                // 銃床が胴の中を通らないように。胴は、服の形から高さ 4cm ごとの断面（だ円）を作って調べる
                float Stock(Vector3 p, Quaternion q) { if (hand) return 0; float sum = 0; for (int i = 1; i <= 6; i++) sum += Inside(p + q * (butt * (i / 6f)), .03f); return sum * 5000; }
                bool tight = kind.Item1 == "assault_ak" && Path.GetFileNameWithoutExtension(path).StartsWith("SurvivorM");      // 肩幅が広く、床尾が肩に入りやすい
                var rng = new System.Random(5); float R(float a) => (float)(rng.NextDouble() * 2 - 1) * a; var say = "";
                // 短い時間に続く段は、1つの置き方でそろえる
                var groups = kind.Item2 == GunKind.Bolt ? new[] { "bolt lifted drawn round" } : kind.Item2 == GunKind.Pistol ? new[] { "mag seat", "rack" } : kind.Item2 == GunKind.Revolver ? new[] { "open", "eject", "round" } : new[] { "mag", "bolt" };
                var placed = new Dictionary<string, (Vector3, Vector3)>(); string beside = kind.Item2 == GunKind.Bolt ? "bolt lifted drawn round" : kind.Item2 == GunKind.Pistol ? "rack" : kind.Item2 == GunKind.Revolver ? "open" : "bolt";      // 構えに戻る直前の段
                foreach (var group in groups.Append("hold"))
                {
                    var ids = group.Split(' '); var set_ = Enumerable.Range(0, grip.shapes.Length).Where(x => ids.Contains(grip.shapes[x].id)).ToArray(); if (set_.Length == 0) continue; int k = set_[0]; var s = grip.shapes[k]; bool right = s.id != "hold" && (kind.Item2 == GunKind.Bolt || s.id == "bolt"); var hold = right ? grip.left : grip.right;
                    float Cost(Vector3 off, Vector3 e, out float a, out float b) { float sum = 0; a = b = 0; foreach (int i in set_) { sum += CostOf(grip.shapes[i], off, e, out float x, out float y); a = Mathf.Max(a, x); b = Mathf.Max(b, y); } if (group == "hold" && placed.TryGetValue(beside, out var by)) { sum += (off - by.Item1).sqrMagnitude * 1200; float turn = Quaternion.Angle(Quaternion.Euler(e), Quaternion.Euler(by.Item2)); sum += turn * turn * .012f; } return sum / set_.Length; }
                    float CostOf(GunHands.Shape s, Vector3 off, Vector3 e, out float a, out float b)
                    {
                        var q = low * (Quaternion.Euler(e) * home); var p = sh + low * (set.Lower + off); Vector3 w = p + q * s.pos, o = p + q * hold.pos; var arm = right ? h.right : h.left; var other = right ? h.left : h.right; float l2 = Vector3.Distance(arm[1].position, arm[2].position); var pole = s.id == "hold" ? Vector3.down - g.transform.right * .45f : w - q * s.fore * l2 - arm[0].position; a = Arm(arm, w, q * s.rot, pole, right ? pr : pl, out var e1); b = Arm(other, o, q * hold.rot, Vector3.down + g.transform.right * (right ? -.45f : .45f), right ? pl : pr, out var e2);
                        float touch = 0; if (!hand) { Vector3 b0 = p + q * (butt * .35f), b1 = p + q * butt; float T(float gap, float want) => Mathf.Max(0, want - gap); touch = T(Gap(b0, b1, Vector3.Lerp(arm[0].position, e1, .4f), e1), ArmRound) + T(Gap(b0, b1, Vector3.Lerp(other[0].position, e2, .4f), e2), ArmRound) + T(Gap(b0, b1, h.head.parent.position, h.head.position), NeckRound + .03f) + T(Gap(b0, b1, Skull(h), Skull(h)), HeadRound + .03f) + T(Gap(p + q * (butt * .8f), b1, e1, w), ArmRound); if (tight) touch += Mathf.Max(0, .03f - Vector3.Dot(b1 - h.right[0].position, g.transform.forward)) * .5f + Mathf.Max(0, .20f - Vector3.Distance(right ? o : w, h.left[0].position + g.transform.forward * .12f)) * .3f + T(Gap(b0, b1, h.right[0].parent.position, h.right[0].position), ShoulderRound) + T(Gap(b0, b1, h.right[0].position, Vector3.Lerp(h.right[0].position, right ? e1 : e2, .5f)), ShoulderRound); }
                        float near = Mathf.Max(0, .20f - Vector3.Dot(p - sh, low * Vector3.forward)) * (hand ? 900 : 0); return Mathf.Pow(Mathf.Max(0, a - 24), 1.5f) + Mathf.Pow(Mathf.Max(0, b - 30), 1.5f) + (kind.Item2 == GunKind.Bolt ? (off - new Vector3(0, -.10f, .12f)).sqrMagnitude * 500 : off.sqrMagnitude * 900) + e.sqrMagnitude * .012f + near + Stock(p, q) + touch * 6000 + (hand ? 0 : e.x * e.x * .03f);      // 銃口を真下へ向けすぎない
                    }
                    Vector3 bo = default, be = default; float best = Cost(bo, be, out float a0, out float b0); 
                    if (hand) Seek(9000, 3000, 6000, ref bo, ref be, ref best);
                    else
                    {
                        // 長い銃は、胴・腕・首を同時によける置き方がいくつも離れてあるので、広く探した良い順に細かく詰める
                        var starts = new List<(float c, Vector3 o, Vector3 e)>(); for (int n = 0; n < 14000; n++) { var o = new Vector3(R(.20f) + .08f, R(.18f) - .05f, R(.18f) + .08f); var e = new Vector3(R(60), R(65), R(60)); starts.Add((Cost(o, e, out _, out _), o, e)); } { var o = new Vector3(.06f, .13f, .07f); var e = new Vector3(40, 17, -61); starts.Add((-1, o, e)); }      // 床尾を右肩の上に載せる形は、必ず試す
                        foreach (var from in starts.OrderBy(x => x.c).Take(17).ToArray()) { var (c, o, e) = from; c = Cost(o, e, out _, out _); for (int n = 0; n < 900; n++) { float z = n < 300 ? .3f : n < 600 ? .12f : .04f; var o2 = o + new Vector3(R(.14f), R(.12f), R(.12f)) * z; var e2 = e + new Vector3(R(45), R(55), R(45)) * z; if (o2.x < -.16f || o2.x > .30f || o2.y > .14f || o2.y < -.26f || o2.z < -.12f || o2.z > .28f) continue; float c2 = Cost(o2, e2, out _, out _); if (c2 < c) (c, o, e) = (c2, o2, e2); } if (c < best) (best, bo, be) = (c, o, e); }
                    }
                    void Seek(int all, int wide, int mid, ref Vector3 bo, ref Vector3 be, ref float best) { for (int n = 0; n < all; n++) { float z = n < wide ? 1 : n < mid ? .35f : .1f; var o = z == 1 ? new Vector3(R(.14f), R(.12f), R(.10f) + .06f) : bo + new Vector3(R(.14f), R(.12f), R(.10f)) * z; var e = z == 1 ? new Vector3(R(45), R(55), R(45)) : be + new Vector3(R(45), R(55), R(45)) * z; if (Mathf.Abs(o.x) > .16f || Mathf.Abs(o.y) > .14f || o.z < -.12f || o.z > .22f) continue; float c = Cost(o, e, out _, out _); if (c < best) { best = c; bo = o; be = e; } } }
                    placed[group] = (bo, be); Cost(bo, be, out float a1, out float b1); foreach (int i in set_) { var x = grip.shapes[i]; x.gunAt = set.Lower + bo; x.gunRot = Quaternion.Euler(be) * home; grip.shapes[i] = x; } say += $" {group}[{best:F0} 位置{bo * 100:F0} 向き{be:F0}]:{a0:F0}/{b0:F0}→{a1:F0}/{b1:F0}";
                }
                // 腰：手首が折れない手の向きと、袋の位置
                {
                    int k = Array.FindIndex(grip.shapes, x => x.id == "belt"); var s = grip.shapes[k]; bool right = kind.Item2 == GunKind.Bolt; var arm = right ? h.right : h.left; var palm = right ? h.rightPalm : h.leftPalm; var level = Quaternion.Euler(0, g.transform.eulerAngles.y, 0); var home_ = h.pelvis.position + level * new Vector3(right ? .20f : -.20f, .07f, .12f); float lift = right ? .10f : 0; float l2 = Vector3.Distance(arm[1].position, arm[2].position);
                    float Cost(Vector3 off, Vector3 e, out float a) { var q = level * Quaternion.Euler(e) * s.rot; var w = home_ + level * off - q * palm; var fore = level * Quaternion.Euler(e) * s.fore; a = Arm(arm, w, q, w - fore * l2 - arm[0].position, right ? pr : pl, out _); return Mathf.Pow(Mathf.Max(0, a - 22), 1.5f) + (off - Vector3.up * lift - Vector3.right * (right ? .03f : -.03f)).sqrMagnitude * 1500 + e.sqrMagnitude * .006f; }
                    Vector3 bo = default, be = default; float best = Cost(bo, be, out float a0); for (int n = 0; n < 6000; n++) { float z = n < 2500 ? 1 : .25f; var o = (z == 1 ? default : bo) + new Vector3(R(.07f), R(.10f), R(.10f)) * z; var e = (z == 1 ? default : be) + new Vector3(R(70), R(70), R(70)) * z; float c = Cost(o, e, out _); if (c < best) { best = c; bo = o; be = e; } } Cost(bo, be, out float a1); s.gunAt = bo; s.rot = Quaternion.Euler(be) * s.rot; s.fore = Quaternion.Euler(be) * s.fore; grip.shapes[k] = s; say += $" belt:{a0:F0}→{a1:F0}";
                }
                to.grips[at] = grip; Object.DestroyImmediate(g); Debug.Log($"[込める手] {Path.GetFileNameWithoutExtension(path)} {kind.Item1} 手首の曲がり（込める手/持つ手、置き方を直す前→後）{say}");
            }
        }
    }
}
