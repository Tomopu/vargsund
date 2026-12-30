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

/// <summary>探索中の画面を、本物の世界の上で3つの大きさで撮り、押せる範囲・重なり・文字切れを数で調べる。</summary>
public class HudTests
{
    static readonly (string name, UiScreen s)[] Sizes =
    {
        ("iphone_small", new UiScreen { Pixels = new Vector2(1334, 750), Safe = new Rect(0, 0, 1334, 750), PixelsPerPoint = 2 }),
        ("iphone", new UiScreen { Pixels = new Vector2(2622, 1206), Safe = new Rect(186, 60, 2250, 1146), PixelsPerPoint = 3 }),
        ("ipad", new UiScreen { Pixels = new Vector2(2752, 2064), Safe = new Rect(0, 40, 2752, 1976), PixelsPerPoint = 2 }),
    };
    string dir; WorldRun run; Hud hud; Language was;

    [UnitySetUp] public IEnumerator Up()
    {
        was = Words.Current; dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>();
        run.PlayerLook = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/SurvivorM/SurvivorM.prefab");
        run.Override = default(ControlFrame); run.Begin(dir, 3); hud = Hud.Attach(run); plain = new ControlSettings(); hud.Use(plain); hud.ForcedDevice = Device.Touch;
        yield return null;
    }
    [TearDown] public void Down() { Words.Current = was; UnityEngine.Object.Destroy(hud.gameObject); UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    void Shoot(string name, UiScreen s, ControlSettings used = null)
    { hud.ForcedScreen = s; hud.Refresh(1); UiShot.Take(name, s, run.Eye, hud.Canvas, cam => Check(name, s, cam, used)); }

    static Rect Pixels(RectTransform r, Camera cam)
    { var w = new Vector3[4]; r.GetWorldCorners(w); Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, w[0]), b = RectTransformUtility.WorldToScreenPoint(cam, w[2]); return Rect.MinMaxRect(a.x, a.y, b.x, b.y); }

    void Check(string name, UiScreen s, Camera cam, ControlSettings used)
    {
        var bad = new List<string>(); float worst = 0;
        if (hud.ForcedDevice == Device.Touch)
        {
            var reader = new TouchReader(); reader.Apply(used ?? plain, s.Tablet, s.Safe, s.PixelsPerPoint);
            Assert.AreEqual(reader.Buttons.Count, hud.Knobs.Count);
            for (int i = 0; i < hud.Knobs.Count; i++)
            {
                var b = reader.Buttons[i]; var k = hud.Knobs[i]; Assert.AreEqual(b.Act, k.Piece.Act); var r = Pixels(k.Face.rectTransform, cam);
                worst = Mathf.Max(worst, (r.center - b.Centre).magnitude, Mathf.Abs(r.width / 2 - b.Radius)); if (k.Piece.Size < 44) bad.Add("小さい " + b.Act);
            }
            var st = Pixels(hud.StickRoot, cam); worst = Mathf.Max(worst, (st.center - reader.StickCentre).magnitude, Mathf.Abs(st.width / 2 - reader.StickRadius));
            if (worst > 0.1f) bad.Add("押せる範囲とのずれ " + worst + "px");
        }
        // 見えている部品どうしの重なりと、安全領域の外
        var shown = new List<(string n, Rect r, bool round)>();
        foreach (Transform side in hud.transform.GetChild(hud.transform.childCount - 1))
        {
            if (!side.gameObject.activeInHierarchy || side.name == "Aim") continue;
            if (side.name == "Touch" || side.name == "Pad") { foreach (RectTransform c in side) if (c.gameObject.activeInHierarchy) shown.Add((c.name, Pixels(c, cam), side.name == "Touch")); }
            else if (side.name == "Signs") { foreach (var i in side.GetComponentsInChildren<Image>()) if (i.enabled && i.name != "icon" && i.name != "ring") shown.Add(("Signs", Pixels(i.rectTransform, cam), false)); }
            else shown.Add((side.name, Pixels((RectTransform)side, cam), side.name == "Vital"));
        }
        var safe = new Rect(s.Safe.x - 1, s.Safe.y - 1, s.Safe.width + 2, s.Safe.height + 2);
        for (int i = 0; i < shown.Count; i++)
        {
            var a = shown[i]; if (!safe.Contains(a.r.min) || !safe.Contains(a.r.max)) bad.Add("安全領域の外 " + a.n + a.r);
            for (int j = i + 1; j < shown.Count; j++)
            {
                var b = shown[j]; if (a.n == b.n || !a.r.Overlaps(b.r)) continue;
                if (a.round && b.round && (a.r.center - b.r.center).magnitude >= (a.r.width + b.r.width) / 2) continue;
                bad.Add($"重なり {a.n} × {b.n}");
            }
        }
        bad.AddRange(EdgeRule.Broken(hud.Canvas, s)); int letters = 0;
        foreach (var t in hud.GetComponentsInChildren<Text>())
        {
            if (!t.isActiveAndEnabled || t.text.Length == 0) continue; letters++;
            if (t.preferredWidth > t.rectTransform.rect.width + 1) bad.Add("文字切れ " + t.text); if (t.text.Contains("hud.") || t.text.Contains("item.")) bad.Add("語が無い " + t.text); if (t.fontSize < 11) bad.Add("小さい文字 " + t.text);
        }
        Debug.Log($"[UI] {name} 部品 {shown.Count} 文字 {letters} 押せる範囲とのずれ最大 {worst:F3}px 問題 {bad.Count} {string.Join(" / ", bad)}");
        problems.AddRange(bad.Select(b => name + ": " + b));
    }
    readonly List<string> problems = new List<string>(); ControlSettings plain;

    void Give(string id, int count, int loaded = 0) => run.Game.Life.Pack.Add(new ItemStack { Id = id, Count = count, Loaded = loaded, Condition = 0.8f });
    void Hold(string id) { var p = run.Game.Life.Pack; p.Equip(p.Items.First(i => i.Id == id)); }

    [UnityTest, Timeout(240000)] public IEnumerator 三つの大きさで_絵と押せる範囲が合い_重なりと文字切れが無い()
    {
        var body = run.Game.Life.Body; Give("pistol", 1, 5); Give("pistol_round", 12); Hold("pistol");
        // 手の届く物の前に立つ
        yield return Near();
        foreach (var l in new[] { Language.Japanese, Language.English })
        {
            Words.Current = l; hud.Rebuild(); string e = l == Language.Japanese ? "ja" : "en";
            body.Health = 100; body.Water = 88; body.Food = 82; body.Stamina = 100; body.Temperature = 36.8f;
            foreach (var (n, s) in Sizes) { Shoot($"hud_{n}_{e}", s); yield return null; }
            body.Health = 18; body.Water = 16; body.Food = 48; body.Stamina = 46; body.Temperature = 35.2f; body.Wetness = 0.6f;
            body[Region.LeftArm].Open = 1; body[Region.RightLeg].Broken = true; if (!body.Has(Illness.FoodPoisoning)) body.Catch(Illness.FoodPoisoning, 0);
            if (run.Game.Life.Pack.CountOf("bandage") == 0) Give("bandage", 2);
            Assert.IsTrue(run.Game.Use(run.Game.Life.Pack.Items.First(i => i.Id == "bandage"))); for (float t = 0; t < 1.6f && run.Game.Using.Busy; t += Mathf.Min(Time.deltaTime, 0.05f)) yield return null;
            foreach (var (n, s) in Sizes) { Shoot($"hud_{n}_{e}_bad", s); Assert.IsTrue(run.Game.Using.Busy); Assert.IsTrue(hud.GetComponentsInChildren<RectTransform>().Any(r => r.name == "Using"), "使用中の表示が無い"); }
            run.Game.Using.Cancel(); yield return null; hud.Refresh(0.1f); Assert.IsFalse(hud.GetComponentsInChildren<RectTransform>().Any(r => r.name == "Using"), "中断しても残る");
            hud.ForcedDevice = Device.Gamepad; foreach (var (n, s) in Sizes) { Shoot($"hud_{n}_{e}_pad", s); yield return null; } hud.ForcedDevice = Device.Touch;
            body[Region.LeftArm].Open = 0; body[Region.RightLeg].Broken = false; body.Illnesses.Clear(); body.Wetness = 0;
        }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(240000)] public IEnumerator 足もとに置いた物も_名前が出て_拾うと消える()
    {
        yield return Near(); hud.ForcedScreen = Sizes[1].s; hud.Refresh(1); var seen = run.InReach.Item; Assert.IsNotNull(seen, "近くに物が無い");
        Text Name() => hud.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "name");
        StringAssert.StartsWith(seen.Type.Name, Name().text);
        Give("apple", 1); var apple = run.Game.Life.Pack.Items.First(i => i.Id == "apple"); run.Loot.Drop(apple); yield return null;
        // 前にある物を拾い終えると、置いた物の番になる
        for (int k = 0; k < 12 && run.InReach.Item != null && run.InReach.Dropped == null; k++) { run.Override = new ControlFrame { Held = Act.Interact, Pressed = Act.Interact }; yield return null; run.Override = default(ControlFrame); yield return null; }
        hud.Refresh(1); var now = run.InReach.Item; Debug.Log($"[UI] 置いた物 {now?.Id} dropped={run.InReach.Dropped != null} 表示 {Name()?.text}");
        if (now != null) StringAssert.StartsWith(now.Type.Name, Name().text); else Assert.IsNull(Name(), "何も無いのに名前が残る");
    }

    string Label() => hud.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "name" && t.transform.parent.name == "Find")?.text;
    string KnobIcon() => hud.Knobs.First(k => k.Piece.Act == Act.Interact).Icon.sprite.name;
    void Set(Offer o) => typeof(WorldRun).GetProperty("Offer").SetValue(run, o);

    [UnityTest, Timeout(300000)] public IEnumerator 拾うの札_着く物は着る_持てる武器は持つ_と書き_跳ぶの絵は越えられる時だけ替わる()
    {
        run.enabled = false; yield return null; var iphone = Sizes.First(x => x.name == "iphone").s; var pack = run.Game.Life.Pack; var reach = typeof(WorldRun).GetProperty("InReach");
        void Near(string id) { var i = new ItemStack { Id = id, Count = 1, Condition = 0.8f }; reach.SetValue(run, new NearbyItem { Item = i }); Set(new Offer { Key = "offer.take", Icon = "search", Name = i.Type.Name, Enabled = true }); }
        foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") })
        {
            Words.Current = l; hud.Rebuild();
            pack.Held = pack.Coat = pack.Bag = pack.Back = pack.Hip = pack.Head = pack.Vest = pack.Gloves = pack.Trousers = pack.Shoes = null;
            foreach (var (id, key, icon) in new[] { ("wool_coat", "take.wear", "sl_coat"), ("wool_cap", "take.head", "sl_head"), ("work_gloves", "take.gloves", "sl_gloves"), ("rubber_boots", "take.legs", "sl_shoes"), ("canvas_bag", "take.bag", "bag"), ("rifle", "take.hold", "hold"), ("bandage", null, "search") })
            {
                Near(id); Shoot($"take_{id}_{e}", iphone); string name = Words.Get("item." + id); Assert.AreEqual(key == null ? name : string.Format(UiWords.Get(key), name), Label(), id); Assert.AreEqual("icon/" + icon, KnobIcon(), id); yield return null;
            }
            // 塞がれば、持ち物が変わっただけで言葉も変わる
            pack.Held = new ItemStack { Id = "rifle", Count = 1, Condition = 0.8f }; Near("rifle"); hud.Refresh(1); Assert.AreEqual(string.Format(UiWords.Get("take.back"), Words.Get("item.rifle")), Label()); pack.Back = new ItemStack { Id = "rifle", Count = 1, Condition = 0.8f }; hud.Refresh(1); Assert.AreEqual(Words.Get("item.rifle"), Label());
            pack.Shoes = new ItemStack { Id = "worn_shoes", Count = 1, Condition = 0.5f }; Near("rubber_boots"); hud.Refresh(1); Assert.AreEqual(string.Format(UiWords.Get("take.change"), Words.Get("item.rubber_boots")), Label()); pack.Shoes = new ItemStack { Id = "rubber_boots", Count = 1, Condition = 0.5f }; hud.Refresh(1); Assert.AreEqual(Words.Get("item.rubber_boots"), Label());
        }
        string Leap() => hud.Knobs.First(k => k.Piece.Act == Act.Vault).Icon.sprite.name; bool wall = false; Assert.AreEqual("icon/jump", Leap()); hud.Hurdle = () => wall; foreach (bool w in new[] { true, false }) { wall = w; for (float t = Time.unscaledTime; Time.unscaledTime - t < 0.3f;) { yield return null; hud.Refresh(0.02f); } Assert.AreEqual(w ? "icon/vault" : "icon/jump", Leap()); if (w) Shoot("hud_iphone_ja_vault", iphone); }
    }

    [UnityTest, Timeout(300000)] public IEnumerator 調べるの札に_すべての行動が出て_文字があふれない()
    {
        run.enabled = false; yield return null; var iphone = Sizes.First(x => x.name == "iphone").s;
        var all = new (string key, string icon, string name, bool on, string want)[] { ("offer.take", "search", "item.firewood", true, "search"), ("offer.door_open", "door", null, true, "door"), ("offer.door_close", "door", null, true, "door"), ("offer.door_locked", "door", null, false, "lock"), ("offer.door_broken", "door", null, false, "door"), ("offer.fill", "fill", null, true, "fill"), ("offer.drink", "fill", null, true, "fill"),
            ("offer.fish", "fish", null, true, "fish"), ("offer.fire_add", "fire", null, true, "flame"), ("offer.fire_relight", "fire", null, false, "flame"), ("offer.boil", "boil", null, true, "boil"), ("offer.cook", "cook", "item.raw_fish", true, "cook"), ("offer.rest", "rest", null, true, "rest"), ("offer.read", "read", null, true, "read") };
        foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") })
        {
            Words.Current = l; hud.Rebuild();
            foreach (var a in all)
            {
                var o = new Offer { Key = a.key, Icon = a.icon, Name = a.name == null ? null : Words.Get(a.name), Enabled = a.on }; Set(o); Shoot($"offer_{a.key.Substring(6)}_{e}", iphone);
                Assert.AreEqual(o.Text, Label(), a.key); Assert.AreNotEqual(a.key, Label(), "語が無い " + a.key); Assert.IsFalse(Label().Contains("{"), a.key); Assert.AreEqual("icon/" + a.want, KnobIcon(), a.key); yield return null;
            }
            Set(default); hud.Refresh(1); Assert.IsNull(Label(), "離れても札が残る"); Assert.AreEqual("icon/search", KnobIcon());
        }
    }

    [UnityTest, Timeout(300000)] public IEnumerator 時間のかかる行動は_弧と言葉で進み_中断すると消え_知らせは3秒で消える()
    {
        run.enabled = false; yield return null; var iphone = Sizes.First(x => x.name == "iphone").s; var d = run.Doing; Image Arc() => hud.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == "arc" && i.transform.parent.name == "Using"); string Word() => hud.GetComponentsInChildren<Text>().FirstOrDefault(t => t.name == "word" && t.enabled && t.transform.parent.name == "Using")?.text;
        foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) foreach (var (key, icon) in new[] { ("offer.fish", "fish"), ("act.fire", "fire"), ("offer.cook", "cook"), ("offer.boil", "boil"), ("offer.fill", "fill"), ("offer.drink", "fill"), ("offer.fire_add", "fire"), ("act.purify", "fill") })
        {
            Words.Current = l; hud.Rebuild(); Set(new Offer { Key = "offer.fish", Icon = "fish", Enabled = true }); Assert.IsTrue(d.Begin(key, icon, 10, null)); d.Tick(4); Shoot($"doing_{key.Substring(key.IndexOf('.') + 1)}_{e}", iphone);
            Assert.AreEqual(0.4f, Arc().fillAmount, 0.02f, key); Assert.IsFalse(Word().StartsWith("doing."), "語が無い " + key); Assert.IsNull(Label(), "進んでいる間も札が出る"); d.Tick(2); hud.Refresh(0.02f); Assert.AreEqual(0.6f, Arc().fillAmount, 0.02f); d.Cancel(); hud.Refresh(0.02f); Assert.IsNull(Arc(), "中断しても残る"); yield return null;
        }
        Set(default); foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") })
        {
            Words.Current = l; hud.Rebuild(); hud.Refresh(0.02f); foreach (var key in new[] { "tell.rest_hunted", "tell.rest_bleeding", "tell.rest_cold", "tell.rest_hungry", "tell.woken", "tell.rested", "tell.no_matches", "tell.too_wet", "tell.fire_failed", "tell.no_bite", "tell.pack_full", "offer.fire_add" })
            { run.Camp.Tell(key); hud.ForcedScreen = iphone; hud.Refresh(0.02f); var t = hud.GetComponentsInChildren<Text>().First(x => x.transform.parent.name == "Note"); Assert.IsFalse(t.text.StartsWith("tell."), key); Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 1); if (key == "tell.rest_hungry") Shoot($"tell_{e}", iphone); }
            for (int i = 0; i < 40; i++) hud.Refresh(0.1f); Assert.IsNull(hud.Note); Assert.IsFalse(hud.GetComponentsInChildren<Text>().Any(x => x.transform.parent.name == "Note"), "知らせが残った");
        }
        run.enabled = true;
    }

    [UnityTest, Timeout(400000)] public IEnumerator 文字を大きくしても_遊んでいる間の画面があふれない()
    {
        bool had = PlayerPrefs.HasKey("text"); int old = PlayerPrefs.GetInt("text"); run.enabled = false; yield return null; var bad = new List<string>(); try
        {
            UserSettings.LargeText = true; hud.RebuildAll(); run.Game.Life.Pack.Equip(new ItemStack { Id = "pistol", Count = 1, Condition = 0.9f, Loaded = 5 }, Slot.Hand); run.Game.Life.Pack.Add(new ItemStack { Id = "pistol_round", Count = 12, Condition = 1 });
            foreach (var (l, e) in new[] { (Language.Japanese, "ja"), (Language.English, "en") }) foreach (var (n, z) in Sizes) foreach (var d in new[] { Device.Touch, Device.Gamepad }) foreach (var (key, icon, name) in new[] { ("offer.cook", "cook", "item.raw_fish"), ("offer.door_locked", "door", null) })
            {
                Words.Current = l; hud.ForcedDevice = d; hud.ForcedScreen = z; hud.Rebuild(); Set(new Offer { Key = key, Icon = icon, Name = name == null ? null : Words.Get(name), Enabled = true }); run.Camp.Tell("tell.rest_hungry"); hud.Refresh(0.02f); hud.Refresh(0.02f); if (key == "offer.cook") UiShot.Take($"large_hud_{n}_{e}_{d}", z, run.Eye, hud.Canvas);
                Vector2 area = z.SafePoints; var root = (RectTransform)hud.GetComponentsInChildren<RectTransform>().First(r => r.name == "Safe"); var seen = new List<(string t, Rect r)>(); foreach (var t in hud.GetComponentsInChildren<Text>().Where(t => t.enabled && t.text.Length > 0))
                { var c = new Vector3[4]; t.rectTransform.GetWorldCorners(c); Vector2 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]); float w = t.preferredWidth, x = t.alignment == TextAnchor.MiddleRight ? b.x - w : t.alignment == TextAnchor.MiddleCenter ? (a.x + b.x - w) / 2 : a.x, m = (a.y + b.y) / 2, h = t.fontSize * 0.45f; var r = Rect.MinMaxRect(x, m - h, x + w, m + h); if (r.xMin < -1 || r.xMax > area.x + 1) bad.Add($"{n} {e} {d}: 画面の外 {t.text}"); foreach (var o in seen) if (o.r.Overlaps(r)) bad.Add($"{n} {e} {d}: 重なり {o.t} × {t.text}"); seen.Add((t.text, r)); }
            }
        }
        finally { UserSettings.LargeText = false; if (had) PlayerPrefs.SetInt("text", old); else PlayerPrefs.DeleteKey("text"); UserSettings.Reload(); run.enabled = true; }
        Assert.IsEmpty(bad, string.Join("\n", bad.Distinct()));
    }

    static readonly string[] guns = { "pistol", "pistol_45", "revolver", "smg", "shotgun_pump", "shotgun_double", "rifle", "sniper", "assault_ak", "assault_ar" };
    static bool Known(string id) { try { return Catalog.Get(id) != null; } catch (KeyNotFoundException) { return false; } }

    [UnityTest, Timeout(300000)] public IEnumerator 武器の札は_銃が増えて桁が増えても崩れず_スタミナの色は減っても変わらない()
    {
        run.enabled = false; yield return null; var p = run.Game.Life.Pack; int n = 0; var body = run.Game.Life.Body;
        foreach (var id in guns.Where(Known))
        {
            p.Held = new ItemStack { Id = id, Count = 1, Loaded = Mathf.Max(1, Catalog.Get(id).Magazine), Condition = 0.8f }; p.Back = new ItemStack { Id = "rifle", Count = 1, Loaded = 5, Condition = 0.7f }; p.Hip = new ItemStack { Id = "pistol", Count = 1, Loaded = 8, Condition = 0.7f };
            foreach (var (z, s) in Sizes) { Shoot($"gun_{z}_{id}", s); if (n == 0) { hud.ForcedDevice = Device.Gamepad; Shoot($"gun_{z}_{id}_pad", s); hud.ForcedDevice = Device.Touch; } } n++; yield return null;
        }
        Debug.Log("[UI] 試した銃 " + n);
        // 予備が3桁でも収まる
        p.Held = new ItemStack { Id = "pistol", Count = 1, Loaded = 100, Condition = 0.8f }; for (int i = 0; i < 40; i++) p.Items.Add(new ItemStack { Id = "pistol_round", Count = 24, In = Container.Pockets }); foreach (var (z, s) in Sizes) { hud.Rebuild(); Shoot($"gun_{z}_many", s); foreach (var t in hud.GetComponentsInChildren<Text>().Where(t => t.transform.parent.name == "Weapon")) Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 0.5f, "札からはみ出す " + t.text); } p.Items.RemoveAll(i => i.Id == "pistol_round");
        // 背中・腰が空でも、入れ替えられる時は濃く、できない時は薄い
        p.Held = p.Back = p.Hip = null; foreach (var (z, s) in Sizes) Shoot($"gun_{z}_none", s); Assert.Less(hud.Knobs.First(k => k.Piece.Act == Act.NextWeapon).Group.alpha, 0.6f);
        Image Arc() => hud.StickRoot.GetComponentsInChildren<Image>().First(i => i.name == "stamina"); hud.ForcedScreen = Sizes[1].s; float last = 2; foreach (float v in new[] { 100f, 60, 25, 4 }) { body.Stamina = v; hud.Refresh(0.02f); Assert.AreEqual(Tone.Stamina, Arc().color, "色が変わった"); Assert.Less(Arc().fillAmount, last); last = Arc().fillAmount; Shoot($"stamina_{v:F0}", Sizes[1].s); }
        run.enabled = true; Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(200000)] public IEnumerator 覗いている間は_照準の印が消え_札と上のボタンだけが薄くなり_つまみは枠の縁まで動く()
    {
        run.enabled = false; yield return null; run.Game.Life.Pack.Held = new ItemStack { Id = "rifle", Count = 1, Loaded = 5, Condition = 0.8f }; hud.ForcedScreen = Sizes[1].s; typeof(WorldRun).GetProperty("Aiming").SetValue(run, true); hud.ForcedLook = 0; hud.Refresh(0.02f); yield return null; hud.Refresh(0.02f);      // 作り直す前の部品が消えるのを待つ
        Image Dot() => hud.GetComponentsInChildren<Image>(true).First(i => i.name == "Aim"); float Of(Act a) => hud.Knobs.First(k => k.Piece.Act == a).Group.alpha; float Plate() => hud.GetComponentsInChildren<CanvasGroup>().First(g => g.name == "Weapon").alpha; Assert.IsTrue(Dot().enabled); Assert.AreEqual(1, Plate(), 0.01f); float fire = Of(Act.Attack), pause = Of(Act.Pause);
        hud.ForcedLook = 0.1f; hud.Refresh(0.02f); Assert.IsFalse(Dot().enabled, "覗き始めても印が残る"); hud.ForcedLook = 1; hud.Refresh(0.02f); hud.Refresh(0.02f); Assert.Less(Plate(), 0.35f); Assert.Less(Of(Act.Pause), pause * 0.35f); foreach (var a in new[] { Act.Attack, Act.Aim, Act.Crouch }) Assert.Greater(Of(a), 0.9f, a + " まで薄い"); Assert.AreEqual(fire, Of(Act.Attack)); Assert.AreEqual(0, hud.Ring.Showing); UiShot.Take("look_iphone", Sizes[1].s, run.Eye, hud.Canvas);
        hud.ForcedLook = null; typeof(WorldRun).GetProperty("Aiming").SetValue(run, false); hud.Refresh(0.02f);
        // 倒しきると、つまみの縁が枠の縁に届き、はみ出さない
        typeof(WorldRun).GetProperty("Frame").SetValue(run, new ControlFrame { MoveX = 0, MoveY = 1 }); hud.Refresh(0.02f); var knob = (RectTransform)hud.StickRoot.Find("knob"); float r = hud.StickRoot.sizeDelta.x / 2, reach = knob.anchoredPosition.y - r + knob.sizeDelta.y / 2; Assert.Greater(reach, r * 0.95f, "縁まで動かない"); Assert.LessOrEqual(reach, r * 1.04f, "枠からはみ出す"); run.enabled = true;
    }

    [UnityTest] public IEnumerator 起動の知らせで_画面が1つだけ出る()
    {
        UnityEngine.Object.Destroy(hud.gameObject); yield return null; Assert.IsEmpty(UnityEngine.Object.FindObjectsByType<Hud>(FindObjectsSortMode.None));
        var ready = (Action<WorldRun>)typeof(GameBoot).GetField("Ready", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        Assert.IsNotNull(ready, "つながっていない"); ready(run); yield return null;
        var all = UnityEngine.Object.FindObjectsByType<Hud>(FindObjectsSortMode.None); Assert.AreEqual(1, all.Length); hud = all[0]; Assert.AreSame(run, hud.Run);
    }

    IEnumerator Near()
    {
        if (run.Infected.Homes is List<Vargsund.World.WorldMarker> homes) homes.Clear(); run.Infected.Reset();      // 開始地点は毎回変わる。殴られて手当てが途切れないよう、画面の試験では感染者を出さない
        foreach (var m in Vargsund.World.WorldMarker.All.Where(m => m.type == Vargsund.World.MarkerType.Loot).OrderBy(m => (m.transform.position - run.Game.Player.transform.position).sqrMagnitude).Take(160))
        {
            for (int k = 0; k < 4; k++)
            {
                Vector3 from = m.transform.position + Quaternion.Euler(0, k * 90, 0) * Vector3.back * 1.3f; if (!UnityEngine.AI.NavMesh.SamplePosition(from, out var h, 1, UnityEngine.AI.NavMesh.AllAreas)) continue;
                Vector3 d = m.transform.position - h.position; if (d.y < 0.55f) continue;      // 棚や机の上の物を選ぶと、真下を向かずに済む
                run.Game.Player.Place(h.position + Vector3.up * 0.05f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                yield return null; float down = Mathf.Atan2(d.y - 1.6f, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg; run.Override = new ControlFrame { LookY = Mathf.Clamp(down, -22, 10) + run.Game.Player.Pitch }; yield return null; run.Override = default(ControlFrame); yield return null;
                if (run.InReach.Item != null && run.Offer.Key == "offer.take") yield break;
            }
        }
    }

    [UnityTest, Timeout(240000)] public IEnumerator 変化が無い時は_文字も絵も作り直さず_ごみを出さない()
    {
        Give("pistol", 1, 5); Give("pistol_round", 12); Hold("pistol"); hud.ForcedScreen = Sizes[1].s; for (int i = 0; i < 10; i++) { hud.Refresh(0.3f); yield return null; }
        run.enabled = false; hud.enabled = false; hud.Refresh(0.016f); int drawn = 0; foreach (var g in hud.GetComponentsInChildren<Graphic>()) g.RegisterDirtyVerticesCallback(() => drawn++);
        long before = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 300; i++) hud.Refresh(0.016f); long used = GC.GetAllocatedBytesForCurrentThread() - before;
        Debug.Log("[UI] 書体 " + UiKit.Regular.name + " / " + UiKit.Bold.name + " 候補 " + string.Join(",", Font.GetOSInstalledFontNames().Where(f => f.Contains("Hira")))); Debug.Log($"[UI] 300 回の更新で ごみ {used} バイト、描き直し {drawn} 回"); Assert.AreEqual(0, drawn); Assert.Less(used, 1024);
        var watch = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 1000; i++) hud.Refresh(0.016f); Debug.Log($"[UI] 更新 1 回 {watch.Elapsed.TotalMilliseconds / 1000:F4} ms（この Mac で）");
    }

    [UnityTest, Timeout(240000)] public IEnumerator 左利きの配置でも_体の状態とボタンが重ならない()
    {
        Give("pistol", 1, 5); Give("pistol_round", 12); Hold("pistol"); var c = new ControlSettings(); c.Phone = c.Phone.Mirrored(); c.Tablet = c.Tablet.Mirrored(); hud.Use(c);
        run.Game.Life.Body[Region.LeftArm].Open = 1; run.Game.Life.Body.Temperature = 35.2f; hud.ForcedDevice = Device.Touch; yield return null;
        foreach (var (n, s) in Sizes)
        {
            Shoot($"hud_{n}_left", s, c); yield return null;
        }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }
}
#endif
