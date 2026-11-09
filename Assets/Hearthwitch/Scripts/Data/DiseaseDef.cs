using UnityEngine;

namespace Hearthwitch
{
    /// <summary>One disease: recipe and one-click brew tuning. The match-3 is deferred.</summary>
    [CreateAssetMenu(menuName = "Hearthwitch/Disease")]
    public class DiseaseDef : ScriptableObject
    {
        public int level = 1;
        public string displayName = "Disease 1";
        public int populationRequired;

        [Header("Recipe")]
        public int recipeHerbs = 20;
        public int recipeMushrooms = 8;
        public float maxMultiplier = 2f;   // extras up to twice the recipe
        public int maxCrystalExtra = 5;

        [Header("Potency")]
        public int herbPotency = 1, mushroomPotency = 2, crystalPotency = 4;

        [Header("One-click brew")]
        public int baseDoses = 10;         // doses at the minimum recipe
        public int potencyPerDose = 6;     // extra potency per extra dose
        public int maxDoses = 15;

        public int MinPotency => recipeHerbs * herbPotency + recipeMushrooms * mushroomPotency;
        public int MaxHerbs => Mathf.FloorToInt(recipeHerbs * maxMultiplier);
        public int MaxMushrooms => Mathf.FloorToInt(recipeMushrooms * maxMultiplier);
    }
}
