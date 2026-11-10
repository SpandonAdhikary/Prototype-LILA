using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Holds the in-memory profile and every village rule.</summary>
    public class MetaProgress
    {
        readonly GameDatabase db;
        public ProfileData Profile { get; private set; } = new ProfileData();

        /// <summary>When true (the game), every change is saved straight away. Tests leave it off.</summary>
        public bool AutoSave { get; set; }

        public MetaProgress(GameDatabase db) { this.db = db; }

        /// <summary>Loads the saved profile (or a fresh one) and turns on auto-save.</summary>
        public void LoadSaved()
        {
            Profile = SaveSystem.Load();
            AutoSave = true;
        }

        public void Save()
        {
            if (AutoSave) SaveSystem.Save(Profile);
        }

        /// <summary>Wipes all progress and the save.</summary>
        public void ResetProgress()
        {
            Profile = new ProfileData();
            SaveSystem.Delete();
            Save();
        }

        public int GetBuildingLevel(BuildingId id) => Profile.buildingLevels[(int)id];

        public bool IsBuildingUnlocked(BuildingDef b) => Profile.population >= b.populationRequired;

        public bool IsMaxLevel(BuildingDef b) => GetBuildingLevel(b.id) >= b.levels.Length;

        public bool CanAfford(int herbs, int mushrooms, int crystals) =>
            Profile.herbs >= herbs && Profile.mushrooms >= mushrooms && Profile.crystals >= crystals;

        /// <summary>Cured villagers not yet working in a building.</summary>
        public int FreeVillagers => Mathf.Max(0, Profile.population - Profile.assignedVillagers);

        /// <summary>Extra villagers the next level needs on top of the current staff.</summary>
        public int VillagerCostOfNext(BuildingDef b)
        {
            int lvl = GetBuildingLevel(b.id);
            if (lvl >= b.levels.Length) return 0;
            int current = lvl > 0 ? b.levels[lvl - 1].villagers : 0;
            return Mathf.Max(0, b.levels[lvl].villagers - current);
        }

        public bool CanUpgrade(BuildingDef b)
        {
            if (!IsBuildingUnlocked(b) || IsMaxLevel(b)) return false;
            return FreeVillagers >= VillagerCostOfNext(b);
        }

        /// <summary>Upgrades by assigning free villagers to the building. Total population is unchanged.</summary>
        public bool TryUpgrade(BuildingDef b)
        {
            if (!CanUpgrade(b)) return false;
            Profile.assignedVillagers += VillagerCostOfNext(b);
            Profile.buildingLevels[(int)b.id]++;
            Save();
            return true;
        }

        public void SpendIngredients(int herbs, int mushrooms, int crystals)
        {
            Profile.herbs -= herbs; Profile.mushrooms -= mushrooms; Profile.crystals -= crystals;
        }

        /// <summary>Total stat bonuses from every building's current level (levels replace, not stack).</summary>
        public List<StatBonus> GetVillageStatBonuses()
        {
            var list = new List<StatBonus>();
            foreach (var b in db.buildings)
            {
                int lvl = GetBuildingLevel(b.id);
                if (lvl <= 0) continue;
                var bonuses = b.levels[lvl - 1].statBonuses;
                if (bonuses != null) list.AddRange(bonuses);
            }
            return list;
        }

        public bool HasRevive()
        {
            foreach (var b in db.buildings)
            {
                int lvl = GetBuildingLevel(b.id);
                if (lvl > 0 && b.levels[lvl - 1].grantsRevive) return true;
            }
            return false;
        }

        public static int RescuedFor(bool victory, int kills, BalanceConfig cfg)
        {
            int baseRescue = kills / cfg.killsPerRescue;
            return victory
                ? baseRescue + cfg.victoryRescueBonus
                : Mathf.FloorToInt(baseRescue * cfg.defeatRescueFactor);
        }

        public void ApplyRunResult(RunResult r)
        {
            Profile.herbs += r.herbs; Profile.mushrooms += r.mushrooms; Profile.crystals += r.crystals;
            Profile.infectedWaiting += r.infectedRescued;
            Profile.runsPlayed++;
            if (r.victory) Profile.victories++;
            Profile.bestSurvivalSeconds = Mathf.Max(Profile.bestSurvivalSeconds, r.seconds);
            Save();
        }

        /// <summary>Returns buildings that the population change just unlocked.</summary>
        public List<BuildingDef> ApplyBrewResult(BrewResult r)
        {
            var before = new List<BuildingDef>();
            foreach (var b in db.buildings) if (!IsBuildingUnlocked(b)) before.Add(b);
            Profile.population += r.villagersCured;
            Profile.infectedWaiting -= r.villagersCured;
            Profile.brewsMade++;
            var unlocked = new List<BuildingDef>();
            foreach (var b in before) if (IsBuildingUnlocked(b)) unlocked.Add(b);
            Save(); // the brew's ingredient spend and its cures land together
            return unlocked;
        }
    }
}
