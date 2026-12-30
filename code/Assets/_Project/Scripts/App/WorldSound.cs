using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>ゲームの出来事と場所の様子を音にする。遊びの結果は変えない。鳴らし方の決まりは docs/AUDIO.md。</summary>
    public sealed class WorldSound : MonoBehaviour
    {
        const DayPart Light = DayPart.Dawn | DayPart.Day | DayPart.Dusk;

        sealed class Bed { public AudioSource source; public SoundBank.Sound sound; public float target, drift; }

        WorldRun run; GameSession game; SoundBoard board; AmbienceDirector calls; AudioLowPassFilter muffle; SeaSound sea; public SeaSound Waves => sea;
        readonly Dictionary<string, Bed> beds = new Dictionary<string, Bed>();
        readonly Dictionary<InfectedActor, float> idle = new Dictionary<InfectedActor, float>();
        readonly List<Call> now = new List<Call>();
        readonly List<InfectedActor> actors = new List<InfectedActor>();
        float coughIn = 6, shiverIn = 3; bool reloading; Survivor heard;
        public SoundBoard Board => board;
        /// <summary>危険を知らせる音がした。種類（infected / door）、場所、近さによる強さ 0〜1。音の向きを画面に出す設定で使う。</summary>
        public event System.Action<string, Vector3, float> Heard;
        void Tell(string kind, Vector3 at, float reach) { float near = 1 - Vector3.Distance(at, Feet) / reach; if (near > 0) Heard?.Invoke(kind, at, Mathf.Clamp01(near)); }

        public void Bind(WorldRun r, SoundBank bank)
        {
            run = r; game = r.Game;
            board = gameObject.AddComponent<SoundBoard>(); board.Bank = bank; sea = gameObject.AddComponent<SeaSound>();
            calls = new AmbienceDirector(Callers(bank), System.Environment.TickCount);
            game.Player.Stepped += OnStep; game.Player.Landed += OnLand;
            game.Staged += OnStaged; game.Fired += OnFired; game.Impact += OnImpact; game.Hurt += OnHurt; game.Died += OnDied; game.Joined += OnJoined;
            game.Using.Began += OnUse; game.Using.Ended += OnUsed; run.Loot.Picked += OnPicked; run.Loot.Worn += OnWorn; run.Entries.Moved += OnDoor; run.Entries.Refused += OnStuck; run.Camp.Sounded += OnCamp; run.Siege.Beaten += OnBeaten; run.Siege.Burst += OnBurst; run.Rest.Opened += OnPaper; run.Camp.Doing.Ended += OnDone; run.Camp.Doing.Began += OnBegun; run.Lamp.Switched += OnLamp; game.Player.Vaulted += OnVault; game.Player.Jumped += OnJump;
            foreach (var a in game.Infected) OnJoined(a);
            Birds.Flew += OnFlew;
        }

        void OnDestroy()
        {
            Birds.Flew -= OnFlew; if (sky != null) sky.Lightning -= OnLightning;
            if (game == null) return;
            game.Player.Stepped -= OnStep; game.Player.Landed -= OnLand;
            game.Staged -= OnStaged; game.Fired -= OnFired; game.Impact -= OnImpact; game.Hurt -= OnHurt; game.Died -= OnDied; game.Joined -= OnJoined;
            game.Using.Began -= OnUse; game.Using.Ended -= OnUsed; run.Loot.Picked -= OnPicked; run.Loot.Worn -= OnWorn; run.Entries.Moved -= OnDoor; run.Entries.Refused -= OnStuck; run.Camp.Sounded -= OnCamp; run.Siege.Beaten -= OnBeaten; run.Siege.Burst -= OnBurst; run.Rest.Opened -= OnPaper; run.Camp.Doing.Ended -= OnDone; run.Camp.Doing.Began -= OnBegun; run.Lamp.Switched -= OnLamp; game.Player.Vaulted -= OnVault; game.Player.Jumped -= OnJump;
            if (heard != null) heard.Vomited -= OnVomit;
        }

        static List<Caller> Callers(SoundBank bank)
        {
            var l = new List<Caller>();
            void Add(string id, DayPart when, Place where, float a, float b, float near, float far, int replies = 0)
            { var s = bank.Get(id); if (s != null) l.Add(new Caller { Id = id, Clips = s.clips.Length, When = when, Where = where, MinGap = a, MaxGap = b, MinDistance = near, MaxDistance = far, MaxReplies = replies }); }
            Add("call_chaffinch", Light, Place.Forest, 14, 70, 14, 55, 3); Add("call_warbler", Light, Place.Forest | Place.Meadow, 18, 90, 14, 50, 3);
            Add("call_tit", Light, Place.Forest, 12, 60, 8, 35, 2); Add("call_goldcrest", Light, Place.Forest, 25, 100, 8, 28, 1);
            Add("call_thrush_far", DayPart.Dawn | DayPart.Dusk, Place.Forest, 20, 90, 45, 90, 2); Add("call_woodpecker", Light, Place.Forest, 40, 160, 25, 80, 2);
            Add("call_crow", Light, Place.Forest | Place.Meadow | Place.Shore, 35, 150, 30, 100, 2); Add("call_gull", Light, Place.Shore, 10, 60, 20, 90, 3);
            Add("call_oystercatcher", Light, Place.Shore, 25, 110, 20, 70, 2); Add("call_curlew_far", DayPart.Dawn | DayPart.Dusk, Place.Shore | Place.Meadow, 40, 170, 60, 110, 1);
            Add("call_owl_far", DayPart.Night, Place.Forest | Place.Meadow, 30, 140, 60, 120, 2); Add("call_owl_short", DayPart.Night, Place.Forest, 45, 170, 18, 50, 1);
            Add("call_fox_far", DayPart.Night, Place.Forest | Place.Meadow, 90, 320, 60, 120); Add("call_deer_far", DayPart.Night, Place.Forest, 110, 360, 60, 120);
            Add("call_cricket", DayPart.Night, Place.Meadow, 10, 45, 4, 16, 2); Add("call_twig", DayPart.Night, Place.Forest, 40, 180, 12, 40); Add("call_wings", Light | DayPart.Night, Place.Forest, 70, 260, 6, 25);
            return l;
        }

        // ---- 自分 ----
        Vector3 Feet => game.Player.transform.position;
        Vector3 Chest => Feet + Vector3.up * 1.3f;

        string Ground()
        {
            var w = WorldEnvironment.Instance;
            if (w == null) return "dirt";
            var e = w.Sample(Feet);
            if (e.submerged > 0.03f) return "water";
            if (e.indoor) return "wood";
            if (PlaceAt(Feet) == Place.Shore) return "gravel";
            return w.data != null && (w.data.Grass(Feet.x, Feet.z) & 31) > 6 ? "grass" : "dirt";
        }

        static Place PlaceAt(Vector3 p)
        {
            var w = WorldEnvironment.Instance;
            if (w == null || w.data == null) return Place.Meadow;
            if (w.Sample(p).indoor) return Place.Indoors;
            if (p.y < 3.2f && (Sea(w, p, 28) || Sea(w, p, 14))) return Place.Shore;
            return w.data.Grass(p.x, p.z) >> 5 == 1 ? Place.Forest : Place.Meadow;
        }

        static bool Sea(WorldEnvironment w, Vector3 p, float r)
        { for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; if (w.data.Water(p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r, out _) == (int)WaterKind.Sea) return true; } return false; }

        void OnStep()
        {
            bool fast = game.Player.Sprinting, low = game.Player.Crouching;
            board.Play("foot_" + Ground() + (fast ? "_run" : "_walk"), Feet, 3, low ? 0.5f : 1);
            if (game.Life == null) return;
            var g = GearNoise.Step(game.Life.Pack, fast, low); string way = fast ? "_run" : "_walk";
            float boost = fast ? 1 : 2.2f;            // GearNoise は走りを 1 とした値なので、歩き専用の録音に合わせて戻す
            board.Play("gear_cloth" + way, Chest, 1, Mathf.Clamp01(g.Cloth * boost));
            board.Play("gear_rattle" + way, Chest, 1, Mathf.Clamp01(g.Rattle * boost));
            board.Play("gear_strap" + way, Chest, 1, Mathf.Clamp01(g.Straps * boost));
            if (g.Heavy) board.Play("gear_heavy" + way, Chest, 1, low ? 0.4f : 0.8f);
        }

        void OnLand(float metres) { if (metres > 0.8f) board.Play("foot_" + Ground() + "_run", Feet, 3, Mathf.Clamp(metres / 3, 0.6f, 1)); }

        static string Voice(string gun) => gun switch { "pistol" => "pistol9", "rifle" => "rifle308", _ => gun };
        string tail; float tailIn;
        bool Has(string id) => board.Bank != null && board.Bank.Get(id) is { } s && s.clips.Length > 0;

        /// <summary>自分の銃声。左右の広がりを残すため、ほぼ平面で鳴らす。連射は1発ごとの頭だけを重ね、撃ち終わりに反響を1回鳴らす。</summary>
        void Shot(ItemType gun, bool inside)
        {
            string v = Voice(gun.Id), id = "wpn_" + v + "_shot", family = gun.AmmoId == "shell_12" ? "shotgun" : gun.Size > 2 && gun.Id != "smg" ? "rifle" : "pistol";
            if (inside && Has("wpn_indoor_" + family)) id = "wpn_indoor_" + family;
            else if (gun.Action == GunAction.Auto && Has("wpn_" + v + "_auto")) { id = "wpn_" + v + "_auto"; tail = "wpn_" + v + "_tail"; tailIn = gun.Interval * 1.5f; }
            if (!Has(id)) id = family == "pistol" ? "wpn_pistol_shot" : "wpn_rifle_shot";
            var a = board.Play(id, Chest, 9, id.EndsWith("_auto") ? 0.85f : 1); if (a != null) a.spatialBlend = 0.12f;      // 連射は重なって大きくなる分だけ下げる
        }

        void Echo(float dt) { if (tail == null || (tailIn -= dt) > 0) return; if (Has(tail)) { var a = board.Play(tail, Chest, 9, 0.85f, -1, board.Bank.Get(tail.Replace("_tail", "_auto"))?.last ?? -1); if (a != null) a.spatialBlend = 0.12f; } tail = null; }

        void OnFired(TriggerResult r)
        {
            var held = game.Life?.Pack.Held;
            if (r == TriggerResult.Shot)
            {
                var w = WorldEnvironment.Instance; bool inside = w != null && w.Sample(Feet).indoor;
                Shot(held.Type, inside);
                if (held.Type.ByHand && held.Type.Action != GunAction.Pump && held.Loaded > 0) { string v = Voice(held.Id); Later("wpn_" + v + "_bolt_open", 0.31f); Later("wpn_" + v + "_bolt_close", 0.50f); } else if (held.Type.Action == GunAction.Pump && held.Loaded > 0) Later("wpn_pump", 0.42f);
                calls.Startle(held.Type.Noise); Birds.Startle(Feet, held.Type.Noise);
            }
            else if (r == TriggerResult.DryFire) board.Play(held != null && held.Type.Size > 2 && Has("wpn_dry_fire_long") ? "wpn_dry_fire_long" : "wpn_dry_fire", Chest, 5);
            else if (held != null && Random.value < 0.6f) Try("body_m_effort", Chest, 4, 0.7f);
            if (r == TriggerResult.Swing) board.Play(held != null && held.Id == "bat" ? "wpn_bat_swing" : "wpn_axe_swing", Chest, 5, held == null ? 0.5f : 1);
        }

        void OnImpact(RaycastHit h)
        {
            var held = game.Life?.Pack.Held; if (held != null && held.Type.Kind == ItemKind.Gun) return;
            bool flesh = h.collider.GetComponent<HitZone>() != null, bat = held == null || held.Id == "bat";
            board.Play(flesh ? (bat ? "wpn_bat_hit_body" : "wpn_axe_hit_body") : "wpn_axe_hit_wood", h.point, 6, held == null ? 0.6f : 1);
        }

        void OnHurt() { board.Play("body_cloth_tear", Chest, 6, 0.8f); Try("body_m_hurt", Chest, 8, 1); }
        void OnDied(LifeRecord _) => Try("body_m_death", Chest, 9, 1);
        void Try(string id, Vector3 at, int rank, float volume) { if (board.Bank.Get(id) != null) board.Play(id, at, rank, volume); }
        // ---- 食べる・飲む・手当て ----
        AudioSource mouth; AudioClip mouthClip; string biting, last; float biteIn;

        /// <summary>開ける→口にする（繰り返し）→片付ける。録音が通しで1本の物は、それだけを鳴らす。</summary>
        void OnUse(ItemStack s)
        {
            string id = s.Type.UseSound; biting = last = null;
            if (id == "drink_can" || s.Type.Kind == ItemKind.Medicine) { Mouth(id == "drink_can" ? "drink_can_full" : id); return; }
            biting = id.StartsWith("drink_") ? id + "_drink" : id + "_eat";
            last = board.Bank.Get(id + "_end") != null ? id + "_end" : id == "eat_crunch" || s.Id == "chocolate" ? "eat_end_wrapper" : "eat_end_hands";
            if (s.Id == "berries") biteIn = 0;                   // 包みが無い
            else { var a = Mouth(id + "_open"); biteIn = a != null ? a.clip.length + 0.1f : 0; }
        }

        AudioSource Mouth(string id) { mouth = board.Play(id, Chest, 6); mouthClip = mouth != null ? mouth.clip : null; return mouth; }

        void Bite(float dt)
        {
            if (biting == null || !game.Using.Busy || (biteIn -= dt) > 0) return;
            if (game.Using.Left < 0.35f) return;                 // 片付ける音と重ねない
            var a = Mouth(biting); biteIn = a != null ? a.clip.length + Random.Range(0.12f, 0.35f) : 1;
        }

        void OnUsed(ItemStack s, bool done)
        {
            // 声の数には限りがあり、別の音に使い回されていることがあるので、自分の録音の時だけ止める
            if (mouth != null && mouth.clip == mouthClip && mouth.isPlaying && (!done || biting != null)) mouth.Stop();
            if (done && last != null) board.Play(last, Chest, 5);
            mouth = null; biting = last = null;
        }

        void OnPicked(ItemStack s) => board.Play(s.Id.EndsWith("_can") ? "obj_can_pick" : "obj_pickup", Chest, 5);
        /// <summary>服や鞄を身に着けた時。持ち物画面からも呼ぶ。</summary>
        public void OnWorn(ItemStack s) => board.Play(s.Type.Wears switch { Slot.Coat or Slot.Vest or Slot.Trousers => "zip_jacket_wear", Slot.Bag => "zip_buckle", _ => "obj_pickup" }, Chest, 5);
        void OnDoor(Door d) => board.Play(d.Open ? "obj_door_open" : "obj_door_close", d.Center, 6);
        /// <summary>鳥が飛び立つ音。自分が驚かせた時は、近くの感染者もその方を気にする。</summary>
        void OnFlew(Vector3 at, string kind)
        {
            if (game.Life == null || game.Night) return; float d = Vector3.Distance(at, Feet); if (d > 110) return;
            board.Play("call_wings", at + Vector3.up * 2, 4, 1); board.Play(kind == "gull" ? "call_gull" : "call_crow", at + Vector3.up * 3, 4, 0.9f);
            if (d < 22) foreach (var i in game.Infected) i.Hear(at, 26);
        }
        void OnStuck(Door d) => board.Play("obj_door_locked", d.Center, 6, d.Locked ? 1 : 0.5f);
        // 専用の録音が入るまでは、近い音で代える
        string Or(string id, string spare) => board.Bank.Get(id) != null ? id : spare;
        void OnBeaten(Door d, float left) { Tell("door", d.Center, 30); board.Play(Or("door_pound", "wpn_axe_hit_wood"), d.Center, 8, 1); if (left < 0.45f && Random.value < 0.4f) board.Play(Or("door_crack", "wpn_axe_hit_wood"), d.Center, 7, 0.8f); }
        void OnBurst(Door d) { board.Play(Or("door_burst", "obj_door_open"), d.Center, 9); Birds.Startle(d.Center, 45); }
        void OnPaper(Letter l) => board.Play("eat_end_wrapper", Chest, 4, 0.5f);
        void OnCamp(string id, Vector3 at) => board.Play(id switch { "water_scoop" or "water_hands" => Or(id, "foot_water_walk"), _ => id }, at, 5);
        void OnBegun(string key)
        {
            string id = key switch { "act.fire" => "fire_light", "offer.boil" => "boil", "offer.cook" => "cook_sizzle", "offer.fire_add" => "fire_add", "offer.fish" => "fish_cast", "offer.rest" => "sleep_in", _ => null };
            work = null; workKey = id; if (id == null || board.Bank.Get(id) == null) return;
            work = board.Play(id, Feet + game.Player.transform.forward * 0.8f + Vector3.up * 0.3f, 5); workClip = work != null ? work.clip : null;
        }
        AudioSource work; AudioClip workClip; string workKey;
        void OnDone(string key, bool ok) { if (work != null && work.clip == workClip && !ok) work.Stop(); work = null; if (!ok) return; string id = key switch { "offer.fill" => "drink_flask_end", "offer.fish" => Or("fish_pull", null), "offer.fire_add" => board.Bank.Get("fire_add") != null ? null : "foot_wood_walk", "offer.cook" or "offer.boil" => "obj_pickup", "act.purify" => "med_blister_pop", _ => null }; if (id != null) board.Play(id, Chest, 5); }
        void OnLamp(bool on) => board.Play(Or(on ? "lamp_on" : "lamp_off", "ui_tap"), Chest, 4, 0.8f);
        void OnJump() => board.Play("gear_cloth_run", Chest, 3);
        void OnVault(bool over) { board.Play("gear_cloth_run", Chest, 3); if (board.Bank.Get("vault_grab") != null) { board.Play("vault_grab", Chest, 5); Later("vault_land", 0.75f); } else board.Play(Ground() == "wood" ? "foot_wood_run" : "foot_dirt_run", Feet, 3, 0.9f); }
        void OnVomit() => board.Play("body_vomit", Chest, 6);

        readonly List<(string id, float t)> later = new List<(string, float)>();
        /// <summary>込める音。手と部品が動く時刻（GunMoves）に合わせ、段ごとに鳴らす。</summary>
        void OnStaged(int stage)
        {
            var h = game.Life?.Pack.Held; if (h == null) return; string v = "wpn_" + Voice(h.Id) + "_"; var a = h.Type.Action;
            void At(string what, float t) { if (Has(v + what)) Later(v + what, t); }
            if (a == GunAction.Break) { At("open", 0.22f); At("eject", 0.86f); At("load", 1.62f); At("load", 1.76f); At("close", 2.10f); }
            else if (a == GunAction.Revolver) { if (stage == 1) { At("open", 0.18f); At("eject", 0.36f); } else At(stage == 2 ? "load" : "close", stage == 2 ? 0.32f : 0.12f); }
            else if (a == GunAction.Bolt) At(stage == 1 ? "bolt_open" : stage == 2 ? "load" : "bolt_close", stage == 1 ? 0.14f : stage == 2 ? 0.34f : 0.09f);
            else if (a == GunAction.Pump) { if (stage == 2) At("load", 0.36f); else if (stage == 3) Later("wpn_pump", 0.06f); }
            else if (h.Type.Size > 2) { At("mag_out", 0.36f); At("mag_in", 1.38f); At("rack", 1.95f); if (a == GunAction.BoltMagazine) { At("bolt_open", 1.95f); At("bolt_close", 2.12f); } }
            else { At("mag_out", 0.17f); At("mag_in", 1.20f); At("rack", 1.62f); }
        }

        void Later(string id, float seconds) => later.Add((id, seconds));

        // ---- 感染者 ----
        static string Voice(InfectedActor a) => a.Female ? "inf_f_" : "inf_m_";
        static float Tone(InfectedActor a) => Mathf.Repeat(a.GetInstanceID() * 0.6180339f, 1);

        void OnJoined(InfectedActor a)
        {
            idle[a] = Random.Range(2f, 14f);
            a.StateChanged += s =>
            {
                string cry = s switch { InfectedState.Suspicious => "alert", InfectedState.Chase => "chase", InfectedState.Attack => "attack", InfectedState.Dead => "death", _ => null };
                if (cry == null || a == null) return; Tell("infected", a.Eyes.position, 45);
                board.Play(Voice(a) + cry, a.Eyes.position, s == InfectedState.Dead ? 8 : 7, 1, Tone(a));
                if (s == InfectedState.Dead) thuds.Add((a.transform.position, 0.8f));
                if (s == InfectedState.Suspicious) calls.Startle(120);          // 鳥が黙るのも危険の合図になる
            };
            a.Wounded += () => { if (a != null) board.Play(Voice(a) + "hurt", a.Eyes.position, 7, 1, Tone(a)); };
        }

        void Update()
        {
            if (game == null) return;
            float dt = Time.deltaTime; Echo(dt);
            for (int i = later.Count - 1; i >= 0; i--)
            { var (id, t) = later[i]; t -= dt; if (t <= 0) { board.Play(id, Chest, 5); later.RemoveAt(i); } else later[i] = (id, t); }

            actors.Clear(); actors.AddRange(idle.Keys);
            foreach (var a in actors)
            {
                if (a == null || a.Mind.State == InfectedState.Dead) { idle.Remove(a); tread.Remove(a); continue; }
                Tread(a, dt);
                if ((idle[a] -= dt) > 0) continue;
                bool chasing = a.Mind.State == InfectedState.Chase;
                Tell("infected", a.Eyes.position, chasing ? 40 : 24);
                board.Play(Voice(a) + (chasing ? "chase" : "idle"), a.Eyes.position, chasing ? 6 : 4, 1, Tone(a));
                idle[a] = chasing ? Random.Range(2.5f, 5f) : Random.Range(7f, 22f);
            }
            for (int i = thuds.Count - 1; i >= 0; i--) { var (at, t) = thuds[i]; t -= dt; if (t <= 0) { Try("inf_body_fall", at, 5, 1); thuds.RemoveAt(i); } else thuds[i] = (at, t); }
            if (game.Life == null) { FadeBeds(dt, 0.4f); return; }
            // 沸く音と焼ける音は、行動が続く間、終わりぎわに次を重ねてつなぐ
            if (work != null && work.clip == workClip && work.isPlaying && (workKey == "boil" || workKey == "cook_sizzle") && run.Camp.Doing.Busy && work.time > work.clip.length - 1 && run.Camp.Doing.Left > 1.2f) { work = board.Play(workKey, work.transform.position, 5); workClip = work != null ? work.clip : null; }
            Bite(dt); Storm(dt);
            Body(dt, game.Life.Body);
            Ambience(dt);
        }

        // ---- 近づく足音 ----
        readonly List<(Vector3, float)> thuds = new List<(Vector3, float)>(); readonly Dictionary<InfectedActor, (Vector3 at, float gone)> tread = new Dictionary<InfectedActor, (Vector3, float)>();
        /// <summary>感染者の足音。進んだ距離で鳴らすので、速さと間が合う。遠い個体は鳴らさない。</summary>
        void Tread(InfectedActor a, float dt)
        {
            Vector3 p = a.transform.position; if (!tread.TryGetValue(a, out var s)) { tread[a] = (p, 0); return; }
            float d = Vector3.Distance(p, s.at), gone = s.gone + (d > 2 ? 0 : d); bool fast = dt > 0 && d / dt > 2.5f;
            if (gone > (fast ? 1.25f : 0.62f)) { gone = 0; if ((p - Feet).sqrMagnitude < 26 * 26) { Tell("infected", p, fast ? 26 : 14); Try(fast ? "inf_step_run" : "inf_step", p, 3, 1); } }
            tread[a] = (p, gone);
        }

        // ---- 雷と突風 ----
        float gustIn = 6; WorldEnvironment sky; readonly List<(float, float)> bolts = new List<(float, float)>();
        /// <summary>光ってから、音の速さの分だけ遅れて鳴る。</summary>
        void OnLightning(float metres) => bolts.Add((metres / 340, metres));
        void Storm(float dt)
        {
            if (sky == null && WorldEnvironment.Instance != null) { sky = WorldEnvironment.Instance; sky.Lightning += OnLightning; }
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var (t, far) = bolts[i]; t -= dt; if (t > 0) { bolts[i] = (t, far); continue; } bolts.RemoveAt(i);
                Try(far < 1300 ? "thunder_near" : "thunder_far", Chest, 8, Mathf.Lerp(1, 0.45f, Mathf.InverseLerp(700, 5200, far)));
            }
            if (run.Sky != Sky.Storm) return;
            if ((gustIn -= dt) <= 0) { gustIn = Random.Range(7f, 20f); Try("wind_gust", Chest + Random.onUnitSphere * 6, 3, 0.8f); }
        }

        void Body(float dt, Survivor b)
        {
            if (heard != b) { if (heard != null) heard.Vomited -= OnVomit; heard = b; b.Vomited += OnVomit; }
            var s = b.Symptoms;
            if ((s & Symptom.Cough) != 0 && (coughIn -= dt) <= 0)
            {
                coughIn = Random.Range(9f, 26f); board.Play("body_m_cough", Chest, 5);
                foreach (var i in game.Infected) i.Hear(Chest, 16);              // せきは近くの感染者に聞こえる
            }
            if ((s & Symptom.Shivering) != 0 && (shiverIn -= dt) <= 0) { shiverIn = Random.Range(6f, 14f); board.Play("body_shiver", Chest, 4); }
            bool now = game.Weapon.Reloading > 0;
            if (!now && reloading) later.RemoveAll(x => x.Item1.StartsWith("wpn_") && x.Item1 != "wpn_pump" && !x.Item1.Contains("_bolt_")); reloading = now;      // 途中でやめたら、残りの音も鳴らさない
            Want("body_heart_loop", b.Health < 25 || b.Blood < 35 ? 0.9f : 0); Want("body_breath_loop", b.Stamina < 22 ? 0.8f : 0);
        }

        // ---- 環境 ----
        void Ambience(float dt)
        {
            var w = WorldEnvironment.Instance; if (w == null) return;
            Vector3 p = Feet; var place = PlaceAt(p); var e = w.Sample(p); float hour = game.Life.ClockHours, rain = w.RainAmount, wind = Mathf.Clamp01(w.WindSpeed / 14);
            bool night = AmbienceDirector.PartOf(hour) == DayPart.Night, inside = place == Place.Indoors;
            float outside = inside ? 0.32f : 1, calm = outside * Mathf.Lerp(1, 0.4f, rain), gust = Mathf.Lerp(0.85f, 1.6f, wind);
            bool wood = place == Place.Forest, shore = place == Place.Shore, open = place == Place.Meadow || inside;
            Want("bed_canopy", wood && !night ? calm * gust : 0); Want("bed_leaves", wood && !night ? calm * gust * Mathf.Lerp(1, 0.7f, rain) : 0);
            Want("bed_air", !shore && !night ? calm : 0); Want("bed_meadow_grass", open && !night ? calm * gust : 0);
            Want("bed_night_air", night ? calm : 0); Want("bed_night_branches", night && wood ? calm * gust : 0); Want("bed_night_insects", night && !shore && rain < 0.3f ? calm * 0.7f : 0);
            sea.Tick(board.Bank, dt, p, night, wind, outside * Mathf.Lerp(1, 0.7f, rain)); Want("bed_sea_low", sea.LowVolume); Want("bed_sea_wash", sea.WashVolume); Want("bed_sea_wind", sea.WindVolume);
            Want("amb_rain_out", inside ? 0 : rain); Want("amb_rain_in", inside ? rain : 0); Want("amb_cabin_creak", inside ? 0.25f + 0.6f * wind : 0);
            float heat = run.Camp.Burning(p, out var flame, out float share) ? Mathf.Clamp01(1.15f - Vector3.Distance(p, flame) / 22) * Mathf.Lerp(0.5f, 1, share) : 0;
            Want("amb_campfire", heat * heat);
            FadeBeds(dt, 0.14f);

            now.Clear(); calls.Tick(dt, hour, inside ? Place.Meadow : place, Mathf.Max(rain, wind * 0.5f), now);
            foreach (var c in now)
            {
                float d = c.Distance * (inside ? 1.6f : 1), a = c.Bearing * Mathf.Deg2Rad;
                var src = board.Play(c.Id, p + new Vector3(Mathf.Sin(a) * d, c.Height, Mathf.Cos(a) * d), 2, c.Volume * (inside ? 0.45f : 1));
                if (src != null) src.pitch = c.Pitch;
            }
        }

        void Want(string id, float volume)
        {
            if (!beds.TryGetValue(id, out var b))
            {
                if (volume <= 0) return;
                var s = board.Bank.Get(id); if (s == null || s.clips.Length == 0) return;
                var o = new GameObject("Bed " + id); o.transform.SetParent(transform, false);
                var a = o.AddComponent<AudioSource>(); a.clip = s.clips[0]; a.loop = true; a.spatialBlend = 0; a.volume = 0; a.playOnAwake = false;
                beds[id] = b = new Bed { source = a, sound = s, drift = Random.value * 100 };
            }
            b.target = volume;
        }

        /// <summary>場所が変わったら数秒かけて入れ替える。音量はゆっくり揺らし、同じ重なりに聞こえないようにする。</summary>
        void FadeBeds(float dt, float speed)
        {
            foreach (var b in beds.Values)
            {
                float sway = 0.86f + 0.2f * Mathf.PerlinNoise(b.drift, Time.time * 0.05f);
                float want = game.Life == null ? 0 : b.target * b.sound.volume * sway;
                b.source.volume = Mathf.MoveTowards(b.source.volume, Mathf.Clamp01(want), dt * speed);
                if (b.source.volume > 0.001f && !b.source.isPlaying) { b.source.time = Random.value * b.source.clip.length * 0.95f; b.source.Play(); }     // 層ごとに違う位置から
                else if (b.source.volume <= 0.001f && want <= 0 && b.source.isPlaying) b.source.Stop();
            }
        }

        public int BedsPlaying { get { int n = 0; foreach (var b in beds.Values) if (b.source.isPlaying) n++; return n; } }
        public bool Playing(string bed) => beds.TryGetValue(bed, out var b) && b.source.isPlaying;
    }
}
