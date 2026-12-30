#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

/// <summary>つないだ動きが実際に再生されるかを確かめ、横から撮る。</summary>
public partial class WorldRunTests
{
    void ShootFrom(string name, Vector3 at, Vector3 look) { var e = run.Eye.transform; var (p, q) = (e.position, e.rotation); e.SetPositionAndRotation(at, Quaternion.LookRotation(look - at)); float f = run.Eye.fieldOfView; run.Eye.fieldOfView = 45; Shoot(name); run.Eye.fieldOfView = f; e.SetPositionAndRotation(p, q); }
    static bool Plays(Animator a, string clip) { for (int l = 0; l < a.layerCount; l++) if (a.GetCurrentAnimatorClipInfo(l).Concat(a.GetNextAnimatorClipInfo(l)).Any(c => c.clip.name.Contains(clip))) return true; return false; }

    [UnityTest, Timeout(180000)] public IEnumerator 動きの撮影_乗り越え()
    {
        run.ForcedSky = Sky.Overcast; var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, 299.5f, 0); floor.transform.localScale = new Vector3(60, 1, 60);
        var body = run.Game.Player.GetComponentInChildren<Animator>();
        foreach (var (name, high, deep) in new[] { ("vault", 0.95f, 0.18f), ("step", 0.6f, 3f) })
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube); w.transform.localScale = new Vector3(4, high, deep); w.transform.position = new Vector3(0, 300 + high / 2, 1 + deep / 2);
            run.Game.Player.Place(new Vector3(0, 300.05f, 0.2f), 0); yield return For(0.5f, () => default); yield return Press(Act.Vault); Assert.IsTrue(run.Game.Player.Vaulting);
            bool played = false; for (int i = 0; i < 4; i++) { yield return For(0.2f, () => default); played |= Plays(body, name == "vault" ? "Vault" : "Step"); ShootFrom($"reel_{name}{i}", new Vector3(-3.6f, 301.3f, 0.6f), new Vector3(0, 300.9f, 1)); }
            Assert.IsTrue(played, name + " の動きが再生されない"); yield return For(0.8f, () => default); Object.DestroyImmediate(w);
        }
        Object.Destroy(floor);
    }

    [UnityTest, Timeout(180000)] public IEnumerator 動きの撮影_着替えて倒れる()
    {
        run.ForcedSky = Sky.Overcast; Go(new Vector3(2, 8, -45)); var life = run.Game.Life; life.Body.SecondsAlive = 0; foreach (string id in new[] { "wool_coat", "wool_cap", "canvas_bag", "rifle" }) life.Pack.Equip(new ItemStack { Id = id, Condition = 1 });
        var body = run.Game.Player.GetComponentInChildren<Animator>(); var hips = body.GetBoneTransform(HumanBodyBones.Hips); Transform at = run.Game.Player.transform;
        for (int i = 0; i < 3; i++) { yield return i == 0 ? null : (object)For(0.7f, () => default); yield return null; ShootFrom($"reel_coat{i}", at.position - at.forward * 2.6f + at.right * 1.2f + Vector3.up * 1.6f, at.position + Vector3.up * 1.1f); }
        float high = hips.position.y - at.position.y; Vector3 p = at.position, r = at.right; life.Body.Hurt(500, false, "infected"); string log = $"腰の高さ {high:0.00}";
        for (int i = 0; i < 3; i++) { yield return For(i == 0 ? 0.6f : 1, () => default); log += $" → {hips.position.y - p.y:0.00}({string.Join("/", body.GetCurrentAnimatorClipInfo(0).Select(c => c.clip.name))})"; ShootFrom($"reel_dead{i}", p + r * 3.4f + Vector3.up * 1.7f, p + Vector3.up * 0.5f); }
        Debug.Log("倒れる " + log); Assert.Less(hips.position.y - p.y, high * 0.55f, "倒れない " + log); run.Game.StartNew(3); yield return For(1.5f, () => default); Assert.Greater(hips.position.y - at.position.y, 0.8f, "次の人が倒れたまま"); run.Game.Life.Body.Hurt(500, false, "infected"); Vector3 q = at.position; yield return For(2.5f, () => default); Assert.Less(hips.position.y - q.y, high * 0.55f, "2人目が倒れない");
    }

    [UnityTest, Timeout(180000)] public IEnumerator 動きの撮影_当たる所と倒れ方()
    {
        run.ForcedSky = Sky.Overcast; Go(new Vector3(2, 8, -45)); run.Game.Life.Body.SecondsAlive = 200; yield return For(1.5f, () => default);
        int n = 0; string log = "";
        foreach (var (part, side) in new[] { (BodyPart.Head, 0f), (BodyPart.Torso, 0f), (BodyPart.Torso, 0.2f), (BodyPart.Leg, 0.1f) })
        {
            float t = 0; InfectedActor a = null; while (a == null && t < 30) { a = run.Game.Infected.FirstOrDefault(i => i != null && i.Mind.State != InfectedState.Dead); t += 0.05f; yield return null; } Assert.IsNotNull(a);
            Vector3 p = run.Game.Player.transform.position; NavMesh.SamplePosition(p + run.Game.Player.transform.forward * 5, out var h, 3, NavMesh.AllAreas); a.GetComponent<NavMeshAgent>().Warp(h.position); a.transform.rotation = Quaternion.LookRotation(new Vector3(p.x - h.position.x, 0, p.z - h.position.z)); a.Mind.Health = 200; var body = a.GetComponentInChildren<Animator>();
            Vector3 cam = h.position + a.transform.forward * 2.6f + a.transform.right * 1.4f + Vector3.up * 1.3f; yield return null;
            a.Mark(part, a.transform.position + a.transform.right * side + Vector3.up); a.TakeHit(20, p); yield return For(0.25f, () => default); ShootFrom($"reel_hit{n}", cam, a.transform.position + Vector3.up); string clip = string.Join("/", Enumerable.Range(0, body.layerCount).SelectMany(l => body.GetCurrentAnimatorClipInfo(l).Concat(body.GetNextAnimatorClipInfo(l))).Select(c => c.clip.name).Distinct());
            a.Mark(part, a.transform.position + a.transform.right * side + Vector3.up); a.TakeHit(500, p); int kind = a.DeathKind; yield return For(2.4f, () => default); ShootFrom($"reel_die{n}", a.transform.position + a.transform.right * 3 + Vector3.up * 1.8f, a.transform.position + Vector3.up * 0.2f);
            log += $"\n当たり{part}/{a.HitPart} {clip} → 倒れ方{kind} {string.Join("/", body.GetCurrentAnimatorClipInfo(0).Select(c => c.clip.name))}"; n++; run.Game.Life.Body.Health = 100;
        }
        Debug.Log("動き" + log);
    }
}
#endif
