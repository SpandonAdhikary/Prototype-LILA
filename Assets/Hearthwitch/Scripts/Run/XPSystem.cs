using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// XP from level n to n+1 is xpBase + xpPerLevel * n. From xpCurveBreakLevel (20) on, an extra
    /// q * (n - break + 1) is added, with q chosen so levels break..cap cost xpFromBreakToCap in total
    /// (10,000): a smooth climb rather than a jump. Capped at levelCap.
    /// </summary>
    public class XPSystem
    {
        readonly BalanceConfig cfg;
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }               // XP into the current level
        public int TotalXp { get; private set; }          // all XP gained this run
        public int PendingLevelUps { get; set; }          // level-ups not yet shown as cards
        public int ToNext => XpToNext(Level, cfg);
        public bool AtCap => Level >= cfg.levelCap;
        public float Progress => AtCap ? 1f : (float)Xp / ToNext;

        public XPSystem(BalanceConfig cfg) { this.cfg = cfg; }

        public static int XpToNext(int level, BalanceConfig cfg)
        {
            int cost = cfg.xpBase + cfg.xpPerLevel * level;
            if (cfg.xpCurveBreakLevel > 0 && level >= cfg.xpCurveBreakLevel)
                cost += Mathf.RoundToInt(ExtraPerStep(cfg) * (level - cfg.xpCurveBreakLevel + 1));
            return cost;
        }

        /// <summary>The q in the doc comment: extra XP per level step past the break.</summary>
        static float ExtraPerStep(BalanceConfig cfg)
        {
            int m = cfg.levelCap - cfg.xpCurveBreakLevel; // levels in the steep part
            if (m <= 0) return 0f;
            int baseSum = 0;
            for (int n = cfg.xpCurveBreakLevel; n < cfg.levelCap; n++) baseSum += cfg.xpBase + cfg.xpPerLevel * n;
            float extra = cfg.xpFromBreakToCap - baseSum;
            return Mathf.Max(0f, extra / (m * (m + 1) / 2f));
        }

        /// <summary>Total XP needed to reach a level from level 1 (below the break: (L - 1)(xpBase + xpPerLevel * L / 2)).</summary>
        public static int CumulativeToReach(int level, BalanceConfig cfg)
        {
            int total = 0;
            for (int n = 1; n < level; n++) total += XpToNext(n, cfg);
            return total;
        }

        public void Add(int amount)
        {
            if (amount <= 0) return;
            TotalXp += amount;
            if (AtCap) return;
            GameEvents.XPGained(amount);
            Xp += amount;
            while (!AtCap && Xp >= ToNext)
            {
                Xp -= ToNext;
                Level++;
                PendingLevelUps++;
                GameEvents.LevelUp(Level);
            }
            if (AtCap) Xp = 0;
        }
    }
}
