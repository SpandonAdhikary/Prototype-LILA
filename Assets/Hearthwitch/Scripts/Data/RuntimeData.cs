using System;

namespace Hearthwitch
{
    /// <summary>In-memory profile. Never written to disk while saving is tabled.</summary>
    [Serializable]
    public class ProfileData
    {
        public int herbs, mushrooms, crystals;
        public int population;        // villagers cured, lifetime (never goes down)
        public int assignedVillagers; // legacy total from older saves; kept equal to the sum of buildingStaff
        public int infectedWaiting;   // rescued but not yet cured
        public int[] buildingLevels = new int[5];
        public int[] buildingStaff = new int[5]; // villagers working in each building; free = population - sum
        public int runsPlayed, victories, brewsMade;
        public float bestSurvivalSeconds;
    }

    public struct RunResult
    {
        public bool victory;
        public float seconds;
        public int kills, level;
        public int levelAtBoss, xpAtBoss;   // 0 if the boss never arrived (for XP-curve tuning)
        public int herbs, mushrooms, crystals;
        public int infectedRescued;
    }

    public struct BrewResult
    {
        public int diseaseLevel;
        public int herbs, mushrooms, crystals;  // ingredients spent
        public PotionQuality quality;
        public int doses, villagersCured;
    }

    /// <summary>Menu-to-Run handoff.</summary>
    public static class RunConfig
    {
        public static WeaponDef startingWeapon;
        public static bool openVillageOnMenu;
    }
}
