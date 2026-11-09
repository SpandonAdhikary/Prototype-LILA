using NUnit.Framework;
using UnityEngine;

namespace Hearthwitch.Tests
{
    public class XPTests
    {
        BalanceConfig cfg;

        [SetUp] public void SetUp() { cfg = ScriptableObject.CreateInstance<BalanceConfig>(); GameEvents.Clear(); }
        [TearDown] public void TearDown() { Object.DestroyImmediate(cfg); GameEvents.Clear(); }

        [TestCase(2, 13)]
        [TestCase(5, 100)]
        [TestCase(10, 405)]
        [TestCase(15, 910)]
        public void CumulativeXp_MatchesGddTable(int level, int expected)
        {
            Assert.AreEqual(expected, XPSystem.CumulativeToReach(level, cfg));
            Assert.AreEqual((level - 1) * (4 * level + 5), expected);
        }

        [Test]
        public void BigGain_QueuesSeveralLevelUps()
        {
            var xp = new XPSystem(cfg);
            int raised = 0;
            GameEvents.OnLevelUp += _ => raised++;
            xp.Add(100); // exactly level 5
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
