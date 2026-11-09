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
        public int weaponSlots = 4, passiveSlots = 4;
        public float witchSize = 0.8f, witchHitRadius = 0.35f;
        public Color witchColor = new Color32(0x8E, 0x5B, 0xD9, 0xFF);

        [Header("XP")]
        public int xpBase = 5, xpPerLevel = 8, levelCap = 20;

        [Header("Enemy scaling and spawning")]
        // HP scaling off (GDD: 0.2) so shot-to-kill counts hold for the whole run.
        public float hpScalePerMinute = 0f, damageScalePerMinute = 0.1f;
        public float spawnRingRadius = 7.5f, relocateDistance = 12f;
        public float packScatter = 0.8f;

        [Header("Cards")]
        public int weightWeaponUpgrade = 4, weightPassiveUpgrade = 3, weightNewWeapon = 3, weightNewPassive = 2;
        public float restorativeTeaPercent = 0.4f;
        public float postCardInvuln = 0.5f;

        [Header("Pickups")]
        public int maxGems = 300;
        public float pickupStartSpeed = 4f, pickupMaxSpeed = 12f, pickupAccel = 20f, collectRadius = 0.3f;
        public int honeyHeal = 20;
        public float bossMagnetMultiplier = 3f, bossMagnetSeconds = 5f;

        [Header("Village")]
        public int killsPerRescue = 60, victoryRescueBonus = 5;
        public float defeatRescueFactor = 0.5f;

        [Header("Revive (Herbalist's Hut level 3)")]
        public float reviveHealthPercent = 0.5f, reviveInvuln = 2f, revivePushDistance = 3f;

        [Header("Feel")]
        public float hitFlashSeconds = 0.1f;
        public bool damageNumbers = true;
        public float shakeSeconds = 0.2f, shakeStrength = 0.15f;
    }
}
