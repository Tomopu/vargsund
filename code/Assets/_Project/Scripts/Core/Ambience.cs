using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    [Flags] public enum DayPart { Dawn = 1, Day = 2, Dusk = 4, Night = 8 }
    [Flags] public enum Place { Forest = 1, Shore = 2, Meadow = 4, Indoors = 8 }

    /// <summary>単発で鳴る声の種類（鳥、フクロウ、枝の音など）。</summary>
    public sealed class Caller
    {
        public string Id;
        public int Clips = 1;
        public DayPart When;
        public Place Where;
        public float MinGap = 12, MaxGap = 60;      // 次に鳴くまでの秒数
        public float MinDistance = 12, MaxDistance = 70;
        public int MaxReplies;                      // 続けて鳴く回数の上限
    }

    public struct Call { public string Id; public int Clip; public float Bearing, Distance, Height, Pitch, Volume; }

    /// <summary>
    /// 環境の声を並べる。録音を回すのではなく、間・方向・距離・高さを毎回変えるので、繰り返しに気づきにくい。
    /// 同じ録音は続けず、鳴いた鳥はしばらく同じ方角にいる。大きな音の後はみな黙る。
    /// </summary>
    public sealed class AmbienceDirector
    {
        sealed class Voice { public Caller Kind; public float Wait, Bearing, Distance; public int Replies; public Queue<int> Deck = new Queue<int>(); public int Last = -1; }

        readonly List<Voice> voices = new List<Voice>();
        readonly Random dice;
        float hush, sinceCall = 99;

        public AmbienceDirector(IEnumerable<Caller> callers, int seed)
        {
            dice = new Random(seed);
            foreach (var c in callers) voices.Add(new Voice { Kind = c, Wait = Range(1, c.MaxGap) });
        }

        public static DayPart PartOf(float hour) => hour < 4.5f || hour >= 21.5f ? DayPart.Night : hour < 8 ? DayPart.Dawn : hour < 18.5f ? DayPart.Day : DayPart.Dusk;

        /// <summary>銃声などで鳥が黙る。metres は音の届く距離。</summary>
        public void Startle(float metres) { if (metres > 40) hush = Math.Max(hush, Math.Min(75, metres * 0.35f)); }

        public void Tick(float dt, float hour, Place place, float rain, List<Call> output)
        {
            sinceCall += dt;
            if (hush > 0) { hush -= dt; return; }
            var part = PartOf(hour);
            foreach (var v in voices)
            {
                if ((v.Kind.When & part) == 0 || (v.Kind.Where & place) == 0) continue;
                v.Wait -= dt * (1 - 0.8f * Math.Min(1, rain));      // 雨の日はまばら
                if (v.Wait > 0) continue;
                if (sinceCall < 0.9f) { v.Wait = Range(0.6f, 3); continue; }
                output.Add(Make(v));
                sinceCall = 0;
            }
        }

        Call Make(Voice v)
        {
            var k = v.Kind;
            if (v.Replies > 0) v.Replies--;
            else
            {
                v.Bearing = Range(0, 360);
                float r = (float)dice.NextDouble();
                v.Distance = k.MinDistance + (k.MaxDistance - k.MinDistance) * (float)Math.Sqrt(r);     // 遠い声が多い
                v.Replies = k.MaxReplies > 0 ? dice.Next(k.MaxReplies + 1) : 0;
            }
            v.Wait = v.Replies > 0 ? Range(2.5f, 7) : Gap(k);
            return new Call
            {
                Id = k.Id, Clip = Draw(v), Bearing = v.Bearing + Range(-4, 4), Distance = v.Distance, Height = Range(4, 14),
                Pitch = Range(0.96f, 1.04f), Volume = Range(0.8f, 1)
            };
        }

        /// <summary>短い間が多く、ときどき長い静けさが入る。</summary>
        float Gap(Caller k) { double r = dice.NextDouble(); return k.MinGap + (k.MaxGap - k.MinGap) * (float)(r * r); }

        /// <summary>全部の録音を使い切るまで同じものを選ばず、切り替わり目でも続けない。</summary>
        int Draw(Voice v)
        {
            if (v.Deck.Count == 0)
            {
                var order = new List<int>();
                for (int i = 0; i < v.Kind.Clips; i++) order.Insert(dice.Next(order.Count + 1), i);
                if (order.Count > 1 && order[0] == v.Last) { order.RemoveAt(0); order.Add(v.Last); }
                foreach (int i in order) v.Deck.Enqueue(i);
            }
            return v.Last = v.Deck.Dequeue();
        }

        float Range(float a, float b) => a + (b - a) * (float)dice.NextDouble();
    }

    /// <summary>荷物の鳴り方。足が着くたびに一度だけ問い合わせる。各値は 0〜1 の音量。</summary>
    public static class GearNoise
    {
        public struct Mix { public float Cloth, Rattle, Straps; public bool Heavy; }

        public static Mix Step(Inventory pack, bool sprinting, bool crouching)
        {
            int hard = 0;
            foreach (var i in pack.Items)
                if (i.Type.Kind == ItemKind.Ammo || i.Type.Kind == ItemKind.Tool || i.Type.Kind == ItemKind.Gun || i.Type.Kind == ItemKind.Melee || i.Id == "fish_can" || i.Id == "flask") hard++;
            float effort = crouching ? 0.15f : sprinting ? 1 : 0.4f, fill = Math.Min(1, pack.Used / (float)Math.Max(1, pack.Room));
            return new Mix
            {
                Cloth = effort * (pack.Coat != null ? 0.7f : 0.4f) + (pack.Bag != null ? 0.2f * effort : 0),
                Rattle = effort * Math.Min(1, hard / 6f) * (1.15f - 0.4f * fill),     // 詰まった袋は中で動きにくい
                Straps = pack.Bag != null ? effort * (0.35f + 0.5f * fill) : 0,
                Heavy = pack.Used >= 16
            };
        }

        /// <summary>荷物の音で、感染者に聞こえる距離が伸びる倍率。</summary>
        public static float Carry(in Mix m) => 1 + 0.35f * m.Rattle + 0.1f * m.Straps;
    }
}
