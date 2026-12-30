using System;
using System.Collections.Generic;
using UnityEngine;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>扉を「調べる」で開け閉めし、今の生存者の記録に残す。物音は感染者にも聞こえる。</summary>
    public sealed class Doors
    {
        const float Reach = 1.9f, Heard = 9;
        readonly GameSession game;
        readonly Dictionary<int, bool> first = new Dictionary<int, bool>();     // 世界を作った時の状態。違う扉だけを記録する
        readonly Dictionary<int, bool> locks = new Dictionary<int, bool>();
        readonly List<Door> bound = new List<Door>();

        public event Action<Door> Moved;
        public event Action<Door> Refused;          // 鍵が掛かっている、または戸口がふさがっている

        public Doors(GameSession game)
        {
            this.game = game;
            foreach (var d in Door.All) { first[d.Id] = d.Open; locks[d.Id] = d.Locked; d.Moved += OnMoved; bound.Add(d); }
        }

        public void Release() { foreach (var d in bound) if (d != null) d.Moved -= OnMoved; bound.Clear(); }

        void OnMoved(Door d)
        {
            var changed = game.Life?.Doors; if (changed == null) return;
            if (d.Open == first[d.Id]) changed.Remove(d.Id); else if (!changed.Contains(d.Id)) changed.Add(d.Id);
            foreach (var i in game.Infected) i.Hear(d.Center, Heard);
            Moved?.Invoke(d);
        }

        /// <summary>生存者が替わった時、続きを開いた時に、扉を記録どおりへ戻す。</summary>
        public void Restore() { foreach (var d in bound) { bool broken = IsBroken(d); d.SetBroken(broken); d.Restore(broken || first[d.Id] ^ game.Life.Doors.Contains(d.Id), locks[d.Id] && !broken); } }

        public bool IsBroken(Door d) => game.Life != null && game.Life.Broken.Contains(d.Id);
        /// <summary>感染者に破られる。叩いた側から奥へ開き、もう閉まらない。</summary>
        public void Burst(Door d, Vector3 from) { if (game.Life == null) return; if (!IsBroken(d)) game.Life.Broken.Add(d.Id); d.Locked = false; if (!d.Open) d.Toggle(from); d.SetBroken(true); }
        public IReadOnlyList<Door> Bound => bound;

        /// <summary>手が届き、いちばん正面にある扉。開いた扉は戸口の中央で探す。</summary>
        public Door Reachable(Ray look)
        {
            Door best = null; float score = 0.6f; Vector3 eye = game.Player.View.position;
            foreach (var d in bound)
            {
                Vector3 to = d.Center - eye; to.y *= 0.3f; float m = to.magnitude;        // 目線が少し上や下でもよい
                if (m > Reach) continue;
                Vector3 f = look.direction; f.y *= 0.3f; float s = m < 0.4f ? 1 : Vector3.Dot(f.normalized, to / m);
                if (s > score) { score = s; best = d; }
            }
            return best;
        }

        public void Use(Door d)
        {
            Vector3 from = game.Player.transform.position; bool was = d.Open;
            if (was && IsBroken(d)) { Refused?.Invoke(d); return; }
            if (!was && !d.CanOpen(from)) { Refused?.Invoke(d); return; }
            d.Toggle(from);
            if (d.Open == was && !d.Moving) Refused?.Invoke(d);
        }
    }
}
