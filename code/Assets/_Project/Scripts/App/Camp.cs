using System;
using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>「調べる」で今できること1つ。画面はこれだけを見て札を出す。</summary>
    public struct Offer
    {
        public string Key, Name, Icon; public bool Enabled;
        public bool Any => Key != null;
        public string Text => Key == null ? "" : string.Format(Words.Get(Key), Name ?? "");
    }

    /// <summary>持ち物の画面から、品物を選んで行う特別な行動。</summary>
    public struct ItemAction { public string Key, Icon, Why; public bool Enabled; public Action Do; }       // Why はできない理由（tell.*）。無ければ空

    /// <summary>たき火、水場、釣り。時間のかかる行動は Doing が持つ。</summary>
    public sealed class Camp
    {
        const float Hand = 2.1f, FlaskFull = 3;
        readonly WorldRun run; readonly GameSession game; readonly List<WorldMarker> wells = new List<WorldMarker>();
        readonly Dictionary<Fire, Campfire> shown = new Dictionary<Fire, Campfire>();
        readonly System.Random dice = new System.Random();
        GameObject prefab; float crackle;

        public readonly LongAct Doing = new LongAct();
        public event Action<string> Told;            // うまくいかなかった理由（tell.*）
        public event Action<string, Vector3> Sounded;   // 音の名前と場所

        public Camp(WorldRun run)
        {
            this.run = run; game = run.Game; prefab = Resources.Load<GameObject>("Campfire");
            foreach (var m in WorldMarker.All) if (m.type == MarkerType.Water && m.kind == "well") wells.Add(m);
            game.Hurt += Doing.Cancel; game.Died += _ => Doing.Cancel();
        }

        Life Life => game.Life;
        Inventory Pack => game.Life.Pack;
        Vector3 Feet => game.Player.transform.position;

        // ---- 火 ----
        public void Reset()
        {
            Doing.Cancel();
            foreach (var c in shown.Values) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            shown.Clear();
            foreach (var f in Life.Fires) Show(f);
        }

        void Show(Fire f)
        {
            var o = prefab != null ? UnityEngine.Object.Instantiate(prefab) : new GameObject("Campfire");
            o.transform.SetParent(run.transform, false); o.transform.position = new Vector3(f.X, f.Y, f.Z); o.transform.rotation = Quaternion.Euler(0, Mathf.Repeat(f.X * 57 + f.Z * 31, 360), 0);
            var c = o.GetComponent<Campfire>(); if (c == null) c = o.AddComponent<Campfire>();
            shown[f] = c; c.Fuel = f.Share; if (f.Lit) c.Light();
        }

        public bool NearFire(Vector3 p) { if (Life == null) return false; foreach (var f in Life.Fires) if (f.Lit && Flat(p, f) < Fire.Warmth && Mathf.Abs(p.y - f.Y) < 2) return true; return false; }
        static float Flat(Vector3 p, Fire f) => new Vector2(p.x - f.X, p.z - f.Z).magnitude;
        public int Lit { get { int n = 0; foreach (var f in Life.Fires) if (f.Lit) n++; return n; } }

        public Fire Closest(float reach)
        {
            Fire best = null; float d = reach;
            foreach (var f in Life.Fires) { float m = Flat(Feet, f); if (m < d && Mathf.Abs(Feet.y - f.Y) < 1.5f) { d = m; best = f; } }
            return best;
        }

        bool Roof(Vector3 p) { var w = WorldEnvironment.Instance; return w != null && w.Sample(p).indoor; }
        float Rain => WorldEnvironment.Instance != null ? WorldEnvironment.Instance.RainAmount : 0;

        void StartFire(Fire old)
        {
            bool roof = Roof(Feet); var why = Fire.Check(Pack, Rain, roof, old == null || old.Left <= 0);
            if (why != Fire.Trouble.None) { Told?.Invoke(why == Fire.Trouble.TooWet ? "tell.too_wet" : why == Fire.Trouble.NoMatches ? "tell.no_matches" : "offer.fire_add"); return; }
            Vector3 at = Feet + game.Player.transform.forward * 1.1f;
            if (old == null)
            {
                if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var h, 2.6f, WorldLink.Walls, QueryTriggerInteraction.Ignore) && h.normal.y > 0.8f) at = h.point; else at = Feet;
                var w = WorldEnvironment.Instance; if (w != null && w.Sample(at).waterDepth > 0.02f) { Told?.Invoke("tell.too_wet"); return; }
            }
            Sounded?.Invoke("obj_match", at);
            Doing.Begin("act.fire", "fire", 4, () =>
            {
                if (!Fire.Strike(Pack, Rain, roof, Life.Body.Wetness, dice)) { Told?.Invoke("tell.fire_failed"); return; }
                var f = old;
                if (f == null) { f = new Fire { X = at.x, Y = at.y, Z = at.z }; Life.Fires.Add(f); Show(f); if (Life.Fires.Count > 12) Drop(Life.Fires[0]); }
                if (f.Left <= 0) { Pack.Take("firewood", 1); f.Feed(); }
                f.Lit = true; shown[f].Fuel = f.Share; shown[f].Light(); game.Save();
            });
        }

        void Drop(Fire f) { if (shown.TryGetValue(f, out var c) && c != null) UnityEngine.Object.Destroy(c.gameObject); shown.Remove(f); Life.Fires.Remove(f); }

        // ---- 水 ----
        /// <summary>0 無し、1 井戸（安全）、2 川か湖（煮沸がいる）、3 海（飲めない）。</summary>
        int WaterNear(out Vector3 at)
        {
            at = Feet;
            foreach (var m in wells) if ((m.transform.position - Feet).sqrMagnitude < 4) { at = m.transform.position; return 1; }
            var w = WorldEnvironment.Instance; if (w == null) return 0;
            Vector3 f = game.Player.transform.forward;
            for (int i = 0; i < 4; i++)
            {
                var p = Feet + f * (0.3f + i * 0.7f); var e = w.Sample(p);
                if (e.water == WaterKind.None || e.waterDepth < 0.05f || Mathf.Abs(p.y - (p.y + e.submerged)) > 1.4f) continue;
                at = p; return e.water == WaterKind.Sea ? 3 : 2;
            }
            return 0;
        }

        ItemStack Flask(Func<ItemStack, bool> want) { foreach (var i in Pack.Items) if (i.Id == "flask" && want(i)) return i; return null; }

        /// <summary>今いちばん役に立つ行動を1つ選ぶ。</summary>
        public Offer Look(out Action act)
        {
            act = null; if (Life == null || Doing.Busy) return default;
            var fire = Closest(Hand);
            if (fire != null)
            {
                if (fire.Lit)
                {
                    var foul = Flask(i => i.Untreated && i.Loaded > 0);
                    if (foul != null) { act = () => Doing.Begin("offer.boil", "boil", 8, () => { foul.Untreated = false; }); return Give("offer.boil", "boil"); }
                    foreach (var i in Pack.Items)
                    {
                        string done = Fire.Cooked(i.Id); if (done == null || i.Spoiled) continue; var raw = i;
                        act = () => Doing.Begin("offer.cook", "cook", 9, () => { if (Pack.Take(raw.Id, 1) == 1) Gain(done); }); return Give("offer.cook", "cook", raw.Type.Name);
                    }
                    if (Pack.CountOf("firewood") > 0 && fire.Left < Fire.Most - Fire.PerWood * 0.5f) { act = () => Doing.Begin("offer.fire_add", "fire", 1.2f, () => { if (Pack.Take("firewood", 1) == 1) { fire.Feed(); shown[fire].Fuel = fire.Share; } }); return Give("offer.fire_add", "fire"); }
                }
                else if (Pack.CountOf("firewood") > 0 || fire.Left > 0) { act = () => StartFire(fire); return Give("offer.fire_relight", "fire", null, Pack.CountOf("matches") > 0); }
            }
            int water = WaterNear(out var at);
            if (water == 0) return default;
            if (water != 3)
            {
                var flask = Flask(i => i.Loaded < FlaskFull);
                if (flask != null) { act = () => { Sounded?.Invoke("water_scoop", at); Doing.Begin("offer.fill", "fill", 2.6f, () => { flask.Untreated = water == 2 || flask.Untreated && flask.Loaded > 0; flask.Loaded = (int)FlaskFull; }); }; return Give("offer.fill", "fill"); }
            }
            if (water != 1 && Pack.CountOf("fishing_line") > 0 && game.Player.PlanarSpeed < 0.3f)
            { act = () => Doing.Begin("offer.fish", "fish", Fishing.Seconds(dice), () => { if (dice.NextDouble() < Fishing.Chance(Life.ClockHours, Wind, water == 3)) Gain("raw_fish"); else Told?.Invoke("tell.no_bite"); }); return Give("offer.fish", "fish"); }
            if (water != 3 && Life.Body.Water < 92) { act = () => { Sounded?.Invoke("water_hands", at); Doing.Begin("offer.drink", "fill", 2.4f, () => { Life.Body.Drink(26, water == 1, (float)dice.NextDouble()); Sounded?.Invoke("body_drink", at); }); }; return Give("offer.drink", "fill"); }
            return default;
        }

        float Wind => WorldEnvironment.Instance != null ? Mathf.Clamp01(WorldEnvironment.Instance.WindSpeed / 14) : 0;
        static Offer Give(string key, string icon, string name = null, bool on = true) => new Offer { Key = key, Icon = icon, Name = name, Enabled = on };

        /// <summary>手に入れる。入らなければ足もとに置く。</summary>
        void Gain(string id) => Gain(new ItemStack { Id = id, Count = 1, Condition = 1 });
        public void Gain(ItemStack s) { Pack.Add(s); if (s.Count > 0) { run.Loot.Lay(s, Feet + game.Player.transform.forward * 0.6f); Told?.Invoke("tell.pack_full"); } }

        public List<ItemAction> Actions(ItemStack s)
        {
            var l = new List<ItemAction>(); if (Life == null || s == null) return l;
            if (s.Type.Kind == ItemKind.Sight) { var to = Pack.Held != null && Pack.Held.Type.Rail ? Pack.Held : Pack.Back != null && Pack.Back.Type.Rail ? Pack.Back : null; l.Add(new ItemAction { Key = "act.mount", Icon = "aim", Enabled = to != null, Do = () => { if (Pack.Mount(s, to)) Sounded?.Invoke("sight_mount", Feet); else Told?.Invoke("tell.pack_full"); } }); }
            if (s.Type.Kind == ItemKind.Gun && !string.IsNullOrEmpty(s.Sight)) l.Add(new ItemAction { Key = "act.unmount", Icon = "aim", Enabled = true, Do = () => { if (Pack.Unmount(s)) Sounded?.Invoke("sight_mount", Feet); else Told?.Invoke("tell.pack_full"); } });
            if (s.Id == "map") l.Add(new ItemAction { Key = "act.map", Icon = "map", Enabled = true, Do = () => run.Rest.OpenMap() });
            if (s.Id == "firewood") l.Add(new ItemAction { Key = "act.fire", Icon = "fire", Enabled = !Doing.Busy && Fire.Check(Pack, Rain, Roof(Feet)) == Fire.Trouble.None, Do = () => StartFire(null) });
            if (s.Id == "flask" && s.Untreated && s.Loaded > 0) l.Add(new ItemAction { Key = "act.purify", Icon = "fill", Enabled = !Doing.Busy && Pack.CountOf("water_tablet") > 0, Do = () => Doing.Begin("act.purify", "fill", 2, () => { if (Pack.Take("water_tablet", 1) == 1) s.Untreated = false; }) });
            run.Workshop.Repairs(s, l); return l;
        }

        /// <summary>眠っている間、火も同じだけ燃え進む。</summary>
        public void Burn(float seconds)
        {
            foreach (var f in Life.Fires)
            {
                if (!f.Lit) continue; f.Tick(seconds, Rain, Roof(new Vector3(f.X, f.Y + 0.3f, f.Z)));
                if (shown.TryGetValue(f, out var c) && c != null) { c.Fuel = f.Share; if (!f.Lit) { c.Die(); Sounded?.Invoke("fire_out", new Vector3(f.X, f.Y, f.Z)); } }
            }
        }

        /// <summary>ほかの仕組みの知らせも、同じ場所に出す。</summary>
        public void Tell(string key) => Told?.Invoke(key);

        public void Tick(float dt)
        {
            if (Life == null) return;
            const Act stop = Act.Attack | Act.Aim | Act.Reload | Act.Vault;
            if (Doing.Busy && (game.Player.PlanarSpeed > 0.9f || (run.Frame.Pressed & stop) != 0 || Life.Body.Dead)) Doing.Cancel();
            Doing.Tick(dt); if (Life == null) return;
            bool any = false;
            foreach (var f in Life.Fires)
            {
                bool was = f.Lit; if (!was) continue; var p = new Vector3(f.X, f.Y, f.Z);
                f.Tick(dt, Rain, Roof(p + Vector3.up * 0.3f)); any = true;
                if (shown.TryGetValue(f, out var c) && c != null) { c.Fuel = f.Share; if (!f.Lit) { c.Die(); Sounded?.Invoke("fire_out", new Vector3(f.X, f.Y, f.Z)); } }
            }
            // 火の音と煙は、近くの感染者の気を引く
            if (any && (crackle -= dt) <= 0) { crackle = 5; foreach (var f in Life.Fires) if (f.Lit) foreach (var i in game.Infected) i.Hear(new Vector3(f.X, f.Y + 0.5f, f.Z), 13); }
        }

        /// <summary>いちばん近い、燃えている火。音の場所に使う。</summary>
        public bool Burning(Vector3 from, out Vector3 at, out float share)
        {
            at = default; share = 0; float best = 26; if (Life == null) return false;
            foreach (var f in Life.Fires) { if (!f.Lit) continue; float d = Flat(from, f); if (d < best) { best = d; at = new Vector3(f.X, f.Y, f.Z); share = f.Share; } }
            return best < 26;
        }
    }
}
