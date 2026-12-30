using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;

public class StashTests
{
    static ItemStack New(string id, int n = 1) => new ItemStack { Id = id, Count = n };
    static void Sound(Stash s) { foreach (var i in s.Items) Assert.IsTrue(s.Fits(i.Type, i.X, i.Y, i.Turned, i), i.Id + " が重なるか、はみ出している"); Assert.AreEqual(s.Items.Count, s.Items.Distinct().Count()); }
    static string Shape(Stash s, Inventory p) => string.Join("|", s.Items.Select(i => $"{i.Id}{i.Count}@{i.X},{i.Y},{i.Turned}")) + "//" + string.Join("|", p.Items.Select(i => $"{i.Id}{i.Count}@{i.In},{i.X},{i.Y},{i.Turned}")) + "//" + string.Join("|", Enumerable.Range(1, 10).Select(k => p[(Slot)k]?.Id));
    static int All(Stash s, Inventory p, string id) => s.Items.Where(i => i.Id == id).Sum(i => i.Count) + p.CountOf(id);

    [Test] public void 初めは六かける六で_大きさどおりに詰まり_重ならない()
    {
        var s = new Stash(); Assert.AreEqual(36, s.Room); Assert.IsTrue(s.Insert(New("wool_coat"), 0, 0, false)); Assert.IsFalse(s.Insert(New("rag"), 1, 1, false)); Assert.IsFalse(s.Insert(New("wool_coat"), 5, 0, false), "端からはみ出した"); Assert.IsTrue(s.Insert(New("rag"), 2, 0, false));
        Assert.AreEqual("wool_coat", s.At(1, 1).Id); Assert.IsNull(s.At(5, 5)); Assert.IsTrue(s.Insert(New("rifle"))); Sound(s); Assert.AreEqual(s.Items.Sum(i => i.Type.Size), s.Used);
    }

    [Test] public void 重ねるのは全部入る時だけ_入らなければ何も変わらない()
    {
        var s = new Stash(); var p = new Inventory(); s.Insert(New("fish_can", 2), 0, 0, false); p.Add(New("fish_can", 2)); string was = Shape(s, p);
        Assert.IsFalse(s.Store(p, p.Items[0], 0, 0, false), "あふれるのに重なった"); Assert.AreEqual(was, Shape(s, p)); Assert.IsTrue(s.Store(p, p.Items[0])); Assert.AreEqual(4, All(s, p, "fish_can")); Assert.AreEqual(0, p.Items.Count); Assert.AreEqual(2, s.Items.Count); Sound(s);
        p.Add(New("fish_can", 1)); Assert.IsTrue(s.Store(p, p.Items[0], s.Items[1].X, s.Items[1].Y, false)); Assert.AreEqual(2, s.Items.Count); Assert.AreEqual(5, All(s, p, "fish_can"));
        var bad = New("fish_can"); bad.Spoiled = true; Assert.IsFalse(s.Insert(bad, s.Items[1].X, s.Items[1].Y, false), "傷んだ物が混ざった");
    }

    [Test] public void 中で動かす_回す_取り除く()
    {
        var s = new Stash(); s.Insert(New("bat"), 0, 0, false); var bat = s.Items[0]; Assert.IsFalse(s.Move(bat, 5, 4, true)); Assert.IsTrue(s.Move(bat, 0, 0, true), "自分のいた所へ回せない"); Assert.IsTrue(bat.Turned); s.Insert(New("rag", 2), 0, 3, false); s.Insert(New("rag", 5), 1, 3, false); var a = s.At(0, 3); var b = s.At(1, 3);
        Assert.IsTrue(s.Move(a, 1, 3, false)); Assert.AreEqual(1, a.Count); Assert.AreEqual(6, b.Count); Assert.IsFalse(s.Move(New("rag"), 4, 4, false)); Assert.IsTrue(s.Remove(a)); Assert.IsFalse(s.Remove(a)); Sound(s);
    }

    [Test] public void 持ち物が一杯なら出せず_何も変わらない()
    {
        var s = new Stash(); var p = new Inventory(); for (int i = 0; i < 8; i++) p.Items.Add(new ItemStack { Id = "torch", X = i % 4, Y = i / 4 }); s.Insert(New("rag", 6)); string was = Shape(s, p);
        Assert.IsFalse(s.Take(p, s.Items[0])); Assert.IsFalse(s.Take(p, s.Items[0], Container.Pockets, 0, 0, false)); Assert.AreEqual(was, Shape(s, p));
        p.Items.RemoveAt(0); Assert.IsTrue(s.Take(p, s.Items[0], Container.Pockets, 0, 0, false)); Assert.AreEqual(6, p.CountOf("rag")); Assert.AreEqual(0, s.Items.Count);
    }

    [Test] public void 着ている物をしまうと脱げ_中身が残せない時は脱がない()
    {
        var s = new Stash(); var p = new Inventory { Coat = New("oilskin"), Held = New("pistol") }; p.Held.Loaded = 5; Assert.IsTrue(s.Store(p, p.Coat)); Assert.IsNull(p.Coat); Assert.IsTrue(s.Store(p, p.Held, 5, 5, false) || s.Store(p, p.Held)); Assert.AreEqual(5, s.Items.First(i => i.Id == "pistol").Loaded, "込めた弾が消えた");
        p = new Inventory { Coat = New("oilskin") }; foreach (var (c, w, h) in new[] { (Container.Pockets, 4, 2), (Container.Coat, 3, 2) }) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) p.Items.Add(new ItemStack { Id = "torch", In = c, X = x, Y = y });
        s = new Stash(); string was = Shape(s, p); Assert.IsFalse(s.Store(p, p.Coat)); Assert.AreEqual(was, Shape(s, p));
    }

    [Test] public void 出してそのまま着られ_前の服は持ち物へ_戻せない時は何も変わらない()
    {
        var s = new Stash(); var p = new Inventory { Coat = New("oilskin") }; s.Insert(New("wool_coat"), 3, 2, false); Assert.IsFalse(s.Wear(p, s.Items[0], Slot.Head)); Assert.IsTrue(s.Wear(p, s.Items[0], Slot.Coat)); Assert.AreEqual("wool_coat", p.Coat.Id); Assert.AreEqual(1, p.CountOf("oilskin")); Assert.AreEqual(0, s.Items.Count);
        p = new Inventory { Shoes = New("rubber_boots") }; for (int i = 0; i < 8; i++) p.Items.Add(new ItemStack { Id = "torch", X = i % 4, Y = i / 4 }); s.Insert(New("worn_shoes"), 1, 4, false); string was = Shape(s, p); Assert.IsFalse(s.Wear(p, s.Items[0], Slot.Shoes)); Assert.AreEqual(was, Shape(s, p));
    }

    [Test] public void でたらめに出し入れしても_品物は増えも減りもしない()
    {
        var dice = new System.Random(7); var s = new Stash(); var p = new Inventory { Bag = New("canvas_bag"), Coat = New("wool_coat") }; string[] ids = { "rag", "fish_can", "bat", "torch", "flask", "firewood", "wool_cap", "pistol_round" };
        foreach (var id in ids) for (int k = 0; k < 2; k++) p.Add(New(id, Math.Min(2, Catalog.Get(id).Stack))); var count = ids.ToDictionary(id => id, id => All(s, p, id)); int moved = 0;
        for (int n = 0; n < 4000; n++)
        {
            bool store = dice.Next(2) == 0, turned = dice.Next(2) == 0; int x = dice.Next(-1, 7), y = dice.Next(-1, 7); string was = Shape(s, p); bool ok;
            if (store) { if (p.Items.Count == 0) continue; var i = p.Items[dice.Next(p.Items.Count)]; ok = dice.Next(3) == 0 ? s.Store(p, i) : s.Store(p, i, x, y, turned); }
            else { if (s.Items.Count == 0) continue; var i = s.Items[dice.Next(s.Items.Count)]; ok = dice.Next(3) == 0 ? s.Take(p, i) : dice.Next(2) == 0 ? s.Move(i, x, y, turned) : s.Take(p, i, (Container)dice.Next(5), x, y, turned); }
            if (ok) moved++; else Assert.AreEqual(was, Shape(s, p), "断ったのに変わった " + n); foreach (var id in ids) Assert.AreEqual(count[id], All(s, p, id), id + " の数が変わった " + n); Sound(s); foreach (var i in p.Items) Assert.IsTrue(p.Fits(i.Type, i.In, i.X, i.Y, i.Turned, i));
        }
        Assert.Greater(moved, 500);
    }

    [Test] public void 保存して読み直しても同じ()
    {
        var s = new Stash(6, 6); s.Insert(New("bat"), 2, 1, true); s.Insert(New("rag", 4), 0, 0, false); var b = JsonUtility.FromJson<Stash>(JsonUtility.ToJson(s)); Assert.AreEqual((6, 6), (b.W, b.H)); Assert.AreEqual(Shape(s, new Inventory()), Shape(b, new Inventory())); Sound(b);
    }

    [Test] public void メモの無い前の保存も読め_書いたメモは残る()
    {
        string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); var c = new Chronicle(); var life = c.Begin(3); life.Marks.Add(new MapMark { X = 12, Z = -30, Kind = 1, Memo = "消える印" }); var file = new SaveFile(dir); file.Write(c);
        string path = Path.Combine(dir, "chronicle.json"), text = File.ReadAllText(path); StringAssert.Contains("消える印", text); Assert.AreEqual("消える印", file.Read().Current.Marks[0].Memo);
        string old = text.Replace("\"Memo\":\"消える印\",", ""); Assert.AreNotEqual(text, old); StringAssert.DoesNotContain("Memo", old); File.WriteAllText(path, old); var m = file.Read().Current.Marks[0]; Assert.AreEqual(12, m.X); Assert.AreEqual(1, m.Kind); Assert.IsTrue(string.IsNullOrEmpty(m.Memo)); Directory.Delete(dir, true);
    }
}
