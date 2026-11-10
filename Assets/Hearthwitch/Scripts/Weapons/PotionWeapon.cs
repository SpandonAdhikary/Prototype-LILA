using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Frostdew Vial: lobs `count` flasks that leave slowing puddles (`radius`, `duration`, `slowPercent`;
    /// `damage` per tick, 0 for a pure slow), thrown where the witch aims (her movement direction; the
    /// nearest enemy when she stands still). Two or more use ThrowPatterns turned to face the aim. A `freezeTime` above 0 freezes
    /// everything inside a puddle when it lands (Rimefrost Vial; bosses are immune).
    /// </summary>
    public class PotionWeapon : Weapon
    {
        readonly List<Vector2> points = new List<Vector2>(5);

        public PotionWeapon(WeaponDef def) : base(def) { }

        protected override bool TryFire()
        {
            var lvl = Current;
            Vector2 from = RunContext.Player.Position;
            var nearest = RunContext.Enemies.GetNearest(from, Def.targetRange);
            if (nearest == null) return false; // only throw while something is on screen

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
            RunContext.Combat.ThrowFlask(Def, from, to, lvl.travelTime,
                lvl.radius * AreaScale, lvl.duration, lvl.tickInterval, Damage(lvl.damage), lvl.slowPercent, lvl.freezeTime);
        }
    }
}
