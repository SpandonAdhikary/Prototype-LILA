using UnityEngine;

namespace Hearthwitch
{
    [CreateAssetMenu(menuName = "Hearthwitch/Passive")]
    public class PassiveDef : ScriptableObject
    {
        public string id;
        public string displayName;
        public string shortName;
        public Color color = Color.white;
        public StatType stat;
        public float perLevel;   // 0.10 for Might, 20 for Vitality
        public bool percent;     // true: perLevel is a fraction
        public int maxLevel = 5;
        public string cardText;  // e.g. "+10% damage"
    }
}
