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
        [Tooltip("False for familiars (Ember the Cat): active and upgradable, but not shown in or counted against weapon slots.")]
        public bool usesSlot = true;
        [Tooltip("Rotates fixed throw patterns (degrees). 0 = same spots as Spore Flask.")]
        public float patternRotation;
        [Tooltip("Multiplies this weapon's level-up card weight (new weapon and upgrade). 1 = normal.")]
        public float cardWeightMultiplier = 1f;
        [Tooltip("Extra card weight multiplier while the level being reached is at most earlyUntilLevel. 1 = none.")]
        public float earlyCardWeightMultiplier = 1f;
        public int earlyUntilLevel;
        [Tooltip("Pulse weapons: burn steadily with no expanding ring (Sunrise Ward).")]
        public bool steadyAura;
        public WeaponLevel[] levels = new WeaponLevel[5]; // index 0 = level 1

        [Header("Evolution")]
        public WeaponDef evolvesInto;        // null if none
        public PassiveDef evolutionPassive;  // passive required (level 1+)
        [Tooltip("Weapon level needed to evolve. 0 = max level.")]
        public int evolveAtLevel;
        public int EvolveLevel => evolveAtLevel > 0 ? Mathf.Min(evolveAtLevel, MaxLevel) : MaxLevel;
        public bool isEvolution;             // evolved weapons are never offered as new weapons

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
        public float restTime;        // wisps: rest after `duration` active
        public float slowPercent;     // 0.4 = 40% slower
        public float freezeTime;      // freeze on landing, seconds
        public float knockback;       // u
        public float spreadAngle;     // fan width in degrees
        public float throwDistance;   // explosives: how far fixed-pattern flasks land from the witch
        public float cloudDamage;     // explosives: lingering cloud damage per tick (0 = no cloud)
        public float cloudRadius;     // explosives: lingering cloud radius
        public float splashPercent;   // familiar level 2: share of damage dealt to enemies behind the target (radius = reach)
        public float range;           // missiles: lock-on range in u (they fly up to 1.5x this before detonating)
        public int fragments;         // missiles: sub-munitions burst out in a full circle on detonation
        public float fragmentDamage;  // missiles: damage each fragment deals to every enemy it passes through
        public float fragmentRange;   // missiles: how far fragments fly, in u
        public float clusterRadius;   // missiles: small blast where each fragment stops (0 = none)
        public float clusterDamage;   // missiles: damage of that small blast
        public string cardText;       // one line shown on the level-up card
    }
}
