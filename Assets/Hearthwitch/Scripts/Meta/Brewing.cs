using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Turns a chosen number of doses (and crystals) into a potion. Swap in a match-3 resolver later.</summary>
    public interface IBrewResolver
    {
        BrewResult Resolve(DiseaseDef disease, int doses, int crystals, int infectedWaiting);
    }

    /// <summary>Dose costs: herbs and mushrooms per dose; each crystal saves some herbs.</summary>
    public static class BrewMath
    {
        public static int HerbCost(DiseaseDef d, int doses, int crystals) =>
            Mathf.Max(0, doses * d.herbsPerDose - crystals * d.herbsSavedPerCrystal);

        public static int MushroomCost(DiseaseDef d, int doses) => doses * d.mushroomsPerDose;

        /// <summary>Crystals that still save herbs for this many doses, capped by the brew limit and what you own.</summary>
        public static int MaxCrystals(DiseaseDef d, int doses, int crystalsOwned)
        {
            int useful = d.herbsSavedPerCrystal > 0
                ? Mathf.CeilToInt(doses * d.herbsPerDose / (float)d.herbsSavedPerCrystal)
                : 0;
            return Mathf.Max(0, Mathf.Min(useful, Mathf.Min(d.maxCrystalExtra, crystalsOwned)));
        }

        /// <summary>Most doses you can afford with these crystals, never more than the villagers waiting.</summary>
        public static int MaxDoses(DiseaseDef d, int herbs, int mushrooms, int crystals, int waiting)
        {
            int byMush = d.mushroomsPerDose > 0 ? mushrooms / d.mushroomsPerDose : int.MaxValue;
            int byHerb = d.herbsPerDose > 0 ? (herbs + crystals * d.herbsSavedPerCrystal) / d.herbsPerDose : int.MaxValue;
            return Mathf.Max(0, Mathf.Min(waiting, Mathf.Min(byMush, byHerb)));
        }

        public static bool CanAfford(DiseaseDef d, int doses, int crystals, ProfileData p) =>
            doses > 0 && p.herbs >= HerbCost(d, doses, crystals) && p.mushrooms >= MushroomCost(d, doses) && p.crystals >= crystals;
    }

    /// <summary>One-click brew: exactly the doses you pick, each curing one waiting villager.</summary>
    public class InstantBrewResolver : IBrewResolver
    {
        public BrewResult Resolve(DiseaseDef d, int doses, int crystals, int infectedWaiting)
        {
            doses = Mathf.Max(0, doses);
            int cured = Mathf.Min(doses, Mathf.Max(0, infectedWaiting));
            return new BrewResult
            {
                diseaseLevel = d.level,
                herbs = BrewMath.HerbCost(d, doses, crystals),
                mushrooms = BrewMath.MushroomCost(d, doses),
                crystals = crystals,
                doses = doses,
                // Perfect when the brew cures everyone waiting.
                quality = doses <= 0 ? PotionQuality.Spoiled : cured >= infectedWaiting ? PotionQuality.Perfect : PotionQuality.Good,
                villagersCured = cured,
            };
        }
    }
}
