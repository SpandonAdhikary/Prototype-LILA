using UnityEngine;

namespace Hearthwitch
{
    /// <summary>XP from level n to n+1 is xpBase + xpPerLevel * n, capped at levelCap.</summary>
    public class XPSystem
    {
        readonly BalanceConfig cfg;
        public int Level { get; private set; } = 1;
        public int Xp { get; private set; }               // XP into the current level
        public int PendingLevelUps { get; set; }          // level-ups not yet shown as cards
        public int ToNext => XpToNext(Level, cfg);
        public bool AtCap => Level >= cfg.levelCap;
        public float Progress => AtCap ? 1f : (float)Xp / ToNext;

        public XPSystem(BalanceConfig cfg) { this.cfg = cfg; }

        public static int XpToNext(int level, BalanceConfig cfg) => cfg.xpBase + cfg.xpPerLevel * level;

        /// <summary>Total XP needed to reach a level from level 1: (L - 1)(4L + 5) with the GDD values.</summary>
        public static int CumulativeToReach(int level, BalanceConfig cfg)
        {
            int total = 0;
            for (int n = 1; n < level; n++) total += XpToNext(n, cfg);
            return total;
        }

        public void Add(int amount)
        {
            if (amount <= 0 || AtCap) return;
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
