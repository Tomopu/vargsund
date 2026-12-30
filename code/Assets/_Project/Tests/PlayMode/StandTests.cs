#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Vargsund.App;

/// <summary>本物の世界で、立っている感染者が地面から浮いていないかを測る。</summary>
public partial class WorldRunTests
{
    [UnityTest, Timeout(180000)] public IEnumerator 感染者が地面から浮いていない()
    {
        if (UnityEngine.AI.NavMesh.SamplePosition(new Vector3(2, 8, -45), out var h, 30, UnityEngine.AI.NavMesh.AllAreas)) run.Game.Player.Place(h.position + Vector3.up * 0.1f, 0);
        run.Game.Life.Body.SecondsAlive = 200; yield return For(4, () => default);
        var gaps = run.Game.Infected.Where(i => i.Mind.State != Vargsund.Core.InfectedState.Dead).Select(i =>
        {
            var look = i.GetComponentInChildren<Animator>().transform.position;
            return Physics.Raycast(look + Vector3.up * 0.5f, Vector3.down, out var g, 1.5f, WorldLink.Walls, QueryTriggerInteraction.Ignore) ? (look.y - g.point.y, i.transform.position.y - g.point.y) : (0, 0);
        }).ToArray();
        Debug.Log("[Stand] 体の浮き cm: " + string.Join(" ", gaps.Select(g => $"{g.Item1 * 100:F1}(元{g.Item2 * 100:F1})")));
        Assert.Greater(gaps.Length, 0); Assert.Less(gaps.Max(g => Mathf.Abs(g.Item1)), 0.03f);
    }
}
#endif
