using System;
using System.Collections.Generic;

namespace Vargsund.Core
{
    public enum ItemKind { Food, Drink, Medicine, Melee, Gun, Ammo, Clothing, Bag, Tool, Sight }
    /// <summary>銃の動き方。撃ち方と込め方が決まる。</summary>
    public enum GunAction { None, Semi, Auto, Bolt, BoltMagazine, Pump, Break, Revolver }
    public enum LootPlace { Shore, House, Sawmill, Clinic, Hut, QuarantineCamp, Wardrobe, Kitchen, Farm, School, Church, Shop, Garage, Police, RadioHut, Crash }

    /// <summary>品物の種類。文字列の Id で保存するので、後から Id を変えない。</summary>
    public sealed class ItemType
    {
        public string Id, AmmoId, UseSound;      // UseSound は docs/AUDIO.md の音の種類
        public float UseSeconds;
        public string Name => Words.Get("item." + Id);
        public ItemKind Kind;
        public int W = 1, H = 1, Stack = 1, Magazine;
        public float Food, Water, Damage, Reach, Interval, Noise, Insulation;
        public Slot Wears;             // 服と袋を着ける場所
        public int RoomW, RoomH;       // 着た時・背負った時に増えるマス目
        public int Size => W * H;
        public int SealedUses;     // 未開封の飲み物。最初から安全な中身が入り、空いたら容器ごと無くなる
        public Medicine? Heals;
        public GunAction Action; public float Kick, Scatter; public int Pellets = 1;      // 反動（度）、覗いた時の散り（度）、1発で出る粒
        public bool Rail;                // 照準器を載せられる
        public float Zoom;               // 照準器の倍率
        public bool Pending;             // 絵と立体がまだ無い。世界にも一覧にも出さない
        /// <summary>弾を1発ずつ込める銃。途中でやめても、込めた分は残る。</summary>
        public bool OneByOne => Action == GunAction.Bolt || Action == GunAction.Pump || Action == GunAction.Revolver;
        /// <summary>撃つたびに、手で次の弾を送る銃。</summary>
        public bool ByHand => Action == GunAction.Bolt || Action == GunAction.BoltMagazine || Action == GunAction.Pump;
        public bool Raw;                 // 生もの。焼かずに食べると当たることがある
        // ---- 仕組みの側が読む印。値だけ先に持たせてある（docs/ITEMS.md）
        public bool Keeps;               // 腐らない。傷んだ状態では出ない
        public int Holds;                // 水をくめる回数。0 はくめない
        public bool Lights;              // 火をつけられる
        public int Cells;                // 動かすのに要る電池の数
        public float Rain;               // 雨をはじく割合 0〜1。着ている物の合計で使う
        public float Guard;              // その部位の傷を減らす割合 0〜1
        public float Rustle;             // 足音と衣ずれの増減。+0.2 で2割大きい、-0.4 で4割静か
        public float Tire;               // 走る疲れの増減。+0.15 で早く疲れる
        public float SwingSeconds;       // 振り始めてから当たるまでの秒。0 は決まりなし
        public string SwingSound;        // 振る音の種類
    }

    public enum Container { Pockets, Coat, Bag, Vest, Trousers }

    /// <summary>身に着ける場所。Hand は今使っている物、Back は長い武器、Hip は短い武器。</summary>
    public enum Slot { None, Hand, Back, Hip, Head, Coat, Vest, Gloves, Trousers, Shoes, Bag }

    [Serializable]
    public sealed class ItemStack
    {
        public string Id;
        public int Count = 1, Loaded;
        public float Condition = 1;      // 0 で壊れる
        public bool Spoiled, Untreated;  // 傷んだ食べ物、煮沸していない水
        public Container In;             // 入っている場所と左上のマス
        public int X, Y;
        public string Sight = "";        // 載せている照準器。無ければ空
        public bool Turned;              // 90度回して置いている
        public ItemType Type => Catalog.Get(Id);
        public int Wide => Turned ? Type.H : Type.W;
        public int Tall => Turned ? Type.W : Type.H;
    }

    public static class Catalog
    {
        static readonly Dictionary<string, ItemType> all = new Dictionary<string, ItemType>();
        static readonly Dictionary<LootPlace, (string id, int weight)[]> loot = new Dictionary<LootPlace, (string, int)[]>();
        public static IEnumerable<ItemType> All { get { foreach (var t in all.Values) if (!t.Pending) yield return t; } }
        public static ItemType Get(string id) => all[id];

        static void Add(ItemType t) => all.Add(t.Id, t);

        static Catalog()
        {
            Add(new ItemType { Id = "fish_can", UseSound = "eat_can", UseSeconds = 5.5f, Kind = ItemKind.Food, Food = 28, Water = 4, Stack = 3, Keeps = true });
            Add(new ItemType { Id = "hard_bread", UseSound = "eat_crunch", UseSeconds = 4f, Kind = ItemKind.Food, Food = 18, Water = -4, Stack = 4, Keeps = true });
            Add(new ItemType { Id = "berries", UseSound = "eat_soft", UseSeconds = 2.5f, Kind = ItemKind.Food, Food = 7, Water = 4, Stack = 10 });
            Add(new ItemType { Id = "flask", W = 1, H = 2, UseSound = "drink_flask", UseSeconds = 3f, Kind = ItemKind.Drink, Water = 40, Holds = 3 });
            Add(new ItemType { Id = "bean_can", UseSound = "eat_can", UseSeconds = 6, Kind = ItemKind.Food, Food = 32, Water = 6, Stack = 3, Keeps = true });
            Add(new ItemType { Id = "crackers", UseSound = "eat_crunch", UseSeconds = 3.5f, Kind = ItemKind.Food, Food = 14, Water = -3, Stack = 4, Keeps = true });
            Add(new ItemType { Id = "apple", UseSound = "eat_fruit", UseSeconds = 3.5f, Kind = ItemKind.Food, Food = 9, Water = 8, Stack = 4 });
            Add(new ItemType { Id = "chocolate", UseSound = "eat_soft", UseSeconds = 2.5f, Kind = ItemKind.Food, Food = 16, Water = -1, Stack = 4, Keeps = true });
            Add(new ItemType { Id = "dried_fish", UseSound = "eat_dry", UseSeconds = 4.5f, Kind = ItemKind.Food, Food = 22, Water = -6, Stack = 4 });
            Add(new ItemType { Id = "potato", UseSound = "eat_raw", UseSeconds = 4, Kind = ItemKind.Food, Food = 12, Water = 3, Stack = 5 });
            Add(new ItemType { Id = "water_bottle", W = 1, H = 2, UseSound = "drink_bottle", UseSeconds = 3, Kind = ItemKind.Drink, Water = 30, SealedUses = 2 });
            Add(new ItemType { Id = "soda_can", UseSound = "drink_can", UseSeconds = 3, Kind = ItemKind.Drink, Water = 18, Food = 5, SealedUses = 1 });
            Add(new ItemType { Id = "antibiotic_shot", UseSound = "med_injection", UseSeconds = 4.5f, Kind = ItemKind.Medicine, Heals = Medicine.AntibioticShot, Stack = 2 });
            Add(new ItemType { Id = "saline_shot", UseSound = "med_injection", UseSeconds = 5.5f, Kind = ItemKind.Medicine, Heals = Medicine.Saline, Stack = 2 });
            Add(new ItemType { Id = "bandage", UseSound = "med_bandage", UseSeconds = 5f, Kind = ItemKind.Medicine, Heals = Medicine.CleanBandage, Stack = 4 });
            Add(new ItemType { Id = "rag", UseSound = "med_bandage", UseSeconds = 5f, Kind = ItemKind.Medicine, Heals = Medicine.DirtyRag, Stack = 6 });
            Add(new ItemType { Id = "antibiotic", UseSound = "med_blister", UseSeconds = 3.5f, Kind = ItemKind.Medicine, Heals = Medicine.Antibiotic, Stack = 4 });
            Add(new ItemType { Id = "charcoal", UseSound = "med_pillbottle", UseSeconds = 3.5f, Kind = ItemKind.Medicine, Heals = Medicine.Charcoal, Stack = 4 });
            Add(new ItemType { Id = "fever_pill", UseSound = "med_blister", UseSeconds = 3.5f, Kind = ItemKind.Medicine, Heals = Medicine.FeverReducer, Stack = 4 });
            Add(new ItemType { Id = "disinfectant", UseSound = "med_disinfect", UseSeconds = 4f, Kind = ItemKind.Medicine, Heals = Medicine.Disinfectant, Stack = 3 });
            Add(new ItemType { Id = "splint", W = 1, H = 2, UseSound = "med_splint", UseSeconds = 7f, Kind = ItemKind.Medicine, Heals = Medicine.Splint });
            Add(new ItemType { Id = "hatchet", W = 1, H = 3, Kind = ItemKind.Melee, Damage = 45, Reach = 1.7f, Interval = 0.95f, Noise = 9, SwingSeconds = 0.44f, SwingSound = "wpn_axe_swing" });
            Add(new ItemType { Id = "bat", W = 1, H = 3, Kind = ItemKind.Melee, Damage = 34, Reach = 1.9f, Interval = 0.8f, Noise = 9, SwingSeconds = 0.52f, SwingSound = "wpn_bat_swing" });
            // 銃。間隔・弾数・音の届く距離は、元にした型の実際の値を遊び用に丸めたもの
            Add(new ItemType { Id = "pistol", W = 2, H = 1, Kind = ItemKind.Gun, Damage = 42, Reach = 60, Interval = 0.16f, Noise = 120, Magazine = 17, AmmoId = "pistol_round", Action = GunAction.Semi, Kick = 1.4f, Scatter = 0.32f });
            Add(new ItemType { Id = "pistol_45", W = 2, H = 1, Kind = ItemKind.Gun, Damage = 54, Reach = 55, Interval = 0.2f, Noise = 130, Magazine = 7, AmmoId = "round_45", Action = GunAction.Semi, Kick = 2.0f, Scatter = 0.3f });
            Add(new ItemType { Id = "revolver", W = 2, H = 1, Kind = ItemKind.Gun, Damage = 66, Reach = 70, Interval = 0.42f, Noise = 150, Magazine = 6, AmmoId = "round_357", Action = GunAction.Revolver, Kick = 2.8f, Scatter = 0.26f });
            Add(new ItemType { Id = "smg", W = 4, H = 2, Kind = ItemKind.Gun, Damage = 40, Reach = 110, Interval = 0.075f, Noise = 125, Magazine = 30, AmmoId = "pistol_round", Action = GunAction.Auto, Kick = 0.55f, Scatter = 0.24f, Rail = true, Pending = true });
            Add(new ItemType { Id = "shotgun_pump", W = 5, H = 1, Kind = ItemKind.Gun, Damage = 19, Reach = 45, Interval = 0.85f, Noise = 190, Magazine = 5, AmmoId = "shell_12", Action = GunAction.Pump, Kick = 4.2f, Scatter = 2.4f, Pellets = 9, Pending = true });
            Add(new ItemType { Id = "shotgun_double", W = 4, H = 1, Kind = ItemKind.Gun, Damage = 19, Reach = 42, Interval = 0.28f, Noise = 195, Magazine = 2, AmmoId = "shell_12", Action = GunAction.Break, Kick = 4.8f, Scatter = 2.7f, Pellets = 9, Pending = true });
            Add(new ItemType { Id = "rifle", W = 5, H = 1, Kind = ItemKind.Gun, Damage = 118, Reach = 320, Interval = 1.25f, Noise = 220, Magazine = 4, AmmoId = "rifle_round", Action = GunAction.Bolt, Kick = 3.4f, Scatter = 0.07f, Rail = true });
            Add(new ItemType { Id = "sniper", W = 6, H = 2, Kind = ItemKind.Gun, Damage = 132, Reach = 600, Interval = 1.35f, Noise = 230, Magazine = 5, AmmoId = "rifle_round", Action = GunAction.BoltMagazine, Kick = 3.0f, Scatter = 0.03f, Rail = true, Pending = true });
            Add(new ItemType { Id = "assault_ak", W = 5, H = 2, Kind = ItemKind.Gun, Damage = 62, Reach = 240, Interval = 0.1f, Noise = 200, Magazine = 30, AmmoId = "round_762", Action = GunAction.Auto, Kick = 1.5f, Scatter = 0.16f });
            Add(new ItemType { Id = "assault_ar", W = 5, H = 2, Kind = ItemKind.Gun, Damage = 52, Reach = 260, Interval = 0.08f, Noise = 185, Magazine = 30, AmmoId = "round_556", Action = GunAction.Auto, Kick = 1.0f, Scatter = 0.11f, Rail = true, Pending = true });
            Add(new ItemType { Id = "pistol_round", Kind = ItemKind.Ammo, Stack = 24 });
            Add(new ItemType { Id = "rifle_round", Kind = ItemKind.Ammo, Stack = 15 });
            Add(new ItemType { Id = "round_45", Kind = ItemKind.Ammo, Stack = 20 });
            Add(new ItemType { Id = "round_357", Kind = ItemKind.Ammo, Stack = 18 });
            Add(new ItemType { Id = "shell_12", Kind = ItemKind.Ammo, Stack = 12, Pending = true });
            Add(new ItemType { Id = "round_762", Kind = ItemKind.Ammo, Stack = 30 });
            Add(new ItemType { Id = "round_556", Kind = ItemKind.Ammo, Stack = 30, Pending = true });
            Add(new ItemType { Id = "dot_sight", Kind = ItemKind.Sight, Zoom = 1 });
            Add(new ItemType { Id = "scope_4x", W = 2, Kind = ItemKind.Sight, Zoom = 4 });
            Add(new ItemType { Id = "scope_8x", W = 2, Kind = ItemKind.Sight, Zoom = 8 });
            Add(new ItemType { Id = "compass", Kind = ItemKind.Tool });
            Add(new ItemType { Id = "wool_coat", W = 2, H = 2, Kind = ItemKind.Clothing, Wears = Slot.Coat, Insulation = 0.45f, RoomW = 2, RoomH = 2 });
            Add(new ItemType { Id = "oilskin", W = 2, H = 2, Kind = ItemKind.Clothing, Wears = Slot.Coat, Insulation = 0.25f, RoomW = 3, RoomH = 2, Rain = 0.5f });
            Add(new ItemType { Id = "canvas_bag", W = 2, H = 3, Kind = ItemKind.Bag, Wears = Slot.Bag, RoomW = 4, RoomH = 5 });
            Add(new ItemType { Id = "wool_cap", Kind = ItemKind.Clothing, Wears = Slot.Head, Insulation = 0.08f });
            Add(new ItemType { Id = "work_vest", W = 2, H = 2, Kind = ItemKind.Clothing, Wears = Slot.Vest, Insulation = 0.06f, RoomW = 4, RoomH = 1 });
            Add(new ItemType { Id = "work_gloves", Kind = ItemKind.Clothing, Wears = Slot.Gloves, Insulation = 0.05f });
            Add(new ItemType { Id = "thick_trousers", W = 2, H = 2, Kind = ItemKind.Clothing, Wears = Slot.Trousers, Insulation = 0.12f, RoomW = 2, RoomH = 2 });
            Add(new ItemType { Id = "worn_trousers", W = 2, H = 2, Kind = ItemKind.Clothing, Wears = Slot.Trousers, Insulation = 0.05f, RoomW = 2, RoomH = 1 });
            Add(new ItemType { Id = "rubber_boots", W = 2, H = 2, Kind = ItemKind.Clothing, Wears = Slot.Shoes, Insulation = 0.06f, Rain = 0.15f });
            Add(new ItemType { Id = "worn_shoes", W = 2, H = 1, Kind = ItemKind.Clothing, Wears = Slot.Shoes, Insulation = 0.02f });
            Add(new ItemType { Id = "torch", Kind = ItemKind.Tool, Cells = 1 });
            Add(new ItemType { Id = "matches", Kind = ItemKind.Tool, Stack = 10, Lights = true });
            Add(new ItemType { Id = "firewood", W = 2, H = 1, Kind = ItemKind.Tool, Stack = 3 });
            Add(new ItemType { Id = "fishing_line", Kind = ItemKind.Tool });
            Add(new ItemType { Id = "raw_fish", W = 2, H = 1, UseSound = "eat_raw", UseSeconds = 5, Kind = ItemKind.Food, Food = 14, Water = 4, Raw = true });
            Add(new ItemType { Id = "grilled_fish", W = 2, H = 1, UseSound = "eat_dry", UseSeconds = 5, Kind = ItemKind.Food, Food = 38, Water = 2 });
            Add(new ItemType { Id = "baked_potato", UseSound = "eat_soft", UseSeconds = 3.5f, Kind = ItemKind.Food, Food = 24, Water = 2, Stack = 5 });
            Add(new ItemType { Id = "map", Kind = ItemKind.Tool, H = 2 });
            Add(new ItemType { Id = "water_tablet", Kind = ItemKind.Tool, Stack = 6 });

            // ---- 食べ物の追加（2026-12-30、docs/ITEMS.md の2と3）
            Add(new ItemType { Id = "peach_can", UseSound = "eat_can", UseSeconds = 5, Kind = ItemKind.Food, Food = 18, Water = 16, Stack = 3, Keeps = true });
            Add(new ItemType { Id = "meat_can", UseSound = "eat_can", UseSeconds = 7.5f, Kind = ItemKind.Food, Food = 40, Water = -2, Stack = 3, Keeps = true });
            Add(new ItemType { Id = "oats", H = 2, UseSound = "eat_dry", UseSeconds = 5, Kind = ItemKind.Food, Food = 10, Water = -8, Stack = 2, Keeps = true });
            Add(new ItemType { Id = "honey", UseSound = "eat_soft", UseSeconds = 3.5f, Kind = ItemKind.Food, Food = 24, Water = -2, Keeps = true });
            Add(new ItemType { Id = "cured_sausage", W = 2, UseSound = "eat_dry", UseSeconds = 5.5f, Kind = ItemKind.Food, Food = 36, Water = -8, Keeps = true });
            Add(new ItemType { Id = "ration_pack", H = 2, UseSound = "eat_crunch", UseSeconds = 7, Kind = ItemKind.Food, Food = 55, Water = -8, Keeps = true });
            Add(new ItemType { Id = "carrot", UseSound = "eat_raw", UseSeconds = 3, Kind = ItemKind.Food, Food = 8, Water = 6, Stack = 5 });
            Add(new ItemType { Id = "mushroom", UseSound = "eat_soft", UseSeconds = 3, Kind = ItemKind.Food, Food = 5, Water = 1, Stack = 6, Raw = true });
            Add(new ItemType { Id = "grilled_mushroom", UseSound = "eat_soft", UseSeconds = 3, Kind = ItemKind.Food, Food = 14, Stack = 6 });
            Add(new ItemType { Id = "raw_meat", W = 2, UseSound = "eat_raw", UseSeconds = 6, Kind = ItemKind.Food, Food = 18, Water = 3, Raw = true });
            Add(new ItemType { Id = "grilled_meat", W = 2, UseSound = "eat_dry", UseSeconds = 6.5f, Kind = ItemKind.Food, Food = 52, Water = 2 });
            Add(new ItemType { Id = "rehydration_salts", UseSound = "drink_bottle", UseSeconds = 4, Kind = ItemKind.Drink, Water = 45, SealedUses = 1 });

            loot[LootPlace.Shore] = new[] { ("rag", 8), ("flask", 3), ("berries", 5), ("oilskin", 2), ("rubber_boots", 2), ("matches", 3), ("fishing_line", 4), ("raw_fish", 2), ("compass", 2) };
            loot[LootPlace.House] = new[] { ("fish_can", 7), ("bean_can", 6), ("hard_bread", 4), ("crackers", 5), ("chocolate", 3), ("dried_fish", 4), ("potato", 5), ("apple", 3), ("soda_can", 4), ("water_bottle", 3), ("rag", 6), ("matches", 4), ("wool_coat", 3), ("wool_cap", 3), ("work_gloves", 2), ("thick_trousers", 2), ("torch", 3), ("map", 2), ("bat", 2), ("canvas_bag", 1), ("pistol_round", 1), ("round_45", 1), ("round_357", 1), ("compass", 1), ("peach_can", 3), ("honey", 1), ("oats", 2) };
            loot[LootPlace.Wardrobe] = new[] { ("wool_coat", 6), ("oilskin", 4), ("wool_cap", 6), ("work_gloves", 6), ("thick_trousers", 7), ("rubber_boots", 5), ("work_vest", 5), ("canvas_bag", 4), ("rag", 6) };
            loot[LootPlace.Kitchen] = new[] { ("fish_can", 7), ("bean_can", 7), ("hard_bread", 5), ("crackers", 5), ("chocolate", 3), ("dried_fish", 4), ("potato", 6), ("apple", 4), ("soda_can", 5), ("water_bottle", 5), ("flask", 3), ("matches", 4), ("rag", 3), ("peach_can", 5), ("meat_can", 4), ("oats", 5), ("honey", 3), ("cured_sausage", 3), ("carrot", 3) };
            loot[LootPlace.Sawmill] = new[] { ("hatchet", 6), ("rag", 6), ("matches", 4), ("torch", 3), ("work_vest", 3), ("work_gloves", 4), ("splint", 4), ("canvas_bag", 2), ("firewood", 9), ("map", 2) };
            loot[LootPlace.Clinic] = new[] { ("bandage", 9), ("fever_pill", 6), ("charcoal", 5), ("disinfectant", 5), ("antibiotic", 3), ("antibiotic_shot", 1), ("saline_shot", 2), ("water_bottle", 2), ("splint", 3), ("rehydration_salts", 5) };
            loot[LootPlace.Hut] = new[] { ("rifle_round", 6), ("berries", 4), ("fish_can", 4), ("matches", 4), ("rifle", 1), ("revolver", 1), ("round_357", 3), ("wool_coat", 2), ("map", 4), ("compass", 3), ("scope_4x", 1), ("cured_sausage", 4), ("raw_meat", 2), ("mushroom", 3) };
            loot[LootPlace.QuarantineCamp] = new[] { ("pistol_round", 8), ("pistol", 3), ("water_tablet", 6), ("antibiotic", 4), ("antibiotic_shot", 2), ("saline_shot", 2), ("water_bottle", 4), ("crackers", 4), ("bandage", 5), ("rifle_round", 3), ("canvas_bag", 2), ("map", 3), ("compass", 3), ("round_45", 4), ("pistol_45", 1), ("round_762", 4), ("assault_ak", 1), ("dot_sight", 1), ("scope_8x", 1), ("ration_pack", 6), ("meat_can", 3), ("rehydration_salts", 4) };
            // 新しい建物。目印の種類は WorldLink.PlaceOf が決める
            loot[LootPlace.Farm] = new[] { ("carrot", 10), ("potato", 8), ("apple", 6), ("oats", 5), ("honey", 4), ("cured_sausage", 4), ("raw_meat", 2), ("firewood", 5), ("rag", 5), ("work_gloves", 4), ("rubber_boots", 3), ("thick_trousers", 2), ("hatchet", 3), ("matches", 3), ("flask", 2) };
            loot[LootPlace.School] = new[] { ("crackers", 6), ("apple", 4), ("chocolate", 5), ("water_bottle", 4), ("soda_can", 4), ("map", 5), ("compass", 3), ("bandage", 4), ("rehydration_salts", 3), ("wool_cap", 4), ("canvas_bag", 2), ("bat", 3), ("rag", 5), ("torch", 2) };
            loot[LootPlace.Church] = new[] { ("hard_bread", 7), ("honey", 4), ("matches", 8), ("wool_coat", 3), ("wool_cap", 4), ("rag", 6), ("water_bottle", 3), ("bandage", 3), ("firewood", 4), ("torch", 2) };
            loot[LootPlace.Shop] = new[] { ("peach_can", 7), ("meat_can", 6), ("fish_can", 6), ("bean_can", 6), ("oats", 5), ("chocolate", 6), ("crackers", 5), ("soda_can", 7), ("water_bottle", 6), ("matches", 5), ("torch", 4), ("fever_pill", 2), ("work_gloves", 2), ("canvas_bag", 1) };
            loot[LootPlace.Garage] = new[] { ("rag", 9), ("torch", 6), ("work_gloves", 6), ("work_vest", 4), ("soda_can", 6), ("chocolate", 4), ("crackers", 3), ("water_bottle", 4), ("map", 6), ("matches", 4), ("hatchet", 2), ("bandage", 2) };
            loot[LootPlace.Police] = new[] { ("pistol_round", 9), ("round_357", 5), ("pistol", 2), ("revolver", 1), ("torch", 6), ("bandage", 6), ("map", 5), ("compass", 3), ("work_vest", 2), ("chocolate", 3), ("water_bottle", 3), ("dot_sight", 1) };
            loot[LootPlace.RadioHut] = new[] { ("torch", 6), ("map", 7), ("compass", 6), ("meat_can", 4), ("oats", 3), ("chocolate", 4), ("wool_coat", 3), ("wool_cap", 4), ("matches", 5), ("firewood", 5), ("scope_4x", 1) };
            loot[LootPlace.Crash] = new[] { ("ration_pack", 9), ("antibiotic_shot", 3), ("saline_shot", 4), ("bandage", 7), ("round_762", 6), ("rifle_round", 4), ("assault_ak", 1), ("scope_8x", 1), ("dot_sight", 2), ("compass", 4), ("map", 3), ("canvas_bag", 3), ("rehydration_salts", 3) };
        }

        public static ItemStack Roll(LootPlace place, Random random)
        {
            var table = loot[place];
            int total = 0;
            foreach (var e in table) total += e.weight;
            int pick = random.Next(total);
            foreach (var e in table)
            {
                pick -= e.weight;
                if (pick >= 0) continue;
                var t = Get(e.id);
                return new ItemStack
                {
                    Id = e.id,
                    Count = t.Kind == ItemKind.Ammo ? random.Next(2, t.Stack / 2 + 1) : 1,
                    Condition = 0.35f + 0.65f * (float)random.NextDouble(),
                    Loaded = t.SealedUses > 0 ? t.SealedUses : t.Kind == ItemKind.Drink ? random.Next(0, 3) : 0,
                    Spoiled = t.Kind == ItemKind.Food && !t.Keeps && random.NextDouble() < 0.18,
                    Untreated = t.Kind == ItemKind.Drink && t.SealedUses == 0 && random.NextDouble() < 0.5
                };
            }
            throw new InvalidOperationException();
        }
    }

    /// <summary>持ち物。品物の縦横の大きさどおりにマス目へ詰める。マス目はポケット、上着、背負い袋に分かれる。</summary>
    [Serializable]
    public sealed class Inventory
    {
        public List<ItemStack> Items = new List<ItemStack>();
        public ItemStack Held, Coat, Bag, Back, Hip, Head, Vest, Gloves, Trousers, Shoes;

        public ItemStack this[Slot s]
        {
            get => s switch { Slot.Hand => Held, Slot.Back => Back, Slot.Hip => Hip, Slot.Head => Head, Slot.Coat => Coat, Slot.Vest => Vest, Slot.Gloves => Gloves, Slot.Trousers => Trousers, Slot.Shoes => Shoes, Slot.Bag => Bag, _ => null };
            private set
            {
                switch (s)
                {
                    case Slot.Hand: Held = value; break; case Slot.Back: Back = value; break; case Slot.Hip: Hip = value; break; case Slot.Head: Head = value; break;
                    case Slot.Coat: Coat = value; break; case Slot.Vest: Vest = value; break; case Slot.Gloves: Gloves = value; break;
                    case Slot.Trousers: Trousers = value; break; case Slot.Shoes: Shoes = value; break; case Slot.Bag: Bag = value; break;
                }
            }
        }

        /// <summary>その場所に着けられるか。長い武器（4マス以上）は背中、短い武器は腰にも持てる。</summary>
        public static bool Suits(ItemType t, Slot s)
        {
            bool weapon = t.Kind == ItemKind.Melee || t.Kind == ItemKind.Gun;
            if (s == Slot.Hand) return weapon;
            if (s == Slot.Back) return weapon && t.Size >= 3;
            if (s == Slot.Hip) return weapon && t.Size <= 3;
            return s != Slot.None && t.Wears == s;
        }

        public int Room { get { int n = 0; for (var c = Container.Pockets; c <= Container.Trousers; c++) { var (w, h) = GridOf(c); n += w * h; } return n; } }

        public (int w, int h) GridOf(Container c)
        {
            if (c == Container.Pockets) return (4, 2);
            var worn = c == Container.Coat ? Coat : c == Container.Bag ? Bag : c == Container.Vest ? Vest : Trousers;
            return worn == null ? (0, 0) : (worn.Type.RoomW, worn.Type.RoomH);
        }

        public ItemStack At(Container c, int x, int y)
        {
            foreach (var i in Items) if (i.In == c && x >= i.X && x < i.X + i.Wide && y >= i.Y && y < i.Y + i.Tall) return i;
            return null;
        }

        /// <summary>そこに置けるか。ignore は動かしている本人。</summary>
        public bool Fits(ItemType t, Container c, int x, int y, bool turned, ItemStack ignore = null)
        {
            int w = turned ? t.H : t.W, h = turned ? t.W : t.H;
            var (gw, gh) = GridOf(c);
            if (x < 0 || y < 0 || x + w > gw || y + h > gh) return false;
            foreach (var i in Items)
                if (i != ignore && i.In == c && x < i.X + i.Wide && i.X < x + w && y < i.Y + i.Tall && i.Y < y + h) return false;
            return true;
        }

        bool FindSpace(ItemType t, out Container c, out int x, out int y, out bool turned, Container? skip = null)
        {
            for (c = Container.Pockets; c <= Container.Trousers; c++)
            {
                if (c == skip) continue;
                var (w, h) = GridOf(c);
                for (int n = 0; n < (t.W == t.H ? 1 : 2); n++)
                    for (y = 0; y < h; y++)
                        for (x = 0; x < w; x++)
                            if (Fits(t, c, x, y, n == 1)) { turned = n == 1; return true; }
            }
            c = Container.Pockets; x = y = 0; turned = false;
            return false;
        }

        /// <summary>動かす。同じ品物の上なら重ねる。だめなら何も変えずに false。</summary>
        public bool Move(ItemStack s, Container c, int x, int y, bool turned)
        {
            if (!Items.Contains(s)) return false;
            var under = At(c, x, y);
            if (under != null && under != s && Same(under, s) && under.Count < under.Type.Stack)
            {
                int n = Math.Min(s.Count, under.Type.Stack - under.Count);
                under.Count += n; s.Count -= n;
                if (s.Count == 0) Items.Remove(s);
                return true;
            }
            if (!Fits(s.Type, c, x, y, turned, s)) return false;
            s.In = c; s.X = x; s.Y = y; s.Turned = turned;
            return true;
        }

        /// <summary>周囲の物を、選んだマスへ直接入れる。入れた数を返す。残りは s に残る。</summary>
        public int Insert(ItemStack s, Container c, int x, int y, bool turned)
        {
            var under = At(c, x, y);
            if (under != null && Same(under, s))
            {
                int n = Math.Min(s.Count, under.Type.Stack - under.Count);
                under.Count += n; s.Count -= n;
                return n;
            }
            if (!Fits(s.Type, c, x, y, turned)) return 0;
            int put = Math.Min(s.Count, s.Type.Stack);
            Items.Add(new ItemStack { Id = s.Id, Count = put, Loaded = s.Loaded, Condition = s.Condition, Sight = s.Sight, Spoiled = s.Spoiled, Untreated = s.Untreated, In = c, X = x, Y = y, Turned = turned });
            s.Count -= put;
            return put;
        }

        /// <summary>手放す。着ている物なら脱ぐ。中身が入りきらなければ何も変えずに false。</summary>
        public bool Release(ItemStack s)
        {
            if (Items.Remove(s)) return true;
            var at = SlotOf(s);
            if (at == Slot.None) return false;
            var undo = Remember();
            this[at] = null;
            if (Settle(null)) return true;
            undo();
            return false;
        }

        /// <summary>選んで「身に着ける」を押した時。武器は手、服と袋は決まった場所へ。</summary>
        public bool Equip(ItemStack s) => Equip(s, s.Type.Wears != Slot.None ? s.Type.Wears : Slot.Hand);

        /// <summary>着ける。前の物は持ち物へ戻す。中身が入りきらなければ何も変えずに false。</summary>
        public bool Equip(ItemStack s, Slot at)
        {
            if (!Suits(s.Type, at)) return false;
            var undo = Remember();
            var old = this[at];
            if (old == s) return true;
            var from = SlotOf(s);
            Items.Remove(s);
            if (from != Slot.None) this[from] = null;
            this[at] = s;
            // 武器を手と背中・腰の間で動かす時は、入れ替える
            if (old != null && from != Slot.None && Suits(old.Type, from)) { this[from] = old; old = null; }
            if (Settle(old)) return true;
            undo();
            return false;
        }

        /// <summary>脱ぐ・しまう。持ち物に入りきらなければ何も変えずに false。</summary>
        public bool TakeOff(Slot at)
        {
            var s = this[at];
            if (s == null) return true;
            var undo = Remember();
            this[at] = null;
            if (Settle(s)) return true;
            undo();
            return false;
        }

        /// <summary>手の武器を、背中か腰の武器と持ち替える。手が空なら抜き、相手が空ならしまう。</summary>
        public bool Swap(Slot holster)
        {
            var a = Held; var b = this[holster];
            if (holster != Slot.Back && holster != Slot.Hip || a == null && b == null) return false;
            if (a != null && !Suits(a.Type, holster)) return false;
            Held = b; this[holster] = a;
            return true;
        }

        public Slot SlotOf(ItemStack s)
        {
            for (var k = Slot.Hand; k <= Slot.Bag; k++) if (ReferenceEquals(this[k], s)) return k;
            return Slot.None;
        }

        Action Remember()
        {
            var saved = Items.ConvertAll(i => (i, i.In, i.X, i.Y, i.Turned));
            var worn = new ItemStack[(int)Slot.Bag + 1];
            for (var k = Slot.Hand; k <= Slot.Bag; k++) worn[(int)k] = this[k];
            return () =>
            {
                Items.Clear();
                foreach (var (i, c, x, y, t) in saved) { i.In = c; i.X = x; i.Y = y; i.Turned = t; Items.Add(i); }
                for (var k = Slot.Hand; k <= Slot.Bag; k++) this[k] = worn[(int)k];
            };
        }

        bool Place(ItemStack s)
        {
            if (!FindSpace(s.Type, out var c, out int x, out int y, out bool turned)) return false;
            s.In = c; s.X = x; s.Y = y; s.Turned = turned; Items.Add(s);
            return true;
        }

        /// <summary>はみ出した物と extra を収める。なるべく今の並びを保ち、だめなら全体を整頓して入れる。</summary>
        bool Settle(ItemStack extra)
        {
            var all = new List<ItemStack>(Items);
            if (extra != null) all.Add(extra);
            if (Repack() && (extra == null || Place(extra))) return true;
            Items.Clear();
            Items.AddRange(all);
            return Tidy();
        }

        /// <summary>服や袋が変わって、はみ出した物だけを空いた所へ移す。</summary>
        bool Repack()
        {
            var loose = Items.FindAll(i => !Fits(i.Type, i.In, i.X, i.Y, i.Turned, i));
            foreach (var i in loose) Items.Remove(i);
            loose.Sort((a, b) => b.Type.Size.CompareTo(a.Type.Size));
            foreach (var i in loose) if (!Place(i)) return false;
            return true;
        }

        /// <summary>大きい物から詰め直す。入りきらなければ元のまま。</summary>
        public bool Tidy()
        {
            var saved = Items.ConvertAll(i => (i, i.In, i.X, i.Y, i.Turned));
            var all = new List<ItemStack>(Items);
            all.Sort((a, b) => a.Type.Size != b.Type.Size ? b.Type.Size.CompareTo(a.Type.Size) : string.CompareOrdinal(a.Id, b.Id));
            Items.Clear();
            foreach (var i in all)
            {
                if (Place(i)) continue;
                Items.Clear();
                foreach (var (k, c, x, y, t) in saved) { k.In = c; k.X = x; k.Y = y; k.Turned = t; Items.Add(k); }
                return false;
            }
            return true;
        }

        public int Used { get { int n = 0; foreach (var i in Items) n += i.Type.Size; return n; } }
        /// <summary>服の暖かさの合計。傷んだ服ほど弱い。</summary>
        public float Insulation
        {
            get
            {
                float n = 0.1f;
                for (var s = Slot.Head; s <= Slot.Shoes; s++) { var i = this[s]; if (i != null) n += i.Type.Insulation * (0.5f + 0.5f * i.Condition); }
                return Math.Min(0.9f, n);
            }
        }

        static bool Same(ItemStack a, ItemStack b) => a.Id == b.Id && a.Spoiled == b.Spoiled && a.Untreated == b.Untreated;

        /// <summary>入る分だけ入れ、残りの個数を返す。0 なら全部入った。</summary>
        public int Add(ItemStack s)
        {
            foreach (var i in Items)
            {
                if (s.Count == 0) break;
                if (!Same(i, s)) continue;
                int n = Math.Min(s.Count, i.Type.Stack - i.Count);
                i.Count += n; s.Count -= n;
            }
            while (s.Count > 0 && FindSpace(s.Type, out var c, out int x, out int y, out bool turned))
            {
                int n = Math.Min(s.Count, s.Type.Stack);
                Items.Add(new ItemStack { Id = s.Id, Count = n, Loaded = s.Loaded, Condition = s.Condition, Sight = s.Sight, Spoiled = s.Spoiled, Untreated = s.Untreated, In = c, X = x, Y = y, Turned = turned });
                s.Count -= n;
            }
            return s.Count;
        }

        public int CountOf(string id) { int n = 0; foreach (var i in Items) if (i.Id == id) n += i.Count; return n; }

        public int Take(string id, int wanted)
        {
            int got = 0;
            for (int k = Items.Count - 1; k >= 0 && got < wanted; k--)
            {
                if (Items[k].Id != id) continue;
                int n = Math.Min(wanted - got, Items[k].Count);
                got += n; Items[k].Count -= n;
                if (Items[k].Count == 0) Items.RemoveAt(k);
            }
            return got;
        }

        public int Reload()
        {
            if (Held == null || Held.Type.Kind != ItemKind.Gun) return 0;
            int n = Take(Held.Type.AmmoId, Held.Type.Magazine - Held.Loaded);
            Held.Loaded += n;
            return n;
        }

        /// <summary>1発だけ込める。</summary>
        public bool LoadOne() { if (Held == null || Held.Loaded >= Held.Type.Magazine || Take(Held.Type.AmmoId, 1) == 0) return false; Held.Loaded++; return true; }

        /// <summary>手や背中の銃に照準器を載せる。前の照準器は持ち物へ戻る。入らなければ何もしない。</summary>
        public bool Mount(ItemStack sight, ItemStack gun)
        {
            if (sight == null || gun == null || sight.Type.Kind != ItemKind.Sight || !gun.Type.Rail || !Items.Contains(sight)) return false;
            string old = gun.Sight; Items.Remove(sight);
            if (!string.IsNullOrEmpty(old)) { var back = new ItemStack { Id = old }; Add(back); if (back.Count > 0) { Items.Add(sight); return false; } }
            gun.Sight = sight.Id; return true;
        }

        /// <summary>照準器を外して持ち物へ入れる。</summary>
        public bool Unmount(ItemStack gun)
        {
            if (gun == null || string.IsNullOrEmpty(gun.Sight)) return false;
            var s = new ItemStack { Id = gun.Sight }; Add(s); if (s.Count > 0) return false;
            gun.Sight = ""; return true;
        }

        /// <summary>食べる・飲む・手当てする。効かなければ減らさない。</summary>
        public bool Consume(ItemStack s, Survivor body, Random random, Region? at = null)
        {
            if (!Items.Contains(s) || body.Dead) return false;
            var t = s.Type;
            switch (t.Kind)
            {
                case ItemKind.Food:
                    body.Eat(t.Food, !s.Spoiled && !t.Raw, (float)random.NextDouble());
                    body.Water = Math.Max(0, Math.Min(100, body.Water + t.Water));
                    break;
                case ItemKind.Drink:
                    if (s.Loaded == 0) return false;
                    body.Drink(t.Water, !s.Untreated, (float)random.NextDouble());
                    if (t.Food > 0) body.Food = Math.Min(100, body.Food + t.Food);
                    if (--s.Loaded == 0 && t.SealedUses > 0) Items.Remove(s);
                    return true;             // 水筒の器は残る
                case ItemKind.Medicine:
                    if (!body.Use(t.Heals.Value, at)) return false;
                    break;
                default: return false;
            }
            if (--s.Count == 0) Items.Remove(s);
            return true;
        }
    }
}
