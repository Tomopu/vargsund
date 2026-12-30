using System;
using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>寝床や火のそばで眠り、置き手紙を読む。眠る間は時計と体だけが早く進み、感染者は普段どおり動く。</summary>
    public sealed class Rest
    {
        const float Hand = 2.2f;
        readonly WorldRun run; readonly GameSession game; readonly System.Random dice = new System.Random();
        readonly List<WorldMarker> beds = new List<WorldMarker>(); readonly List<(Vector3 at, Letter letter)> notes = new List<(Vector3, Letter)>();
        float slept, hourIn;

        public bool Asleep => run.Camp.Doing.Key == "offer.rest";
        /// <summary>まぶたの閉じ具合 0〜1。画面はこの分だけ黒くする。</summary>
        public float Eyelids { get; private set; }
        /// <summary>今読んでいる紙。閉じる時は Close を呼ぶ。</summary>
        public Letter Reading { get; private set; }
        public event Action<Letter> Opened;
        public event Action Closed;
        /// <summary>紙の地図を広げた。自分の位置は教えない。</summary>
        public event Action MapOpened;
        public void OpenMap() { if (game.Life != null && game.Life.Pack.CountOf("map") > 0) MapOpened?.Invoke(); }
        public event Action<string> Told;

        public Rest(WorldRun run)
        {
            this.run = run; game = run.Game; var count = new Dictionary<string, int>();
            var papers = new List<WorldMarker>();
            foreach (var m in WorldMarker.All) if (m.type == MarkerType.Shelter && m.kind != "tower") beds.Add(m); else if (m.type == MarkerType.Note) papers.Add(m);
            papers.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            foreach (var m in papers)
            {
                count.TryGetValue(m.site ?? "", out int n); count[m.site ?? ""] = n + 1;
                var l = Letters.At(m.site, n); if (l != null) notes.Add((m.transform.position, l));
            }
            game.Hurt += Close; game.Died += _ => Close();
        }

        public IReadOnlyList<WorldMarker> Beds => beds;
        public IReadOnlyList<(Vector3 at, Letter letter)> Notes => notes;
        Vector3 Feet => game.Player.transform.position;

        /// <summary>手の届く紙。見ている向きにある物だけ。</summary>
        public Offer Paper(Ray look, out Action act, float facing = 0.55f)
        {
            act = null; if (game.Life == null || run.Camp.Doing.Busy) return default;
            foreach (var n in notes)
            {
                Vector3 to = n.at - game.Player.View.position; if (to.magnitude > Hand || Vector3.Dot(look.direction, to.normalized) < (game.Life.Read.Contains(n.letter.Id) ? Mathf.Max(0.55f, facing) : to.magnitude < 0.9f ? 0.3f : 0.55f)) continue;      // まだ読んでいない紙は、そばの品物に隠れないようにする
                var l = n.letter; act = () => Open(l); return new Offer { Key = "offer.read", Icon = "read", Enabled = true };
            }
            return default;
        }

        public Offer Bed(out Action act)
        {
            act = null; if (game.Life == null || run.Camp.Doing.Busy || game.Player.PlanarSpeed > 0.3f) return default;
            bool found = run.Camp.NearFire(Feet);
            if (!found) foreach (var b in beds) if ((b.transform.position - Feet).sqrMagnitude < Hand * Hand) { found = true; break; }
            if (!found) return default;
            act = Lie; return new Offer { Key = "offer.rest", Icon = "rest", Enabled = true };
        }

        public void Open(Letter l) { Reading = l; if (game.Life != null && !game.Life.Read.Contains(l.Id)) game.Life.Read.Add(l.Id); Opened?.Invoke(l); }
        public void Close() { if (Reading == null) return; Reading = null; Closed?.Invoke(); }

        bool Hunted() { foreach (var i in game.Infected) if ((i.Mind.State == InfectedState.Chase || i.Mind.State == InfectedState.Attack || i.Mind.State == InfectedState.Suspicious) && Vector3.Distance(i.transform.position, Feet) < 45) return true; return false; }
        bool Roof() { var w = WorldEnvironment.Instance; return w != null && w.Sample(Feet).indoor; }
        bool Shut() { foreach (var d in run.Entries.Bound) if (d.Open && Vector3.Distance(d.Center, Feet) < 8) return false; return true; }

        void Lie()
        {
            string no = Sleep.Refuses(game.Life.Body, Hunted()); if (no != null) { Told?.Invoke(no); return; }
            slept = 0; hourIn = 1; run.Camp.Doing.Begin("offer.rest", "rest", Sleep.Seconds, () => { Told?.Invoke("tell.rested"); game.Save(); });
        }

        void Wake(string why) { run.Camp.Doing.Cancel(); Told?.Invoke(why); game.Save(); }

        public void Tick(float dt)
        {
            bool asleep = Asleep; Eyelids = Mathf.MoveTowards(Eyelids, asleep ? 1 : 0, dt / (asleep ? 1.6f : 0.7f));
            if (!asleep || game.Life == null) return;
            float hours = dt * Sleep.Hours / Sleep.Seconds, seconds = hours * game.DayMinutes * 60 / 24;
            var life = game.Life; var around = game.Climate(Feet); around.Insulation = life.Pack.Insulation; around.Resting = around.Sleeping = true;
            life.ClockHours = (life.ClockHours + hours) % 24; life.Body.Tick(seconds, around); run.Camp.Burn(seconds); slept += hours;
            if (life.Body.Dead) { run.Camp.Doing.Cancel(); return; }        // 記録は次の Game.Tick が付ける
            string bad = Sleep.Refuses(life.Body, Hunted()); if (bad != null) { Wake(bad == "tell.rest_hunted" ? "tell.woken" : bad); return; }
            if ((hourIn -= hours) > 0) return; hourIn += 1;
            if (dice.NextDouble() >= Sleep.Disturbed(Roof(), Shut(), game.Night)) return;
            InfectedActor close = null; float best = 90;
            foreach (var i in game.Infected) { float d = Vector3.Distance(i.transform.position, Feet); if (i.Mind.State != InfectedState.Dead && d < best) { best = d; close = i; } }
            if (close == null) return; close.Hear(Feet + Vector3.up, 900); Wake("tell.woken");
        }
    }
}
