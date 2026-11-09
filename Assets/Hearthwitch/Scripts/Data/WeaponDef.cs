using System;
using UnityEngine;

namespace Hearthwitch
{
    [CreateAssetMenu(menuName = "Hearthwitch/Weapon")]
    public class WeaponDef : ScriptableObject
    {
        public string id;
        public string displayName;
        public string shortName;          // shown on HUD slots
        public Color color = Color.white; // HUD and card tint
        public WeaponKind kind;
        public WeaponBehavior behavior;
        public TargetRule targeting;
        public float targetRange = 8f;
        public ShapeType projectileShape = ShapeType.Diamond;
        public Color projectileColor = Color.white;
        public float projectileSize = 0.3f;
        public Color areaColor = new Color(0.44f, 0.81f, 0.31f, 0.35f);
        public bool startsUnlocked = true;
        public WeaponLevel[] levels = new WeaponLevel[5]; // index 0 = level 1

        public int MaxLevel => levels.Length;
        public WeaponLevel Level(int level) => levels[Mathf.Clamp(level, 1, levels.Length) - 1];
    }

    /// <summary>Full values for one level, not changes from the last one.</summary>
    [Serializable]
    public struct WeaponLevel
    {
        public float damage, cooldown;
        public int count, pierce;     // bolts or flasks; pierce
        public float speed;           // projectile u/s
        public float radius;          // cloud radius in u
        public float duration;        // projectile life or cloud lifetime
        public float tickInterval;    // damage-over-time tick, seconds
        public float travelTime;      // flask flight time, seconds
        public string cardText;       // one line shown on the level-up card
    }
}
