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
        public int xpBase = 5, xpPerLevel = 5, levelCap = 40; // xpPerLevel was 8 (GDD); cheaper so a run reaches ~30 by the boss
        [Tooltip("From this level on, levels get steadily more expensive (see xpFromBreakToCap).")]
        public int xpCurveBreakLevel = 20;
        [Tooltip("Total XP to go from xpCurveBreakLevel to levelCap. The extra cost is spread so each level costs a bit more than the last.")]
        public int xpFromBreakToCap = 5300; // playtest: 2,923 XP at the 4:30 boss -> level 30 (2,400 -> 27, 3,500 -> 32)

        [Header("Enemy scaling and spawning")]
        public float hpScalePerMinute = 0.2f, damageScalePerMinute = 0.1f;
        [Tooltip("Extra enemy HP per witch level above hpLevelThreshold, multiplied on top of the per-minute growth. Bosses included.")]
        public float hpScalePerLevel = 0.08f;
        public int hpLevelThreshold = 10;

        /// <summary>HP multiplier from the witch's level: 1 up to the threshold, then +hpScalePerLevel per level.</summary>
        public float LevelHpMultiplier(int witchLevel) => 1f + hpScalePerLevel * Mathf.Max(0, witchLevel - hpLevelThreshold);
        // Spawn ring sits just outside the zoomed-out view (half-diagonal about 7.9 u at camera size 6.9).
        public float spawnRingRadius = 8.6f, relocateDistance = 13.5f;
        public float packScatter = 0.8f;
        [Tooltip("Minimum empty space between neighbouring enemies, in u, so the witch can slip between them.")]
        public float enemyMinGap = 0.6f;

        [Header("Boss arena")]
        [Tooltip("The 'Something is approaching' warning starts this many seconds before the boss.")]
        public float bossWarningSeconds = 10f; // warning at 4:20 for the 4:30 boss
        [Tooltip("Width and height of the rectangular arena that locks the witch and boss in (bigger than the 7.8 x 13.8 view; the camera follows the witch inside it).")]
        public Vector2 arenaSize = new Vector2(14f, 22f);
        [Tooltip("Damage the witch takes when touching the arena wall, at most once per arenaWallCooldown. 0 = walls only block.")]
        public float arenaWallDamage = 0f;
        public float arenaWallCooldown = 0.5f;
        [Tooltip("How far a damaging wall shoves the witch back inside, in u (only used when arenaWallDamage is above 0).")]
        public float arenaWallPush = 0f;

        [Header("Camera")]
        [Tooltip("Orthographic size (half the visible height). GDD 6; 6.9 shows about 15% more of the meadow.")]
        public float cameraSize = 6.9f;

        [Header("Cards")]
        public int weightWeaponUpgrade = 4, weightPassiveUpgrade = 3, weightNewWeapon = 3, weightNewPassive = 2;
        [Tooltip("Card weight multiplier when the card completes an evolution pair you half-own (e.g. Might while holding Thorn Bolt).")]
        public float evoPartnerWeightMultiplier = 3f;
        public float restorativeTeaPercent = 0.4f;
        [Tooltip("Share of max HP restored on every level-up (each level of a multi-level jump heals).")]
        public float levelUpHealPercent = 0.2f;
        public float postCardInvuln = 0.5f;

        [Header("Pickups")]
        public int maxGems = 500;
        public float pickupStartSpeed = 4f, pickupMaxSpeed = 12f, pickupAccel = 20f, collectRadius = 0.3f;
        public int honeyHeal = 20;
        public float bossMagnetMultiplier = 3f, bossMagnetSeconds = 5f;

        [Header("Village")]
        public int killsPerRescue = 250, victoryRescueBonus = 5; // GDD 60; tuned so a ~5,000-kill win rescues about 25
        public float defeatRescueFactor = 0.5f;

        [Header("Revive (Herbalist's Hut level 3)")]
        public float reviveHealthPercent = 0.5f, reviveInvuln = 2f, revivePushDistance = 3f;

        [Header("Feel")]
        public float hitFlashSeconds = 0.1f;
        [Tooltip("Draw the witch, horde and Stag with the baked character art (Resources/Characters). Off: the placeholder shapes.")]
        public bool useCharacterArt = true;
        [Tooltip("Which witch to draw with the character art: the hat, or the full mane.")]
        public WitchLook witchLook = WitchLook.Hat;
        [Tooltip("Draw her powers with the approved art (Resources/Characters/fx_*). Off: the placeholder shapes.")]
        public bool usePowerArt = true;
        [Tooltip("Draw the core loop with the approved art (Resources/Characters/fx_core): hit sparks, kill burns, gems and pickups, spores, her light pool, healing, level-up. Off: the placeholder shapes.")]
        public bool useCoreFx = true;
        [Tooltip("Draw the world with the approved art (Resources/Characters/env_*): the Meadow's dark ground and flat decals, and the refuge (buildings, palisade, forest, Cauldron, villagers). Off: the placeholder shapes.")]
        public bool useEnvArt = true;
        public bool damageNumbers = true;
        public float shakeSeconds = 0.2f, shakeStrength = 0.15f;
    }
}
