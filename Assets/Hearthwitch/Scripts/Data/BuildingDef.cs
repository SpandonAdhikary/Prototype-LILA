using System;
using UnityEngine;

namespace Hearthwitch
{
    [CreateAssetMenu(menuName = "Hearthwitch/Building")]
    public class BuildingDef : ScriptableObject
    {
        public BuildingId id;
        public string displayName;
        public Color color = Color.white;
        public int populationRequired;
        public BuildingLevel[] levels = new BuildingLevel[3]; // index 0 = level 1
    }

    [Serializable]
    public struct BuildingLevel
    {
        public int herbs, mushrooms, crystals;  // cost to reach this level
        public StatBonus[] statBonuses;         // total bonuses at this level
        public bool grantsRevive;
        public string description;
    }

    [Serializable]
    public struct StatBonus
    {
        public StatType stat;
        public float value;
        public bool percent;

        public StatBonus(StatType stat, float value, bool percent)
        {
            this.stat = stat; this.value = value; this.percent = percent;
        }
    }
}
