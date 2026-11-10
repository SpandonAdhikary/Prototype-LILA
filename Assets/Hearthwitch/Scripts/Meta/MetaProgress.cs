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
            MigrateStaff();
            AutoSave = true;
        }

        public void Save()
        {
            if (!AutoSave) return;
            Profile.assignedVillagers = TotalStaff;
            SaveSystem.Save(Profile);
        }

        /// <summary>Wipes all progress and the save.</summary>
        public void ResetProgress()
        {
            Profile = new ProfileData();
            SaveSystem.Delete();
            Save();
        }

        /// <summary>
        /// Older saves only kept a total of assigned villagers. Hand it out to built buildings in order,
        /// each up to its current level's need, so they keep working after the update.
        /// </summary>
        void MigrateStaff()
        {
            if (TotalStaff > 0 || Profile.assignedVillagers <= 0 || db == null || db.buildings == null) return;
            int left = Mathf.Min(Profile.assignedVillagers, Profile.population);
            foreach (var b in db.buildings)
            {
                int give = Mathf.Min(left, RequiredStaff(b, GetBuildingLevel(b.id)));
                Profile.buildingStaff[(int)b.id] = give;
                left -= give;
            }
        }

        /// <summary>Upgrade level (what has been built), whether or not it is staffed.</summary>
        public int GetBuildingLevel(BuildingId id) => Profile.buildingLevels[(int)id];

        public bool IsBuildingUnlocked(BuildingDef b) => Profile.population >= b.populationRequired;

        public bool IsMaxLevel(BuildingDef b) => GetBuildingLevel(b.id) >= b.levels.Length;

        public bool CanAfford(int herbs, int mushrooms, int crystals) =>
            Profile.herbs >= herbs && Profile.mushrooms >= mushrooms && Profile.crystals >= crystals;

        // ------------------------------------------------------------------ staffing

        public int GetStaff(BuildingId id) => Profile.buildingStaff[(int)id];

        public int TotalStaff
        {
            get { int t = 0; foreach (var s in Profile.buildingStaff) t += s; return t; }
        }

        /// <summary>Cured villagers not working in any building.</summary>
        public int FreeVillagers => Mathf.Max(0, Profile.population - TotalStaff);

        /// <summary>Villagers a building needs to run at `level` (0 for level 0).</summary>
        public static int RequiredStaff(BuildingDef b, int level) =>
            level > 0 && level <= b.levels.Length ? b.levels[level - 1].villagers : 0;

        /// <summary>Villagers needed to run the building at its built level.</summary>
        public int RequiredStaff(BuildingDef b) => RequiredStaff(b, GetBuildingLevel(b.id));

        /// <summary>
        /// The level the building is working at: the highest built level its staff covers. 0 means idle (no buff).
        /// </summary>
        public int GetActiveLevel(BuildingDef b)
        {
            int staff = GetStaff(b.id);
            for (int lvl = GetBuildingLevel(b.id); lvl > 0; lvl--)
                if (staff >= RequiredStaff(b, lvl)) return lvl;
            return 0;
        }

        public int GetActiveLevel(BuildingId id)
        {
            foreach (var b in db.buildings) if (b.id == id) return GetActiveLevel(b);
            return 0;
        }

        /// <summary>Villagers the next level needs to run (also the number needed to upgrade).</summary>
        public int StaffForNext(BuildingDef b) => IsMaxLevel(b) ? 0 : RequiredStaff(b, GetBuildingLevel(b.id) + 1);

        /// <summary>Villagers that could work here right now: free ones plus those already here.</summary>
        public int AvailableFor(BuildingDef b) => FreeVillagers + GetStaff(b.id);

        /// <summary>Upgrading only checks that enough villagers exist to run the next level; nobody is moved.</summary>
        public bool CanUpgrade(BuildingDef b)
        {
            if (!IsBuildingUnlocked(b) || IsMaxLevel(b)) return false;
            return AvailableFor(b) >= StaffForNext(b);
        }

        public bool TryUpgrade(BuildingDef b)
        {
            if (!CanUpgrade(b)) return false;
            Profile.buildingLevels[(int)b.id]++;
            Save();
            return true;
        }

        /// <summary>True when Staff would move at least one free villager in.</summary>
        public bool CanStaff(BuildingDef b) =>
            GetBuildingLevel(b.id) > 0 && GetStaff(b.id) < RequiredStaff(b) && FreeVillagers > 0;

        /// <summary>Fills the building up to its built level's need with free villagers (as many as there are).</summary>
        public int StaffBuilding(BuildingDef b)
        {
            if (!CanStaff(b)) return 0;
            int add = Mathf.Min(RequiredStaff(b) - GetStaff(b.id), FreeVillagers);
            Profile.buildingStaff[(int)b.id] += add;
            Save();
            return add;
        }

        /// <summary>Sends every villager in the building back to the free pool. Returns how many.</summary>
        public int UnstaffBuilding(BuildingDef b)
        {
            int had = GetStaff(b.id);
            if (had <= 0) return 0;
            Profile.buildingStaff[(int)b.id] = 0;
            Save();
            return had;
        }

        public void SpendIngredients(int herbs, int mushrooms, int crystals)
        {
            Profile.herbs -= herbs; Profile.mushrooms -= mushrooms; Profile.crystals -= crystals;
        }

        /// <summary>Total stat bonuses from every building's active (staffed) level. Levels replace, not stack.</summary>
        public List<StatBonus> GetVillageStatBonuses()
        {
            var list = new List<StatBonus>();
            foreach (var b in db.buildings)
            {
                int lvl = GetActiveLevel(b);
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
                int lvl = GetActiveLevel(b);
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
