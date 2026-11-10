using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Lobbed explosive (formerly Spore Flask; no weapon uses it now): each throw lobs `count` flasks that explode on landing for `damage`
    /// in `radius`, thrown where the witch aims (her movement direction; the nearest enemy when she
    /// stands still). Two or more use ThrowPatterns turned to face the aim, each landing `throwDistance` away. With `cloudDamage` above 0 (the evolution),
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
            float distance = lvl.throwDistance > 0f ? lvl.throwDistance : 2f;
            bool moving = RunContext.Player.Velocity.sqrMagnitude > 0.01f;
            Vector2 aim = ThrowPatterns.AimDirection(from, nearest);
            if (count == 1)
            {
                // Moving: lob it ahead along the aim. Standing still: straight onto the nearest enemy.
                Throw(from, moving ? from + aim * distance : nearest.Pos, lvl);
                return true;
            }
            ThrowPatterns.Points(count, from, distance, ThrowPatterns.RotationFor(aim, Def.patternRotation), points);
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
