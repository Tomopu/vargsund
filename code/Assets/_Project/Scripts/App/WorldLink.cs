using UnityEngine;
using Vargsund.Core;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>世界の目印と環境を、遊びの仕組みの言葉に直す。</summary>
    public static class WorldLink
    {
        public const int PlayerLayer = 2, InfectedLayer = 8, NearLayer = 9;      // 2 は Ignore Raycast
        public static readonly LayerMask Walls = ~((1 << PlayerLayer) | (1 << InfectedLayer));
        public static readonly LayerMask Shootable = ~(1 << PlayerLayer);

        public static Surroundings Climate(Vector3 feet)
        {
            var w = WorldEnvironment.Instance;
            if (w == null) return new Surroundings { AirCelsius = 5 };
            var e = w.Sample(feet);
            return new Surroundings { AirCelsius = e.temperature, Wind = Mathf.Clamp01(e.wind / 14), Rain = e.rain, Indoors = e.indoor, InWater = e.submerged > 0.35f };
        }

        /// <summary>その目印に出る物。無い時は null。同じ種なら、いつ見ても同じ結果になる。</summary>
        public static ItemStack Roll(WorldMarker m, int index, int seed)
        {
            var dice = new System.Random(unchecked(seed * 397 ^ index * 7919));
            double chance = m.kind == "starter" ? 1 : m.indoor ? 0.74 + 0.05 * m.tier : 0.55 + 0.05 * m.tier;
            if (dice.NextDouble() > chance) return null;
            if (m.kind == "berry" || m.kind == "mushroom") return new ItemStack { Id = m.kind == "berry" ? "berries" : "mushroom", Count = dice.Next(1, 4) };
            return Catalog.Roll(PlaceOf(m.kind), dice);
        }

        public static LootPlace PlaceOf(string kind) => kind switch
        {
            "clothing" => LootPlace.Wardrobe,
            "kitchen" or "food" => LootPlace.Kitchen,
            "medical" => LootPlace.Clinic,
            "military" => LootPlace.QuarantineCamp,
            "hunting" => LootPlace.Hut,
            "tool" or "fuel" or "wood" => LootPlace.Sawmill,
            "fishing" or "fish" or "starter" => LootPlace.Shore,
            "farm" => LootPlace.Farm,
            "school" => LootPlace.School,
            "church" => LootPlace.Church,
            "shop" => LootPlace.Shop,
            "garage" => LootPlace.Garage,
            "police" => LootPlace.Police,
            "radio" => LootPlace.RadioHut,
            "crash" => LootPlace.Crash,
            _ => LootPlace.House
        };
    }
}
