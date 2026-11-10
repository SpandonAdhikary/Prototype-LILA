using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Base for all weapons: level data, a cooldown scaled by the Cooldown stat, and Tick.
    /// A weapon whose target rule finds no enemy stays ready and fires the moment one appears.
    /// </summary>
    public abstract class Weapon
    {
        public WeaponDef Def { get; }
        public int Level { get; private set; } = 1;
        public WeaponLevel Current => Def.Level(Level);
        public bool IsMaxLevel => Level >= Def.MaxLevel;

        protected float cooldown;

        protected Weapon(WeaponDef def) { Def = def; cooldown = 0.25f; }

        public void LevelUp() { if (!IsMaxLevel) Level++; }

        /// <summary>Sets the level directly (Ember the Cat follows the Cat Shelter's level).</summary>
        public void SetLevel(int level) => Level = Mathf.Clamp(level, 1, Def.MaxLevel);

        public virtual void Tick(float dt)
        {
            cooldown -= dt;
            if (cooldown > 0f) return;
            if (TryFire()) cooldown = Current.cooldown * RunContext.Stats.CooldownMul;
            else cooldown = 0f; // stay ready
        }

        /// <summary>Fire if a target exists. Return false to stay ready.</summary>
        protected abstract bool TryFire();

        /// <summary>Called when the weapon leaves the inventory (evolution): clean up any visuals it owns.</summary>
        public virtual void OnRemoved() { }

        protected static float Damage(float baseDamage) => baseDamage * RunContext.Stats.Might;
        protected static float AreaScale => RunContext.Stats.Area;

        public static Weapon Create(WeaponDef def)
        {
            switch (def.behavior)
            {
                case WeaponBehavior.Projectile: return new ProjectileWeapon(def);
                case WeaponBehavior.Potion: return new PotionWeapon(def);
                case WeaponBehavior.Orbit: return new OrbitWeapon(def);
                case WeaponBehavior.Pulse: return new PulseWeapon(def);
                case WeaponBehavior.Familiar: return new FamiliarWeapon(def);
                case WeaponBehavior.Explosive: return new ExplosiveWeapon(def);
                case WeaponBehavior.Bouncer: return new BouncerWeapon(def);
                case WeaponBehavior.Missile: return new MissileWeapon(def);
            }
            Debug.LogError("Hearthwitch: no weapon class for behavior " + def.behavior);
            return null;
        }
    }
}
