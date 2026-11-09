using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>An owned passive and its level (1 to 5).</summary>
    public class PassiveSlot
    {
        public PassiveDef def;
        public int level;
    }

    /// <summary>Each stat = (base + flat bonuses) x (1 + percent bonuses). Cooldown is clamped to its floor.</summary>
    public class PlayerStats
    {
        const int Count = 9;
        readonly BalanceConfig cfg;
        readonly float[] baseValue = new float[Count];
        readonly float[] flat = new float[Count];
        readonly float[] percent = new float[Count];

        /// <summary>Temporary multiplier on magnet radius (boss death).</summary>
        public float MagnetBoost = 1f;

        public PlayerStats(BalanceConfig cfg)
        {
            this.cfg = cfg;
            baseValue[(int)StatType.MaxHP] = cfg.baseMaxHP;
            baseValue[(int)StatType.Regen] = cfg.baseRegen;
            baseValue[(int)StatType.MoveSpeed] = cfg.baseMoveSpeed;
            baseValue[(int)StatType.Might] = 1f;
            baseValue[(int)StatType.Cooldown] = cfg.baseCooldown;
            baseValue[(int)StatType.Area] = 1f;
            baseValue[(int)StatType.Magnet] = cfg.baseMagnet;
            baseValue[(int)StatType.Foraging] = 1f;
            baseValue[(int)StatType.Rerolls] = cfg.baseRerolls;
        }

        public void Recompute(IList<StatBonus> village, IList<PassiveSlot> passives)
        {
            System.Array.Clear(flat, 0, Count);
            System.Array.Clear(percent, 0, Count);
            if (village != null)
                foreach (var b in village) Add(b.stat, b.value, b.percent);
            if (passives != null)
                foreach (var p in passives) Add(p.def.stat, p.def.perLevel * p.level, p.def.percent);
        }

        void Add(StatType s, float v, bool isPercent)
        {
            if (isPercent) percent[(int)s] += v; else flat[(int)s] += v;
        }

        public float Get(StatType s)
        {
            int i = (int)s;
            float v = (baseValue[i] + flat[i]) * (1f + percent[i]);
            if (s == StatType.Cooldown) v = Mathf.Max(cfg.minCooldownMultiplier, v);
            if (s == StatType.Magnet) v *= MagnetBoost;
            return v;
        }

        public float Might => Get(StatType.Might);
        public float CooldownMul => Get(StatType.Cooldown);
        public float Area => Get(StatType.Area);
    }
}
