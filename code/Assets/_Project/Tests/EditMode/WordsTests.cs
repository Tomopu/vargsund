using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;

public class WordsTests
{
    [TearDown] public void Back() => Words.Current = Language.Japanese;

    [Test] public void すべての言葉が両方の言語にあり_差し込みの数も同じ()
    {
        foreach (string k in Words.Keys)
        {
            string ja = Words.Get(k, Language.Japanese), en = Words.Get(k, Language.English);
            Assert.IsNotEmpty(ja, k); Assert.IsNotEmpty(en, k);
            Assert.IsFalse(Regex.IsMatch(en, "[ぁ-んァ-ヶ一-龥]"), k);
            Assert.AreEqual(ja.Contains("{0}"), en.Contains("{0}"), k);
        }
    }

    [Test] public void 品物_部位_症状_死因に訳の漏れがない()
    {
        foreach (var t in Catalog.All) Assert.AreNotEqual("item." + t.Id, t.Name);
        foreach (Region r in Enum.GetValues(typeof(Region))) Assert.IsFalse(Words.Of(r).StartsWith("region."));
        foreach (Symptom s in Enum.GetValues(typeof(Symptom))) if (s != Symptom.None) Assert.AreNotEqual("symptom." + s, Words.Get("symptom." + s));
        foreach (string c in new[] { "infected", "bleeding", "fall", "starvation", "thirst", "cold", "infection" }) Assert.AreNotEqual("cause." + c, Words.Get("cause." + c));
    }

    [Test] public void 言語を変えると過去の覚え書きも変わる()
    {
        var s = new Survivor(); s.Hurt(8, true, "infected", Region.LeftArm);
        Assert.AreEqual("左腕から血が出た", s.Notes[0].Text);
        Words.Current = Language.English; Assert.AreEqual("Started bleeding: left arm", s.Notes[0].Text);
    }

    [Test] public void 日本語以外の端末は英語で始まる()
    {
        Assert.AreEqual(Language.Japanese, LanguageChoice.ForSystem(SystemLanguage.Japanese));
        Assert.AreEqual(Language.English, LanguageChoice.ForSystem(SystemLanguage.French));
    }
}
