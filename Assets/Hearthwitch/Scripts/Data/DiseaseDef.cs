using UnityEngine;

namespace Hearthwitch
{
    /// <summary>One disease: what a dose of its cure costs. The match-3 is deferred.</summary>
    [CreateAssetMenu(menuName = "Hearthwitch/Disease")]
    public class DiseaseDef : ScriptableObject
    {
        public int level = 1;
        public string displayName = "Disease 1";
        public int populationRequired;

        [Header("Cost per dose (one dose cures one villager)")]
        public int herbsPerDose = 2;
        public int mushroomsPerDose = 1;

        [Header("Crystals (optional)")]
        [Tooltip("Herbs each crystal saves.")]
        public int herbsSavedPerCrystal = 2;
        [Tooltip("Most crystals one brew can use.")]
        public int maxCrystalExtra = 5;
    }
}
