using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    public enum Illness { Cholera, FoodPoisoning, Influenza, WoundInfection }

    [Flags]
    public enum Symptom { None = 0, Vomiting = 1, Cough = 2, Fever = 4, BlurredSight = 8, Shivering = 16, PaleSight = 32, Limp = 64 }

    public enum Medicine { Antibiotic, Charcoal, FeverReducer, Disinfectant, CleanBandage, DirtyRag, Splint, AntibioticShot, Saline }

    public enum Region { Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

    /// <summary>体の一部分。Harm は 0（無傷）〜1（ほとんど使えない）。</summary>
    [Serializable]
    public sealed class RegionState
    {
        public float Harm;
        public int Open, Dirty;
        public bool Broken, Splinted;
        public bool Troubled => Harm > 0.05f || Open > 0 || Dirty > 0 || Broken;
    }

    /// <summary>体に起きたことの覚え書き。原因の推理に使うので、病名や安全かどうかは書かない。</summary>
    [Serializable]
    public sealed class BodyNote
    {
        public float At;
        public string Key;
        public int Where = -1;      // Region の番号。部位に関係なければ -1
        public string Text => Where < 0 ? Words.Get(Key) : string.Format(Words.Get(Key), Words.Of((Region)Where));
    }

    /// <summary>周囲の様子。世界の側が毎フレーム渡す。</summary>
    public struct Surroundings
    {
        public float AirCelsius, Wind, Rain;      // Wind と Rain は 0〜1
        public bool Indoors, NearFire, InWater, Resting, Sprinting, Sleeping;
        public float Insulation;                  // 服の暖かさ 0〜1
    }

    [Serializable]
    public sealed class IllnessCourse
    {
        public Illness Kind;
        public float Incubation;   // 発症までの残り秒数
        public float Severity;     // 0 で治る、1 が最も重い
        public bool Active => Incubation <= 0;
    }

    /// <summary>
    /// 一人の生存者の体。時間は実時間の秒。Unity に依存しないので、そのまま試験できる。
    /// 発病した原因は画面に出さず、Symptoms だけを見せて遊ぶ人に推理させる。
    /// </summary>
    [Serializable]
    public sealed class Survivor
    {
        public const float NormalTemperature = 36.8f;
        const float Hour = 3600;

        public float Health = 100, Blood = 100, Food = 60, Water = 60, Stamina = 100;
        public float Temperature = NormalTemperature, Wetness;
        public float SecondsAlive;
        public RegionState[] Regions = { new RegionState(), new RegionState(), new RegionState(), new RegionState(), new RegionState(), new RegionState() };
        public List<BodyNote> Notes = new List<BodyNote>();
        public string CauseOfDeath;
        public List<IllnessCourse> Illnesses = new List<IllnessCourse>();

        // 中断しても効き目や経過が続くように保存する。
        public float antibiotic, feverReducer, charcoal, chilled, untreated, vomitIn = 40;

        public bool Dead => CauseOfDeath != null;
        public RegionState this[Region r] => Regions[(int)r];
        public int OpenWounds { get { int n = 0; foreach (var r in Regions) n += r.Open; return n; } }
        public int DirtyDressings { get { int n = 0; foreach (var r in Regions) n += r.Dirty; return n; } }
        public bool BrokenLeg => this[Region.LeftLeg].Broken || this[Region.RightLeg].Broken;
        /// <summary>折れた脚すべてに添え木がある。</summary>
        public bool Splinted => (!this[Region.LeftLeg].Broken || this[Region.LeftLeg].Splinted) && (!this[Region.RightLeg].Broken || this[Region.RightLeg].Splinted);
        /// <summary>腕の傷による狙いの乱れ 0〜1。</summary>
        public float ArmTrouble => Math.Max(this[Region.LeftArm].Harm, this[Region.RightArm].Harm);
        public float LegTrouble => Math.Max(this[Region.LeftLeg].Harm, this[Region.RightLeg].Harm);

        void Note(string key, Region? where = null)
        {
            Notes.Add(new BodyNote { At = SecondsAlive, Key = "note." + key, Where = where == null ? -1 : (int)where.Value });
            if (Notes.Count > 16) Notes.RemoveAt(0);
        }

        /// <summary>条件に合う部位のうち、いちばん傷んだ所。無ければ null。</summary>
        Region? Worst(Region? wanted, Func<RegionState, bool> match)
        {
            if (wanted != null) return match(this[wanted.Value]) ? wanted : null;
            Region? best = null;
            for (int i = 0; i < Regions.Length; i++)
                if (match(Regions[i]) && (best == null || Regions[i].Harm > this[best.Value].Harm)) best = (Region)i;
            return best;
        }
        public bool CanSprint => !Dead && !(BrokenLeg && !Splinted) && Stamina > 5;
        /// <summary>嘔吐した時に呼ばれる（音と動きのため）。</summary>
        public event Action Vomited;

        public Symptom Symptoms
        {
            get
            {
                var s = Symptom.None;
                foreach (var i in Illnesses)
                {
                    if (!i.Active) continue;
                    switch (i.Kind)
                    {
                        case Illness.Cholera: s |= Symptom.Vomiting; break;
                        case Illness.FoodPoisoning: s |= Symptom.Vomiting | (i.Severity > 0.5f ? Symptom.Fever : 0); break;
                        case Illness.Influenza: s |= Symptom.Cough | Symptom.Fever; break;
                        case Illness.WoundInfection: s |= Symptom.Fever | (i.Severity > 0.4f ? Symptom.BlurredSight : 0); break;
                    }
                }
                if (feverReducer > 0) s &= ~Symptom.Fever;
                if (Temperature < 35.5f) s |= Symptom.Shivering;
                if (Blood < 60) s |= Symptom.PaleSight;
                if (BrokenLeg) s |= Symptom.Limp;
                return s;
            }
        }

        public bool Has(Illness kind) => Illnesses.Exists(i => i.Kind == kind);

        public void Catch(Illness kind, float incubationSeconds)
        {
            if (Dead || Has(kind)) return;
            Illnesses.Add(new IllnessCourse { Kind = kind, Incubation = incubationSeconds, Severity = 0.3f });
        }

        /// <summary>水を飲む。安全でない水は、roll（0〜1 の乱数）しだいでコレラになる。</summary>
        public void Drink(float amount, bool safe, float roll)
        {
            if (Dead) return;
            Water = Math.Min(100, Water + amount);
            Note("drank");
            if (!safe && roll < 0.35f) Catch(Illness.Cholera, 180);
        }

        public void Eat(float amount, bool safe, float roll)
        {
            if (Dead) return;
            Food = Math.Min(100, Food + amount);
            Note("ate");
            if (!safe && roll < 0.5f) Catch(Illness.FoodPoisoning, 120);
        }

        /// <summary>けがをする。bleeds なら傷口が増える。</summary>
        public void Hurt(float damage, bool bleeds, string cause, Region at = Region.Torso)
        {
            if (Dead) return;
            Health -= damage;
            var r = this[at];
            r.Harm = Math.Min(1, r.Harm + damage / 60);
            if (bleeds) { r.Open++; untreated = 0; Note("bled", at); }
            else if (damage >= 5) Note("hurt", at);
            if (Health <= 0) Die(cause);
        }

        public void Break(Region at) { this[at].Broken = true; this[at].Splinted = false; Note("broke", at); }

        public void Fall(float metres, Region leg = Region.LeftLeg)
        {
            if (metres < 4) return;
            if (metres > 5.5f && !Dead) Break(leg);
            Hurt((metres - 4) * 14, false, "fall", leg);
        }

        /// <summary>手当てする。効く相手がいなければ false を返し、道具は減らさない。</summary>
        /// <summary>使う前に、効く相手がいるかを見る。包帯を巻き終えてから「効かない」とならないようにする。</summary>
        public bool CanUse(Medicine m, Region? at = null) => !Dead && m switch
        {
            Medicine.Saline => Blood < 99 || Water < 99,
            Medicine.Disinfectant => Worst(at, r => r.Open > 0 || r.Dirty > 0) != null,
            Medicine.CleanBandage or Medicine.DirtyRag => Worst(at, r => r.Open > 0) != null,
            Medicine.Splint => Worst(at, r => r.Broken && !r.Splinted) != null,
            _ => true,
        };

        public bool Use(Medicine m, Region? at = null)
        {
            if (Dead) return false;
            switch (m)
            {
                case Medicine.Antibiotic: antibiotic = Math.Max(antibiotic, 600); Note("pill"); return true;
                case Medicine.AntibioticShot: antibiotic = Math.Max(antibiotic, 1000); Note("injected"); return true;
                case Medicine.Saline:
                    if (Blood >= 99 && Water >= 99) return false;
                    Blood = Math.Min(100, Blood + 22); Water = Math.Min(100, Water + 15); Note("injected"); return true;
                case Medicine.Charcoal: charcoal = 300; Note("pill"); return true;
                case Medicine.FeverReducer: feverReducer = 420; Note("pill"); return true;
                case Medicine.Disinfectant:
                {
                    var w = Worst(at, r => r.Open > 0 || r.Dirty > 0);
                    if (w == null) return false;
                    this[w.Value].Dirty = 0; untreated = 0; Note("disinfected", w); return true;
                }
                case Medicine.CleanBandage:
                {
                    var w = Worst(at, r => r.Open > 0);
                    if (w == null) return false;
                    this[w.Value].Open--; Note("bandaged", w); return true;
                }
                case Medicine.DirtyRag:
                {
                    var w = Worst(at, r => r.Open > 0);
                    if (w == null) return false;
                    this[w.Value].Open--; this[w.Value].Dirty++; Note("ragged", w); return true;
                }
                case Medicine.Splint:
                {
                    var w = Worst(at, r => r.Broken && !r.Splinted);
                    if (w == null) return false;
                    this[w.Value].Splinted = true; Note("splinted", w); return true;
                }
            }
            return false;
        }

        public void Tick(float dt, in Surroundings a)
        {
            // 早送りしても結果が変わらないように、1秒以下に刻む。
            while (dt > 0 && !Dead) { float step = Math.Min(dt, 1); Step(step, a); dt -= step; }
        }

        void Step(float dt, in Surroundings a)
        {
            SecondsAlive += dt;
            Food = Math.Max(0, Food - dt * (a.Sprinting ? 70 : 38) / Hour);
            Water = Math.Max(0, Water - dt * (a.Sprinting ? 95 : 52) / Hour);

            float limit = 40 + 0.6f * Math.Min(Food, Water);
            foreach (var i in Illnesses) if (i.Active && i.Kind == Illness.Influenza) limit *= 0.65f;
            Stamina = Clamp(Stamina + dt * (a.Sprinting ? -9 : a.Resting ? 14 : 8), 0, limit);

            StepTemperature(dt, a);
            StepWounds(dt);
            StepIllnesses(dt, a);
            antibiotic = Math.Max(0, antibiotic - dt);
            feverReducer = Math.Max(0, feverReducer - dt);
            charcoal = Math.Max(0, charcoal - dt);

            if (Food <= 0) Drain(dt * 0.12f, "starvation");
            if (Water <= 0) Drain(dt * 0.2f, "thirst");
            if (Temperature < 33) Drain(dt * (33 - Temperature) * 0.25f, "cold");
            if (!Dead && Blood <= 20) Die("bleeding");
            if (!Dead && Food > (a.Sleeping ? 25 : 50) && Water > (a.Sleeping ? 25 : 50) && OpenWounds == 0 && Illnesses.Count == 0)
            {
                Blood = Math.Min(100, Blood + dt * (a.Sleeping ? 0.05f : 0.03f));
                Health = Math.Min(100, Health + dt * (a.Sleeping ? 0.07f : 0.04f));
                foreach (var r in Regions) if (!r.Broken) r.Harm = Math.Max(0, r.Harm - dt * 0.0006f);
            }
        }

        void StepTemperature(float dt, in Surroundings a)
        {
            if (a.InWater) Wetness = 1;
            else if (a.Rain > 0 && !a.Indoors) Wetness = Math.Min(1, Wetness + dt * a.Rain / 240);
            else Wetness = Math.Max(0, Wetness - dt / (a.NearFire ? 90 : 900));

            float felt = a.AirCelsius + (a.Indoors ? 6 : -8 * a.Wind) + (a.NearFire ? 22 : 0) + (a.Sprinting ? 5 : 0)
                         + 16 * a.Insulation * (1 - 0.7f * Wetness) - 9 * Wetness - (a.InWater ? 10 : 0);
            float target = Settles(felt);
            float speed = target > Temperature ? 1 / 150f : 1 / 600f;
            Temperature += (target - Temperature) * (1 - (float)Math.Exp(-dt * speed));

            chilled = Temperature < 35.5f ? chilled + dt : Math.Max(0, chilled - dt * 2);
            if (chilled > 240) { chilled = 0; Catch(Illness.Influenza, 60); }
        }

        /// <summary>体感温度 felt で長く過ごした時に落ち着く体温。14℃より寒いと下がり始め、寒いほど下がり方は緩む。
        /// 漂着の服は曇りの昼でも8分ほどで震え、毛織りの上着なら昼は平気で、晴れた夜は10分前後で震える。</summary>
        public static float Settles(float felt) => NormalTemperature - 5.5f * (1 - (float)Math.Exp(-Math.Max(0, 14 - felt) / 23));

        void StepWounds(float dt)
        {
            Blood = Math.Max(0, Blood - dt * 0.18f * OpenWounds);
            if (OpenWounds + DirtyDressings == 0) { untreated = 0; return; }
            untreated += dt * (OpenWounds + DirtyDressings);
            if (untreated > 300) { untreated = 0; Catch(Illness.WoundInfection, 60); }
        }

        void StepIllnesses(float dt, in Surroundings a)
        {
            for (int n = Illnesses.Count - 1; n >= 0; n--)
            {
                var i = Illnesses[n];
                if (!i.Active) { i.Incubation -= dt; continue; }
                float change;
                switch (i.Kind)
                {
                    case Illness.Cholera:
                        Water = Math.Max(0, Water - dt * 0.07f * (0.5f + i.Severity));
                        change = antibiotic > 0 ? -1 / 300f : Water > 60 ? -1 / 1500f : 1 / 900f; break;
                    case Illness.FoodPoisoning:
                        Water = Math.Max(0, Water - dt * 0.03f);
                        Food = Math.Max(0, Food - dt * 0.03f);
                        change = charcoal > 0 ? -1 / 180f : a.Resting ? -1 / 500f : -1 / 1100f; break;
                    case Illness.Influenza: // ウイルスなので抗菌薬は効かない
                        change = Temperature > 36.3f ? (a.Resting ? -1 / 400f : -1 / 1000f) : 1 / 700f; break;
                    default:
                        change = antibiotic > 0 ? -1 / 300f : 1 / 800f;
                        if (i.Severity > 0.5f) Drain(dt * 0.08f * i.Severity, "infection"); break;
                }
                i.Severity = Math.Min(1, i.Severity + dt * change);
                if (i.Severity <= 0) Illnesses.RemoveAt(n);
                if (Dead) return;
            }
            if ((Symptoms & Symptom.Vomiting) == 0) { vomitIn = 40; return; }
            vomitIn -= dt;
            if (vomitIn > 0) return;
            vomitIn = 75;
            Water = Math.Max(0, Water - 6);
            Food = Math.Max(0, Food - 6);
            Note("vomited");
            Vomited?.Invoke();
        }

        void Drain(float amount, string cause)
        {
            if (Dead) return;
            Health -= amount;
            if (Health <= 0) Die(cause);
        }

        void Die(string cause) { Health = Math.Max(0, Health); CauseOfDeath = cause; }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
