using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>閉じた扉の向こうへ逃げた主人公を、感染者が扉を叩いて追う。破るか、しばらくしてあきらめる。</summary>
    public sealed class Siege
    {
        const float Near = 24, DoorNear = 7, Noise = 24;
        sealed class Attempt { public Door Door; public float Left, Rest; }
        readonly GameSession game; readonly Doors doors; readonly NavMeshPath path = new NavMeshPath();
        readonly Dictionary<InfectedActor, Attempt> tries = new Dictionary<InfectedActor, Attempt>();
        readonly Dictionary<Door, DoorHold> holds = new Dictionary<Door, DoorHold>();
        readonly Dictionary<Transform, float> shaken = new Dictionary<Transform, float>(); readonly List<Transform> still = new List<Transform>();
        readonly System.Random dice = new System.Random();
        float lookIn; int turn;

        public event Action<Door, float> Beaten;      // 叩かれた。残りの割合
        public event Action<Door> Burst;

        public Siege(GameSession game, Doors doors) { this.game = game; this.doors = doors; }

        public void Reset() { foreach (var t in tries) if (t.Key != null) t.Key.Barrier = null; tries.Clear(); holds.Clear(); shaken.Clear(); }
        public float Hold(Door d) => holds.TryGetValue(d, out var h) ? Mathf.Clamp01(h.Left / 100) : 1;

        public void Joined(InfectedActor a) => a.Pounded += OnPounded;

        public void Tick(float dt)
        {
            Settle(dt);
            foreach (var p in tries) { p.Value.Left -= dt; p.Value.Rest -= dt; }
            if ((lookIn -= dt) > 0 || game.Infected.Count == 0) return;
            lookIn = 0.08f;
            for (int i = 0; i < game.Infected.Count; i++)       // 道を調べるのは1回に1体だけ。追っていない個体は飛ばす
            {
                var a = game.Infected[turn++ % game.Infected.Count];
                if (a.Mind.State != InfectedState.Chase && !tries.ContainsKey(a)) continue;
                Consider(a); break;
            }
        }

        void Consider(InfectedActor a)
        {
            tries.TryGetValue(a, out var t);
            if (a.Mind.State == InfectedState.Dead) { a.Barrier = null; tries.Remove(a); return; }
            if (t != null && a.Barrier != null)
            {
                if (a.Mind.State == InfectedState.Chase && !t.Door.Open && t.Left > 0) return;
                a.Barrier = null;
                if (t.Left <= 0) { a.Mind.Awareness = 0.4f; t.Rest = 30; }              // あきらめて、辺りをうろつく
                return;
            }
            if (a.Mind.State != InfectedState.Chase || t != null && t.Rest > 0) return;
            Vector3 from = a.transform.position, to = game.Player.transform.position;
            if ((to - from).sqrMagnitude > Near * Near) return;
            if (NavMesh.SamplePosition(to, out var goal, 1.2f, NavMesh.AllAreas) && NavMesh.CalculatePath(from, goal.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return;
            Door best = null; float score = float.MaxValue; Vector3 stand = default;
            foreach (var d in doors.Bound)
            {
                if (d.Open) continue; Vector3 c = d.Center; float m = Vector3.Distance(c, to); if (m > DoorNear || Mathf.Abs(c.y - 1 - to.y) > 2) continue;
                float side = Mathf.Sign(d.transform.InverseTransformPoint(from).z); Vector3 at = c + d.transform.forward * (side * 0.8f) - Vector3.up;
                if (!NavMesh.SamplePosition(at, out var h, 0.8f, NavMesh.AllAreas) || !NavMesh.CalculatePath(from, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float s = m + Vector3.Distance(from, c) * 0.6f; if (s < score) { score = s; best = d; stand = c; }
            }
            if (best == null) return;
            tries[a] = new Attempt { Door = best, Left = UnityEngine.Random.Range(40f, 70f) }; a.Barrier = stand;
        }

        void OnPounded(InfectedActor a)
        {
            if (!tries.TryGetValue(a, out var t) || t.Door == null || t.Door.Open) return;
            if (!holds.TryGetValue(t.Door, out var h)) holds[t.Door] = h = new DoorHold();
            var leaf = Leaf(t.Door); if (leaf != null) shaken[leaf] = 0.35f;
            bool burst = h.Blow(dice.NextDouble());
            foreach (var i in game.Infected) if (i != a) i.Hear(t.Door.Center, Noise);         // 音がほかの感染者を呼ぶ
            Beaten?.Invoke(t.Door, Mathf.Clamp01(h.Left / 100));
            if (!burst) return;
            holds.Remove(t.Door); if (leaf != null) { shaken.Remove(leaf); leaf.localRotation = Quaternion.identity; }
            doors.Burst(t.Door, a.transform.position); Burst?.Invoke(t.Door);
        }

        static Transform Leaf(Door d) { foreach (var c in d.GetComponentsInChildren<BoxCollider>()) if (c.transform != d.transform) return c.transform; return null; }

        /// <summary>叩かれた戸板が、枠の中でがたつく。</summary>
        void Settle(float dt)
        {
            if (shaken.Count == 0) return; still.Clear(); still.AddRange(shaken.Keys);
            foreach (var l in still)
            {
                float left = shaken[l] - dt; var d = l != null ? l.GetComponentInParent<Door>() : null;
                if (d == null || d.Open || d.Moving) { shaken.Remove(l); continue; }
                l.localRotation = left <= 0 ? Quaternion.identity : Quaternion.Euler(0, Mathf.Sin(left * 70) * 2.2f * (left / 0.35f), 0);
                if (left <= 0) shaken.Remove(l); else shaken[l] = left;
            }
        }
    }
}
