using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Thorn Bolt: fires `count` bolts at the nearest enemy, 0.1 s apart.</summary>
    public class ProjectileWeapon : Weapon
    {
        const float ShotGap = 0.1f;
        int shotsLeft;
        float shotTimer;
        Vector2 lastDir = Vector2.right;

        public ProjectileWeapon(WeaponDef def) : base(def) { }

        public override void Tick(float dt)
        {
            if (shotsLeft > 0)
            {
                shotTimer -= dt;
                if (shotTimer <= 0f)
                {
                    FireOne();
                    shotsLeft--;
                    shotTimer = ShotGap;
                }
            }
            base.Tick(dt);
        }

        protected override bool TryFire()
        {
            if (shotsLeft > 0) return false;
            var target = RunContext.Enemies.GetNearest(RunContext.Player.Position, Def.targetRange);
            if (target == null) return false;
            if (Current.spreadAngle > 0f) { FireFan(target); return true; }
            shotsLeft = Mathf.Max(1, Current.count);
            shotTimer = 0f;
            return true;
        }

        /// <summary>Briar Tempest: all bolts at once, spread evenly across `spreadAngle` around the target.</summary>
        void FireFan(Enemy target)
        {
            var lvl = Current;
            Vector2 from = RunContext.Player.Position;
            Vector2 d = target.Pos - from;
            float baseAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            int n = Mathf.Max(1, lvl.count);
            for (int i = 0; i < n; i++)
            {
                float a = (baseAngle + (n > 1 ? Mathf.Lerp(-lvl.spreadAngle * 0.5f, lvl.spreadAngle * 0.5f, i / (float)(n - 1)) : 0f)) * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                RunContext.Combat.FireBolt(Def, from, dir, Damage(lvl.damage), lvl.speed, lvl.duration, lvl.pierce, Def.projectileSize * AreaScale);
            }
        }

        void FireOne()
        {
            Vector2 from = RunContext.Player.Position;
            var target = RunContext.Enemies.GetNearest(from, Def.targetRange);
            if (target != null)
            {
                Vector2 d = target.Pos - from;
                if (d.sqrMagnitude > 0.0001f) lastDir = d.normalized;
            }
            var lvl = Current;
            RunContext.Combat.FireBolt(Def, from, lastDir, Damage(lvl.damage), lvl.speed, lvl.duration, lvl.pierce, Def.projectileSize * AreaScale);
        }
    }
}
