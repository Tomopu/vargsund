#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.UI;

/// <summary>持ち物の画面を、本物の世界と本物の持ち物で動かす。指は Pointer.Fake で渡す。</summary>
public class PackTests
{
    static readonly (string name, UiScreen s)[] Sizes =
    {
        ("iphone_small", new UiScreen { Pixels = new Vector2(1334, 750), Safe = new Rect(0, 0, 1334, 750), PixelsPerPoint = 2 }),
        ("iphone", new UiScreen { Pixels = new Vector2(2622, 1206), Safe = new Rect(186, 60, 2250, 1146), PixelsPerPoint = 3 }),
        ("ipad", new UiScreen { Pixels = new Vector2(2752, 2064), Safe = new Rect(0, 40, 2752, 1976), PixelsPerPoint = 2 }),
    };
    static readonly Vector2 Away = new Vector2(-900, -900);
    string dir; WorldRun run; Hud hud; PackScreen pack; Language was; readonly List<string> problems = new List<string>();
    Inventory P => run.Game.Life.Pack;

    [UnitySetUp] public IEnumerator Up()
    {
        problems.Clear(); was = Words.Current; Words.Current = Language.Japanese; dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single)); yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>(); run.PlayerLook = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/SurvivorM/SurvivorM.prefab"); run.Sounds = UnityEditor.AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Project/Resources/SoundBank.asset");
        run.Override = default(ControlFrame); run.Begin(dir, 3); hud = Hud.Attach(run); hud.Use(new ControlSettings()); hud.ForcedDevice = Device.Touch; hud.ForcedScreen = Sizes[1].s; pack = hud.Pack; pack.Pointer.Fake = new List<Finger>();
        Stock(); yield return null; yield return null;
    }
    [TearDown] public void Down() { Words.Current = was; UnityEngine.Object.Destroy(hud.gameObject); UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    static ItemStack S(string id, int n = 1, float cond = 0.85f, int loaded = 0) => new ItemStack { Id = id, Count = n, Condition = cond, Loaded = loaded };
    void Stock()
    {
        run.Game.Life.Pack = new Inventory(); run.Game.Life.Dropped.Clear();
        foreach (var s in new[] { S("canvas_bag"), S("wool_coat", 1, 0.8f), S("work_vest"), S("worn_trousers", 1, 0.72f), S("worn_shoes", 1, 0.78f) }) Assert.IsTrue(P.Equip(s), s.Id);
        Assert.IsTrue(P.Equip(S("pistol", 1, 0.9f, 5), Slot.Hand)); Assert.IsTrue(P.Equip(S("rifle", 1, 0.75f, 3), Slot.Back));
        void In(ItemStack s, Container c, int x, int y) => Assert.Greater(P.Insert(s, c, x, y, false), 0, s.Id);
        In(S("bandage", 2), Container.Pockets, 0, 0); In(S("antibiotic", 4), Container.Pockets, 1, 0); In(S("chocolate", 2), Container.Pockets, 3, 0); In(S("torch"), Container.Pockets, 0, 1); In(S("fish_can", 2), Container.Coat, 0, 0); In(S("disinfectant"), Container.Coat, 1, 1);
        In(S("matches", 6), Container.Vest, 0, 0); In(S("pistol_round", 12), Container.Vest, 1, 0); In(S("rag", 3), Container.Trousers, 0, 0); In(S("flask", 1, 1, 3), Container.Bag, 0, 0); In(S("hatchet"), Container.Bag, 3, 0); In(S("dried_fish", 2), Container.Bag, 0, 3); In(S("potato", 3), Container.Bag, 1, 3);
        foreach (var s in new[] { S("oilskin", 1, 0.8f), S("apple"), S("water_bottle", 1, 1, 2), S("bean_can"), S("work_gloves"), S("crackers", 2) }) { P.Items.Add(s); Assert.IsTrue(run.Loot.Drop(s)); }
        var b = run.Game.Life.Body; b.Health = 92; b.Water = 78; b.Food = 73; b.Temperature = 36.6f; b.Wetness = 0.08f;
    }

    void Frame(float dt = 0.02f) => pack.Refresh(dt);
    void Frames(int n) { for (int i = 0; i < n; i++) Frame(); }
    Vector2 Px(Vector2 p) => new Vector2(pack.PageOrigin.x + p.x, pack.PageOrigin.y - p.y) * pack.Screen.PixelsPerPoint;
    void Put(Vector2 p, bool began = false, bool ended = false) { pack.Pointer.Fake.Clear(); pack.Pointer.Fake.Add(new Finger { Id = 1, At = Px(p), Began = began, Ended = ended }); Frame(); }
    void Leave(Vector2 p) { Put(p, false, true); pack.Pointer.Fake.Clear(); Frame(); }
    void Tap(Vector2 p) { Put(p, true); Leave(p); Frames(30); }
    void Drag(Vector2 a, Vector2 b, bool drop = true)
    {
        Put(a, true); var side = new Vector2(b.x < a.x ? -1 : 1, 0); for (int i = 1; i <= 4; i++) Put(a + side * i * 3); Assert.IsTrue(pack.Dragging, "持ち上がらない");
        for (int i = 1; i <= 16; i++) Put(Vector2.Lerp(a, b, i / 16f)); if (drop) { Leave(b); Frames(4); }
    }
    PackScreen.Spot Item(string id) => pack.Spots.First(s => s.Item != null && s.Item.Id == id && s.Kind != PackScreen.Kind.Slot);
    PackScreen.Spot At(Slot k) => pack.Spots.First(s => s.Kind == PackScreen.Kind.Slot && s.Slot == k);
    Vector2 Mid(PackScreen.Spot s) => pack.Seen(s).center;
    PackScreen.Spot Main() => pack.Spots.Where(s => s.Kind == PackScreen.Kind.Button).OrderBy(s => s.R.x).First();
    void Open() { pack.Open(); Frames(30); Assert.IsTrue(pack.IsOpen); }
    void Shut() { pack.Close(); Frames(2); }
    int Played(string id) => run.Sound.Board.Played.TryGetValue(id, out int n) ? n : 0;

    void Shoot(string name, UiScreen s) { UiShot.Take(name, s, run.Eye, pack.Canvas); Check(name, s); }

    void Check(string name, UiScreen s)
    {
        var bad = new List<string>(); float k = s.PixelsPerPoint, smallest = 999; var safe = Rect.MinMaxRect(s.Safe.x / k, s.Safe.y / k, s.Safe.xMax / k, s.Safe.yMax / k); var seen = new List<(PackScreen.Spot s, Rect r)>();
        string Name(PackScreen.Spot p) => $"{p.Kind} {(p.Kind == PackScreen.Kind.Slot ? p.Slot.ToString() : p.Item?.Id ?? p.Fold)}";
        foreach (var p in pack.Spots)
        {
            var r = pack.Seen(p); float m = Mathf.Min(r.width, r.height); smallest = Mathf.Min(smallest, m); if (m < 43.9f) bad.Add($"小さい {Name(p)} {m:F1}");
            Vector2 a = new Vector2(pack.PageOrigin.x + r.x, pack.PageOrigin.y - r.yMax), b = a + r.size; bool list = p.Kind == PackScreen.Kind.Item || p.Kind == PackScreen.Kind.Near || p.Kind == PackScreen.Kind.Far || p.Kind == PackScreen.Kind.Header;
            if (a.x < safe.x - 1 || b.x > safe.xMax + 1 || !list && (a.y < safe.y - 1 || b.y > safe.yMax + 1)) bad.Add($"安全領域の外 {Name(p)} {a} {b}");
            foreach (var o in seen) if (o.s.Col == p.Col && p.Kind != PackScreen.Kind.Close && o.s.Kind != PackScreen.Kind.Close && o.r.xMin < r.xMax - 1 && r.xMin < o.r.xMax - 1 && o.r.yMin < r.yMax - 1 && r.yMin < o.r.yMax - 1) bad.Add($"重なり {Name(o.s)} × {Name(p)}");
            seen.Add((p, r));
        }
        int words = 0;
        foreach (var t in pack.GetComponentsInChildren<Text>())
        {
            if (!t.enabled || t.text.Length == 0) continue; words++; if (t.text.EndsWith("…")) bad.Add("省略 " + t.text); if (t.preferredWidth > t.rectTransform.rect.width + 1.5f) bad.Add("はみ出し " + t.text);
            if (t.text.Contains("pack.") || t.text.Contains("desc.") || t.text.Contains("slot.") || t.text.Contains("{")) bad.Add("語が無い " + t.text); if (t.fontSize < 11) bad.Add("小さい文字 " + t.text);
        }
        bad.AddRange(EdgeRule.Broken(pack.Canvas, s)); Debug.Log($"[UI] {name} 選べる所 {pack.Spots.Count} 文字 {words} 最小 {smallest:F1}pt 問題 {bad.Count} {string.Join(" / ", bad)}"); problems.AddRange(bad.Select(b => name + ": " + b));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 調べる_品物が写り_回せて大きくなり_閉じると持ち物に戻る()
    {
        var ex = hud.Examine; ex.Pointer.Fake = new List<Finger>(); pack.Open(); var bad = new List<string>();
        foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) foreach (var id in new[] { "bean_can", "water_bottle", "crackers", "rifle" }) foreach (var (n, z) in Sizes)
        {
            Words.Current = l; hud.ForcedScreen = z; Assert.IsTrue(ExamineScreen.Can(id), id); ex.Show(id); for (int i = 0; i < 3; i++) ex.Refresh(0.02f); Assert.IsTrue(ex.IsOpen); bad.AddRange(EdgeRule.Broken(ex.Canvas, z).Where(b => !b.Contains("View（Page）")).Select(b => $"{id} {n} {e} {b}"));
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && e == "ja") { var rt = ex.Picture; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); RenderTexture.active = null; int seen = t.GetPixels32().Count(p => p.a > 60); UnityEngine.Object.Destroy(t); Assert.Greater(seen, rt.width * rt.height / 100, id + " が写っていない"); }
            var was = ex.Pose; ex.Turn(new Vector2(40, 0)); Assert.Greater(Quaternion.Angle(was, ex.Pose), 10); ex.ZoomTo(99); Assert.LessOrEqual(ex.Zoom, 5); Assert.Greater(ex.Zoom, 3); ex.Taps.First(k => k.Id == "close").Do(); Assert.IsFalse(ex.IsOpen); Assert.IsTrue(pack.IsOpen, "持ち物まで閉じた"); yield return null;
        }
        Assert.IsFalse(ExamineScreen.Can("rag")); Words.Current = Language.Japanese; pack.Close(); Assert.IsEmpty(bad, string.Join("\n", bad));
    }

    [UnityTest, Timeout(400000)] public IEnumerator 三つの大きさと日英で_三列が出て_重なりと文字切れが無い()
    {
        foreach (var l in new[] { Language.Japanese, Language.English }) foreach (var (n, s) in Sizes)
        {
            Words.Current = l; string e = n + (l == Language.Japanese ? "_ja" : "_en"); hud.ForcedScreen = s; Open(); Assert.AreEqual(0, pack.ScrollOf(1)); Assert.AreEqual(0, pack.ScrollOf(2));
            Tap(Mid(Item("water_bottle"))); Shoot($"pack_{e}", s); yield return null;
            Tap(Mid(At(Slot.Coat))); Shoot($"pack_{e}_slot", s); yield return null;
            Tap(Mid(At(Slot.Bag))); Shoot($"pack_{e}_back", s); yield return null; Shut(); Open();
            Drag(Mid(Item("oilskin")), Mid(At(Slot.Coat)) + new Vector2(16, 14), false); Shoot($"pack_{e}_wear", s); Leave(Away); yield return null; Shut(); Open();
            var torch = pack.Seen(Item("torch")); Drag(Mid(Item("bean_can")), torch.center + new Vector2(torch.width * 2, 0), false); Shoot($"pack_{e}_drag", s); Leave(Away); yield return null; Shut();
        }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 指で_拾う_動かす_着る_脱ぐ_置くができ_物が増減しない()
    {
        Open(); int Sum() => P.Items.Sum(i => i.Count) + run.Game.Life.Dropped.Sum(d => d.Item.Count) + Enumerable.Range((int)Slot.Hand, 10).Count(k => P[(Slot)k] != null); int all = Sum();
        Drag(Mid(Item("bean_can")), Mid(Item("torch")) + new Vector2(88, 0)); var can = P.Items.FirstOrDefault(i => i.Id == "bean_can"); Assert.IsNotNull(can, "拾えない"); Assert.AreEqual((Container.Pockets, 2, 1), (can.In, can.X, can.Y));
        Drag(Mid(Item("bean_can")), Mid(Item("torch")) + new Vector2(44, 0)); Assert.AreEqual((1, 1), (can.X, can.Y), "動かない");
        Drag(Mid(Item("bean_can")), Mid(Item("bandage"))); Assert.AreEqual((1, 1), (can.X, can.Y), "重なる所へ動いた");
        Drag(Mid(Item("oilskin")), Mid(At(Slot.Coat))); Assert.AreEqual("oilskin", P.Coat.Id); Assert.IsTrue(P.Items.Any(i => i.Id == "wool_coat"), "前の上着が消えた"); Assert.Greater(Played("zip_jacket_wear"), 0, "着る音");
        Tap(Mid(At(Slot.Vest))); Tap(Main().R.center); Assert.IsNull(P.Vest, "脱げない " + pack.Message); Assert.IsTrue(P.Items.Any(i => i.Id == "work_vest"));
        int before = run.Game.Life.Dropped.Count; pack.Reveal(Item("torch"));
        Drag(Mid(Item("torch")), Mid(pack.Spots.First(s => s.Fold == "ground")) + new Vector2(0, 40)); Assert.AreEqual(before + 1, run.Game.Life.Dropped.Count, "置けない"); Assert.IsFalse(P.Items.Any(i => i.Id == "torch"));
        Assert.AreEqual(all, Sum(), "増えたり減ったりした");
        // 枠に重ねた後、外へ出して離したら、何も起きない
        string coat = P.Coat.Id; pack.Reveal(Item("wool_coat")); Drag(Mid(Item("wool_coat")), Mid(At(Slot.Coat)), false); Leave(Away); Assert.AreEqual(coat, P.Coat.Id, "外で離したのに着た"); Shut(); yield return null;
    }

    [UnityTest, Timeout(300000)] public IEnumerator 入りきらない時は脱げず_理由とあふれる物が出て_何も変わらない()
    {
        foreach (var id in new[] { "oilskin", "splint", "splint", "bat", "apple", "bean_can", "crackers", "soda_can", "charcoal", "fever_pill", "water_tablet", "rifle_round" }) P.Add(S(id));
        string Now() => string.Join(",", P.Items.Select(i => $"{i.Id}{i.In}{i.X}{i.Y}{i.Turned}{i.Count}")) + P.Bag?.Id; Open(); string before = Now(); Tap(Mid(At(Slot.Bag))); Put(Main().R.center, true); Leave(Main().R.center); Frames(3);
        Assert.IsNotNull(pack.Message, "理由が出ない"); Assert.AreEqual(before, Now(), "断られたのに変わった"); Shoot("pack_iphone_ja_stuck", Sizes[1].s); Assert.IsEmpty(problems, string.Join("\n", problems)); Shut(); yield return null;
    }

    [UnityTest, Timeout(300000)] public IEnumerator 縦になぞると送り_開いている間は歩かず_世界は進み_鞄の音は鞄がある時だけ()
    {
        Open(); Assert.AreEqual(1, Played("zip_bag_open_slow")); Vector2 a = Mid(Item("fish_can")); Put(a, true); for (int i = 1; i <= 10; i++) Put(a + new Vector2(0, -i * 12)); Assert.Greater(pack.ScrollOf(1), 80); Assert.IsFalse(pack.Dragging); Leave(a + new Vector2(0, -120)); Assert.AreEqual(0, pack.ScrollOf(2), "右の列まで動いた");
        Vector3 at = run.Game.Player.transform.position; float alive = run.Game.Life.Body.SecondsAlive; for (int i = 0; i < 40; i++) yield return null;
        Assert.Less(Vector3.Distance(at, run.Game.Player.transform.position), 0.05f); Assert.Greater(run.Game.Life.Body.SecondsAlive, alive, "世界が止まった"); Assert.IsFalse(hud.Canvas.enabled);
        Shut(); yield return null; yield return null; Assert.IsTrue(hud.Canvas.enabled); Assert.AreEqual(1, Played("zip_bag_close_slow"));
        P.Items.Clear(); Assert.IsTrue(run.Loot.Drop(P.Bag)); Open(); Shut(); Assert.AreEqual(1, Played("zip_bag_open_slow"), "鞄が無いのに鳴った"); Assert.AreEqual(1, Played("zip_bag_close_slow"));
    }

    [UnityTest, Timeout(300000)] public IEnumerator コントローラーで_列を移り_拾い_閉じられる()
    {
        hud.ForcedDevice = Device.Gamepad; Open(); void Hit(Act a) { pack.Press(a, a); Frame(); Frames(12); }
        Assert.AreEqual(2, pack.Chosen.Col); Hit(Act.PreviousWeapon); Assert.AreEqual(1, pack.Chosen.Col); Hit(Act.PreviousWeapon); Assert.AreEqual(0, pack.Chosen.Col); Hit(Act.NextWeapon); Hit(Act.NextWeapon); Assert.AreEqual(2, pack.Chosen.Col);
        foreach (var (n, s) in Sizes) { hud.ForcedScreen = s; Frames(4); Shoot($"pack_{n}_ja_pad", s); yield return null; } Assert.IsEmpty(problems, string.Join("\n", problems));
        var first = pack.Chosen.Item; Hit(Act.Down); if (pack.Chosen.Item == first) Hit(Act.Up); Assert.AreNotSame(first, pack.Chosen.Item, "上下に動かない"); for (int i = 0; i < 8 && pack.Chosen.Kind != PackScreen.Kind.Near; i++) Hit(Act.Down);
        int before = run.Game.Life.Dropped.Count; Hit(Act.Confirm); Assert.Less(run.Game.Life.Dropped.Count, before, "拾えない " + pack.Message); Hit(Act.Back); Assert.IsFalse(pack.IsOpen);
    }

    [UnityTest] public IEnumerator 白と黒の面が_デザインの濃さどおりに見える()
    {
        const string file = "Preview/ui/check_flat.png"; if (File.Exists(file)) File.Delete(file);
        Open(); UiShot.Flat = new Color(0.5f, 0.5f, 0.5f); try { Shoot("check_flat", Sizes[1].s); } finally { UiShot.Flat = null; }
        if (!File.Exists(file)) { Shut(); yield break; } var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(file));
        float At(Vector2 page) { Vector2 p = Px(page); float n = 0; for (int x = -3; x <= 3; x++) for (int y = -3; y <= 3; y++) n += t.GetPixel((int)p.x + x, (int)p.y + y).grayscale; return n / 49; }
        // 一様な灰色の上で、幕（黒 84%）と、空いたマス（白 5%）を、sRGB で重ねた時の値と比べる
        var torch = pack.Seen(Item("torch")); float bare = At(new Vector2(torch.x - 10, torch.center.y)), white = At(torch.center + new Vector2(torch.width * 2, 0)), veil = 0.5f * 0.16f + 0.042f * 0.84f, want = bare + (1 - bare) * 0.05f; Debug.Log($"[UI] 幕 {bare:F3}（目標 {veil:F3}） マス目 {white:F3}（目標 {want:F3}）");
        UnityEngine.Object.Destroy(t); Shut(); Assert.AreEqual(veil, bare, 0.015f, "幕の濃さ"); Assert.AreEqual(want, white, 0.015f, "マス目の明るさ");
    }

    [UnityTest, Timeout(300000)] public IEnumerator 薪で火を起こし_水筒に浄水剤を入れられ_足りない時は理由が出る()
    {
        run.Game.Life.Dropped.Clear(); P.Items.RemoveAll(i => i.Id == "matches"); P.Items.RemoveAll(i => i.Id == "potato"); P.Items.RemoveAll(i => i.Id == "chocolate"); P.Add(S("firewood", 2)); Assert.AreEqual(2, P.CountOf("firewood")); var f = P.Items.First(i => i.Id == "flask"); f.Untreated = true; foreach (var id in new[] { "fishing_line", "raw_fish", "grilled_fish", "baked_potato" }) { var s = S(id); P.Items.Add(s); Assert.IsTrue(run.Loot.Drop(s), id); }
        Open(); pack.Choose(Item("firewood")); Frames(3); foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) { Words.Current = l; foreach (var (n, z) in Sizes) { hud.ForcedScreen = z; Frames(4); pack.Choose(Item("firewood")); Frames(3); Shoot($"pack_{n}_{e}_wood", z); pack.Choose(Item("flask")); Frames(3); Shoot($"pack_{n}_{e}_flask", z); } yield return null; }
        Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; Frames(4); pack.Choose(Item("firewood")); Frames(3); PackScreen.Spot Last() => pack.Spots.Where(s => s.Kind == PackScreen.Kind.Button).OrderBy(s => s.R.x).First();
        Tap(Mid(Last())); Assert.IsTrue(pack.IsOpen); StringAssert.Contains("マッチ", pack.Message); pack.Choose(Item("flask")); Frames(3); Tap(Mid(Last())); Assert.IsTrue(pack.IsOpen || run.Doing.Busy || run.Game.Using.Busy); if (pack.IsOpen) StringAssert.Contains("浄水剤", pack.Message);
        P.Add(S("water_tablet", 2)); Assert.AreEqual(2, P.CountOf("water_tablet")); if (!pack.IsOpen) Open(); pack.Choose(Item("flask")); Frames(3); hud.ForcedDevice = Device.Gamepad; Shut(); Open(); pack.Choose(Item("flask")); Frames(2); pack.Press(Act.Attack, Act.Attack); Frame(); Assert.IsFalse(pack.IsOpen, "コントローラーで入れられない"); Assert.IsTrue(run.Doing.Busy); Assert.AreEqual("act.purify", run.Doing.Key); run.Doing.Tick(9); Assert.IsFalse(f.Untreated); Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator コントローラーで_持って_動かして_回して_置ける()
    {
        int Sum() => P.Items.Sum(i => i.Count) + run.Game.Life.Dropped.Sum(d => d.Item.Count) + Enumerable.Range((int)Slot.Hand, 10).Count(k => P[(Slot)k] != null); int all = Sum();
        hud.ForcedDevice = Device.Gamepad; Open(); void Hit(Act a) { pack.Press(a, a); Frame(); Frames(2); } const Act Hold = Act.Interact, Ok = Act.Confirm;      // 左ボタンは最初の割り当てで「調べる」
        Frame(); pack.Choose(Item("torch")); Hit(Hold); Assert.IsTrue(pack.Carrying); Assert.AreEqual((1, 0, 0, 1), pack.CarryAt); Hit(Act.Right); Hit(Act.Right); Assert.AreEqual((1, 0, 2, 1), pack.CarryAt);
        foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) { Words.Current = l; foreach (var (n, z) in Sizes) { pack.Press(Act.None, Act.None); hud.ForcedScreen = z; Frames(2); if (!pack.Carrying) { pack.Choose(Item("torch")); Hit(Hold); Hit(Act.Right); Hit(Act.Right); } Shoot($"pack_{n}_{e}_carry", z); yield return null; } } Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; Frames(3); if (!pack.Carrying) { pack.Choose(Item("torch")); Hit(Hold); Hit(Act.Right); Hit(Act.Right); }
        Hit(Ok); Assert.IsFalse(pack.Carrying); var t = P.Items.First(i => i.Id == "torch"); Assert.AreEqual((Container.Pockets, 2, 1), (t.In, t.X, t.Y), "置けない");
        // 塞がっている所には置けず、持ったまま。やめると元のまま
        pack.Choose(Item("torch")); Hit(Hold); Hit(Act.Up); Hit(Act.Left); Hit(Act.Left); Hit(Ok); Assert.IsTrue(pack.Carrying, "塞がった所に置けた"); Assert.IsNotNull(pack.Message); Hit(Act.Back); Assert.IsFalse(pack.Carrying); Assert.IsTrue(pack.IsOpen, "やめるつもりが画面ごと閉じた"); Assert.AreEqual((2, 1), (t.X, t.Y));
        // 下へ抜けると次の入れ物。肩ボタンでも移れる
        pack.Choose(Item("torch")); Hit(Hold); Hit(Act.Down); Assert.AreEqual(1, pack.CarryAt.grid); Hit(Act.NextWeapon); Hit(Act.NextWeapon); Hit(Act.NextWeapon); Assert.AreEqual(4, pack.CarryAt.grid); var spot = pack.CarryAt; Hit(Act.Back);
        // 長い物は回せる
        pack.Choose(Item("hatchet")); var h = P.Items.First(i => i.Id == "hatchet"); bool was = h.Turned; Hit(Hold); Hit(Hold); int guard = 0; while (pack.Carrying && guard++ < 40) { Hit(Ok); if (pack.Carrying) Hit(guard % 4 == 0 ? Act.Down : guard % 8 < 4 ? Act.Right : Act.Left); } Assert.IsFalse(pack.Carrying, "回して置く所が見つからない"); if (h.Type.W != h.Type.H && P.Items.Contains(h)) Assert.AreNotEqual(was, h.Turned, "回っていない");
        // 右の列へ出すと足もとに置き、左の列では着る
        int before = run.Game.Life.Dropped.Count; pack.Choose(Item("torch")); Hit(Hold); for (int i = 0; i < 6; i++) Hit(Act.Right); Assert.AreEqual(2, pack.CarryAt.col); Hit(Ok); Assert.AreEqual(before + 1, run.Game.Life.Dropped.Count, "足もとに置けない");
        pack.Choose(pack.Spots.First(s => s.Kind == PackScreen.Kind.Near && s.Item.Id == "work_gloves")); Hit(Hold); for (int i = 0; i < 6; i++) Hit(Act.Left); Assert.AreEqual(0, pack.CarryAt.col); Hit(Ok); Assert.AreEqual("work_gloves", P[Slot.Gloves]?.Id, "着けられない");
        // 着けている物も、持ってマスへ入れられる。指で触れたら、持つのをやめる
        pack.Choose(At(Slot.Gloves)); Hit(Hold); Hit(Ok); Assert.IsNull(P[Slot.Gloves]); pack.Choose(Item("bandage")); Hit(Hold); Put(Away, true); Leave(Away); Assert.IsFalse(pack.Carrying); Assert.AreEqual(all, Sum(), "増えたり減ったりした"); Assert.IsEmpty(problems, string.Join("\n", problems)); yield return null;
    }

    [UnityTest, Timeout(500000)] public IEnumerator 物入れ_崩れず_指とコントローラーで出し入れでき_閉じると元の持ち物に戻る()
    {
        Stock(); var st = new Stash(); foreach (var (id, n, x, y, turned) in new[] { ("rifle", 1, 0, 0, false), ("firewood", 1, 0, 2, false), ("bean_can", 2, 5, 5, false), ("wool_cap", 1, 3, 3, false) }) Assert.IsTrue(st.Insert(new ItemStack { Id = id, Count = n, Condition = 0.8f }, x, y, turned) || st.Insert(new ItemStack { Id = id, Count = n, Condition = 0.8f }), id);
        int All(string id) => P.CountOf(id) + st.Items.Where(i => i.Id == id).Sum(i => i.Count) + Enumerable.Range(1, 10).Count(k => P[(Slot)k]?.Id == id); PackScreen.Spot Far(string id) => pack.Spots.First(k => k.Kind == PackScreen.Kind.Far && k.Item.Id == id); PackScreen.Spot Mine(string id) => pack.Spots.First(k => k.Kind == PackScreen.Kind.Item && k.Item.Id == id);
        foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) foreach (var (n, z) in Sizes)
        {
            Words.Current = l; hud.ForcedScreen = z; pack.OpenStash(st); Frames(30); Assert.AreEqual(st, pack.Stash); Assert.IsFalse(pack.Spots.Any(k => k.Kind == PackScreen.Kind.Near)); pack.Choose(Far("wool_cap")); Frames(3); Shoot($"stash_{n}_{e}", z); pack.Choose(Mine("bandage")); Frames(3); Shoot($"stash_{n}_{e}_mine", z); pack.Choose(At(Slot.Coat)); Frames(30); Shoot($"stash_{n}_{e}_worn", z); Shut(); Assert.IsNull(pack.Stash); yield return null;
        }
        Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; var ids = new[] { "bandage", "wool_cap", "bean_can", "firewood", "rifle" }; var had = ids.ToDictionary(i => i, All); void Same(string why) { foreach (var i in ids) Assert.AreEqual(had[i], All(i), why + " " + i); }
        // 押して：しまう・取り出す・そのまま着る
        pack.OpenStash(st); Frames(30); Tap(Mid(Mine("bandage"))); int put = pack.Chosen.Item.Count, before = P.CountOf("bandage"); Tap(Mid(Main())); Assert.AreEqual(before - put, P.CountOf("bandage")); Same("しまう"); Tap(Mid(Far("bandage"))); Tap(Mid(Main())); Assert.AreEqual(before, P.CountOf("bandage")); Same("取り出す");
        // 引っぱって：物入れの中、持ち物から物入れへ、物入れから持ち物へ
        var cap = Far("wool_cap"); Vector2 origin = Mid(cap) - new Vector2((cap.Item.X + 0.5f) * 44, (cap.Item.Y + 0.5f) * 44); Vector2 Cell(int x, int y) => origin + new Vector2((x + 0.5f) * 44, (y + 0.5f) * 44); var item = cap.Item; Drag(Mid(cap), Cell(5, 3)); Assert.AreEqual((5, 3), (item.X, item.Y), "中で動かない"); Same("動かす");
        var b = Mine("bandage").Item; Drag(Mid(Mine("bandage")), Cell(4, 3)); Assert.IsTrue(st.Items.Contains(b) && !P.Items.Contains(b)); Assert.AreEqual((4, 3), (b.X, b.Y)); Same("しまう（引っぱる）"); Drag(Mid(Far("bandage")), Cell(5, 3)); Assert.AreEqual((4, 3), (b.X, b.Y), "ふさがった所へ動いた");
        P.Items.Clear(); had = ids.ToDictionary(i => i, All); Frames(30); var pocket = pack.Spots.First(k => k.Kind == PackScreen.Kind.Header && k.Fold == "Pockets"); var r = pack.Seen(pocket); Drag(Mid(Far("bandage")), new Vector2(r.x + 22, r.yMax + 22)); Assert.AreEqual(had["bandage"], P.CountOf("bandage")); Assert.AreEqual((0, 0), (P.Items[0].X, P.Items[0].Y)); Same("取り出す（引っぱる）");
        // 入りきらない時は、何も動かずに理由が出る
        var full = new Stash(1, 1); full.Insert(new ItemStack { Id = "rag" }); Shut(); pack.OpenStash(full); Frames(30); Tap(Mid(Mine("bandage"))); Tap(Mid(Main())); Assert.AreEqual(UiWords.Get("stash.full"), pack.Message); Assert.AreEqual(had["bandage"], P.CountOf("bandage")); Shut();
        // コントローラー：決めるで出し入れ、持って列をまたぐ
        hud.ForcedDevice = Device.Gamepad; pack.OpenStash(st); Frames(30); void Hit(Act a) { pack.Press(a, a); Frame(); Frames(12); } Shoot("stash_iphone_ja_pad", Sizes[1].s); pack.Choose(Far("bean_can")); Hit(Act.Confirm); Assert.AreEqual(had["bean_can"], P.CountOf("bean_can")); Same("決める"); pack.Choose(Mine("bean_can")); Hit(Act.Confirm); Assert.AreEqual(0, P.CountOf("bean_can")); Same("決めるでしまう");
        pack.Choose(Mine("bandage")); Hit(Act.Interact); Assert.IsTrue(pack.Carrying); for (int i = 0; i < 4; i++) Hit(Act.Right); for (int i = 0; i < 40 && P.CountOf("bandage") > 0; i++) { Hit(Act.Confirm); if (P.CountOf("bandage") > 0) Hit(i % 6 == 5 ? Act.Down : Act.Right); } Assert.AreEqual(0, P.CountOf("bandage"), "持って物入れへ渡せない"); Same("持って渡す"); Shut();
        // ふだんの画面に戻る。死んだら閉じる
        hud.ForcedDevice = Device.Touch; Open(); Assert.IsNull(pack.Stash); Assert.IsFalse(pack.Spots.Any(k => k.Kind == PackScreen.Kind.Far)); Shoot("stash_after", Sizes[1].s); Shut(); Assert.IsFalse(run.Blocked); pack.OpenStash(st); Frames(3); run.Game.Life.Body.Hurt(500, false, "infected"); for (int i = 0; i < 600 && pack.IsOpen; i++) yield return null; Assert.IsFalse(pack.IsOpen); Assert.IsNull(pack.Stash);
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 近くの物の欄が_足もとと分かれて出て_拾える()
    {
        run.enabled = false; yield return null; run.Game.Life.Dropped.Clear(); var near = new List<NearbyItem>(); bool found = false; foreach (var m in Vargsund.World.WorldMarker.All.Where(m => m.type == Vargsund.World.MarkerType.Loot)) { run.Game.Player.Place(m.transform.position, 0); near.Clear(); run.Loot.Nearby(near); if (near.Count(x => x.Spot >= 0 && x.Dropped == null) >= 2) { found = true; break; } }
        if (!found) foreach (var m in Vargsund.World.WorldMarker.All.Where(m => m.type == Vargsund.World.MarkerType.Loot)) { run.Game.Player.Place(m.transform.position, 0); near.Clear(); run.Loot.Nearby(near); if (near.Any(x => x.Spot >= 0 && x.Dropped == null)) { found = true; break; } } Assert.IsTrue(found, "世界に物が無い");
        var extra = S("apple"); P.Items.Add(extra); Assert.IsTrue(run.Loot.Drop(extra)); Open(); foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) { Words.Current = l; foreach (var (n, z) in Sizes) { hud.ForcedScreen = z; Frames(4); Shoot($"pack_{n}_{e}_found", z); } Assert.IsTrue(pack.GetComponentsInChildren<Text>().Any(t => t.enabled && t.text == UiWords.Get("pack.found")), "見出しが無い"); yield return null; } Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; Frames(4);
        var it = pack.Spots.First(s => s.Kind == PackScreen.Kind.Near && s.Near.Spot >= 0 && s.Near.Dropped == null); string id = it.Item.Id; int before = P.CountOf(id); pack.Choose(it); Frames(3); Tap(Mid(pack.Spots.Where(s => s.Kind == PackScreen.Kind.Button).OrderBy(s => s.R.x).First())); Assert.Greater(P.CountOf(id), before, "拾えない " + id); run.enabled = true; Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 開け閉めの音は_開く時と閉じる時に一つずつ()
    {
        IEnumerator Turn(Action open, Action close, string name) { for (float t = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t < 1.2f;) yield return null; int o = Played("ui_open"), c = Played("ui_close"); open(); Assert.AreEqual(o + 1, Played("ui_open"), name + " 開く"); yield return null; close(); Assert.AreEqual(c + 1, Played("ui_close"), name + " 閉じる"); yield return null; }
        yield return Turn(pack.Open, pack.Close, "持ち物"); yield return Turn(hud.Body.Open, hud.Body.Close, "体"); yield return Turn(hud.Settings.Open, hud.Settings.Close, "設定"); yield return Turn(() => run.Rest.Open(Letters.All[0]), run.Rest.Close, "手紙"); yield return Turn(hud.Guide.Open, hud.Guide.Close, "説明");
        for (float t = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t < 1.2f;) yield return null; int all = Played("ui_open") + Played("ui_close"); pack.Open(); for (float t = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t < 1.2f;) yield return null; hud.ForcedDevice = Device.Gamepad; pack.Press(Act.None, Act.Aim); pack.Refresh(0.02f); if (!hud.Body.IsOpen) { pack.Press(Act.None, Act.Aim); pack.Refresh(0.02f); } Assert.IsTrue(hud.Body.IsOpen); Assert.AreEqual(all + 2, Played("ui_open") + Played("ui_close"), "移る時に2つ重なった"); hud.Body.Close();
    }

    [UnityTest, Timeout(300000)] public IEnumerator 文字を大きくしても_持ち物があふれない()
    {
        bool had = PlayerPrefs.HasKey("text"); int old = PlayerPrefs.GetInt("text"); try
        {
            UserSettings.LargeText = true; hud.RebuildAll(); Open(); foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) { Words.Current = l; foreach (var (n, z) in Sizes) { hud.ForcedScreen = z; Frames(4); pack.Choose(Item("oilskin")); Frames(3); Shoot($"large_pack_{n}_{e}", z); pack.Choose(Item("flask")); Frames(3); Check($"large_pack_{n}_{e}_flask", z); } yield return null; }
        }
        finally { UserSettings.LargeText = false; if (had) PlayerPrefs.SetInt("text", old); else PlayerPrefs.DeleteKey("text"); UserSettings.Reload(); }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 起動の時に準備を済ませ_最初に開く時も_組み直さない()
    {
        // 準備：覆いの下で進み、音・操作・記録に跡を残さず、終わると消える
        int lives = run.Game.Book.Past.Count, sounds = run.Sound.Board.Played.Values.Sum(); hud.Warm(); yield return null; Assert.IsTrue(run.Blocked, "準備中に歩ける"); Assert.IsNotNull(GameObject.Find("Curtain"), "覆いが無い");
        for (int i = 0; i < 600 && !hud.Warmed; i++) yield return null; yield return null; Assert.IsTrue(hud.Warmed, "準備が終わらない"); Assert.IsNull(GameObject.Find("Curtain"), "覆いが残った"); Assert.IsFalse(run.Blocked, "操作が戻らない"); Assert.IsTrue(hud.Canvas.enabled);
        foreach (var o in new[] { pack.Canvas, hud.Body.Canvas, hud.Records.Canvas }) Assert.IsFalse(o.enabled, o.name + " が出たまま"); Assert.IsFalse(pack.IsOpen || hud.Body.IsOpen || hud.Records.IsOpen); Assert.AreEqual(0, Played("zip_bag_open_slow")); Assert.AreEqual(lives, run.Game.Book.Past.Count, "見本が記録に残った");

        // 最初の1回：準備で作った部品をそのまま使い、開いたその場で中身が出ている
        double First(string name, Canvas c, Action open, Func<bool> filled)
        {
            var page = c.transform.Find("Page"); Assert.IsNotNull(page, name + " の用意が無い"); int parts = c.GetComponentsInChildren<Graphic>(true).Length; var w = System.Diagnostics.Stopwatch.StartNew(); open(); Canvas.ForceUpdateCanvases(); double ms = w.Elapsed.TotalMilliseconds;
            Assert.IsTrue(c.enabled && filled(), name + " が空のまま出た"); Assert.AreSame(page, c.transform.Find("Page"), name + " を組み直した"); Debug.Log($"[UI] 最初に開く {name} {ms:F1} ms、増えた部品 {c.GetComponentsInChildren<Graphic>(true).Length - parts}"); return ms;
        }
        double a = First("持ち物", pack.Canvas, pack.Open, () => pack.Spots.Count > 10); yield return null; Shut(); double again = First("持ち物（2回目）", pack.Canvas, pack.Open, () => pack.Spots.Count > 10); yield return null; Shut();
        double b = First("体の状態", hud.Body.Canvas, hud.Body.Open, () => hud.Body.Taps.Count > 6); yield return null; hud.Body.Close();
        var life = new LifeRecord { Number = 1, SecondsAlive = 900, CauseOfDeath = "cold" }; run.Game.Book.Past.Add(life);
        double r = First("記録", hud.Records.Canvas, () => hud.Records.Show(life), () => true); yield return null; hud.Records.Close();
        Assert.Less(Math.Max(a, Math.Max(b, r)), 60, "最初の1回が遅い"); Assert.Less(a, again * 4 + 10, "1回目だけ遅い");
    }

    [UnityTest, Timeout(300000)] public IEnumerator 開いたまま何もしない時は_描き直さない()
    {
        Open(); run.enabled = pack.enabled = hud.enabled = false; Frames(120); int drawn = 0; foreach (var g in pack.GetComponentsInChildren<Graphic>()) g.RegisterDirtyVerticesCallback(() => drawn++);
        long m = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 300; i++) Frame(0.016f); long used = GC.GetAllocatedBytesForCurrentThread() - m; Debug.Log($"[UI] 持ち物 300 回の更新で ごみ {used} バイト、描き直し {drawn} 回"); Assert.AreEqual(0, drawn);
        var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 20; i++) { pack.Choose(Item(i % 2 == 0 ? "apple" : "bandage")); Frame(0.016f); } Debug.Log($"[UI] 持ち物の並べ直し 1 回 {w.Elapsed.TotalMilliseconds / 20:F2} ms（この Mac で）"); yield return null;
    }
}
#endif
