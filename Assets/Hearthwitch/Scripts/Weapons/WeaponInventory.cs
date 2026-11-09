using System;
using System.Collections.Generic;

namespace Hearthwitch
{
    /// <summary>Up to 4 weapons and 4 passives. Levels them and ticks every weapon each frame.</summary>
    public class WeaponInventory
    {
        public readonly List<Weapon> Weapons = new List<Weapon>(4);
        public readonly List<PassiveSlot> Passives = new List<PassiveSlot>(4);
        readonly BalanceConfig cfg;

        /// <summary>Raised after any weapon or passive change.</summary>
        public event Action Changed;

        public WeaponInventory(BalanceConfig cfg) { this.cfg = cfg; }

        public bool HasFreeWeaponSlot => Weapons.Count < cfg.weaponSlots;
        public bool HasFreePassiveSlot => Passives.Count < cfg.passiveSlots;

        public Weapon Get(WeaponDef def)
        {
            foreach (var w in Weapons) if (w.Def == def) return w;
            return null;
        }

        public PassiveSlot Get(PassiveDef def)
        {
            foreach (var p in Passives) if (p.def == def) return p;
            return null;
        }

        public void AddWeapon(WeaponDef def)
        {
            if (def == null || Get(def) != null || !HasFreeWeaponSlot) return;
            var w = Weapon.Create(def);
            if (w == null) return;
            Weapons.Add(w);
            Changed?.Invoke();
        }

        public void LevelWeapon(WeaponDef def)
        {
            var w = Get(def);
            if (w == null || w.IsMaxLevel) return;
            w.LevelUp();
            Changed?.Invoke();
        }

        /// <summary>Ready when the weapon reaches its evolve level and its paired passive is owned.</summary>
        public bool CanEvolve(Weapon w) =>
            w.Def.evolvesInto != null && w.Level >= w.Def.EvolveLevel &&
            w.Def.evolutionPassive != null && Get(w.Def.evolutionPassive) != null;

        /// <summary>The evolved weapon replaces the original in its slot.</summary>
        public void Evolve(WeaponDef from)
        {
            int i = Weapons.FindIndex(w => w.Def == from);
            if (i < 0 || !CanEvolve(Weapons[i])) return;
            var evolved = Weapon.Create(from.evolvesInto);
            if (evolved == null) return;
            Weapons[i] = evolved;
            Changed?.Invoke();
        }

        public void AddPassive(PassiveDef def)
        {
            if (def == null || Get(def) != null || !HasFreePassiveSlot) return;
            Passives.Add(new PassiveSlot { def = def, level = 1 });
            Changed?.Invoke();
        }

        public void LevelPassive(PassiveDef def)
        {
            var p = Get(def);
            if (p == null || p.level >= p.def.maxLevel) return;
            p.level++;
            Changed?.Invoke();
        }

        public void Tick(float dt)
        {
            for (int i = 0; i < Weapons.Count; i++) Weapons[i].Tick(dt);
        }
    }
}
