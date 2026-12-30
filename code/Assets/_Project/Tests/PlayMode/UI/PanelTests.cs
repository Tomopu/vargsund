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

/// <summary>体の状態と記録。3つの大きさと日英で撮り、押せる範囲・重なり・文字切れを数で調べる。</summary>
public class PanelTests
{
    static readonly (string name, UiScreen s)[] Sizes =
    {
        ("iphone_small", new UiScreen { Pixels = new Vector2(1334, 750), Safe = new Rect(0, 0, 1334, 750), PixelsPerPoint = 2 }),
        ("iphone", new UiScreen { Pixels = new Vector2(2622, 1206), Safe = new Rect(186, 60, 2250, 1146), PixelsPerPoint = 3 }),
        ("ipad", new UiScreen { Pixels = new Vector2(2752, 2064), Safe = new Rect(0, 40, 2752, 1976), PixelsPerPoint = 2 }),
    };
    static readonly (Language l, string e)[] Tongues = { (Language.Japanese, "ja"), (Language.English, "en") };
    string dir; WorldRun run; Hud hud; Language was; readonly List<string> problems = new List<string>();
    Survivor Body => run.Game.Life.Body;

    [UnitySetUp] public IEnumerator Up()
    {
        problems.Clear(); was = Words.Current; Words.Current = Language.Japanese; dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/World.unity", new LoadSceneParameters(LoadSceneMode.Single)); yield return null;
        run = new GameObject("Run").AddComponent<WorldRun>(); run.PlayerLook = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/SurvivorM/SurvivorM.prefab");
        run.Override = default(ControlFrame); run.Begin(dir, 3); hud = Hud.Attach(run); hud.Use(new ControlSettings()); hud.ForcedDevice = Device.Touch; hud.ForcedScreen = Sizes[1].s;
        hud.Body.Pointer.Fake = new List<Finger>(); hud.Records.Pointer.Fake = new List<Finger>(); hud.Pack.Pointer.Fake = new List<Finger>(); hud.Menu.Pointer.Fake = new List<Finger>(); hud.Settings.Pointer.Fake = new List<Finger>(); hud.Layout.Pointer.Fake = new List<Finger>(); hud.Bind.Pointer.Fake = new List<Finger>(); yield return null; yield return null;
    }
    [TearDown] public void Down() { Words.Current = was; UnityEngine.Object.Destroy(hud.gameObject); UnityEngine.Object.Destroy(run.gameObject); UnityEngine.Object.Destroy(run.Game.Player.gameObject); }

    static void Frames(UiPanel p, int n) { for (int i = 0; i < n; i++) p.Refresh(0.02f); }
    static void Put(UiPanel p, Vector2 a, bool began, bool ended) { p.Pointer.Fake.Clear(); p.Pointer.Fake.Add(new Finger { Id = 1, At = new Vector2(p.PageOrigin.x + a.x, p.PageOrigin.y - a.y) * p.Screen.PixelsPerPoint, Began = began, Ended = ended }); p.Refresh(0.02f); }
    static void Touch(UiPanel p, string id)
    {
        var t = p.Taps.FirstOrDefault(x => x.Id == id); Assert.IsNotNull(t, "押す所が無い " + id + "：" + string.Join(",", p.Taps.Select(x => x.Id)));
        Vector2 c = p.Seen(t).center; Put(p, c, true, false); Put(p, c, false, true); p.Pointer.Fake.Clear(); Frames(p, 2);
    }

    void Shoot(UiPanel p, string name, UiScreen s) { hud.ForcedScreen = s; Frames(p, 3); UiShot.Take(name, s, run.Eye, p.Canvas); Check(p, name, s); }

    void Check(UiPanel p, string name, UiScreen s)
    {
        var bad = new List<string>(); float k = s.PixelsPerPoint; var safe = Rect.MinMaxRect(s.Safe.x / k, s.Safe.y / k, s.Safe.xMax / k, s.Safe.yMax / k); var seen = new List<(string id, Rect r)>();
        bool Beside(string a, string b) => a.StartsWith("card") || b.StartsWith("card") || p is LayoutScreen && a.StartsWith("piece.") && b.StartsWith("piece.") || Enum.TryParse<Region>(a, out _) && Enum.TryParse<Region>(b, out _);      // 体の部位は隣り合うので、縁の重なりは許す
        foreach (var t in p.Taps)
        {
            var r = p.Seen(t); if (Mathf.Min(r.width, r.height) < 43.9f) bad.Add($"小さい {t.Id} {r.width:F0}x{r.height:F0}"); if (t.Scroll != null && !t.Scroll.View.Overlaps(r)) continue;
            Vector2 a = new Vector2(p.PageOrigin.x + r.x, p.PageOrigin.y - r.yMax), b = a + r.size; if (!t.Id.StartsWith("card.") && (a.x < safe.x - 1 || b.x > safe.xMax + 1 || t.Scroll == null && (a.y < safe.y - 1 || b.y > safe.yMax + 1))) bad.Add($"安全領域の外 {t.Id} {a} {b}");
            foreach (var o in seen) if (!Beside(o.id, t.Id) && o.r.xMin < r.xMax - 1 && r.xMin < o.r.xMax - 1 && o.r.yMin < r.yMax - 1 && r.yMin < o.r.yMax - 1) bad.Add($"重なり {o.id} × {t.Id}"); seen.Add((t.Id, r));
        }
        var texts = p.GetComponentsInChildren<Text>().Where(t => t.enabled && t.text.Length > 0 && t.horizontalOverflow != HorizontalWrapMode.Wrap).ToArray(); var root = p.transform;
        Rect Box(Text t)
        {
            var c = new Vector3[4]; t.rectTransform.GetWorldCorners(c); Vector2 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]); float w = t.preferredWidth, x = t.alignment == TextAnchor.MiddleRight ? b.x - w : t.alignment == TextAnchor.MiddleCenter ? (a.x + b.x - w) / 2 : a.x, m = (a.y + b.y) / 2, h = t.fontSize * 0.45f; return Rect.MinMaxRect(x, m - h, x + w, m + h);
        }
        foreach (var t in texts)
        {
            if (t.text.EndsWith("…")) bad.Add("省略 " + t.text); if (t.preferredWidth > t.rectTransform.rect.width + 1.5f) bad.Add("はみ出し " + t.text); if (t.fontSize < 11) bad.Add("小さい文字 " + t.text);
            if (new[] { "craft.", "make.", "tell.", "body.", "rec.", "stat.", "cause.", "note.", "symptom.", "menu.", "set.", "lay.", "bind.", "act.", "guide.", "map.", "fact.", "{" }.Any(t.text.Contains)) bad.Add("語が無い " + t.text);
        }
        for (int i = 0; i < texts.Length; i++) for (int j = i + 1; j < texts.Length; j++) if (texts[i].GetComponentInParent<RectMask2D>() == texts[j].GetComponentInParent<RectMask2D>() && Box(texts[i]).Overlaps(Box(texts[j]))) bad.Add($"文字の重なり {texts[i].text} × {texts[j].text}");
        bad.AddRange(EdgeRule.Broken(p, s)); Debug.Log($"[UI] {name} 押せる所 {p.Taps.Count} 文字 {texts.Length} 問題 {bad.Count} {string.Join(" / ", bad)}"); problems.AddRange(bad.Select(b => name + ": " + b));
    }

    void Give(string id, int n) => run.Game.Life.Pack.Add(new ItemStack { Id = id, Count = n, Condition = 0.8f });
    void Wound()
    {
        var b = Body; Give("bandage", 2); Give("disinfectant", 1); Give("splint", 1); Give("antibiotic", 4); b.SecondsAlive = 1800; b.Drink(5, true, 1); b.SecondsAlive += 20; b.Hurt(24, true, "infected", Region.LeftArm); b.SecondsAlive += 14; b.Hurt(20, false, "fall", Region.RightLeg); b.Break(Region.RightLeg); b.SecondsAlive += 30;
        b[Region.LeftLeg].Dirty = 1; b[Region.LeftLeg].Harm = 0.2f; if (!b.Has(Illness.FoodPoisoning)) b.Catch(Illness.FoodPoisoning, 0); b.Health = 46; b.Blood = 54; b.Food = 48; b.Water = 31; b.Temperature = 35.2f; b.Stamina = 74;
    }

    [UnityTest, Timeout(300000)] public IEnumerator 素材の作者_表記が全部出て_全文が読め_設定へ戻る()
    {
        string docs = string.Concat(new[] { "docs/CREDITS.md", "docs/credits-world.md", "docs/credits-characters.md" }.Where(System.IO.File.Exists).Select(System.IO.File.ReadAllText)); var all = CreditsScreen.Groups.SelectMany(g => g.all).ToArray();
        // 記録にある CC BY の頁は、1つ残らず画面にも出す
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(docs, @"https://(sketchfab\.com/3d-models/\S+)")) Assert.IsTrue(all.Any(e => e.Link == m.Groups[1].Value && e.License == "CC BY 4.0" && e.Author != "" && e.Use != ""), "画面に無い: " + m.Value);
        foreach (var (l, e) in Tongues) foreach (var (n, z) in Sizes)
        {
            Words.Current = l; hud.ForcedScreen = z; hud.Settings.Open(); Frames(hud.Settings, 2); hud.Settings.Taps.First(k => k.Id == "credits").Do(); var c = hud.Credits; Assert.IsTrue(c.IsOpen && !hud.Settings.IsOpen); Frames(c, 3); if (e == "ja" || n == "iphone") Shoot(c, $"credits_{n}_{e}", z); else Check(c, $"credits_{n}_{e}", z);
            string seen = string.Join("\n", c.GetComponentsInChildren<Text>().Where(k => k.enabled).Select(k => k.text)); foreach (var x in all) { StringAssert.Contains(x.Name, seen); StringAssert.Contains(x.Author, seen); StringAssert.Contains(x.Link, seen); StringAssert.Contains(x.License, seen); }
            foreach (var x in all.Where(k => k.Text != "")) { c.Taps.First(k => k.Id == "text." + x.Text).Do(); Frames(c, 2); Assert.AreEqual(x, c.Reading); int len = c.GetComponentsInChildren<Text>().Where(k => k.enabled).Sum(k => k.text.Length), want = Resources.Load<TextAsset>("licenses/" + x.Text).text.Count(ch => !char.IsWhiteSpace(ch)); Assert.GreaterOrEqual(len, want, x.Text + " の全文が欠けた"); if (n == "iphone" && x.Text == "klee") Shoot(c, $"credits_text_{e}", z); c.Taps.First(k => k.Id == "close").Do(); Frames(c, 2); Assert.IsNull(c.Reading); Assert.IsTrue(c.IsOpen); }
            c.Taps.First(k => k.Id == "close").Do(); Assert.IsFalse(c.IsOpen); Assert.IsTrue(hud.Settings.IsOpen, "設定へ戻らない"); hud.Settings.Close(); yield return null;
        }
        Words.Current = Language.Japanese; Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(400000)] public IEnumerator 体の状態_三つの大きさと日英で崩れない()
    {
        foreach (bool hurt in new[] { false, true })
        {
            if (hurt) Wound();
            foreach (var (l, e) in Tongues) { Words.Current = l; hud.Body.Open(); foreach (var (n, s) in Sizes) { Shoot(hud.Body, $"body_{n}_{e}{(hurt ? "" : "_well")}", s); yield return null; } hud.Body.Close(); }
            // 開いてすぐ、6部位と異変が、送らずに全部見える
            foreach (var (n, s) in Sizes) { hud.ForcedScreen = s; hud.Body.Open(); Frames(hud.Body, 20); foreach (var t in hud.Body.Taps.Where(t => t.Id.StartsWith("part.") || t.Id.StartsWith("feel."))) Assert.LessOrEqual(t.R.yMax, t.Scroll.View.height + 0.5f, n + " 送らないと見えない " + t.Id); Assert.AreEqual(6, hud.Body.Taps.Count(t => t.Id.StartsWith("part."))); if (hurt) Assert.Greater(hud.Body.Taps.Count(t => t.Id.StartsWith("feel.")), 2); hud.Body.Close(); }
            if (!hurt) continue;
            foreach (var (l, e) in Tongues) foreach (var (n, s) in Sizes)
            {
                Words.Current = l; hud.ForcedScreen = s; hud.Body.Open(); Frames(hud.Body, 20); Touch(hud.Body, "LeftArm"); Shoot(hud.Body, $"body_{n}_{e}_arm", s); Touch(hud.Body, "item.bandage"); Shoot(hud.Body, $"body_{n}_{e}_use", s); hud.Body.Close(); yield return null;
                foreach (Symptom k in Enum.GetValues(typeof(Symptom))) { if (k == Symptom.None || (Body.Symptoms & k) == 0) continue; hud.Body.Open(); Frames(hud.Body, 20); Touch(hud.Body, "feel." + k); if (k != Symptom.Limp) Assert.AreEqual(k, hud.Body.Feel); else Assert.AreEqual(Region.RightLeg, hud.Body.Chosen); Shoot(hud.Body, $"body_{n}_{e}_{k}", s); hud.Body.Close(); }
                yield return null;
            }
        }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 手当て_自分で選ぶまで始まらず_選んだ部位に効き_開いたまま結果が出る()
    {
        // ボタンは体の画面を開くだけ。使える物を持っていても、何も選ばれず、何も減らない
        Wound(); foreach (var i in run.Game.Life.Pack.Items.Where(i => i.Id == "rag").ToArray()) run.Game.Life.Pack.Items.Remove(i); int Total() => run.Game.Life.Pack.Items.Where(i => i.Type.Kind == ItemKind.Medicine).Sum(i => i.Count); int had = Total();
        run.Override = new ControlFrame { Held = Act.Treat, Pressed = Act.Treat }; yield return null; run.Override = default(ControlFrame); for (int i = 0; i < 20; i++) yield return null;
        Assert.IsTrue(hud.Body.IsOpen, "開かない"); Assert.IsTrue(run.Blocked); Assert.IsFalse(run.Game.Using.Busy, "開いただけで使った"); Assert.AreEqual(had, Total()); Assert.IsNull(hud.Body.Chosen); Assert.IsFalse(hud.Body.Taps.Any(t => t.Id == "use" || t.Id.StartsWith("item.")), "選ぶ前に物が並ぶ"); hud.Body.Close(); Assert.IsFalse(run.Blocked);
        foreach (Region r in Enum.GetValues(typeof(Region))) foreach (string id in new[] { r.ToString(), "part." + r }) { hud.Body.Open(); Frames(hud.Body, 20); Touch(hud.Body, id); Assert.AreEqual(r, hud.Body.Chosen, "部位を選べない " + id); hud.Body.Close(); }
        // 並ぶのは、選んだ所に使える物だけ
        hud.Body.Open(); Frames(hud.Body, 20); bool Has(string id) => hud.Body.Taps.Any(t => t.Id == "item." + id); Touch(hud.Body, "LeftArm"); Assert.IsTrue(Has("bandage") && !Has("splint") && !Has("antibiotic"), "左腕"); Touch(hud.Body, "RightLeg"); Assert.IsTrue(!Has("bandage") && Has("splint"), "右脚"); Touch(hud.Body, "Head"); Assert.IsFalse(Has("bandage") || Has("splint") || Has("disinfectant"), "頭");
        Touch(hud.Body, "all"); Assert.IsNull(hud.Body.Chosen, "全身へ戻れない"); Touch(hud.Body, "feel.Vomiting"); Assert.IsTrue(Has("antibiotic") && !Has("bandage"), "吐き気"); Touch(hud.Body, "all"); Touch(hud.Body, "whole"); Assert.IsTrue(Has("antibiotic"), "薬"); hud.Body.Close();
        foreach (var (id, m) in new[] { ("bandage", Medicine.CleanBandage), ("splint", Medicine.Splint), ("disinfectant", Medicine.Disinfectant) })
        {
            var at = BodyScreen.Target(Body, m); Assert.IsNotNull(at, id); var s = Body[at.Value]; var before = (s.Open, s.Splinted, s.Dirty); hud.Body.Open(); Frames(hud.Body, 20); Touch(hud.Body, at.Value.ToString()); Touch(hud.Body, "item." + id); Assert.AreEqual(id, hud.Body.Picked); Assert.IsFalse(run.Game.Using.Busy, "選んだだけで使った " + id);
            Frames(hud.Body, 20); Touch(hud.Body, "use"); Assert.IsTrue(run.Game.Using.Busy, "始まらない " + id); Assert.IsTrue(hud.Body.IsOpen, "結果を見る前に閉じた " + id); Assert.IsNull(hud.Body.Chosen, "全身へ戻らない");
            yield return null; if (id == "bandage") { for (int i = 0; i < 4000 && run.Game.Using.Progress < 0.5f; i++) yield return null; Shoot(hud.Body, "body_iphone_ja_busy", Sizes[1].s); }
            for (int i = 0; i < 4000 && run.Game.Using.Busy; i++) { Body.Health = 60; Body.Blood = 60; yield return null; }
            Assert.AreNotEqual(before, (s.Open, s.Splinted, s.Dirty), id + " が選んだ部位に効いていない"); Assert.IsNotNull(hud.Body.Told, "結果が出ない"); if (id == "bandage") Shoot(hud.Body, "body_iphone_ja_done", Sizes[1].s); hud.Body.Close();
        }
        // 途中でやめれば減らない
        Body.Hurt(4, true, "infected", Region.Head); int left = Total(); hud.Body.Open(); Frames(hud.Body, 20); Touch(hud.Body, "Head"); Touch(hud.Body, "item.bandage"); Frames(hud.Body, 20); Touch(hud.Body, "use"); yield return null; Touch(hud.Body, "stop"); Assert.IsFalse(run.Game.Using.Busy); Assert.AreEqual(left, Total()); Assert.AreEqual(UiWords.Get("body.stopped"), hud.Body.Told); hud.Body.Close();
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 手当て_開いた指や速い二度押しで_物を使わない()
    {
        Wound(); var b = hud.Body; int Total() => run.Game.Life.Pack.Items.Where(i => i.Type.Kind == ItemKind.Medicine).Sum(i => i.Count); int had = Total();
        foreach (var (n, s) in Sizes)
        {
            hud.ForcedScreen = s; b.Open(); Frames(b, 20); var spots = b.Taps.Select(t => b.Seen(t).center).ToArray(); b.Close();
            // 開くボタンに触れたままの指。どこで離しても、何も起きない
            foreach (var c in spots)
            {
                Vector2 px = new Vector2(b.PageOrigin.x + c.x, b.PageOrigin.y - c.y) * s.PixelsPerPoint; b.Pointer.Fake.Clear(); b.Pointer.Fake.Add(new Finger { Id = 1, At = px, Began = true }); b.Open(); b.Refresh(0.02f); for (int i = 0; i < 30; i++) Put(b, c, false, false); Put(b, c, false, true); b.Pointer.Fake.Clear(); Frames(b, 2);
                Assert.IsTrue(b.IsOpen, n + " 開いた指で閉じた"); Assert.IsNull(b.Chosen); Assert.AreEqual(Symptom.None, b.Feel);
                // すぐ後の2回目も数えない。落ち着いてからの1回は効く
                b.Close(); b.Open(); Put(b, c, true, false); Put(b, c, false, true); b.Pointer.Fake.Clear(); Assert.IsTrue(b.IsOpen && b.Chosen == null && b.Feel == Symptom.None, n + " 二度押しが中へ届いた"); Frames(b, 20); Touch(b, "LeftArm"); Assert.AreEqual(Region.LeftArm, b.Chosen); b.Close();
            }
            // 品物の行のどこを速く続けて押しても、始まらない
            foreach (string id in new[] { "bandage", "rag", "disinfectant" })
            {
                if (run.Game.Life.Pack.CountOf(id) == 0) continue; b.Open(); Frames(b, 20); Touch(b, "LeftArm"); if (!b.Taps.Any(t => t.Id == "item." + id)) { b.Close(); continue; } var c = b.Seen(b.Taps.First(t => t.Id == "item." + id)).center;
                for (int i = 0; i < 4; i++) { Put(b, c, true, false); Put(b, c, false, true); } b.Pointer.Fake.Clear(); Assert.IsFalse(run.Game.Using.Busy, n + " 連打で使った " + id);
                if (b.Picked == null) Touch(b, "item." + id); b.Close(); b.Open(); Frames(b, 20); Touch(b, "LeftArm"); Touch(b, "item." + id); b.Taps.First(t => t.Id == "use").Do(); Assert.IsFalse(run.Game.Using.Busy, "選んだ直後に始まった"); Frames(b, 20); b.Taps.First(t => t.Id == "use").Do(); Assert.IsTrue(run.Game.Using.Busy); run.Game.Using.Cancel(); b.Close();
            }
            yield return null;
        }
        Assert.AreEqual(had, Total());
        // コントローラー：決めるの連打では始まらず、戻るは全身へ、もう1度で閉じる
        hud.ForcedScreen = Sizes[1].s; hud.ForcedDevice = Device.Gamepad; b.Open(); Frames(b, 3); Assert.AreEqual("part.LeftArm", b.Focus?.Id); Act2(b, Act.Confirm); Assert.AreEqual(Region.LeftArm, b.Chosen); StringAssert.StartsWith("item.", b.Focus.Id); for (int i = 0; i < 5; i++) Act2(b, Act.Confirm); Assert.IsNotNull(b.Picked); Assert.IsFalse(run.Game.Using.Busy, "決めるの連打で使った"); Shoot(b, "body_iphone_ja_pad_use", Sizes[1].s);
        Act2(b, Act.Back); Assert.IsTrue(b.IsOpen && b.Chosen == null, "全身へ戻らない"); Act2(b, Act.Back); Assert.IsFalse(b.IsOpen); hud.ForcedDevice = Device.Touch; Assert.AreEqual(had, Total());
    }

    /// <summary>仕組みが入るまでの見本。数は本物の持ち物から数え、できた物も本当に鞄へ入れる。</summary>
    sealed class SampleBench : IWorkbench
    {
        public WorldRun Run; public bool Fire = true; public int Extra;
        static readonly (string id, string gives, int count, string word, float seconds, bool loud, bool fire, (string id, int n)[] needs)[] all =
        {
            ("splint", "splint", 1, "make.splint", 6, true, false, new[] { ("firewood", 1), ("rag", 1) }), ("bandage", "bandage", 1, "make.bandage", 9, false, true, new[] { ("rag", 2) }),
            ("tear.wool_coat", "rag", 4, "make.tear", 3.5f, false, false, new[] { ("wool_coat", 1) }), ("tear.thick_trousers", "rag", 3, "make.tear", 3.5f, false, false, new[] { ("thick_trousers", 1) })
        };
        public void List(List<CraftItem> to)
        {
            var pack = Run.Game.Life.Pack; foreach (var r in all)
            {
                if (r.needs.All(n => pack.CountOf(n.id) == 0)) continue; var c = new CraftItem { Id = r.id, Gives = r.gives, Count = r.count, Word = r.word, Seconds = r.seconds, Loud = r.loud }; foreach (var (id, n) in r.needs) c.Parts.Add(new CraftPart { Item = id, Have = pack.CountOf(id), Need = n });
                if (r.fire) { c.Parts.Add(new CraftPart { Icon = "flame", Word = "craft.fire", Have = Fire ? 1 : 0, Need = 1, Kept = true }); c.Parts.Add(new CraftPart { Icon = "fill", Word = "craft.water", Have = pack.Items.Where(i => i.Id == "flask").Sum(i => i.Loaded), Need = 1 }); }
                if (r.id == "splint" && Extra > 0) for (int i = 0; i < Extra; i++) c.Parts.Add(new CraftPart { Item = "hatchet", Have = pack.CountOf("hatchet"), Need = 1, Kept = true });
                c.Why = c.Parts.Any(p => p.Item != null && !p.Met) ? "tell.no_parts" : r.fire && !Fire ? "tell.need_fire" : c.Parts.All(p => p.Met) ? null : "tell.need_water"; to.Add(c);
            }
        }
        public bool Begin(CraftItem c)
        {
            var pack = Run.Game.Life.Pack; return Run.Doing.Begin(c.Word, "take", c.Seconds, () => { foreach (var p in c.Parts) if (p.Item != null && !p.Kept) pack.Take(p.Item, p.Need); pack.Add(new ItemStack { Id = c.Gives, Count = c.Count, Condition = 1 }); });
        }
    }

    [UnityTest, Timeout(400000)] public IEnumerator 作る_崩れず_選んで始めるまで減らず_二度押しでやめず_持ち物と行き来できる()
    {
        var pack = run.Game.Life.Pack; var b = hud.Craft; b.Pointer.Fake = new List<Finger>(); foreach (var i in pack.Items.ToArray()) pack.Items.Remove(i); pack.Bag = new ItemStack { Id = "canvas_bag", Count = 1, Condition = 1 };
        // 仕組みが無い間は、入口も画面も出ない
        b.Show(); Assert.IsFalse(b.IsOpen); var bench = new SampleBench { Run = run }; hud.Bench = bench;
        foreach (var (l, e) in Tongues) foreach (var (n, z) in Sizes) { Words.Current = l; hud.ForcedScreen = z; b.Show(); Frames(b, 3); Assert.AreEqual(0, b.Items.Count); Shoot(b, $"craft_{n}_{e}_none", z); b.Close(); hud.Pack.Open(); hud.Pack.Refresh(0.02f); UiShot.Take($"craft_pack_{n}_{e}", z, run.Eye, hud.Pack.Canvas); problems.AddRange(EdgeRule.Broken(hud.Pack.Canvas, z)); hud.Pack.Close(); yield return null; }
        Give("firewood", 1); Give("rag", 3); Give("wool_coat", 1); Give("flask", 1);
        foreach (int extra in new[] { 0, 3 }) foreach (var (l, e) in Tongues) foreach (var (n, z) in Sizes)
        {
            bench.Extra = extra; bench.Fire = false; Words.Current = l; hud.ForcedScreen = z; b.Show(); Frames(b, 3); Assert.IsTrue(b.Items[0].Ready, "作れる物が先に来ない"); Assert.IsFalse(b.Items[b.Items.Count - 1].Ready); string x = extra > 0 ? "_long" : ""; Assert.IsTrue(b.Chosen.Ready); Touch(b, "make.splint"); Assert.AreEqual(extra == 0, b.Chosen.Ready); Shoot(b, $"craft_{n}_{e}{x}", z); if (extra == 0) { Touch(b, "make.bandage"); Shoot(b, $"craft_{n}_{e}_lack", z); Assert.AreEqual("tell.need_fire", b.Chosen.Why); Touch(b, "go"); Assert.IsFalse(run.Doing.Busy, "足りないのに始まった"); } b.Close(); yield return null;
        }
        bench.Extra = 0; bench.Fire = true; Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s;
        // 持ち物で選んでいた物から始まる
        b.Show("wool_coat"); Assert.AreEqual("tear.wool_coat", b.Chosen.Id); b.Close(); b.Show(); Frames(b, 3); Touch(b, "make.splint"); Assert.AreEqual(1, pack.CountOf("firewood"), "選んだだけで減った"); Assert.IsFalse(run.Doing.Busy);
        Touch(b, "go"); Assert.IsTrue(run.Doing.Busy && b.IsOpen); Touch(b, "stop"); Assert.IsTrue(run.Doing.Busy, "二度押しでやめた"); Assert.AreEqual(1, pack.CountOf("firewood"), "終わる前に減った");
        for (int i = 0; i < 4000 && run.Doing.Progress < 0.5f; i++) yield return null; Frames(b, 4); Shoot(b, "craft_iphone_ja_busy", Sizes[1].s); Touch(b, "stop"); Assert.IsFalse(run.Doing.Busy); Assert.AreEqual(1, pack.CountOf("firewood")); Assert.AreEqual(T("craft.stopped"), b.Told);
        Frames(b, 30); Touch(b, "go"); Assert.IsTrue(run.Doing.Busy); for (int i = 0; i < 6000 && run.Doing.Busy; i++) yield return null; Frames(b, 4); Assert.AreEqual(1, pack.CountOf("splint")); Assert.AreEqual(0, pack.CountOf("firewood")); Assert.AreEqual(2, pack.CountOf("rag")); StringAssert.Contains(Words.Get("item.splint"), b.Told); Shoot(b, "craft_iphone_ja_done", Sizes[1].s);
        // 行き来
        Touch(b, "pack"); Assert.IsTrue(hud.Pack.IsOpen && !b.IsOpen && run.Blocked); var go = hud.Pack.Spots.First(k => k.Kind == PackScreen.Kind.Close && k.Col == 1); go.Do(); Assert.IsTrue(b.IsOpen && !hud.Pack.IsOpen); b.Close(); Assert.IsFalse(run.Blocked);
        hud.ForcedDevice = Device.Gamepad; hud.Pack.Open(); hud.Pack.Refresh(0.02f); UiShot.Take("craft_pack_iphone_ja_pad", Sizes[1].s, run.Eye, hud.Pack.Canvas); hud.Pack.Close(); b.Show(); Frames(b, 3); Shoot(b, "craft_iphone_ja_pad", Sizes[1].s); string was = b.Chosen.Id; Act2(b, Act.Down); Assert.AreNotEqual(was, b.Chosen.Id, "下で次を選べない"); Act2(b, Act.Back); Assert.IsFalse(b.IsOpen); hud.ForcedDevice = Device.Touch;
        hud.Bench = null; Assert.IsEmpty(problems, string.Join("\n", problems));
    }
    static string T(string key) => UiWords.Get(key);

    void Lives(params float[] days)
    {
        var past = run.Game.Book.Past; past.Clear(); string[] why = { "infected", "bleeding", "cold", "thirst", "infection", "fall", "starvation" };
        for (int i = 0; i < days.Length; i++) past.Add(new LifeRecord { Number = i + 1, SecondsAlive = days[i] * 2880, MetresWalked = 900 + days[i] * 4300, InfectedKilled = (int)(days[i] * 1.7f) + i % 3, CauseOfDeath = why[i * 3 % 7] });
    }

    [UnityTest, Timeout(600000)] public IEnumerator 記録_人数や長さが変わっても崩れない()
    {
        var many = Enumerable.Range(0, 200).Select(i => i == 199 ? 4.25f : 0.15f - Mathf.Log(1 - Mathf.Repeat(Mathf.Sin(i * 127.1f + 3) * 43758.5453f, 1) * 0.985f) * (1.1f + i * 0.007f)).ToArray();
        var cases = new (string n, float[] d)[]
        {
            ("12", new[] { .4f, 1.1f, .7f, 2.3f, 1.6f, 3.4f, 2.1f, 2.1f, 9.08f, 1.3f, 5.4f, 4.25f }), ("1", new[] { .31f }), ("2", new[] { .31f, 1.7f }), ("best", new[] { .4f, 1.1f, .7f, 2.3f, 1.6f, 3.4f, 2.1f, 2.9f, 5.1f, 1.3f, 3.4f, 6.9f }),
            ("long", new[] { .4f, 1.1f, .7f, 2.3f, 1.6f, 31, 2.1f, 1.9f, .9f, 1.3f, 2.4f, 1.5f }), ("short", new[] { .004f, .012f, .007f, .006f, .016f }), ("200", many)
        };
        foreach (var (l, e) in Tongues) foreach (var (c, d) in cases)
        {
            Words.Current = l; Lives(d); hud.Records.Show(run.Game.Book.Past.Last()); foreach (var (n, s) in Sizes) Shoot(hud.Records, $"rec_{n}_{e}_{c}", s);
            if (d.Length > 1) { Touch(hud.Records, "all"); foreach (var (n, s) in Sizes) Shoot(hud.Records, $"rec_{n}_{e}_{c}_all", s); } hud.Records.Close(); yield return null;
        }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    // ---- 開始・一時停止・設定

    void Act2(UiPanel p, Act a) { p.Press(a); Frames(p, 2); }

    [UnityTest, Timeout(600000)] public IEnumerator 開始と一時停止と設定_三つの大きさと日英で崩れない()
    {
        Lives(1.2f, 2.4f); run.Game.Life.Number = 3; Body.SecondsAlive = 12240;
        foreach (var (l, e) in Tongues)
        {
            Words.Current = l; var continued = typeof(GameSession).GetProperty("Continued");
            foreach (bool on in new[] { false, true }) { continued.SetValue(run.Game, on); hud.Menu.ShowStart(); foreach (var (n, s) in Sizes) Shoot(hud.Menu, $"menu_{n}_{e}{(on ? "" : "_first")}", s); if (!on) hud.Menu.Close(); }
            Touch(hud.Menu, "new"); Assert.IsTrue(hud.Menu.Asking); foreach (var (n, s) in Sizes) Shoot(hud.Menu, $"menu_{n}_{e}_ask", s); Assert.AreEqual("no", hud.Menu.Taps[0].Id); hud.Menu.Close();
            hud.Menu.ShowPause(); foreach (var (n, s) in Sizes) Shoot(hud.Menu, $"pause_{n}_{e}", s); hud.Menu.Close();
            hud.Settings.Open(); foreach (var (n, s) in Sizes) Shoot(hud.Settings, $"set_{n}_{e}", s); Touch(hud.Settings, "tab.controls"); foreach (var (n, s) in Sizes) Shoot(hud.Settings, $"set_{n}_{e}_controls", s); hud.Settings.Close(); yield return null;
        }
        run.Game.Life.Pack.Items.Clear(); Wound(); Words.Current = Language.Japanese; run.Game.Book.Past.Last().CauseOfDeath = "left"; hud.Records.ShowAll(); Shoot(hud.Records, "rec_iphone_ja_left", Sizes[1].s); hud.Records.Close();
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 開始画面が出ている間は進まず_続きからと新しく始めるが分かれている()
    {
        // 起動：すぐ止まり、準備が済んでも開始画面のまま
        Lives(1.2f); run.Game.Life.Number = 2; typeof(GameSession).GetProperty("Continued").SetValue(run.Game, true); hud.Boot(); Assert.IsTrue(run.Blocked && run.Game.Paused, "起動してすぐ止まらない");
        for (int i = 0; i < 600 && !hud.Warmed; i++) yield return null; Assert.IsTrue(hud.Menu.IsOpen && run.Blocked && run.Game.Paused); float t = Body.SecondsAlive, h = run.Game.Life.ClockHours; for (int i = 0; i < 30; i++) yield return null; Assert.AreEqual(t, Body.SecondsAlive, "体が進んだ"); Assert.AreEqual(h, run.Game.Life.ClockHours, "時計が進んだ"); Assert.IsFalse(hud.Canvas.enabled);
        hud.Menu.Pointer.Fake = new List<Finger>(); hud.Settings.Pointer.Fake = new List<Finger>(); Act2(hud.Menu, Act.Back); Assert.IsTrue(hud.Menu.IsOpen, "開始画面が戻るで閉じた");
        // 記録と設定は、閉じると開始画面へ戻る。その間も止まったまま
        Touch(hud.Menu, "records"); Assert.IsTrue(hud.Records.IsOpen && !hud.Menu.IsOpen && run.Game.Paused); Frames(hud.Records, 2); Touch(hud.Records, "close"); Assert.IsTrue(hud.Menu.IsOpen && !hud.Records.IsOpen && run.Game.Paused); Frames(hud.Menu, 2);
        Touch(hud.Menu, "settings"); Assert.IsTrue(hud.Settings.IsOpen && run.Game.Paused); Frames(hud.Settings, 2); Touch(hud.Settings, "close"); Assert.IsTrue(hud.Menu.IsOpen); Frames(hud.Menu, 2);
        // 続きから
        var same = run.Game.Life; Touch(hud.Menu, "go"); Assert.IsFalse(hud.Menu.IsOpen || run.Blocked || run.Game.Paused); Assert.AreSame(same, run.Game.Life); for (int i = 0; i < 10; i++) yield return null; Assert.Greater(Body.SecondsAlive, t, "動き出さない"); Assert.IsTrue(hud.Canvas.enabled);
        // 一時停止のボタンから。やめると何も変わらず、終えると記録に残って次の人になる
        run.Override = new ControlFrame { Held = Act.Pause, Pressed = Act.Pause }; yield return null; run.Override = default(ControlFrame); yield return null; Assert.IsTrue(hud.Menu.IsOpen && hud.Menu.Pausing && run.Game.Paused); hud.Menu.Seed = () => 11;
        Touch(hud.Menu, "new"); Touch(hud.Menu, "no"); Assert.IsFalse(hud.Menu.Asking); Assert.AreSame(same, run.Game.Life); Touch(hud.Menu, "new"); Touch(hud.Menu, "yes"); Assert.IsTrue(hud.Passing); while (hud.Passing) yield return null;
        Assert.IsFalse(hud.Menu.IsOpen || run.Blocked || run.Game.Paused); Assert.AreNotSame(same, run.Game.Life); Assert.AreEqual(2, run.Game.Book.Past.Count); Assert.AreEqual("left", run.Game.Book.Past.Last().CauseOfDeath);
        hud.Menu.ShowPause(); Frames(hud.Menu, 2); Act2(hud.Menu, Act.Down); Act2(hud.Menu, Act.Back); Assert.IsFalse(hud.Menu.IsOpen || run.Game.Paused, "一時停止が戻るで閉じない");
    }

    [UnityTest, Timeout(300000)] public IEnumerator 設定は_変えたその場で効き_端末に残る()
    {
        string[] keys = { "controls", "language", "volume", "quality", "haptics" }; int h0 = PlayerPrefs.GetInt("haptics", 1); string c0 = PlayerPrefs.GetString("controls", null); var had = keys.ToDictionary(k => k, PlayerPrefs.HasKey); int l0 = PlayerPrefs.GetInt("language"), q0 = PlayerPrefs.GetInt("quality"); float v0 = PlayerPrefs.GetFloat("volume"), heard = AudioListener.volume; bool silent = UserSettings.Silent; UserSettings.Silent = true;
        try
        {
            run.ApplyControls(new ControlSettings()); var s = hud.Settings; s.Pointer.Fake = new List<Finger>(); s.Open(); Frames(s, 2);
            Touch(s, "language.1"); Assert.AreEqual(Language.English, Words.Current); Touch(s, "language.0"); Assert.AreEqual(Language.Japanese, Words.Current);
            Tap Of(string id) => s.Taps.First(t => t.Id == id); void SlideTo(string id, float to) { var r = s.Seen(Of(id)); Vector2 a = r.center, b = new Vector2(Mathf.Lerp(r.x + 12, r.xMax - 12, to), a.y); Put(s, a, true, false); for (int i = 1; i <= 8; i++) Put(s, Vector2.Lerp(a, b, i / 8f), false, false); Put(s, b, false, true); s.Pointer.Fake.Clear(); Frames(s, 2); }
            SlideTo("volume", 0.25f); Assert.AreEqual(0.25f, UserSettings.Volume, 0.02f); Assert.AreEqual(0, AudioListener.volume, "試験で音が出る"); Touch(s, "quality.1"); Assert.AreEqual(1, UserSettings.Quality); var q = UnityEngine.Object.FindFirstObjectByType<Vargsund.World.AdaptiveQuality>(); if (q != null) { Assert.IsFalse(q.automatic); Assert.AreEqual(0, q.level); } Touch(s, "quality.0"); if (q != null) Assert.IsTrue(q.automatic);
            Touch(s, "haptics.0"); Assert.IsFalse(Haptics.On); Touch(s, "haptics.1"); Assert.IsTrue(Haptics.On);
            Touch(s, "tab.controls"); SlideTo("look", 1); Assert.AreEqual(3, run.Controls.TouchSpeed, 0.05f); SlideTo("look", 0.5f); Assert.AreEqual(1, run.Controls.TouchSpeed, 0.05f); void Row(string id) { var t = Of(id); t.Scroll.To(t.R.y - 60); Frames(s, 2); Touch(s, id); } Row("invert.1"); Row("aim.0"); Row("sprint.0"); Of("layout").Scroll.To(0); Frames(s, 2); Assert.IsTrue(run.Controls.InvertY && run.Controls.HoldToAim && run.Controls.HoldToSprint);
            // コントローラー：下へ選び、左右でつまみを動かす。決定では動かない
            Act2(s, Act.Down); foreach (var want in new[] { "layout", "bind" }) { Act2(s, Act.Down); Assert.AreEqual(want, s.Focus?.Id, "行を飛ばす"); } Act2(s, Act.Down); Assert.AreEqual("look", s.Focus?.Id, "つまみを選べない"); float v = run.Controls.TouchSpeed; Act2(s, Act.Right); Assert.Greater(run.Controls.TouchSpeed, v); v = run.Controls.TouchSpeed; Act2(s, Act.Confirm); Assert.AreEqual(v, run.Controls.TouchSpeed); s.Close();
            var kept = ControlSettingsStore.Load(); Assert.IsTrue(kept.InvertY && kept.HoldToAim); Assert.AreEqual(v, kept.TouchSpeed, 0.01f, "残らない"); yield return null;
        }
        finally
        {
            foreach (var k in keys) PlayerPrefs.DeleteKey(k); if (had["controls"]) PlayerPrefs.SetString("controls", c0); if (had["language"]) PlayerPrefs.SetInt("language", l0); if (had["volume"]) PlayerPrefs.SetFloat("volume", v0); if (had["quality"]) PlayerPrefs.SetInt("quality", q0); if (had["haptics"]) PlayerPrefs.SetInt("haptics", h0); PlayerPrefs.Save(); UserSettings.Silent = silent; AudioListener.volume = heard;
        }
    }

    // ---- 操作の説明と、初めての案内

    [UnityTest, Timeout(500000)] public IEnumerator 操作の説明_今の配置と割り当てがそのまま図になる() => Kept(Guides);
    IEnumerator Guides()
    {
        var g = hud.Guide; g.Pointer.Fake = new List<Finger>(); string[] Words_() => g.GetComponentsInChildren<Text>().Where(t => t.enabled).Select(t => t.text).ToArray();
        foreach (var (l, e) in Tongues)
        {
            Words.Current = l; foreach (var d in new[] { Device.Touch, Device.Gamepad })
            { hud.ForcedDevice = d; g.Open(); foreach (var (n, s) in Sizes) Shoot(g, $"guide_{n}_{e}_{(d == Device.Touch ? "touch" : "pad")}", s); foreach (Act a in new[] { Act.Attack, Act.Aim, Act.Reload, Act.Sprint, Act.Crouch, Act.Vault, Act.Interact, Act.Pack, Act.Treat, Act.Torch, Act.NextWeapon, Act.PreviousWeapon, Act.Pause, Act.None }) CollectionAssert.Contains(Words_(), UiWords.Get("act." + a), d + " に無い操作"); g.Close(); yield return null; }
            hud.ForcedDevice = Device.Touch; g.Open(); Frames(g, 2); Touch(g, "tab.tips"); foreach (var (n, s) in Sizes) Shoot(g, $"guide_{n}_{e}_tips", s); foreach (var f in new[] { "behind", "door", "water", "sleep" }) CollectionAssert.Contains(Words_(), UiWords.Get("fact." + f)); g.Close();
        }
        // 配置と割り当てを替えると、図も替わる
        Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; var c = SettingsScreen.Copy(run.Controls); c.Phone = c.Phone.Mirrored(); c.Pad.Assign(PadButton.South, Act.Crouch); c.Pad.Acts[(int)PadButton.North] = Act.None; c.Pad.Acts[(int)PadButton.RightStick] = Act.Reload; run.ApplyControls(c);
        g.Open(); Shoot(g, "guide_iphone_ja_touch_left", Sizes[1].s); Touch(g, "act.Crouch"); Shoot(g, "guide_iphone_ja_touch_picked", Sizes[1].s); g.Close(); hud.ForcedDevice = Device.Gamepad; g.Open(); Shoot(g, "guide_iphone_ja_pad_changed", Sizes[1].s); g.Close(); hud.ForcedDevice = Device.Touch;
        hud.Menu.ShowPause(); Frames(hud.Menu, 2); Touch(hud.Menu, "guide"); Assert.IsTrue(g.IsOpen && run.Game.Paused); Frames(g, 2); Touch(g, "close"); Assert.IsTrue(hud.Menu.IsOpen && hud.Menu.Pausing); hud.Menu.Close(); Assert.IsFalse(run.Game.Paused); Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(500000)] public IEnumerator 初めての案内_必要な時に一回だけ出て_切れて_もう一度出せる()
    {
        string seen0 = PlayerPrefs.GetString("hints.seen", null); bool hadSeen = PlayerPrefs.HasKey("hints.seen"), hadOn = PlayerPrefs.HasKey("hints"); int on0 = PlayerPrefs.GetInt("hints", 1); PlayerPrefs.DeleteKey("hints.seen"); PlayerPrefs.DeleteKey("hints");
        try
        {
            run.enabled = false; yield return null; var h = hud.Hints; var player = run.Game.Player.transform; typeof(WorldRun).GetProperty("Offer").SetValue(run, default(Offer)); run.Game.Life.ClockHours = 12; foreach (var i in run.Game.Infected.ToArray()) i.transform.position = player.position + new Vector3(500, 0, 0);
            void Pass(float s) { for (float t = 0; t < s; t += 0.1f) hud.Refresh(0.1f); } void Snap(string n) { foreach (var (z, s) in Sizes) { hud.ForcedScreen = s; hud.Refresh(0.02f); UiShot.Take($"hint_{z}_{n}", s, run.Eye, hud.Canvas); var t = hud.GetComponentsInChildren<Text>().First(x => x.transform.parent.name == "Hint"); Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 1.5f, n); Assert.IsFalse(t.text.StartsWith("hint."), n); } hud.ForcedScreen = Sizes[1].s; hud.Refresh(0.02f); }
            hud.Refresh(0.02f); Pass(3); Assert.IsNull(h.Now, "教える設定でないのに出た"); hud.Teaching = true; Pass(1.6f); Assert.AreEqual("move", h.Now); Snap("move_ja");
            Pass(1); player.position += player.forward * 3; Pass(0.3f); Assert.IsNull(h.Now, "動いても消えない"); Pass(1.6f); Assert.AreEqual("look", h.Now); Snap("look_ja"); Pass(1); for (int i = 0; i < 9; i++) { player.Rotate(0, 10, 0); hud.Refresh(0.02f); } Assert.IsNull(h.Now, "見回しても消えない");
            Pass(4); Assert.IsNull(h.Now, "用が無いのに出た"); typeof(WorldRun).GetProperty("Offer").SetValue(run, new Offer { Key = "offer.door_open", Icon = "door", Enabled = true }); Pass(1.5f); Assert.AreEqual("search", h.Now); Snap("search_ja");
            // 血が出たら、ほかの案内より先に出る
            Body.Hurt(12, true, "infected", Region.LeftArm); hud.Refresh(0.02f); Assert.AreEqual("treat", h.Now, "急ぐ案内が後回し"); Pass(0.5f); Snap("treat_ja"); hud.ForcedDevice = Device.Gamepad; hud.Refresh(0.02f); Snap("treat_ja_pad"); hud.ForcedDevice = Device.Touch; Pass(11); Assert.AreNotEqual("treat", h.Now, "10秒で消えない"); Assert.IsTrue(Hints.Seen("treat"));
            typeof(WorldRun).GetProperty("Offer").SetValue(run, default(Offer)); Pass(14); run.Game.Life.ClockHours = 22; Pass(1.5f); Assert.AreEqual("night", h.Now); Words.Current = Language.English; hud.Rebuild(); hud.Refresh(0.02f); Snap("night_en"); Words.Current = Language.Japanese; hud.Rebuild(); Pass(12); Assert.IsNull(h.Now);
            // 気づいていない感染者が近くにいると、しゃがむ案内が出て、しゃがむと消える
            run.Game.Life.ClockHours = 12; var foe = run.Game.Infected.FirstOrDefault(i => i.Mind.State == InfectedState.Wander || i.Mind.State == InfectedState.Suspicious); if (foe != null)
            {
                foe.transform.position = player.position + player.forward * 20; Pass(1.8f); Assert.AreEqual("crouch", h.Now, "近くにいるのに出ない"); Pass(0.5f); Snap("crouch_ja"); Pass(1); typeof(PlayerMotor).GetProperty("Crouching").SetValue(run.Game.Player, true); Pass(0.3f); Assert.IsNull(h.Now, "しゃがんでも消えない"); typeof(PlayerMotor).GetProperty("Crouching").SetValue(run.Game.Player, false); foe.transform.position = player.position + new Vector3(500, 0, 0); Assert.IsTrue(Hints.Seen("crouch"));
            }
            else Debug.Log("[UI] しゃがむ案内は、感染者がいないので試していない");
            // 端末に残り、作り直しても繰り返さない。切れば出ず、もう一度を選ぶと最初から
            foreach (var id in new[] { "move", "look", "treat", "night" }) Assert.IsTrue(Hints.Seen(id), id); Pass(5); Assert.IsNull(h.Now); hud.Settings.Open(); Frames(hud.Settings, 2); Pull(hud.Settings, new Vector2(200, 250), new Vector2(200, 60)); Frames(hud.Settings, 60); Touch(hud.Settings, "again"); Assert.IsFalse(Hints.Seen("move")); Touch(hud.Settings, "hints.0"); Assert.IsFalse(Hints.On); hud.Settings.Close(); run.Game.Life.ClockHours = 12; Body[Region.LeftArm].Open = 0; Pass(4); Assert.IsNull(h.Now, "切ったのに出た"); Hints.On = true; Pass(2); Assert.AreEqual("move", h.Now);
        }
        finally { hud.Teaching = false; run.enabled = true; PlayerPrefs.DeleteKey("hints.seen"); PlayerPrefs.DeleteKey("hints"); if (hadSeen) PlayerPrefs.SetString("hints.seen", seen0); if (hadOn) PlayerPrefs.SetInt("hints", on0); PlayerPrefs.Save(); }
    }

    // ---- 見やすさ・音の向き・読んだ手紙

    [UnityTest, Timeout(600000)] public IEnumerator 文字を大きくしても_どの画面もあふれない()
    {
        bool had = PlayerPrefs.HasKey("text"); int old = PlayerPrefs.GetInt("text"); try
        {
            hud.Guide.Pointer.Fake = new List<Finger>(); UserSettings.LargeText = true; hud.RebuildAll(); Lives(.4f, 1.1f, .7f, 2.3f, 9.08f, 4.25f); Wound(); run.Game.Life.Read.AddRange(new[] { "beach", "village" });
            foreach (var (l, e) in Tongues)
            {
                Words.Current = l; void Every(UiPanel p, string name) { foreach (var (n, s) in Sizes) Shoot(p, $"large_{name}_{n}_{e}", s); }
                hud.Body.Open(); Every(hud.Body, "body"); hud.Body.Close(); hud.Records.Show(run.Game.Book.Past.Last()); Every(hud.Records, "rec"); Touch(hud.Records, "all"); Every(hud.Records, "rec_all"); Touch(hud.Records, "tab.letters"); Every(hud.Records, "rec_letters"); hud.Records.Close(); yield return null;
                hud.Menu.ShowPause(); Every(hud.Menu, "menu"); Touch(hud.Menu, "new"); Every(hud.Menu, "ask"); hud.Menu.Close(); hud.Settings.Open(); Every(hud.Settings, "set"); Touch(hud.Settings, "tab.controls"); Every(hud.Settings, "set_controls"); Touch(hud.Settings, "tab.comfort"); Every(hud.Settings, "set_comfort"); hud.Settings.Close(); yield return null;
                hud.Layout.Open(); Every(hud.Layout, "lay"); hud.Layout.Close(); hud.Bind.Fake = b => false; hud.Bind.Open(); Every(hud.Bind, "bind"); hud.Bind.Close(); foreach (var d in new[] { Device.Gamepad, Device.Touch }) { hud.ForcedDevice = d; hud.Guide.Open(); Every(hud.Guide, "guide_" + d); hud.Guide.Close(); } hud.Guide.Open(); Frames(hud.Guide, 2); Touch(hud.Guide, "tab.tips"); Every(hud.Guide, "tips"); hud.Guide.Close(); yield return null;
                foreach (var x in Letters.All) { run.Rest.Open(x); foreach (var (n, z) in Sizes) { hud.ForcedScreen = z; Frames(hud.Letter, 2); if (x.Id is "clinic" or "sawmill") Shoot(hud.Letter, $"large_letter_{x.Id}_{n}_{e}", z); else Check(hud.Letter, $"large_letter_{x.Id}_{n}_{e}", z); Within(hud.Letter, $"large_letter_{x.Id}_{n}_{e}"); } run.Rest.Close(); }
                hud.Map.Open(); Every(hud.Map, "map"); hud.Map.Close(); yield return null;
                run.enabled = false; Assert.IsTrue(run.Doing.Begin("offer.rest", "rest", 10, null)); run.Doing.Tick(4); typeof(Rest).GetProperty("Eyelids").SetValue(run.Rest, 1f); hud.Refresh(0.02f); Every(hud.Sleep, "sleep"); run.Doing.Cancel(); typeof(Rest).GetProperty("Eyelids").SetValue(run.Rest, 0f); Frames(hud.Sleep, 1); hud.Refresh(0.02f); run.enabled = true; yield return null;
            }
        }
        finally { UserSettings.LargeText = false; if (had) PlayerPrefs.SetInt("text", old); else PlayerPrefs.DeleteKey("text"); UserSettings.Reload(); }
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    /// <summary>折り返す文章が、送れる長さに収まり、紙の幅を越えないか。</summary>
    void Within(UiPanel p, string name) { foreach (var t in p.GetComponentsInChildren<Text>().Where(t => t.enabled && t.horizontalOverflow == HorizontalWrapMode.Wrap)) if (t.preferredHeight > t.rectTransform.rect.height + 1) problems.Add($"{name}: 縦にあふれる {t.text.Split('\n')[0]}"); }

    [UnityTest, Timeout(400000)] public IEnumerator 見やすさの設定が効き_音の向きが正しく出て_切れば出ない()
    {
        var keys = new[] { "text", "shake", "hearing" }; var had = keys.ToDictionary(k => k, PlayerPrefs.HasKey); var old = keys.ToDictionary(k => k, k => PlayerPrefs.GetInt(k)); foreach (var k in keys) PlayerPrefs.DeleteKey(k); UserSettings.Reload();
        try
        {
            var s = hud.Settings; foreach (var (l, e) in Tongues) { Words.Current = l; s.Open(); Frames(s, 2); Touch(s, "tab.comfort"); foreach (var (n, z) in Sizes) Shoot(s, $"set_{n}_{e}_comfort", z); s.Close(); } Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; s.Open(); Frames(s, 2); Touch(s, "tab.comfort");
            Assert.AreEqual(1f, Feel.ShakeScale); Touch(s, "shake.0"); Assert.AreEqual(0f, Feel.ShakeScale); Touch(s, "shake.1"); Assert.Greater(Feel.ShakeScale, 0.2f); Assert.Less(Feel.ShakeScale, 0.7f); Touch(s, "shake.2"); Assert.AreEqual(1f, Feel.ShakeScale); Touch(s, "text.1"); Assert.IsTrue(UserSettings.LargeText); Frames(s, 2); Touch(s, "text.0"); Assert.IsFalse(UserSettings.LargeText); Frames(s, 2);
            // 切っている間は、音がしても出ない
            var player = run.Game.Player.transform; run.enabled = false; var hear = typeof(Hud).GetMethod("OnHeard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); void Sound(string kind, Vector3 way, float power) => hear.Invoke(hud, new object[] { kind, player.position + way * 12, power });
            Assert.IsFalse(UserSettings.Hearing, "最初から入っている"); s.Close(); hud.Refresh(0.02f); Sound("infected", player.right, 1); hud.Refresh(0.02f); Assert.AreEqual(0, hud.Ring.Showing); s.Open(); Frames(s, 2); Touch(s, "tab.comfort"); Touch(s, "hearing.1"); Assert.IsTrue(UserSettings.Hearing); s.Close(); hud.Refresh(0.02f);
            // 右の音は右に。向きを変えると弧も回る。同じ向きの同じ音は1つにまとまる
            Sound("infected", player.right, 1); hud.Refresh(0.02f); Assert.AreEqual(1, hud.Ring.Showing); int at = Enumerable.Range(0, 6).First(i => hud.Ring.IsOn(i)); Assert.AreEqual(90, Mathf.DeltaAngle(0, hud.Ring.AngleOf(at)), 1f, "右の音が右に出ない"); Sound("infected", (player.right + player.forward * 0.1f).normalized, 0.5f); Assert.AreEqual(1, hud.Ring.Showing, "まとまらない"); player.Rotate(0, 90, 0); hud.Refresh(0.02f); Assert.AreEqual(0, Mathf.DeltaAngle(0, hud.Ring.AngleOf(at)), 8f, "向きを変えても付いてこない"); player.Rotate(0, -90, 0);
            Sound("door", -player.forward, 0.6f); Sound("infected", -player.right, 0.25f); foreach (var (n, z) in Sizes) { hud.ForcedScreen = z; hud.Refresh(0.02f); UiShot.Take($"hear_{n}", z, run.Eye, hud.Canvas); } hud.ForcedScreen = Sizes[1].s; hud.Refresh(0.02f); Assert.AreEqual(3, hud.Ring.Showing); for (int i = 0; i < 30; i++) hud.Refresh(0.1f); Assert.AreEqual(0, hud.Ring.Showing, "消えない"); for (int i = 0; i < 20; i++) Sound("infected", Quaternion.Euler(0, i * 40, 0) * player.forward, 0.5f); Assert.LessOrEqual(hud.Ring.Showing, 6);
        }
        finally { run.enabled = true; foreach (var k in keys) { if (had[k]) PlayerPrefs.SetInt(k, old[k]); else PlayerPrefs.DeleteKey(k); } PlayerPrefs.Save(); UserSettings.Reload(); }
        Assert.IsEmpty(problems, string.Join("\n", problems)); yield return null;
    }

    [UnityTest, Timeout(300000)] public IEnumerator 読んだ手紙を_記録の画面から読み返せる()
    {
        var rec = hud.Records; var let = hud.Letter; let.Pointer.Fake = new List<Finger>(); run.Game.Book.Past.Clear(); hud.Menu.ShowPause(); Frames(hud.Menu, 2); Assert.IsFalse(hud.Menu.Taps.Any(t => t.Id == "records"), "見せる物が無いのに出た"); hud.Menu.Close();
        foreach (var x in Letters.All) run.Rest.Open(x); run.Rest.Close(); Assert.AreEqual(Letters.All.Count, run.Game.Life.Read.Count); hud.Menu.ShowPause(); Frames(hud.Menu, 2); Touch(hud.Menu, "records"); Assert.IsTrue(rec.IsOpen && rec.Reading && run.Game.Paused, "1人目でも手紙は見られる"); Frames(rec, 2);
        foreach (var (l, e) in Tongues) { Words.Current = l; foreach (var (n, s) in Sizes) Shoot(rec, $"rec_{n}_{e}_letters", s); } Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; Frames(rec, 2);
        Touch(rec, "letter.beach"); Assert.IsTrue(let.IsOpen && !rec.IsOpen && run.Game.Paused); Assert.AreEqual("beach", let.Now.Id); Frames(let, 2); Touch(let, "close"); Assert.IsTrue(rec.IsOpen && rec.Reading && run.Game.Paused, "一覧へ戻らない"); Frames(rec, 2); Touch(rec, "close"); Assert.IsTrue(hud.Menu.IsOpen); hud.Menu.Close(); Assert.IsFalse(run.Game.Paused || run.Blocked);
        Lives(1, 2); hud.Menu.ShowPause(); Frames(hud.Menu, 2); Touch(hud.Menu, "records"); Assert.IsFalse(rec.Reading); Frames(rec, 2); Touch(rec, "tab.letters"); Assert.IsTrue(rec.Reading); Touch(rec, "tab.records"); Assert.IsFalse(rec.Reading); rec.Then = null; rec.Close(); Assert.IsEmpty(problems, string.Join("\n", problems)); yield return null;
    }

    // ---- 手紙と眠り

    [UnityTest, Timeout(200000)] public IEnumerator 紙の文字は_端末によらず同じ書体で_欠ける字が無く_同じ字も同じ形にならない()
    {
        var fonts = InkFonts.All; Assert.IsNotNull(fonts); foreach (var f in new[] { fonts.Klee, fonts.KleeBold, fonts.Kurenaido, fonts.Elite }) Assert.IsNotNull(f, "書体のファイルにつながっていない"); var missing = new List<string>(); var hands = new HashSet<InkHand>();
        foreach (var (l, e) in Tongues)
        {
            Words.Current = l; void Look(InkHand h, string id, string s) { if (h.Font != fonts.Klee && h.Font != fonts.KleeBold && h.Font != fonts.Kurenaido && h.Font != fonts.Elite) return; foreach (char c in s.Distinct()) if (!char.IsWhiteSpace(c) && !h.Font.HasCharacter(c)) missing.Add($"{e} {id} {c}（{h.Font.name}）"); }
            foreach (var x in Letters.All) { var (main, tail) = InkHand.Of(x.Id); hands.Add(main); if (l == Language.English) Assert.IsTrue(main.Font.name.Contains("Klee") || main.Font.name.Contains("Kurenaido") || main.Font.name.Contains("Elite"), x.Id + " " + main.Font.name); Look(main, x.Id, x.Title + (tail == null ? x.Body : x.Body.Substring(0, x.Body.IndexOf(l == Language.Japanese ? '（' : '(')))); if (tail != null) Look(tail, x.Id, x.Body.Substring(x.Body.IndexOf(l == Language.Japanese ? '（' : '('))); }
            foreach (var p in new[] { "beach", "village", "sawmill", "bridge", "clinic", "cabin", "lighthouse", "camp", "checkpoint", "north", "scale" }) Look(InkHand.Map, "地図", UiWords.Get("map." + p)); Look(InkHand.Map, "地図", "1234567890ABCDEFGHIJ");
        }
        Assert.IsEmpty(missing, string.Join("\n", missing)); Assert.GreaterOrEqual(hands.Count, 8, "書き手が少ない");
        // 同じ字を並べても、形が1つずつ違う。もう一度描いても同じ形になる
        var o = new GameObject("Ink", typeof(RectTransform)).AddComponent<Canvas>(); var t = UiKit.Label("t", o.transform, 40, false, Color.black); t.rectTransform.sizeDelta = new Vector2(900, 80); InkHand.Pencil.Apply(t, 40); t.text = "ののの"; Canvas.ForceUpdateCanvases(); var vh = new VertexHelper(); List<Vector3> Shape() { var g = new TextGenerator(); var v = new List<UIVertex>(); var h2 = new VertexHelper(); g.Populate(t.text, t.GetGenerationSettings(t.rectTransform.rect.size)); var q = new UIVertex[4]; for (int i = 0; i < g.vertexCount; i++) { q[i & 3] = g.verts[i]; if ((i & 3) == 3) h2.AddUIVertexQuad(q); } t.GetComponent<InkText>().ModifyMesh(h2); h2.GetUIVertexStream(v); return v.Select(k => k.position).ToList(); }
        var a = Shape(); int per = a.Count / 3; Assert.AreEqual(54, per, "文字を細かく分けていない"); Vector3 Rel(int g, int i) => a[g * per + i] - a[g * per]; Assert.Greater(Enumerable.Range(0, per).Max(i => (Rel(0, i) - Rel(1, i)).magnitude), 1.2f, "同じ字が同じ形"); CollectionAssert.AreEqual(a, Shape(), "描き直すと形が変わる"); UnityEngine.Object.Destroy(o.gameObject); yield return null;
    }

    [UnityTest, Timeout(400000)] public IEnumerator 手紙_全部の紙が読めて_世界は進み_閉じ方が三つある()
    {
        var let = hud.Letter; let.Pointer.Fake = new List<Finger>(); int n = 0;
        foreach (var (l, e) in Tongues) foreach (var x in Letters.All)
        {
            Words.Current = l; run.Rest.Open(x); Assert.IsTrue(let.IsOpen && run.Blocked && !run.Game.Paused); foreach (var (z, s) in Sizes) { hud.ForcedScreen = s; Frames(let, 2);
                Assert.IsFalse(let.Over, $"{x.Id} {z} {e} が1枚に入らない"); Assert.GreaterOrEqual(let.Finest, 11, $"{x.Id} {z} {e} の字が小さい"); Assert.IsNull(let.GetComponentInChildren<RectMask2D>(), "手紙が送れる形のまま"); Assert.IsFalse(let.Taps.First(k => k.Id == "close").R.Overlaps(let.Paper), $"{x.Id} {z} 閉じるが紙に重なる");
                if (n < 2 || x.Id == "checkpoint" || x.Id == "camp") Shoot(let, $"letter_{z}_{e}_{x.Id}", s); else Check(let, $"letter_{z}_{e}_{x.Id}", s); }
            string all = string.Join("\n", let.GetComponentsInChildren<Text>().Where(t => t.enabled && t.transform.parent.name == "Words").Select(t => t.text)); Assert.IsFalse(all.Contains("・\n"), "区切りの点が見えている"); string Flat(string q) => l == Language.Japanese ? q.Replace("\n", "") : q.Replace("\n", " "); string flat = Flat(all); if (l == Language.Japanese) foreach (var t in let.GetComponentsInChildren<Text>().Where(t => t.enabled && t.transform.parent.name == "Words")) foreach (var row in t.text.Split('\n')) Assert.IsFalse(row.Length > 0 && "。、」！？".IndexOf(row[0]) >= 0, "行の頭に句読点 " + row); foreach (var line in x.Body.Split('\n')) if (line.Length > 0 && line != "・") StringAssert.Contains(line.TrimEnd(), flat, x.Id + " の本文が欠けた"); run.Rest.Close(); Assert.IsFalse(let.IsOpen); Assert.IsFalse(run.Blocked); n++; yield return null;
        }
        Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; float t0 = Body.SecondsAlive; run.Rest.Open(Letters.All[0]); for (int i = 0; i < 10; i++) yield return null; Assert.Greater(Body.SecondsAlive, t0, "世界が止まった");
        Touch(let, "close"); Assert.IsFalse(let.IsOpen); Assert.IsNull(run.Rest.Reading); run.Rest.Open(Letters.All[1]); Frames(let, 2); Put(let, new Vector2(20, 200), true, false); Put(let, new Vector2(20, 200), false, true); let.Pointer.Fake.Clear(); Assert.IsFalse(let.IsOpen, "紙の外で閉じない");
        run.Rest.Open(Letters.All[1]); Frames(let, 2); Put(let, new Vector2(let.Screen.SafePoints.x / 2, 200), true, false); Put(let, new Vector2(let.Screen.SafePoints.x / 2, 200), false, true); let.Pointer.Fake.Clear(); Assert.IsTrue(let.IsOpen, "紙に触れたら閉じた"); Act2(let, Act.Down); Act2(let, Act.Back); Assert.IsFalse(let.IsOpen || run.Blocked); Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    // ---- 紙の地図

    static void Two(UiPanel p, Vector2 a, Vector2 b, bool began, bool ended) { p.Pointer.Fake.Clear(); int i = 1; foreach (var v in new[] { a, b }) p.Pointer.Fake.Add(new Finger { Id = i++, At = new Vector2(p.PageOrigin.x + v.x, p.PageOrigin.y - v.y) * p.Screen.PixelsPerPoint, Began = began, Ended = ended }); p.Refresh(0.02f); }
    static void Lift(UiPanel p) { p.Pointer.Fake.Clear(); Frames(p, 2); }

    [UnityTest, Timeout(500000)] public IEnumerator 地図_三つの大きさと日英で崩れず_世界は進み_死んだら閉じる()
    {
        var map = hud.Map; map.Pointer.Fake = new List<Finger>(); var marks = run.Game.Life.Marks; marks.Clear(); marks.Add(new MapMark { X = 60, Z = -60, Kind = 1 }); marks.Add(new MapMark { X = 190, Z = 215 }); marks.Add(new MapMark { X = -200, Z = 20 });
        foreach (var (l, e) in Tongues)
        {
            Words.Current = l; if (e == "ja") Give("map", 1); run.Rest.OpenMap(); Assert.IsTrue(map.IsOpen && run.Blocked && !run.Game.Paused); Assert.IsNotNull(map.GetComponentInChildren<RawImage>().texture, "紙の絵が無い");
            foreach (var (n, z) in Sizes) { hud.ForcedDevice = Device.Touch; Shoot(map, $"map_{n}_{e}", z); hud.ForcedDevice = Device.Gamepad; Act2(map, Act.Up); Assert.IsTrue(map.GetComponentsInChildren<Text>().Any(t => t.enabled && t.text == UiWords.Get("map.put")), "コントローラーの案内が出ない"); Shoot(map, $"map_{n}_{e}_pad", z); Put(map, new Vector2(60, 330), true, false); Lift(map); }
            hud.ForcedDevice = Device.Touch; hud.ForcedScreen = Sizes[1].s; Frames(map, 2); Touch(map, "zoom.in"); Touch(map, "zoom.in"); Shoot(map, $"map_iphone_{e}_near", Sizes[1].s); map.Close(); Assert.IsFalse(run.Blocked); yield return null;
        }
        Words.Current = Language.Japanese; map.Open(); float t0 = Body.SecondsAlive; for (int i = 0; i < 10; i++) yield return null; Assert.Greater(Body.SecondsAlive, t0, "世界が止まった"); Touch(map, "close"); Assert.IsFalse(map.IsOpen || run.Blocked);
        map.Open(); Frames(map, 2); Body.Hurt(500, false, "infected"); float w = Time.time; while (map.IsOpen && Time.time - w < 10) yield return null; Assert.IsFalse(map.IsOpen, "死んでも閉じない"); Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 地図_印の付け外しと上限_つまんで拡大_コントローラーでも同じことができる()
    {
        var map = hud.Map; map.Pointer.Fake = new List<Finger>(); var marks = run.Game.Life.Marks; marks.Clear(); hud.ForcedScreen = Sizes[1].s; hud.ForcedDevice = Device.Touch; map.Open(); Frames(map, 3);
        void Tap(Vector2 at) { Put(map, at, true, false); Put(map, at, false, true); Lift(map); }
        // 押した所に、選んだ種類で付く。その上を押すと消える
        var spot = map.ToPaper(-120, 60); Tap(spot); Assert.AreEqual(1, marks.Count); Assert.AreEqual(-120, marks[0].X, 1.5f); Assert.AreEqual(60, marks[0].Z, 1.5f); Assert.AreEqual(0, marks[0].Kind); Touch(map, "tool.1"); Assert.AreEqual(1, marks.Count, "ボタンを押したら印が付いた"); Tap(map.ToPaper(150, -40)); Assert.AreEqual(1, marks[1].Kind); Tap(spot + new Vector2(6, 4)); Assert.AreEqual(2, marks.Count, "押しただけで消えた"); Assert.AreEqual(marks[0], map.OpenMark); Tap(map.ToPaper(0, -300)); Assert.IsNull(map.OpenMark, "よそを押しても閉じない"); Assert.AreEqual(2, marks.Count, "閉じるつもりで印が付いた"); Tap(spot); Touch(map, "erase"); Assert.AreEqual(1, marks.Count, "消えない"); Assert.AreEqual(1, marks[0].Kind);
        Tap(new Vector2(map.ToPaper(-512, 0).x - 40, 300)); Assert.AreEqual(1, marks.Count, "紙の外に付いた");
        // つまんで広げる。真ん中の場所は動かず、離しても印は付かない
        var mid = map.ToPaper(100, 40); var keep = map.ToWorld(mid); Two(map, mid - Vector2.right * 40, mid + Vector2.right * 40, true, false); Two(map, mid - Vector2.right * 60, mid + Vector2.right * 60, false, false); Two(map, mid - Vector2.right * 100, mid + Vector2.right * 100, false, false); Assert.AreEqual(2.5f, map.Zoom, 0.05f); Assert.Less(Vector2.Distance(keep, map.ToWorld(mid)), 3, "つまんだ所がずれる"); Two(map, mid - Vector2.right * 100, mid + Vector2.right * 100, false, true); Lift(map); Assert.AreEqual(1, marks.Count, "つまんだら印が付いた");
        // 片方の指が先に離れても付かない
        Two(map, mid - Vector2.right * 50, mid + Vector2.right * 50, true, false); Two(map, mid - Vector2.right * 52, mid + Vector2.right * 52, false, false); Put(map, mid - Vector2.right * 52, false, false); Put(map, mid - Vector2.right * 52, false, true); Lift(map); Assert.AreEqual(1, marks.Count, "片方ずつ離したら印が付いた");
        // 1本で動かす。端より先は見せない
        var from = map.View; Put(map, mid, true, false); Put(map, mid + new Vector2(-60, 0), false, false); Put(map, mid + new Vector2(-60, 0), false, true); Lift(map); Assert.Greater(map.View.x, from.x + 5, "動かない"); Assert.AreEqual(1, marks.Count, "動かしたら印が付いた"); for (int i = 0; i < 12; i++) { Put(map, mid, true, false); Put(map, mid + new Vector2(-300, -120), false, false); Put(map, mid + new Vector2(-300, -120), false, true); Lift(map); }
        Assert.GreaterOrEqual(map.ToPaper(512 / MapScreen.Printed, 0).x, map.Screen.Room.width - 2, "紙の端より外が見える"); for (int i = 0; i < 6; i++) Touch(map, "zoom.out"); Assert.AreEqual(1, map.Zoom, 0.001f);
        // 上限
        while (marks.Count < MapMark.Most) marks.Add(new MapMark { X = -400 + marks.Count * 25, Z = 470 }); Tap(map.ToPaper(0, -200)); Assert.AreEqual(MapMark.Most, marks.Count); Assert.IsNotNull(map.Note, "上限を知らせない"); foreach (var (l, e) in Tongues) { Words.Current = l; foreach (var (n, z) in Sizes) Shoot(map, $"map_{n}_{e}_full", z); } Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s;
        // 保存して読み直しても残る
        marks.RemoveRange(1, marks.Count - 1); Frames(map, 2); Tap(map.ToPaper(-60, -300)); Assert.AreEqual(2, marks.Count); var again = new SaveFile(dir).Read().Current; Assert.AreEqual(2, again.Marks.Count, "保存されない"); Assert.AreEqual(-60, again.Marks[1].X, 1.5f);
        // コントローラー
        hud.ForcedDevice = Device.Gamepad; marks.Clear(); Frames(map, 2); var a0 = map.Aim; map.FakePad = new Vector3(1, 0, 0); Frames(map, 10); Assert.Greater(map.Aim.x, a0.x + 10); map.FakePad = Vector3.zero; Act2(map, Act.Down); int before = marks.Count; map.FakePad = new Vector3(0, 0, 1); Frames(map, 40); Assert.Greater(map.Zoom, 1.5f); map.FakePad = new Vector3(1, 1, 0); Frames(map, 300); Assert.AreEqual(512, map.Aim.x, 1); var shown = map.ToPaper(map.Aim.x, map.Aim.y); Assert.IsTrue(shown.x < map.Screen.SafePoints.x && shown.y > 0, "照準が画面の外へ出た"); map.FakePad = new Vector3(0, 0, -1); Frames(map, 200); Assert.AreEqual(1, map.Zoom, 0.001f); map.FakePad = null;
        map.Close(); Assert.IsFalse(run.Blocked); Assert.IsEmpty(problems, string.Join("\n", problems)); yield return null;
    }

    sealed class FakeTyping : ITyping { public string Text { get; set; } public bool Done { get; set; } public bool Stopped { get; set; } public bool Closed; public void Close() => Closed = true; }

    [UnityTest, Timeout(400000)] public IEnumerator 地図のメモ_書く_読む_直す_消す_二十字まで_保存される()
    {
        var map = hud.Map; map.Pointer.Fake = new List<Finger>(); var marks = run.Game.Life.Marks; marks.Clear(); hud.ForcedScreen = Sizes[1].s; hud.ForcedDevice = Device.Touch; FakeTyping keys = null; string first = null; map.Keys = (text, hint) => { first = text; StringAssert.Contains("20", hint); return keys = new FakeTyping { Text = text }; };
        void Tap(Vector2 at) { Put(map, at, true, false); Put(map, at, false, true); Lift(map); } string Kept() => new SaveFile(dir).Read().Current.Marks[0].Memo;
        map.Open(); Frames(map, 3); var spot = map.ToPaper(-120, 60); Tap(spot); Tap(spot); Assert.AreEqual(marks[0], map.OpenMark); Touch(map, "memo"); Assert.IsTrue(map.Typing); Assert.AreEqual("", first); Tap(map.ToPaper(200, 200)); Assert.AreEqual(1, marks.Count, "書いている間に印が付いた"); Assert.IsTrue(map.Typing);
        keys.Text = "  井戸の水は\nまだ飲める "; keys.Done = true; Frames(map, 2); Assert.IsFalse(map.Typing); Assert.AreEqual("井戸の水は まだ飲める", marks[0].Memo); Assert.AreEqual(marks[0].Memo, Kept(), "保存されない");
        // 途中でやめたら変わらない。閉じれば文字盤も閉じる
        Touch(map, "memo"); Assert.AreEqual(marks[0].Memo, first); keys.Text = "別の字"; keys.Stopped = true; Frames(map, 2); Assert.AreEqual("井戸の水は まだ飲める", marks[0].Memo); Touch(map, "memo"); var left = keys; map.Close(); Assert.IsTrue(left.Closed, "文字盤が残った"); Assert.AreEqual("井戸の水は まだ飲める", marks[0].Memo);
        Assert.AreEqual(20, MapScreen.Neat(new string('あ', 40)).Length); Assert.AreEqual("", MapScreen.Neat(" \n ")); Assert.AreEqual("", MapScreen.Neat(null)); string pair = new string('a', 19) + "\U0001F41F" + "b"; Assert.AreEqual(new string('a', 19) + "\U0001F41F", MapScreen.Neat(pair), "組の字が途中で切れた");
        // 見た目：書いた物が紙に出て、札にも出る。込み合っても重ならない
        marks[0].Memo = null; marks.Add(new MapMark { X = 60, Z = -60, Kind = 1, Memo = "夜に4体。近づかない" }); marks.Add(new MapMark { X = 190, Z = 215, Memo = "赤い屋根の家、鍵が無い" }); marks.Add(new MapMark { X = -300, Z = -200, Memo = "<b>煙</b>を見た" }); marks.Add(new MapMark { X = -285, Z = -215, Kind = 1, Memo = "ここまで来た時に日が暮れた。戻る道は東" });
        foreach (var (l, e) in Tongues) foreach (var (n, z) in Sizes)
        {
            Words.Current = l; hud.ForcedScreen = z; map.Open(); Frames(map, 3); Shoot(map, $"map_{n}_{e}_memo", z); string seen = string.Join("\n", map.GetComponentsInChildren<Text>().Where(t => t.enabled).Select(t => t.text)); StringAssert.Contains("夜に4体", seen, n);
            Vector2 lo = map.ToPaper(-512, 512), hi = map.ToPaper(512, -512); int shown = 0; foreach (var t in map.GetComponentsInChildren<Text>().Where(t => t.enabled && t.name == "memo")) { var q = t.rectTransform.anchoredPosition; if (q.x < -1000) continue; shown++; Assert.IsTrue(q.x >= lo.x - 1 && q.x + t.preferredWidth <= hi.x + 1 && -q.y >= lo.y - 1 && -q.y <= hi.y, n + " 紙の外に書いた " + t.text); } Assert.GreaterOrEqual(shown, 3, n + " メモが出ていない");
            foreach (int k in new[] { 0, 2, 4 }) { Tap(map.ToPaper(marks[k].X, marks[k].Z)); if (k != 4) Assert.AreEqual(marks[k], map.OpenMark); Shoot(map, $"map_{n}_{e}_card{k}", z); Tap(new Vector2(map.Screen.Room.width / 2, 8)); if (map.OpenMark != null) Tap(new Vector2(map.Screen.Room.width / 2, map.Screen.Room.height - 8)); Assert.IsNull(map.OpenMark); } map.Close(); yield return null;
        }
        // コントローラー
        Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; marks.RemoveRange(1, marks.Count - 1); marks[0].X = marks[0].Z = 0; hud.ForcedDevice = Device.Gamepad; map.Open(); Frames(map, 3); map.FakePad = Vector3.zero; Act2(map, new PadMap()[PadButton.South]); Assert.AreEqual(marks[0], map.OpenMark); Shoot(map, "map_iphone_ja_card_pad", Sizes[1].s); Act2(map, new PadMap()[PadButton.South]); Assert.IsTrue(map.Typing); keys.Text = "ここ"; keys.Done = true; Frames(map, 2); Assert.AreEqual("ここ", marks[0].Memo); Act2(map, new PadMap()[PadButton.East]); Assert.IsTrue(map.IsOpen && map.OpenMark == null, "戻るで札だけが閉じない"); Act2(map, Act.Back); Assert.IsFalse(map.IsOpen);
        map.FakePad = null; map.Keys = (a, b) => null; hud.ForcedDevice = Device.Touch; map.Open(); Frames(map, 2); Tap(map.ToPaper(0, 0)); Touch(map, "memo"); Assert.IsNotNull(map.Note, "文字盤が無いことを知らせない"); Touch(map, "erase"); Assert.AreEqual(0, marks.Count); Assert.AreEqual(0, new SaveFile(dir).Read().Current.Marks.Count); map.Close(); Assert.IsEmpty(problems, string.Join("\n", problems)); yield return null;
    }

    [UnityTest, Timeout(400000)] public IEnumerator 地図の道具_定規と分度器で測り_線が残り_二本の交わりが今いる場所になる()
    {
        var map = hud.Map; map.Pointer.Fake = new List<Finger>(); var life = run.Game.Life; life.Marks.Clear(); life.Lines.Clear(); life.Pack.Items.RemoveAll(i => i.Id == "compass"); hud.ForcedScreen = Sizes[1].s; hud.ForcedDevice = Device.Touch; map.Open(); Frames(map, 3);
        void Tap(Vector2 at) { Put(map, at, true, false); Put(map, at, false, true); Lift(map); } void Sweep(Vector2 a, Vector2 b) { Put(map, a, true, false); for (int i = 1; i <= 12; i++) Put(map, Vector2.Lerp(a, b, i / 12f), false, false); Put(map, b, false, true); Lift(map); } string[] Said() => map.GetComponentsInChildren<Text>().Where(t => t.enabled).Select(t => t.text).ToArray();
        // 方角の計算：北 0、東 90
        Assert.AreEqual(0, MapScreen.Bearing(Vector2.zero, Vector2.up), 0.01f); Assert.AreEqual(90, MapScreen.Bearing(Vector2.zero, Vector2.right), 0.01f); Assert.AreEqual(225, MapScreen.Bearing(Vector2.zero, -Vector2.one), 0.01f); Assert.AreEqual("000°", MapScreen.Degrees(359.8f));
        // 定規：なぞっている間は値が出て、離すと線が残る。押すと消える。地図は動かない
        Touch(map, "tool.2"); var view = map.View; Vector2 a = map.ToPaper(-100, 0), b = map.ToPaper(200, 0); Put(map, a, true, false); for (int i = 1; i <= 12; i++) Put(map, Vector2.Lerp(a, b, i / 12f), false, false); Assert.IsTrue(Said().Any(t => t.Contains(" m") && t.Contains("090°")), "読みが出ない " + string.Join(",", Said())); foreach (var (l, e) in Tongues) { Words.Current = l; hud.ForcedScreen = Sizes[1].s; map.Refresh(0.02f); UiShot.Take($"map_ruler_{e}", Sizes[1].s, run.Eye, map.Canvas); Check(map, $"map_ruler_{e}", Sizes[1].s); } Words.Current = Language.Japanese;
        Put(map, b, false, true); Lift(map); Assert.AreEqual(1, life.Lines.Count); Assert.AreEqual(300, Vector2.Distance(new Vector2(life.Lines[0].X1, life.Lines[0].Z1), new Vector2(life.Lines[0].X2, life.Lines[0].Z2)), 6); Assert.AreEqual(view, map.View, "線を引いたら地図が動いた"); Assert.AreEqual(1, new SaveFile(dir).Read().Current.Lines.Count, "線が保存されない"); Assert.AreEqual(0, life.Marks.Count);
        Tap(map.ToPaper(50, 0)); Assert.AreEqual(0, life.Lines.Count, "線が消えない");
        // つまんでも線は引かれない
        Two(map, a, b, true, false); Two(map, a - Vector2.right * 20, b + Vector2.right * 20, false, false); Two(map, a - Vector2.right * 20, b + Vector2.right * 20, false, true); Lift(map); Assert.AreEqual(0, life.Lines.Count, "つまんだら線が引かれた"); for (int i = 0; i < 4; i++) Touch(map, "zoom.out");
        // 方位磁石は、持っていなければ使えない
        Touch(map, "tool.3"); Assert.AreEqual(MapScreen.Tool.Ruler, map.Using); Assert.IsNotNull(map.Note); Give("compass", 1); Touch(map, "tool.3"); Assert.AreEqual(MapScreen.Tool.Compass, map.Using);
        // 今いる場所を割り出す：2つの建物の見える方角を読み、逆向きの線を引いて、交わる所
        var here = new Vector2(-60, -160); var seen = new[] { new Vector2(112, 38), new Vector2(-345, 192) }; foreach (var s in seen)
        {
            float read = Mathf.Round(MapScreen.Bearing(here, s)); Tap(map.ToPaper(s.x, s.y)); Assert.Less(Vector2.Distance(map.Dial, s), 4); map.TurnBy(Mathf.RoundToInt(read + 180 - map.Arm)); Frames(map, 2); Touch(map, "draw");
        }
        Assert.AreEqual(2, life.Lines.Count); Vector2 P(int i, bool end) => end ? new Vector2(life.Lines[i].X2, life.Lines[i].Z2) : new Vector2(life.Lines[i].X1, life.Lines[i].Z1); Vector2 p = P(0, false), d = P(0, true) - p, q = P(1, false), v = P(1, true) - q; float k = ((q.x - p.x) * v.y - (q.y - p.y) * v.x) / (d.x * v.y - d.y * v.x); var cross = p + d * k; Debug.Log($"[UI] 割り出した場所 {cross} 本当の場所 {here} ずれ {Vector2.Distance(cross, here):F1} m"); Assert.Less(Vector2.Distance(cross, here), 12, "割り出せない");
        foreach (var (l, e) in Tongues) { Words.Current = l; foreach (var (n, z) in Sizes) Shoot(map, $"map_fix_{n}_{e}", z); } Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; Frames(map, 2);
        // 輪をなぞると回り、真ん中を引くと動く
        Tap(map.ToPaper(0, 0)); var c = map.ToPaper(map.Dial.x, map.Dial.y); map.TurnBy(-(int)map.Arm); Frames(map, 1); Sweep(c + new Vector2(0, -92), c + new Vector2(92, 0)); Assert.AreEqual(90, map.Arm, 2); var was = map.Dial; Sweep(c, c + new Vector2(40, 0)); Assert.Greater(map.Dial.x, was.x + 20); Assert.AreEqual(90, map.Arm, 2);
        // 上限
        while (life.Lines.Count < MapLine.Most) life.Lines.Add(new MapLine { X1 = -400, Z1 = -400 + life.Lines.Count * 20, X2 = -300, Z2 = -400 + life.Lines.Count * 20 }); Touch(map, "draw"); Assert.AreEqual(MapLine.Most, life.Lines.Count); Assert.IsNotNull(map.Note);
        // コントローラーだけで、線を引いて、分度器を置いて回す
        life.Lines.Clear(); map.Close(); hud.ForcedDevice = Device.Gamepad; map.Open(); Frames(map, 3); Act Of(PadButton b2) => new PadMap()[b2]; Act2(map, Of(PadButton.West)); Act2(map, Of(PadButton.West)); Assert.AreEqual(MapScreen.Tool.Ruler, map.Using); Act2(map, Of(PadButton.South)); map.FakePad = new Vector3(1, 0, 0); Frames(map, 14); map.FakePad = Vector3.zero; Shoot(map, "map_ruler_pad", Sizes[1].s); Act2(map, Of(PadButton.South)); Assert.AreEqual(1, life.Lines.Count, "コントローラーで線を引けない"); Act2(map, Of(PadButton.West)); Assert.AreEqual(MapScreen.Tool.Compass, map.Using); map.TurnBy(47); Shoot(map, "map_compass_pad", Sizes[1].s); Act2(map, Of(PadButton.North)); Assert.AreEqual(2, life.Lines.Count); map.FakePad = null; map.Close(); life.Lines.Clear();
        Assert.IsEmpty(problems, string.Join("\n", problems)); yield return null;
    }

    [UnityTest, Timeout(300000)] public IEnumerator 方角は_方位磁石を持って構えている間だけ出る()
    {
        run.enabled = false; yield return null; void Aim(bool on) => typeof(WorldRun).GetProperty("Aiming").SetValue(run, on); run.Game.Life.Pack.Items.RemoveAll(i => i.Id == "compass"); hud.ForcedScreen = Sizes[1].s; Aim(true); hud.Refresh(0.02f); Assert.AreEqual(-1, hud.Heading, "持っていないのに出た"); Give("compass", 1); hud.Refresh(0.02f); Assert.GreaterOrEqual(hud.Heading, 0);
        foreach (var (y, want) in new[] { (0f, 0), (47.3f, 47), (359.7f, 0), (270f, 270) }) { run.Eye.transform.rotation = Quaternion.Euler(8, y, 0); hud.Refresh(0.02f); Assert.AreEqual(want, hud.Heading); }
        run.Eye.transform.rotation = Quaternion.Euler(4, 47, 0); foreach (var (l, e) in Tongues) { Words.Current = l; hud.Rebuild(); foreach (var (n, z) in Sizes) { hud.ForcedScreen = z; hud.Refresh(0.02f); UiShot.Take($"heading_{n}_{e}", z, run.Eye, hud.Canvas); Assert.IsEmpty(EdgeRule.Broken(hud.Canvas, z)); } } Aim(false); hud.Refresh(0.02f); Assert.AreEqual(-1, hud.Heading, "下ろしても残る"); run.enabled = true;
    }

    [UnityTest, Timeout(400000)] public IEnumerator 眠り_まぶたの分だけ暗くなり_起きるとすぐ動ける()
    {
        run.enabled = false; yield return null; hud.Sleep.Pointer.Fake = new List<Finger>(); var lids = typeof(Rest).GetProperty("Eyelids"); foreach (var (h, ja, en) in new[] { (0.1f, "午前0:05", "12:05 AM"), (6.34f, "午前6:20", "6:20 AM"), (12.5f, "午後0:30", "12:30 PM"), (23.99f, "午後11:55", "11:55 PM") }) { Words.Current = Language.Japanese; Assert.AreEqual(ja, SleepScreen.Clock(h)); Words.Current = Language.English; Assert.AreEqual(en, SleepScreen.Clock(h)); }
        foreach (var (l, e) in Tongues)
        {
            Words.Current = l; run.Game.Life.ClockHours = 3.4f; Assert.IsTrue(run.Doing.Begin("offer.rest", "rest", 10, null)); run.Doing.Tick(4); lids.SetValue(run.Rest, 0.5f); hud.Refresh(0.02f); Assert.IsTrue(hud.Sleep.IsOpen && run.Blocked && hud.Canvas.enabled, "まぶたが閉じきる前に画面が消えた");
            if (e == "ja") Shoot(hud.Sleep, "sleep_iphone_ja_half", Sizes[1].s); lids.SetValue(run.Rest, 1f); foreach (var (n, s) in Sizes) { Shoot(hud.Sleep, $"sleep_{n}_{e}", s); Assert.AreEqual(1, hud.Sleep.GetComponentsInChildren<Image>().First(i => i.name == "Dark").color.a, 0.01f, "暗くならない " + n); } hud.ForcedScreen = Sizes[1].s; Frames(hud.Sleep, 2); Touch(hud.Sleep, "wake"); Assert.IsFalse(run.Doing.Busy, "起きない"); hud.Refresh(0.02f); Assert.IsFalse(run.Blocked, "暗さが引くまで動けない"); Assert.IsTrue(hud.Sleep.IsOpen); lids.SetValue(run.Rest, 0f); Frames(hud.Sleep, 1); Assert.IsFalse(hud.Sleep.IsOpen); yield return null;
        }
        run.enabled = true; Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    // ---- 配置変更と割り当て

    IEnumerator Kept(Func<IEnumerator> body)
    {
        bool had = PlayerPrefs.HasKey("controls"); string old = PlayerPrefs.GetString("controls"); run.ApplyControls(new ControlSettings()); var inner = body();
        try { while (inner.MoveNext()) yield return inner.Current; } finally { if (had) PlayerPrefs.SetString("controls", old); else PlayerPrefs.DeleteKey("controls"); PlayerPrefs.Save(); }
    }
    Vector2 Mid(UiPanel p, string id) => p.Seen(p.Taps.First(t => t.Id == id)).center;
    void Pull(UiPanel p, Vector2 a, Vector2 b) { Put(p, a, true, false); for (int i = 1; i <= 10; i++) Put(p, Vector2.Lerp(a, b, i / 10f), false, false); Put(p, b, false, true); p.Pointer.Fake.Clear(); Frames(p, 2); }
    static string Id(Act a) => "piece." + (int)a;

    [UnityTest, Timeout(400000)] public IEnumerator 配置変更_動かす_大きさ_濃さ_重なりは保存できず_機種ごとに残る() => Kept(Layouts);
    IEnumerator Layouts()
    {
        var lay = hud.Layout; TouchPiece Of(Act a) => lay.Edit.Pieces.First(p => p.Act == a);
        foreach (var (l, e) in Tongues) { Words.Current = l; foreach (var (n, s) in Sizes) { hud.ForcedScreen = s; lay.Open(); Shoot(lay, $"lay_{n}_{e}", s); Assert.IsTrue(lay.CanSave, "最初の配置が重なっている " + n); Touch(lay, "lefty"); Shoot(lay, $"lay_{n}_{e}_left", s); Assert.IsTrue(lay.CanSave); Touch(lay, "close"); Assert.IsTrue(lay.Asking); Shoot(lay, $"lay_{n}_{e}_drop", s); Touch(lay, "discard"); Assert.IsFalse(lay.IsOpen); yield return null; } }
        Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; lay.Open(); Frames(lay, 2); var was = TouchPlan.Default(false, Sizes[1].s.SafePoints, true).Pieces.First(p => p.Act == Act.Crouch); var kept = run.Controls.Phone.Pieces.First(p => p.Act == Act.Crouch).X;
        float tabletWas = run.Controls.Tablet.Pieces.First(p => p.Act == Act.Crouch).X;
        // 重ねる：赤くなり、保存できない
        Pull(lay, Mid(lay, Id(Act.Crouch)), Mid(lay, Id(Act.Vault)) + new Vector2(20, 0)); Assert.IsFalse(lay.CanSave, "重なりに気づかない"); Assert.IsFalse(lay.Taps.First(t => t.Id == "save").On); Touch(lay, "save"); Assert.IsTrue(lay.IsOpen); Assert.AreEqual(kept, run.Controls.Phone.Pieces.First(p => p.Act == Act.Crouch).X); Shoot(lay, "lay_iphone_ja_bad", Sizes[1].s);
        // 画面の外へ引いても、端で止まる
        Pull(lay, Mid(lay, Id(Act.Crouch)), new Vector2(2000, -500)); var size = Sizes[1].s.SafePoints; var c = Of(Act.Crouch); Assert.LessOrEqual(c.X * size.x + c.Size / 2, size.x - 20 + 0.5f, "余白の中へ動かせた"); Assert.LessOrEqual(c.Y * size.y + c.Size / 2, size.y - 20 + 0.5f, "余白の中へ動かせた");
        // 武器の札の上にも置けない
        var held = TouchPlan.HeldAt(false, size); Pull(lay, Mid(lay, Id(Act.Crouch)), new Vector2(held.center.x - 20, size.y - 20 - held.center.y)); Assert.IsFalse(lay.CanSave, "武器の札に重なる");
        // ハートの上にも置けない
        Pull(lay, Mid(lay, Id(Act.Crouch)), new Vector2(40, 36)); Assert.IsFalse(lay.CanSave, "ハートに重なる");
        // 空いた所へ置き、大きさと濃さを変えて保存する
        Pull(lay, Mid(lay, Id(Act.Crouch)), new Vector2(480, 100)); Assert.IsTrue(lay.CanSave, "空いた所なのに保存できない"); var r = lay.Seen(lay.Taps.First(t => t.Id == "opacity")); Pull(lay, new Vector2(r.xMax - 12, r.center.y), new Vector2(r.x + 12 + (r.width - 24) * 0.4f, r.center.y)); Assert.AreEqual(0.55f, Of(Act.Crouch).Opacity, 0.04f);
        r = lay.Seen(lay.Taps.First(t => t.Id == "size")); float before = Of(Act.Crouch).Size; Put(lay, new Vector2(r.x + 14, r.center.y), true, false); Put(lay, new Vector2(r.x + 14, r.center.y), false, true); lay.Pointer.Fake.Clear(); Frames(lay, 2); Assert.Less(Of(Act.Crouch).Size, before); Assert.GreaterOrEqual(Of(Act.Crouch).Size, 44);
        var want = Of(Act.Crouch).Copy(); Shoot(lay, "lay_iphone_ja_moved", Sizes[1].s); Touch(lay, "save"); Assert.IsFalse(lay.IsOpen); var got = ControlSettingsStore.Load().Phone.Pieces.First(p => p.Act == Act.Crouch); Assert.AreEqual(want.X, got.X, 0.001f); Assert.AreEqual(want.Y, got.Y, 0.001f); Assert.AreEqual(want.Size, got.Size); Assert.AreEqual(want.Opacity, got.Opacity, 0.001f);
        Assert.AreEqual(tabletWas, run.Controls.Tablet.Pieces.First(p => p.Act == Act.Crouch).X, "iPad まで変わった");
        // iPad だけを左利き用に
        hud.ForcedScreen = Sizes[2].s; lay.Open(); Frames(lay, 2); Touch(lay, "lefty"); Touch(lay, "save"); Assert.Greater(run.Controls.Tablet.Pieces.First(p => p.Act == Act.None).X, 0.5f); Assert.Less(run.Controls.Phone.Pieces.First(p => p.Act == Act.None).X, 0.5f, "iPhone まで変わった"); hud.ForcedScreen = Sizes[1].s;
        // 最初に戻す
        lay.Open(); Frames(lay, 2); Touch(lay, "reset"); Assert.AreEqual(was.X, Of(Act.Crouch).X, 0.02f); Touch(lay, "save"); Assert.IsFalse(lay.IsOpen);
        // 設定から入り、閉じると設定の「操作」へ、その次は一時停止へ戻る
        hud.Menu.ShowPause(); Frames(hud.Menu, 2); Touch(hud.Menu, "settings"); Touch(hud.Settings, "tab.controls"); Touch(hud.Settings, "layout"); Assert.IsTrue(lay.IsOpen && !hud.Settings.IsOpen && run.Game.Paused); Frames(lay, 2); Touch(lay, "close"); Assert.IsTrue(hud.Settings.IsOpen && hud.Settings.Controls && run.Game.Paused); Frames(hud.Settings, 2); Touch(hud.Settings, "close"); Assert.IsTrue(hud.Menu.IsOpen && hud.Menu.Pausing); hud.Menu.Close(); Assert.IsFalse(run.Game.Paused || run.Blocked);
        Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(300000)] public IEnumerator 左の撃つボタンは_設定で消えて戻り_前の版の配置は新しい配置に替わる() => Kept(LeftFire);
    IEnumerator LeftFire()
    {
        bool had = PlayerPrefs.HasKey("leftfire"); int old = PlayerPrefs.GetInt("leftfire"); PlayerPrefs.DeleteKey("leftfire"); try
        {
            foreach (var (n, z) in Sizes)
            {
                hud.ForcedScreen = z; var c = new ControlSettings(); hud.Use(c); hud.Refresh(0.02f); Assert.AreEqual(2, hud.Knobs.Count(k => k.Piece.Act == Act.Attack), "最初から左にもある"); var fires = hud.Knobs.Where(k => k.Piece.Act == Act.Attack).ToArray(); Assert.Greater(fires[0].Piece.X, 0.6f); Assert.Less(fires[1].Piece.X, 0.4f);
                float Y(Act a) => hud.Knobs.First(k => k.Piece.Act == a).Piece.Y; float X(Act a) => hud.Knobs.First(k => k.Piece.Act == a).Piece.X; Assert.Greater(Y(Act.Sprint), 0.25f, "走るは移動の上"); Assert.Less(X(Act.Pack), 0.2f); Assert.Less(Y(Act.Pack), 0.25f); Assert.Greater(X(Act.Aim), fires[0].Piece.X); Assert.Greater(Y(Act.Aim), fires[0].Piece.Y); Assert.AreEqual(0.5f, (X(Act.NextWeapon) + X(Act.PreviousWeapon)) / 2, 0.01f);
                // 自分で動かした配置は、そのまま残る
                var mine = SettingsScreen.Copy(c); (z.Tablet ? mine.Tablet : mine.Phone).Pieces.First(p => p.Act == Act.Torch).Y -= 0.2f; float at = (z.Tablet ? mine.Tablet : mine.Phone).Pieces.First(p => p.Act == Act.Torch).Y; hud.Use(mine); hud.Refresh(0.02f); Assert.AreEqual(at, Y(Act.Torch), 0.001f, "動かした配置が消えた");
            }
            hud.ForcedScreen = Sizes[1].s; run.ApplyControls(new ControlSettings()); var s = hud.Settings; s.Pointer.Fake = new List<Finger>(); s.OpenControls(); Frames(s, 2); var row = s.Taps.First(t => t.Id == "leftfire.0"); row.Do(); Frames(s, 2); s.Close(); Assert.IsFalse(UserSettings.LeftFire); hud.Use(SettingsScreen.Copy(run.Controls)); hud.Refresh(0.02f); Assert.AreEqual(1, hud.Knobs.Count(k => k.Piece.Act == Act.Attack), "消えない");
            s.OpenControls(); Frames(s, 2); s.Taps.First(t => t.Id == "leftfire.1").Do(); s.Close(); hud.Use(SettingsScreen.Copy(run.Controls)); hud.Refresh(0.02f); Assert.AreEqual(2, hud.Knobs.Count(k => k.Piece.Act == Act.Attack), "戻らない");
        }
        finally { if (had) PlayerPrefs.SetInt("leftfire", old); else PlayerPrefs.DeleteKey("leftfire"); } yield return null;
    }

    [UnityTest, Timeout(400000)] public IEnumerator 割り当て_押したボタンに替わり_入れ替わって_どの操作も無くならない() => Kept(Binds);
    IEnumerator Binds()
    {
        var bind = hud.Bind; PadButton? down = null; bind.Fake = b => b == down; PadMap Map() => run.Controls.Pad; void Click(PadButton b) { down = b; Frames(bind, 2); down = null; Frames(bind, 2); }
        foreach (var (l, e) in Tongues) { Words.Current = l; bind.Open(); foreach (var (n, s) in Sizes) Shoot(bind, $"bind_{n}_{e}", s); Touch(bind, "act.Vault"); foreach (var (n, s) in Sizes) Shoot(bind, $"bind_{n}_{e}_wait", s); bind.Close(); }
        Words.Current = Language.Japanese; hud.ForcedScreen = Sizes[1].s; bind.Open(); Frames(bind, 2);
        // 決定を押したまま選んでも、離すまでは割り当てない
        down = PadButton.South; Touch(bind, "act.Crouch"); Frames(bind, 3); Assert.AreEqual(Act.Crouch, bind.Waiting, "決定のボタンがそのまま入った"); down = null; Frames(bind, 2);
        Click(PadButton.South); Assert.IsNull(bind.Waiting); Assert.AreEqual(Act.Crouch, Map()[PadButton.South]); Assert.AreEqual(Act.Vault, Map()[PadButton.East], "入れ替わらない"); StringAssert.Contains(UiWords.Get("act.Vault"), bind.Message); Assert.IsTrue(bind.IsOpen); Shoot(bind, "bind_iphone_ja_swapped", Sizes[1].s);
        // 空いているボタンへ移すと、元は空く
        Touch(bind, "act.Reload"); Click(PadButton.RightStick); Assert.AreEqual(Act.Reload, Map()[PadButton.RightStick]); Assert.AreEqual(Act.None, Map()[PadButton.North]);
        // 一時停止のボタンは、やめる
        Touch(bind, "act.Torch"); Click(PadButton.Menu); Assert.IsNull(bind.Waiting); Assert.AreEqual(Act.Pause, Map()[PadButton.Menu]); Assert.AreEqual(Act.Torch, Map()[PadButton.DpadRight]);
        // でたらめに 200 回替えても、どの操作も残る
        var dice = new System.Random(5); var acts = new PadMap().Acts.Where(a => a != Act.None && a != Act.Pause).Distinct().ToArray(); for (int i = 0; i < 200; i++) { Touch(bind, "act." + acts[dice.Next(acts.Length)]); Click((PadButton)dice.Next(16)); Assert.IsTrue(Map().Complete, i + " 回目で操作が無くなった"); }
        Assert.IsTrue(ControlSettingsStore.Load().Pad.Acts.SequenceEqual(Map().Acts), "残らない"); Touch(bind, "reset"); Assert.IsTrue(Map().Acts.SequenceEqual(new PadMap().Acts)); bind.Close();
        // つながっていない時は、待たずに知らせる
        bind.Fake = null; if (UnityEngine.InputSystem.Gamepad.current == null) { bind.Open(); Frames(bind, 2); Shoot(bind, "bind_iphone_ja_none", Sizes[1].s); Touch(bind, "act.Aim"); Assert.IsNull(bind.Waiting); bind.Close(); }
        // 左のトリガーで、持ち物と体の状態を行き来する。割り当てを替えても同じボタン
        hud.ForcedDevice = Device.Gamepad; hud.Pack.Open(); hud.Pack.Refresh(0.02f); hud.Pack.Press(Act.Aim, Act.Aim); hud.Pack.Refresh(0.02f); Assert.IsTrue(hud.Body.IsOpen && !hud.Pack.IsOpen && run.Blocked, "体の状態へ移れない"); Shoot(hud.Body, "body_iphone_ja_pad", Sizes[1].s); Act2(hud.Body, Act.Aim); Assert.IsTrue(hud.Pack.IsOpen && !hud.Body.IsOpen, "持ち物へ戻れない"); hud.Pack.Close(); Assert.IsFalse(run.Blocked); hud.ForcedDevice = Device.Touch;
        Assert.IsEmpty(problems, string.Join("\n", problems)); yield return null;
    }

    [UnityTest, Timeout(300000)] public IEnumerator 倒れると静かに暗くなって記録が出て_次の生存者で始められ_操作が戻る()
    {
        Lives(.4f, 1.1f, .7f, 2.3f, 1.6f, 3.4f); run.Game.Life.Number = 7; Body.SecondsAlive = 6100; yield return null; hud.Pack.Open(); Assert.IsTrue(run.Blocked); Body.Hurt(500, false, "infected"); while (run.Game.Life != null) yield return null; float t0 = Time.time; var z = Sizes[1].s; void Snap(string n) => UiShot.TakeAll("death_after_" + n, z, run.Eye); IEnumerator Until(float t) { while (Time.time - t0 < t) yield return null; }
        Assert.IsFalse(hud.Pack.IsOpen, "持ち物が開いたまま"); yield return Until(0.4f); Snap("0.4"); yield return Until(1.2f); Snap("1.2"); Assert.AreEqual(0, hud.Dusk, "倒れきる前に暗い"); yield return Until(2.6f); Snap("2.6"); Assert.IsFalse(hud.Records.IsOpen, "間が無い"); yield return Until(3.6f); Assert.AreEqual(1, hud.Dusk, 0.01f); while (!hud.Records.IsOpen) yield return null; t0 = Time.time; Assert.AreEqual(7, run.Game.Book.Past.Count);
        var rec = hud.Records; Assert.IsTrue(rec.Revealing); Assert.IsFalse(rec.Taps.Any(t => t.Id == "next"), "読む前にボタンが出た"); foreach (float t in new[] { 0.7f, 1.9f, 2.4f, 4.2f }) { yield return Until(t); Snap("rec_" + t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)); } for (int i = 0; i < 600 && rec.Revealing; i++) yield return null; Assert.IsFalse(rec.Revealing, "出そろわない"); Snap("rec_4.2"); Check(rec, "death_after", z); rec.Seed = () => 11;
        Touch(rec, "all"); Assert.IsTrue(rec.All); Touch(rec, "close"); Assert.IsFalse(rec.All); Assert.IsTrue(rec.IsOpen, "記録が閉じてしまう");
        Touch(rec, "next"); Assert.IsTrue(hud.Passing); Assert.IsNull(run.Game.Life, "暗くなる前に始まった"); Touch(rec, "next"); t0 = Time.time; while (run.Game.Life == null) yield return null; Assert.AreEqual(8, run.Game.Life.Number); Assert.IsFalse(rec.IsOpen); Assert.IsTrue(run.Blocked && run.Game.Paused, "見えないうちに進んだ"); float alive = Body.SecondsAlive; for (float t = Time.time; Time.time - t < 1.2f;) yield return null; Snap("next_1"); Assert.AreEqual(alive, Body.SecondsAlive);
        while (hud.Passing) yield return null; Assert.IsFalse(run.Blocked || run.Game.Paused, "操作が戻らない"); for (float t = Time.time; Time.time - t < 0.75f;) yield return null; Snap("next_2"); for (float t = Time.time; Time.time - t < 1.2f;) yield return null; Snap("next_3"); Assert.IsNull(GameObject.Find("Passage"), "暗転が残った"); Assert.AreEqual(0, hud.Dusk); hud.Refresh(0.02f); Assert.IsTrue(hud.Canvas.enabled); Assert.AreEqual(8, run.Game.Life.Number, "二度押しで二人進んだ");
        // 急ぐ人は、触れればすぐ全部出る
        Body.Hurt(500, false, "infected"); while (!rec.IsOpen) yield return null; Frames(rec, 2); Touch(rec, "skip"); Assert.IsFalse(rec.Revealing); Assert.IsTrue(rec.Taps.Any(t => t.Id == "next")); Assert.IsEmpty(problems, string.Join("\n", problems));
    }

    [UnityTest, Timeout(200000)] public IEnumerator 記録は横に送れ_コントローラーでも選べる()
    {
        Lives(Enumerable.Range(0, 60).Select(i => 0.5f + i % 7).ToArray()); var rec = hud.Records; rec.Show(run.Game.Book.Past.Last()); Frames(rec, 3); Touch(rec, "all"); string Left() => rec.Taps.First(t => t.Id.StartsWith("life")).Id; string a = Left();
        Vector2 p = new Vector2(300, 120); Put(rec, p, true, false); for (int i = 1; i <= 10; i++) Put(rec, p + new Vector2(i * 30, 0), false, false); Put(rec, p + new Vector2(300, 0), false, true); rec.Pointer.Fake.Clear(); Frames(rec, 2); Assert.AreNotEqual(a, Left(), "送れない");
        Touch(rec, Left()); Assert.AreEqual(Left(), "life" + rec.Picked); int at = rec.Picked; for (int i = 0; i < 2; i++) { rec.Press(Act.Right); Frames(rec, 1); } Assert.Greater(rec.Picked, at); rec.Press(Act.Back); Frames(rec, 1); Assert.IsFalse(rec.All); rec.Close(); yield return null;
    }
}
#endif
