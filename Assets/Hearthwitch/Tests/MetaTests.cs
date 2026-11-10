using NUnit.Framework;
using UnityEngine;

namespace Hearthwitch.Tests
{
    public class MetaTests
    {
        DiseaseDef disease;
        BalanceConfig cfg;

        [SetUp]
        public void SetUp()
        {
            disease = ScriptableObject.CreateInstance<DiseaseDef>();
            cfg = ScriptableObject.CreateInstance<BalanceConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(disease);
            Object.DestroyImmediate(cfg);
        }

        [Test]
        public void MinimumRecipe_Gives10Doses()
        {
            int potency = BrewMath.Potency(disease, 20, 8, 0);
            Assert.AreEqual(36, potency);
            Assert.AreEqual(10, BrewMath.Doses(disease, potency));
        }

        [Test]
        public void ExtraPotency_AddsOneDosePerSix_CappedAt15()
        {
            Assert.AreEqual(10, BrewMath.Doses(disease, 41));
            Assert.AreEqual(11, BrewMath.Doses(disease, 42));
            Assert.AreEqual(15, BrewMath.Doses(disease, 66));
            Assert.AreEqual(15, BrewMath.Doses(disease, BrewMath.Potency(disease, 40, 16, 5)));
        }

        [Test]
        public void BelowRecipe_GivesNoDoses()
        {
            var r = new InstantBrewResolver().Resolve(disease, 19, 20, 5, 10);
            Assert.AreEqual(0, r.doses);
            Assert.AreEqual(PotionQuality.Spoiled, r.quality);
        }

        [Test]
        public void Brew_CuresNoMoreThanWaiting()
        {
            var r = new InstantBrewResolver().Resolve(disease, 40, 16, 5, 6);
            Assert.AreEqual(15, r.doses);
            Assert.AreEqual(PotionQuality.Perfect, r.quality);
            Assert.AreEqual(6, r.villagersCured);
        }

        [Test]
        public void RescueFormula_MatchesGdd()
        {
            int per = cfg.killsPerRescue;
            Assert.AreEqual(9600 / per + 5, MetaProgress.RescuedFor(true, 9600, cfg));
            Assert.AreEqual((9600 / per) / 2, MetaProgress.RescuedFor(false, 9600, cfg));
            Assert.AreEqual(0, MetaProgress.RescuedFor(false, per * 2 - 1, cfg));
        }
    }
}
