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
        public void DoseCost_IsTwoHerbsAndOneMushroomEach()
        {
            Assert.AreEqual(8, BrewMath.HerbCost(disease, 4, 0));
            Assert.AreEqual(4, BrewMath.MushroomCost(disease, 4));
        }

        [Test]
        public void Crystals_SaveTwoHerbsEach_UpToFive()
        {
            Assert.AreEqual(14, BrewMath.HerbCost(disease, 10, 3));
            Assert.AreEqual(5, BrewMath.MaxCrystals(disease, 10, 99), "brew limit");
            Assert.AreEqual(2, BrewMath.MaxCrystals(disease, 2, 99), "no point saving more herbs than the doses cost");
            Assert.AreEqual(1, BrewMath.MaxCrystals(disease, 10, 1), "only what you own");
            Assert.AreEqual(0, BrewMath.HerbCost(disease, 2, 2));
        }

        [Test]
        public void MaxDoses_NeverMoreThanWaiting_OrAffordable()
        {
            Assert.AreEqual(4, BrewMath.MaxDoses(disease, 426, 209, 0, 4), "capped by villagers waiting");
            Assert.AreEqual(3, BrewMath.MaxDoses(disease, 100, 3, 0, 10), "capped by mushrooms");
            Assert.AreEqual(5, BrewMath.MaxDoses(disease, 10, 50, 0, 10), "capped by herbs");
            Assert.AreEqual(7, BrewMath.MaxDoses(disease, 10, 50, 2, 10), "crystals stretch the herbs");
        }

        [Test]
        public void Brew_MakesExactlyTheChosenDoses_NoWaste()
        {
            var r = new InstantBrewResolver().Resolve(disease, 4, 1, 4);
            Assert.AreEqual(4, r.doses);
            Assert.AreEqual(4, r.villagersCured);
            Assert.AreEqual(6, r.herbs);
            Assert.AreEqual(4, r.mushrooms);
            Assert.AreEqual(1, r.crystals);
            Assert.AreEqual(PotionQuality.Perfect, r.quality, "cured everyone waiting");
            Assert.AreEqual(PotionQuality.Good, new InstantBrewResolver().Resolve(disease, 3, 0, 6).quality);
        }

        static BuildingDef Hut()
        {
            var b = ScriptableObject.CreateInstance<BuildingDef>();
            b.id = BuildingId.HerbalistHut; b.populationRequired = 0;
            b.levels = new[] { new BuildingLevel { villagers = 15 }, new BuildingLevel { villagers = 50 }, new BuildingLevel { villagers = 110 } };
            return b;
        }

        [Test]
        public void Upgrade_OnlyChecksVillagers_AndStaffingIsSeparate()
        {
            var b = Hut();
            var db = ScriptableObject.CreateInstance<GameDatabase>();
            db.buildings = new[] { b };
            var meta = new MetaProgress(db);
            meta.Profile.population = 40;
            Assert.IsTrue(meta.TryUpgrade(b));                 // 15 needed, 40 available
            Assert.AreEqual(40, meta.FreeVillagers, "upgrading moves nobody");
            Assert.AreEqual(0, meta.GetActiveLevel(b), "unstaffed building is idle");
            Assert.AreEqual(15, meta.StaffBuilding(b));
            Assert.AreEqual(1, meta.GetActiveLevel(b));
            Assert.AreEqual(25, meta.FreeVillagers);
            Assert.IsFalse(meta.TryUpgrade(b));                // level 2 needs 50: 15 here + 25 free = 40
            meta.Profile.population = 50;
            Assert.IsTrue(meta.TryUpgrade(b));                 // 15 + 35 free = 50
            Assert.AreEqual(1, meta.GetActiveLevel(b), "staff 15 still covers level 1 only");
            Assert.AreEqual(35, meta.StaffBuilding(b));
            Assert.AreEqual(2, meta.GetActiveLevel(b));
            Assert.AreEqual(0, meta.FreeVillagers);
            Assert.AreEqual(50, meta.Profile.population, "population never drops");
            Object.DestroyImmediate(b); Object.DestroyImmediate(db);
        }

        [Test]
        public void Unstaff_TurnsBuildingOff_AndFreesVillagers()
        {
            var b = Hut();
            var db = ScriptableObject.CreateInstance<GameDatabase>();
            db.buildings = new[] { b };
            var meta = new MetaProgress(db);
            meta.Profile.population = 30;
            meta.Profile.buildingLevels[(int)b.id] = 2;        // needs 50, only 30 exist
            Assert.AreEqual(30, meta.StaffBuilding(b), "fills with what is free");
            Assert.AreEqual(1, meta.GetActiveLevel(b), "partial staff works as the lower level");
            Assert.IsFalse(meta.CanStaff(b), "no free villagers left");
            Assert.AreEqual(30, meta.UnstaffBuilding(b));
            Assert.AreEqual(0, meta.GetActiveLevel(b));
            Assert.AreEqual(30, meta.FreeVillagers);
            Object.DestroyImmediate(b); Object.DestroyImmediate(db);
        }

        [Test]
        public void Profile_SurvivesJsonRoundTrip()
        {
            var p = new ProfileData { herbs = 12, mushrooms = 7, crystals = 3, population = 40, infectedWaiting = 6, assignedVillagers = 15 };
            p.buildingLevels[1] = 2;
            p.buildingStaff[1] = 15;
            var copy = new ProfileData();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(p), copy);
            Assert.AreEqual(12, copy.herbs);
            Assert.AreEqual(40, copy.population);
            Assert.AreEqual(15, copy.assignedVillagers);
            Assert.AreEqual(2, copy.buildingLevels[1]);
            Assert.AreEqual(15, copy.buildingStaff[1]);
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
