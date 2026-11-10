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
        public void Upgrade_AssignsVillagers_PopulationUnchanged()
        {
            var b = ScriptableObject.CreateInstance<BuildingDef>();
            b.id = BuildingId.HerbalistHut; b.populationRequired = 0;
            b.levels = new[] { new BuildingLevel { villagers = 15 }, new BuildingLevel { villagers = 50 }, new BuildingLevel { villagers = 110 } };
            var db = ScriptableObject.CreateInstance<GameDatabase>();
            db.buildings = new[] { b };
            var meta = new MetaProgress(db);
            meta.Profile.population = 40;
            Assert.IsTrue(meta.TryUpgrade(b));           // level 1 assigns 15
            Assert.AreEqual(25, meta.FreeVillagers);
            Assert.AreEqual(35, meta.VillagerCostOfNext(b));
            Assert.IsFalse(meta.TryUpgrade(b));          // 35 needed, 25 free
            meta.Profile.population = 50;
            Assert.IsTrue(meta.TryUpgrade(b));           // level 2 assigns 35 more
            Assert.AreEqual(50, meta.Profile.population, "population never drops");
            Assert.AreEqual(0, meta.FreeVillagers);
            Object.DestroyImmediate(b); Object.DestroyImmediate(db);
        }

        [Test]
        public void Profile_SurvivesJsonRoundTrip()
        {
            var p = new ProfileData { herbs = 12, mushrooms = 7, crystals = 3, population = 40, infectedWaiting = 6, assignedVillagers = 15 };
            p.buildingLevels[1] = 2;
            var copy = new ProfileData();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(p), copy);
            Assert.AreEqual(12, copy.herbs);
            Assert.AreEqual(40, copy.population);
            Assert.AreEqual(15, copy.assignedVillagers);
            Assert.AreEqual(2, copy.buildingLevels[1]);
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
