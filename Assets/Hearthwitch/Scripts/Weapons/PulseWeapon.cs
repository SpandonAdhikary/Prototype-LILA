using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Dawn Nova: a persistent aura around the witch. Every `cooldown` seconds (the tick, scaled by
    /// the Cooldown stat) it damages and knocks back every enemy within `radius`. A faint disc shows
    /// its reach and a ring flashes outward on each tick. With `steadyAura` (Sunrise Ward) there is no
    /// ring: it just burns everything inside on a fast tick.
    /// </summary>
    public class PulseWeapon : Weapon
    {
        readonly List<Enemy> hits = new List<Enemy>(64);
        SpriteRenderer aura;

        public PulseWeapon(WeaponDef def) : base(def) { }

        public override void Tick(float dt)
        {
            if (aura == null)
            {
                var c = Def.areaColor; c.a *= Def.steadyAura ? 0.6f : 0.35f; // the steady ward glows brighter
                aura = ShapeLibrary.MakeSprite("DawnAura", ShapeType.Circle, c, 1f, Sorting.Ground - 1);
            }
            float d = Current.radius * AreaScale * 2f;
            aura.transform.position = RunContext.Player.Position;
            aura.transform.localScale = new Vector3(d, d, 1f);
            base.Tick(dt);
        }

        public override void OnRemoved()
        {
            if (aura != null) Object.Destroy(aura.gameObject);
        }

        protected override bool TryFire()
        {
            var lvl = Current;
            Vector2 center = RunContext.Player.Position;
            float radius = lvl.radius * AreaScale;
            RunContext.Enemies.Query(center, radius, hits);
            if (hits.Count > 0)
            {
                float damage = Damage(lvl.damage);
                for (int i = 0; i < hits.Count; i++)
                {
                    var e = hits[i];
                    e.TakeDamage(new DamageInfo { amount = damage, knockbackDir = e.Pos - center, knockback = lvl.knockback });
                }
                if (!Def.steadyAura)
                    RunContext.Combat.PulseRing(center, radius, lvl.duration > 0f ? lvl.duration : 0.3f, Def.areaColor);
            }
            return true; // the aura ticks constantly, with or without targets
        }
    }
}
