using NUnit.Framework;
using Vargsund.Core;

public class SurvivorTests
{
    static readonly Surroundings Mild = new Surroundings { AirCelsius = 16, Insulation = 0.5f };
    static readonly Surroundings Storm = new Surroundings { AirCelsius = 1, Wind = 1, Rain = 1, Insulation = 0.2f };

    [Test] public void 安全な水ではコレラにならない()
    { var s = new Survivor(); s.Drink(20, true, 0); Assert.IsFalse(s.Has(Illness.Cholera)); }

    [Test] public void コレラは潜伏の後に吐き_抗菌薬で治る()
    {
        var s = new Survivor(); int vomits = 0; s.Vomited += () => vomits++;
        s.Drink(20, false, 0); s.Tick(100, Mild);
        Assert.AreEqual(Symptom.None, s.Symptoms & Symptom.Vomiting);
        s.Tick(150, Mild);
        Assert.AreNotEqual(Symptom.None, s.Symptoms & Symptom.Vomiting); Assert.Greater(vomits, 0);
        s.Use(Medicine.Antibiotic); s.Tick(300, Mild);
        Assert.IsFalse(s.Has(Illness.Cholera));
    }

    [Test] public void 食中毒は活性炭で早く治る()
    {
        var a = new Survivor(); var b = new Survivor();
        a.Eat(10, false, 0); b.Eat(10, false, 0); a.Tick(121, Mild); b.Tick(121, Mild);
        a.Use(Medicine.Charcoal); a.Tick(90, Mild); b.Tick(90, Mild);
        Assert.IsFalse(a.Has(Illness.FoodPoisoning)); Assert.IsTrue(b.Has(Illness.FoodPoisoning));
    }

    [Test] public void 嵐で冷え続けるとインフルエンザになり_抗菌薬は効かない()
    {
        var s = new Survivor { Food = 100, Water = 100 }; s.Tick(900, Storm);
        Assert.Less(s.Temperature, 35.5f); Assert.IsTrue(s.Has(Illness.Influenza)); Assert.IsFalse(s.Dead);
        s.Use(Medicine.Antibiotic); s.Tick(300, Storm);
        Assert.IsTrue(s.Has(Illness.Influenza));
    }

    [Test] public void 汚れた布は血を止めるが感染し_清潔な包帯は感染しない()
    {
        var dirty = new Survivor(); var clean = new Survivor();
        dirty.Hurt(5, true, "x"); clean.Hurt(5, true, "x");
        Assert.IsTrue(dirty.Use(Medicine.DirtyRag)); Assert.IsTrue(clean.Use(Medicine.CleanBandage));
        dirty.Tick(400, Mild); clean.Tick(400, Mild);
        Assert.AreEqual(0, dirty.OpenWounds);
        Assert.IsTrue(dirty.Has(Illness.WoundInfection)); Assert.IsFalse(clean.Has(Illness.WoundInfection));
    }

    [Test] public void 傷を放置すると失血で死ぬ()
    { var s = new Survivor(); s.Hurt(1, true, "x"); s.Hurt(1, true, "x"); s.Tick(260, Mild); Assert.AreEqual("bleeding", s.CauseOfDeath); }

    [Test] public void 高く落ちると折れ_添え木で走れる()
    {
        var s = new Survivor(); s.Fall(6); Assert.IsFalse(s.CanSprint);
        Assert.IsTrue(s.Use(Medicine.Splint)); Assert.IsTrue(s.CanSprint);
    }

    [Test] public void 解熱剤は熱だけを隠し_病気は残る()
    {
        var s = new Survivor(); s.Catch(Illness.Influenza, 0);
        s.Use(Medicine.FeverReducer);
        Assert.AreEqual(Symptom.Cough, s.Symptoms); Assert.IsTrue(s.Has(Illness.Influenza));
    }

    [Test] public void 使う相手がない手当ては道具を減らさない()
    { var s = new Survivor(); Assert.IsFalse(s.Use(Medicine.CleanBandage)); Assert.IsFalse(s.Use(Medicine.Splint)); }
}
