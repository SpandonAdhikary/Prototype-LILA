using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Holds the in-memory profile and every village rule.</summary>
    public class MetaProgress
    {
        readonly GameDatabase db;
        public ProfileData Profile { get; } = new ProfileData();

        public MetaProgress(GameDatabase db) { this.db = db; }

        public int GetBuildingLevel(BuildingId id) => Profile.buildingLevels[(int)id];

        public bool IsBuildingUnlocked(BuildingDef b) => Profile.population >= b.populationRequired;

        public bool IsMaxLevel(BuildingDef b) => GetBuildingLevel(b.id) >= b.levels.Length;

        public bool CanAfford(int herbs, int mushrooms, int crystals) =>
            Profile.herbs >= herbs && Profile.mushrooms >= mushrooms && Profile.crystals >= crystals;

        public bool CanUpgrade(BuildingDef b)
        {
            if (!IsBuildingUnlocked(b) || IsMaxLevel(b)) return false;
            var next = b.levels[GetBuildingLevel(b.id)];
            return CanAfford(next.herbs, next.mushrooms, next.crystals);
        }

        public bool TryUpgrade(BuildingDef b)
        {
            if (!CanUpgrade(b)) return false;
            var next = b.levels[GetBuildingLevel(b.id)];
            SpendIngredients(next.herbs, next.mushrooms, next.crystals);
            Profile.buildingLevels[(int)b.id]++;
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
            return unlocked;
        }
    }
}
