using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Ember the Cat: trails the witch at about (1.0, 0.6) u. When ready and an enemy is within 4 u,
    /// dashes at 14 u/s through it and 1 u past, hitting every enemy on the path once, then returns
    /// at 10 u/s. With count above 1 it pounces again 0.15 s later at the nearest enemy.
    /// </summary>
    public class FamiliarWeapon : Weapon
    {
        enum State { Follow, Dash, Gap, Return }

        static readonly Vector2 FollowOffset = new Vector2(1.0f, 0.6f);
        const float ReturnSpeed = 10f, Overshoot = 1f, PounceGap = 0.15f;

        SpriteRenderer cat;
        State state = State.Follow;
        Vector2 pos, dashEnd;
        int poundsLeft;
        float gapTimer;
        readonly HashSet<Enemy> hitThisDash = new HashSet<Enemy>();
        readonly List<Enemy> hits = new List<Enemy>(16);

        public FamiliarWeapon(WeaponDef def) : base(def) { }

        void EnsureCat()
        {
            if (cat != null) return;
            cat = ShapeLibrary.MakeSprite("EmberCat", Def.projectileShape, Def.projectileColor, Def.projectileSize, Sorting.Player - 1);
            pos = RunContext.Player.Position + FollowOffset;
            cat.transform.position = pos;
        }

        public override void Tick(float dt)
        {
            EnsureCat();
            Vector2 home = RunContext.Player.Position + FollowOffset;
            switch (state)
            {
                case State.Follow:
                    pos = Vector2.Lerp(pos, home, 1f - Mathf.Exp(-dt * 10f));
                    base.Tick(dt); // TryFire starts a dash when ready
                    break;
                case State.Dash:
                    DashStep(dt);
                    break;
                case State.Gap:
                    gapTimer -= dt;
                    if (gapTimer <= 0f && !StartPounce()) state = State.Return;
                    break;
                case State.Return:
                    pos = Vector2.MoveTowards(pos, home, ReturnSpeed * dt);
                    if ((pos - home).sqrMagnitude < 0.01f) state = State.Follow;
                    break;
            }
            if (state != State.Follow) cooldown -= dt; // cooldown keeps running during the attack
            cat.transform.position = pos;
        }

        protected override bool TryFire()
        {
            poundsLeft = Mathf.Max(1, Current.count);
            return StartPounce();
        }

        bool StartPounce()
        {
            if (poundsLeft <= 0) return false;
            var target = RunContext.Enemies.GetNearest(RunContext.Player.Position, Def.targetRange);
            if (target == null) return false;
            Vector2 dir = target.Pos - pos;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
            dir.Normalize();
            dashEnd = target.Pos + dir * Overshoot;
            hitThisDash.Clear();
            poundsLeft--;
            state = State.Dash;
            cat.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            return true;
        }

        void DashStep(float dt)
        {
            var lvl = Current;
            pos = Vector2.MoveTowards(pos, dashEnd, lvl.speed * dt);
            RunContext.Enemies.Query(pos, Def.projectileSize * 0.5f * AreaScale, hits);
            float damage = Damage(lvl.damage);
            foreach (var e in hits)
            {
                if (!hitThisDash.Add(e)) continue;
                e.TakeDamage(new DamageInfo { amount = damage, knockbackDir = dashEnd - pos });
            }
            if ((pos - dashEnd).sqrMagnitude < 0.0004f)
            {
                cat.transform.rotation = Quaternion.identity;
                if (poundsLeft > 0) { state = State.Gap; gapTimer = PounceGap; }
                else state = State.Return;
            }
        }
    }
}
