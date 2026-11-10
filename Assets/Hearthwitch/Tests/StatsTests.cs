using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hearthwitch.Tests
{
    public class StatsTests
    {
        BalanceConfig cfg;
        readonly List<Object> made = new List<Object>();

        [SetUp] public void SetUp() { cfg = Make<BalanceConfig>(); }
        [TearDown] public void TearDown() { foreach (var o in made) Object.DestroyImmediate(o); made.Clear(); }

        T Make<T>() where T : ScriptableObject { var t = ScriptableObject.CreateInstance<T>(); made.Add(t); return t; }

        PassiveSlot Passive(StatType s, float perLevel, bool percent, int level)
        {
            var d = Make<PassiveDef>();
            d.stat = s; d.perLevel = perLevel; d.percent = percent;
            return new PassiveSlot { def = d, level = level };
        }

        [Test]
        public void EnemyHp_GrowsEightPercentPerWitchLevelAboveTen()
        {
            Assert.AreEqual(1f, cfg.LevelHpMultiplier(1), 1e-4f);
            Assert.AreEqual(1f, cfg.LevelHpMultiplier(10), 1e-4f);
            Assert.AreEqual(1.08f, cfg.LevelHpMultiplier(11), 1e-4f);
            Assert.AreEqual(1.8f, cfg.LevelHpMultiplier(20), 1e-4f);
            Assert.AreEqual(2.84f, cfg.LevelHpMultiplier(33), 1e-4f);
        }

        [Test]
        public void BaseStats_MatchGdd()
        {
            var s = new PlayerStats(cfg);
            Assert.AreEqual(100f, s.Get(StatType.MaxHP));
            Assert.AreEqual(3.2f, s.Get(StatType.MoveSpeed), 1e-4f);
            Assert.AreEqual(1.2f, s.Get(StatType.Magnet), 1e-4f);
            Assert.AreEqual(cfg.baseCooldown, s.Get(StatType.Cooldown), 1e-4f);
            Assert.AreEqual(1.3f, 1f / cfg.baseCooldown, 0.01f, "base fire rate is 30% faster");
        }

        [Test]
        public void PercentBonuses_AddThenApply()
        {
            var s = new PlayerStats(cfg);
            var village = new List<StatBonus> { new StatBonus(StatType.Might, 0.15f, true) };
            s.Recompute(village, new List<PassiveSlot> { Passive(StatType.Might, 0.10f, true, 5) });
            Assert.AreEqual(1.65f, s.Get(StatType.Might), 1e-4f);
        }

        [Test]
        public void FlatBonuses_AddToBase()
        {
            var s = new PlayerStats(cfg);
            s.Recompute(new List<StatBonus> { new StatBonus(StatType.MaxHP, 45, false) },
                new List<PassiveSlot> { Passive(StatType.MaxHP, 20, false, 5) });
            Assert.AreEqual(245f, s.Get(StatType.MaxHP), 1e-4f);
        }

        [Test]
        public void Cooldown_NeverBelowFloor()
        {
            var s = new PlayerStats(cfg);
            s.Recompute(new List<StatBonus> { new StatBonus(StatType.Cooldown, -0.3f, true) },
                new List<PassiveSlot> { Passive(StatType.Cooldown, -0.08f, true, 5) });
            Assert.AreEqual(0.4f, s.Get(StatType.Cooldown), 1e-4f);
        }
    }
}
