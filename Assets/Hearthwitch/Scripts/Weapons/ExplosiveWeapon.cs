using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Spore Flask (explosive): each throw lobs `count` flasks that explode on landing for `damage`
    /// in `radius`. One flask aims at the nearest on-screen enemy; two or more use ThrowPatterns
    /// around the witch, each landing `throwDistance` away. With `cloudDamage` above 0 (the evolution),
    /// each impact also leaves a cloud that ticks for `duration` seconds.
    /// </summary>
    public class ExplosiveWeapon : Weapon
    {
        readonly List<Vector2> points = new List<Vector2>(5);

        public ExplosiveWeapon(WeaponDef def) : base(def) { }

        protected override bool TryFire()
        {
            var lvl = Current;
            Vector2 from = RunContext.Player.Position;
            // Only throw while something is on screen (stay ready otherwise).
            var nearest = RunContext.Enemies.GetNearest(from, Def.targetRange);
            if (nearest == null) return false;

            int count = Mathf.Clamp(lvl.count, 1, 5);
            if (count == 1) { Throw(from, nearest.Pos, lvl); return true; }
            ThrowPatterns.Points(count, from, lvl.throwDistance > 0f ? lvl.throwDistance : 2f, Def.patternRotation, points);
            foreach (var p in points) Throw(from, p, lvl);
            return true;
        }

        void Throw(Vector2 from, Vector2 to, WeaponLevel lvl)
        {
            float cloudDamage = lvl.cloudDamage > 0f ? Damage(lvl.cloudDamage) : 0f;
            RunContext.Combat.ThrowExplosive(Def, from, to, lvl.travelTime,
                lvl.radius * AreaScale, Damage(lvl.damage),
                lvl.cloudRadius * AreaScale, lvl.duration, lvl.tickInterval, cloudDamage);
        }
    }
}
