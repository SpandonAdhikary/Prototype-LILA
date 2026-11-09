using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Turns a chosen ingredient load into a potion. Swap in a match-3 resolver later.</summary>
    public interface IBrewResolver
    {
        BrewResult Resolve(DiseaseDef disease, int herbs, int mushrooms, int crystals, int infectedWaiting);
    }

    public static class BrewMath
    {
        public static int Potency(DiseaseDef d, int herbs, int mushrooms, int crystals) =>
            herbs * d.herbPotency + mushrooms * d.mushroomPotency + crystals * d.crystalPotency;

        public static int Doses(DiseaseDef d, int potency)
        {
            if (potency < d.MinPotency) return 0;
            int extra = (potency - d.MinPotency) / Mathf.Max(1, d.potencyPerDose);
            return Mathf.Min(d.maxDoses, d.baseDoses + extra);
        }

        public static bool RecipeMet(DiseaseDef d, int herbs, int mushrooms) =>
            herbs >= d.recipeHerbs && mushrooms >= d.recipeMushrooms;
    }

    /// <summary>One-click brew: the result follows directly from the ingredients.</summary>
    public class InstantBrewResolver : IBrewResolver
    {
        public BrewResult Resolve(DiseaseDef d, int herbs, int mushrooms, int crystals, int infectedWaiting)
        {
            int potency = BrewMath.Potency(d, herbs, mushrooms, crystals);
            int doses = BrewMath.RecipeMet(d, herbs, mushrooms) ? BrewMath.Doses(d, potency) : 0;
            return new BrewResult
            {
                diseaseLevel = d.level,
                herbs = herbs, mushrooms = mushrooms, crystals = crystals,
                potency = potency,
                doses = doses,
                quality = doses <= 0 ? PotionQuality.Spoiled : doses >= d.maxDoses ? PotionQuality.Perfect : PotionQuality.Good,
                villagersCured = Mathf.Min(doses, Mathf.Max(0, infectedWaiting)),
            };
        }
    }
}
