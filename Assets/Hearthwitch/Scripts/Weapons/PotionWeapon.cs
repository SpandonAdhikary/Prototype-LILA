using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Frostdew Vial: lobs `count` flasks that leave slowing puddles (`radius`, `duration`, `slowPercent`;
    /// `damage` per tick, 0 for a pure slow). One flask aims at the nearest on-screen enemy; two or more
    /// use ThrowPatterns rotated by the weapon's `patternRotation`. A `freezeTime` above 0 freezes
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
            if (count == 1) { Throw(from, nearest.Pos, lvl); return true; }
            ThrowPatterns.Points(count, from, lvl.throwDistance > 0f ? lvl.throwDistance : 2f, Def.patternRotation, points);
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
