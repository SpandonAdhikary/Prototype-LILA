using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Spore Missile: launches `count` homing missiles at the nearest enemies within `range`
    /// (one per enemy; extra missiles double up when there are fewer targets). Each detonates on contact
    /// for `damage` in `radius`, then bursts into `fragments` that fly `fragmentRange` in a full circle,
    /// piercing every enemy on their path for `fragmentDamage`. With `clusterRadius` above 0 (the evolution),
    /// each fragment also explodes where it stops, and with `cloudDamage` above 0 it leaves a puddle
    /// (`cloudRadius`) that deals `cloudDamage` every `tickInterval` for `duration` seconds.
    /// </summary>
    public class MissileWeapon : Weapon
    {
        const float DefaultSpeed = 7f;
        readonly List<Enemy> targets = new List<Enemy>(5);

        public MissileWeapon(WeaponDef def) : base(def) { }

        protected override bool TryFire()
        {
            var lvl = Current;
            Vector2 from = RunContext.Player.Position;
            float range = lvl.range > 0f ? lvl.range : Def.targetRange;
            int count = Mathf.Clamp(lvl.count, 1, 5);
            RunContext.Enemies.GetNearestN(from, range, count, targets);
            if (targets.Count == 0) return false; // stay ready until something is in range

            float area = AreaScale;
            for (int i = 0; i < count; i++)
            {
                RunContext.Combat.FireMissile(Def, from, targets[i % targets.Count],
                    lvl.speed > 0f ? lvl.speed : DefaultSpeed, range,
                    lvl.radius * area, Damage(lvl.damage),
                    lvl.fragments, Damage(lvl.fragmentDamage), lvl.fragmentRange * area,
                    lvl.clusterRadius * area, Damage(lvl.clusterDamage),
                    lvl.cloudRadius * area, lvl.duration, lvl.tickInterval > 0f ? lvl.tickInterval : 0.5f, Damage(lvl.cloudDamage));
            }
            return true;
        }
    }
}
