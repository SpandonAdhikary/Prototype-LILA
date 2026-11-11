using NUnit.Framework;
using UnityEngine;

namespace Hearthwitch.Tests
{
    public class XPTests
    {
        BalanceConfig cfg;

        [SetUp] public void SetUp() { cfg = ScriptableObject.CreateInstance<BalanceConfig>(); GameEvents.Clear(); }
        [TearDown] public void TearDown() { Object.DestroyImmediate(cfg); GameEvents.Clear(); }

        // XP from level n to n+1 is 5 + 5n below the break (playtest tuning; the GDD used 5 + 8n).
        [TestCase(2, 10)]
        [TestCase(5, 70)]
        [TestCase(10, 270)]
        [TestCase(15, 595)]
        [TestCase(20, 1045)]
        public void CumulativeXp_MatchesTable(int level, int expected)
        {
            Assert.AreEqual(expected, XPSystem.CumulativeToReach(level, cfg));
            Assert.AreEqual((level - 1) * 5 + 5 * (level - 1) * level / 2, expected);
        }

        [Test]
        public void PlaytestBossXp_LandsAroundLevel30()
        {
            int Level(int xp) { int l = 1; while (l < cfg.levelCap && XPSystem.CumulativeToReach(l + 1, cfg) <= xp) l++; return l; }
            Assert.AreEqual(30, Level(2923), "the Nov 11 playtest reached the boss with 2,923 XP");
        }

        [Test]
        public void LevelsFromBreak_SumToTarget_AndRiseEveryLevel()
        {
            Assert.AreEqual(cfg.xpBase + cfg.xpPerLevel * 19, XPSystem.XpToNext(19, cfg), "levels before the break follow the base formula");
            int total = XPSystem.CumulativeToReach(cfg.levelCap, cfg) - XPSystem.CumulativeToReach(cfg.xpCurveBreakLevel, cfg);
            Assert.AreEqual(cfg.xpFromBreakToCap, total, 25, "levels 20 to 40 cost about the target in total");
            for (int n = cfg.xpCurveBreakLevel; n < cfg.levelCap - 1; n++)
                Assert.Greater(XPSystem.XpToNext(n + 1, cfg), XPSystem.XpToNext(n, cfg), "each level costs more than the last");
        }

        [Test]
        public void BigGain_QueuesSeveralLevelUps()
        {
            var xp = new XPSystem(cfg);
            int raised = 0;
            GameEvents.OnLevelUp += _ => raised++;
            xp.Add(70); // exactly level 5
            Assert.AreEqual(5, xp.Level);
            Assert.AreEqual(0, xp.Xp);
            Assert.AreEqual(4, xp.PendingLevelUps);
            Assert.AreEqual(4, raised);
        }

        [Test]
        public void Level_StopsAtCap()
        {
            var xp = new XPSystem(cfg);
            xp.Add(100000);
            Assert.AreEqual(cfg.levelCap, xp.Level);
            Assert.AreEqual(1f, xp.Progress);
        }
    }
}
