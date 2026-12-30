#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;

/// <summary>感染者の着いた足が地面を滑らないかを、さまよう・探す・追う・曲がりながら追うで測る。</summary>
public class InfectedFootTests
{
    [TearDown] public void Down() => Time.captureDeltaTime = 0;

    [UnityTest, Timeout(180000)] public IEnumerator 感染者の着いた足が滑らない()
    {
        var old = SceneManager.GetActiveScene(); var scene = SceneManager.CreateScene("InfectedFeet"); SceneManager.SetActiveScene(scene); Time.captureDeltaTime = 1 / 60f;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, 599.5f, 0); floor.transform.localScale = new Vector3(120, 1, 120); var nav = floor.AddComponent<NavMeshSurface>(); nav.collectObjects = CollectObjects.Children; nav.BuildNavMesh(); yield return null;
        var bad = new List<string>();
        foreach (var (label, state, speed, curve) in new[] { ("さまよう", InfectedState.Wander, .75f, 0f), ("探す", InfectedState.Search, 1.6f, 0f), ("追う", InfectedState.Chase, 5.1f, 0f), ("曲がりながら追う", InfectedState.Chase, 5.1f, 60f) })
        for (int variant = 0; variant < 2; variant++)
        {
            var go = new GameObject("inf"); go.transform.position = new Vector3(0, 600, curve > 0 ? 0 : -25); var agent = go.AddComponent<NavMeshAgent>(); var actor = go.AddComponent<InfectedActor>(); var look = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/InfectedMedic/InfectedMedic.prefab"), go.transform, false);
            var motion = go.AddComponent<InfectedMotion>(); var body = look.GetComponentInChildren<Animator>(); yield return null; body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            motion.GetType().GetField("variant", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, variant); body.SetInteger("Variant", variant); actor.Mind.State = state; agent.speed = speed; agent.isStopped = false;
            var toes = new[] { body.GetBoneTransform(HumanBodyBones.LeftToes), body.GetBoneTransform(HumanBodyBones.RightToes) }; var rows = new List<(Vector3 l, Vector3 r, Vector3 fwd, Vector3 at)>(); float heading = 0;
            for (int i = 0; i < 90 + 300; i++)
            {
                heading += curve / 60f; agent.SetDestination(curve > 0 ? go.transform.position + Quaternion.Euler(0, heading, 0) * Vector3.forward * 6 : new Vector3(0, 600, 50));
                yield return null; if (i >= 90) rows.Add((toes[0].position, toes[1].position, go.transform.forward, go.transform.position));
            }
            float path = 0, drift = 0; for (int i = 1; i < rows.Count; i++) { var d = rows[i].at - rows[i - 1].at; d.y = 0; path += d.magnitude; if (d.magnitude > 1e-4f) drift += Vector3.Angle(d, rows[i].fwd); }
            float real = path / (rows.Count - 1) * 60, slip = 0, side = 0, along = 0; int n = 0; drift /= rows.Count - 1;
            for (int f = 0; f < 2; f++)
            {
                Vector3 P(int i) => f == 0 ? rows[i].l : rows[i].r; float min = Enumerable.Range(0, rows.Count).Min(i => P(i).y);
                for (int i = 1; i < rows.Count; i++) if (P(i).y < min + .018f && P(i - 1).y < min + .018f) { var d = (P(i) - P(i - 1)) * 60; d.y = 0; slip += d.magnitude; float a = Vector3.Dot(d, rows[i].fwd); along += a; side += (d - a * rows[i].fwd).magnitude; n++; }
            }
            n = Mathf.Max(1, n); float ratio = slip / n / Mathf.Max(.1f, real), net = along / n / Mathf.Max(.1f, real), lateral = side / n / Mathf.Max(.1f, real);
            Debug.Log($"[InfFoot] {label} 種={variant} 速さ={real:F2} 滑り={ratio:P1} 前後の偏り={net:P1} 横={lateral:P1} 体と進む向きの差={drift:F1}度 Speed={body.GetFloat("Speed"):F2} Rate={body.GetFloat("Rate"):F2} 接地率={n / (2f * (rows.Count - 1)):P0}");
            if (Mathf.Abs(net) > .05f || ratio > .3f) bad.Add($"{label}{variant} 滑り{ratio:P0} 偏り{net:P0}"); Object.Destroy(go); yield return null;
        }
        SceneManager.SetActiveScene(old); yield return SceneManager.UnloadSceneAsync(scene);
        Assert.IsEmpty(bad, string.Join("、", bad));
    }
}

/// <summary>すべての銃を構えて覗いた画を撮る（人物担当の確認用）。</summary>
public partial class WorldRunTests
{
    /// <summary>追ってくる→襲う→横へ避けて外す→また追う。横から追いかけて撮り、使われた動きと、低く構えたまま走り出すかを確かめる。</summary>
    [UnityTest, Timeout(180000)] public IEnumerator 感染者が追って襲い_外してまた追う()
    {
        run.ForcedSky = Sky.Overcast; Go(new Vector3(2, 8, -45)); var life = run.Game.Life; life.Body.SecondsAlive = 200; life.ClockHours = 13; yield return For(1.5f, () => default);
        InfectedActor a = null; for (float w = 0; a == null && w < 30; w += Time.deltaTime) { a = run.Game.Infected.FirstOrDefault(i => i != null && i.Mind.State != InfectedState.Dead); yield return null; } Assert.IsNotNull(a, "感染者がいない");
        foreach (var o in run.Game.Infected) if (o != null && o != a) o.gameObject.SetActive(false);
        var me = run.Game.Player.transform; var body = a.GetComponentInChildren<Animator>(); body.cullingMode = AnimatorCullingMode.AlwaysAnimate; var head = body.GetBoneTransform(HumanBodyBones.Head); int struck = 0; a.Struck += _ => struck++; a.Run = 5;
        Vector3 from = default; for (int k = 0; k < 24; k++) { Vector3 d = Quaternion.Euler(0, k * 15, 0) * Vector3.forward; if (NavMesh.SamplePosition(me.position + d * 11, out var h, 1, NavMesh.AllAreas) && !NavMesh.Raycast(h.position, me.position, out _, NavMesh.AllAreas)) { from = h.position; break; } } Assert.AreNotEqual(Vector3.zero, from, "追える場所がない");
        a.GetComponent<NavMeshAgent>().Warp(from); a.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(me.position - from, Vector3.up)); a.TakeHit(1, me.position); yield return null;
        var log = new System.Text.StringBuilder(); var used = new HashSet<string>(); bool dodged = false, chased = false; int before = 0, missed = -1; float low = 9, since = -1; int shot = 0, attacks = 0; var was = a.Mind.State; float next = 0, longest = 0; Time.captureDeltaTime = 1 / 60f;
        for (float t = 0; t < 7; t += Time.deltaTime)
        {
            life.Body.Health = 100; if (a.Mind.State != was) { if (was == InfectedState.Attack) longest = Mathf.Max(longest, t - since); if (a.Mind.State == InfectedState.Attack) { attacks++; since = t; } was = a.Mind.State; }
            if (was == InfectedState.Attack && !dodged && t - since > .30f) { foreach (float w in new[] { 90f, -90, 120, -120, 60, -60, 180 }) { Vector3 go = Quaternion.Euler(0, w, 0) * a.transform.forward; if (!NavMesh.SamplePosition(me.position + go * 4, out var h, 1.2f, NavMesh.AllAreas) || Vector3.Distance(h.position, a.transform.position) < 3) continue; run.Game.Player.Place(h.position + Vector3.up * .05f, me.eulerAngles.y); dodged = true; before = struck; break; } }
            string clip = string.Join("+", body.GetCurrentAnimatorClipInfo(0).Concat(body.GetNextAnimatorClipInfo(0)).Select(c => c.clip.name.Replace("Inf_", "")).Distinct()); chased |= clip.Contains("ChaseStart"); if (chased) foreach (var c in clip.Split('+')) used.Add(c); if (dodged && missed < 0 && was == InfectedState.Chase) missed = struck - before; float up = head.position.y - a.transform.position.y; if (dodged && was == InfectedState.Chase) low = Mathf.Min(low, up);
            if (t >= next && shot < 36) { next += .19f; var f = a.transform.position; var r = a.transform.right; ShootFrom($"hunt_{shot:00}", f + r * 4.2f + Vector3.up * 1.3f, f + Vector3.up * .9f); log.AppendLine($"{shot:00} {t:F2} {was} {clip} 速さ{a.GetComponent<NavMeshAgent>().velocity.magnitude:F1} 頭{up:F2} 間{Vector3.Distance(f, me.position):F2} 当たり{struck}"); shot++; }
            yield return null;
        }
        Time.captureDeltaTime = 0; Debug.Log("[追って襲う]\n" + log + $"攻撃の長さ {longest:F2}秒 使った動き " + string.Join(" ", used)); Assert.IsTrue(used.Any(x => x is "ChaseA" or "ChaseB"), "新しい追う動きが出ない"); Assert.IsTrue(used.Contains("ChaseStart"), "走り出しの動きが出ない"); Assert.GreaterOrEqual(attacks, 2, "外した後にまた襲わない"); Assert.IsTrue(dodged, "避ける場所がない"); Assert.AreEqual(0, missed, "避けたのに当たる"); Assert.IsFalse(used.Contains("IdleA"), "走り出した後に、うなだれた立ち姿が混ざる");
    }

    /// <summary>素手・拳銃・小銃で、その場と走りながら跳ぶ。踏み切り・空中・着地の動きが順に出て、着いた後に普段の動きへ戻るかを確かめ、横から撮る。</summary>
    [UnityTest, Timeout(180000)] public IEnumerator 跳ぶ動きが_踏み切りから着地まで続く()
    {
        run.ForcedSky = Sky.Overcast; var life = run.Game.Life; life.Body.SecondsAlive = 0; life.ClockHours = 13; var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, 299.5f, 0); floor.transform.localScale = new Vector3(80, 1, 80);
        var me = run.Game.Player.transform; var body = run.Game.Player.GetComponentInChildren<Animator>(); var log = new System.Text.StringBuilder("[跳ぶ] " + Look); var bad = new List<string>();
        foreach (string id in new[] { "", "pistol", "assault_ak" })
        {
            if (life.Pack.Held != null) life.Pack.Release(life.Pack.Held); if (id != "") Assert.IsTrue(life.Pack.Equip(new ItemStack { Id = id, Condition = 1, Loaded = 3 }), id);
            foreach (bool moving in new[] { false, true })
            {
                run.Game.Player.Place(new Vector3(0, 300.05f, -15), 0); life.Body.Stamina = 100; var walk = new ControlFrame { MoveY = moving ? 1 : 0 }; yield return For(1.2f, () => walk); Time.captureDeltaTime = 1 / 60f; run.Override = new ControlFrame { MoveY = walk.MoveY, Pressed = Act.Vault, Held = Act.Vault }; yield return null; run.Override = walk;
                float ground = 300, top = 0, air = -1; int shot = 0; var seen = new List<string>(); string tag = $"jump_{Look[^1]}_{(id == "" ? "hands" : id)}_{(moving ? "run" : "stand")}";
                for (int f = 0; f < 72; f++)
                {
                    float t = f / 60f; top = Mathf.Max(top, me.position.y - ground); if (air < 0 && f > 6 && !run.Game.Player.Airborne) air = t; string c = string.Join("+", body.GetCurrentAnimatorClipInfo(0).Select(x => x.clip.name)); if (seen.Count == 0 || seen[^1] != c) seen.Add(c);
                    if (f % 7 == 0 && shot < 10) { var at = new Vector3(me.position.x, ground + .95f, me.position.z); ShootFrom($"{tag}_{shot++:00}", at + new Vector3(3.6f, .35f, 0), at); } yield return null;
                }
                Time.captureDeltaTime = 0; log.Append($"\n{tag} 高さ{top:F2}m 着地{air:F2}秒 {string.Join(" → ", seen)}");
                if (!seen.Any(x => x.Contains(moving ? "Jump_Run" : "Jump_Stand"))) bad.Add(tag + " 踏み切り"); if (!seen.Any(x => x.Contains("Jump_Air"))) bad.Add(tag + " 空中"); if (!seen.Any(x => x.Contains(moving ? "Land_Run" : "Land_Stand"))) bad.Add(tag + " 着地"); if (seen[^1].Contains("Jump") || seen[^1].Contains("Land")) bad.Add(tag + " 戻らない");
            }
        }
        Object.Destroy(floor); Debug.Log(log.ToString()); Assert.IsEmpty(bad, string.Join("、", bad));
    }

    [UnityTest, Timeout(180000)] public IEnumerator 銃ごとに覗いた画を撮る()
    {
        run.ForcedSky = Sky.Clear; Go(new Vector3(2, 8, -45)); var life = run.Game.Life; life.Body.SecondsAlive = 0; life.ClockHours = 13; var late = run.gameObject.AddComponent<LateShot>();
        foreach (string id in new[] { "pistol", "pistol_45", "revolver", "rifle", "assault_ak" })
        {
            if (life.Pack.Held != null) life.Pack.Release(life.Pack.Held); Assert.IsTrue(life.Pack.Equip(new ItemStack { Id = id, Condition = 1, Loaded = 3 }), id + " を持てない"); yield return For(0.8f, () => default);
            var aim = new ControlFrame { Held = Act.Aim }; yield return For(1.2f, () => aim); bool done = false; string shot = "hold_" + id; late.Do = () => { Shoot(shot); done = true; }; while (!done) yield return null; Assert.IsTrue(run.Sights.Through, id + " 覗けない"); yield return For(0.8f, () => default);
        }
    }
}
#endif
