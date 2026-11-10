using UnityEngine;

namespace Hearthwitch
{
    [CreateAssetMenu(menuName = "Hearthwitch/Enemy")]
    public class EnemyDef : ScriptableObject
    {
        public string id;
        public string displayName;
        public EnemyBehavior behavior;
        public ShapeType shape = ShapeType.Circle;
        public Color color = Color.green;
        public float size = 0.8f;            // diameter in u
        public float maxHP = 20f;
        public float moveSpeed = 1.1f;
        public float contactDamage = 8f;
        public int xpValue = 1;
        [Range(0, 1)] public float knockbackResist;
        [Range(0, 1)] public float herbChance, mushroomChance, crystalChance, honeyChance;

        [Header("Ranged only (Spitter)")]
        public float preferredRange = 4f;   // stops approaching at this distance
        public float shotInterval = 2.5f;   // one spore every N seconds (uses shotDamage/Speed/Life below)

        [Header("Boss only")]
        public float fanInterval = 6f;
        public int fanCount = 8;
        public float fanAngle = 90f;
        public float shotDamage = 10f;   // boss fan and Spitter shots
        public float shotSpeed = 4f;
        public float shotLife = 4f;
        public int dropHerbs = 10, dropMushrooms = 6, dropCrystals = 3;

        [Header("Boss phases (GDD section 5)")]
        [Range(0, 1)] public float phase2At = 0.6f, phase3At = 0.25f;   // HP fractions
        public float phase3SpeedMultiplier = 1.3f;
        [Tooltip("Phase 2+: telegraphed charge.")]
        public float chargeInterval = 5f, chargeTelegraph = 1f, chargeSpeed = 8f, chargeDuration = 1.5f, chargeDamage = 25f;
        [Tooltip("Phase 2+: summons.")]
        public EnemyDef summonEnemy;
        public float summonInterval = 10f;
        public int summonCount = 6;
        [Tooltip("Phase 2+: spore burst, a ring of slow spores between summons.")]
        public float burstInterval = 10f, burstSpeed = 2.5f, burstLife = 5f, burstOffset;
        public int burstCount = 16;
        [Tooltip("Phase 3: the fan becomes a full ring.")]
        public float ringInterval = 4f;
        public int ringCount = 12;
        [Tooltip("Phase 3: toxic spore mines dropped along its path (hurt only the witch).")]
        public float mineInterval = 0.8f, mineRadius = 1.2f, mineLife = 3f, mineTickDamage = 5f;

        public float Radius => size * 0.5f;
    }
}
