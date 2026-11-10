using UnityEngine;

namespace Hearthwitch
{
    [CreateAssetMenu(menuName = "Hearthwitch/BalanceConfig")]
    public class BalanceConfig : ScriptableObject
    {
        [Header("Witch")]
        public float baseMaxHP = 100, baseRegen = 0, baseMoveSpeed = 3.2f, baseMagnet = 1.2f;
        public int baseRerolls = 1;
        public float invulnSeconds = 0.6f, minCooldownMultiplier = 0.4f;
        // Base Cooldown multiplier. 0.77 = 30% faster fire rate than the GDD (1 / 1.3).
        public float baseCooldown = 0.77f;
        public int weaponSlots = 6, passiveSlots = 6;
        public float witchSize = 0.8f, witchHitRadius = 0.35f;
        public Color witchColor = new Color32(0x8E, 0x5B, 0xD9, 0xFF);

        [Header("XP")]
        public int xpBase = 5, xpPerLevel = 8, levelCap = 40;
        [Tooltip("From this level on, levels get steadily more expensive (see xpFromBreakToCap).")]
        public int xpCurveBreakLevel = 20;
        [Tooltip("Total XP to go from xpCurveBreakLevel to levelCap. The extra cost is spread so each level costs a bit more than the last.")]
        public int xpFromBreakToCap = 10000;

        [Header("Enemy scaling and spawning")]
        public float hpScalePerMinute = 0.2f, damageScalePerMinute = 0.1f;
        // Spawn ring sits just outside the zoomed-out view (half-diagonal about 7.9 u at camera size 6.9).
        public float spawnRingRadius = 8.6f, relocateDistance = 13.5f;
        public float packScatter = 0.8f;
        [Tooltip("Minimum empty space between neighbouring enemies, in u, so the witch can slip between them.")]
        public float enemyMinGap = 0.6f;

        [Header("Boss arena")]
        [Tooltip("The 'Something is approaching' warning starts this many seconds before the boss.")]
        public float bossWarningSeconds = 10f;
        [Tooltip("Radius of the circular arena that locks the witch and boss in when the boss arrives.")]
        public float arenaRadius = 7f;

        [Header("Camera")]
        [Tooltip("Orthographic size (half the visible height). GDD 6; 6.9 shows about 15% more of the meadow.")]
        public float cameraSize = 6.9f;

        [Header("Cards")]
        public int weightWeaponUpgrade = 4, weightPassiveUpgrade = 3, weightNewWeapon = 3, weightNewPassive = 2;
        public float restorativeTeaPercent = 0.4f;
        public float postCardInvuln = 0.5f;

        [Header("Pickups")]
        public int maxGems = 500;
        public float pickupStartSpeed = 4f, pickupMaxSpeed = 12f, pickupAccel = 20f, collectRadius = 0.3f;
        public int honeyHeal = 20;
        public float bossMagnetMultiplier = 3f, bossMagnetSeconds = 5f;

        [Header("Village")]
        public int killsPerRescue = 500, victoryRescueBonus = 5; // GDD 60; raised because runs now reach ~10,000 kills
        public float defeatRescueFactor = 0.5f;

        [Header("Revive (Herbalist's Hut level 3)")]
        public float reviveHealthPercent = 0.5f, reviveInvuln = 2f, revivePushDistance = 3f;

        [Header("Feel")]
        public float hitFlashSeconds = 0.1f;
        public bool damageNumbers = true;
        public float shakeSeconds = 0.2f, shakeStrength = 0.15f;
    }
}
