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

        SpriteRenderer cat, catGlow; // catGlow: the art's light, once dressed
        int face = 1;
        float poseT;
        State state = State.Follow;
        Vector2 pos, dashEnd;
        int poundsLeft;
        float gapTimer;
        readonly HashSet<Enemy> hitThisDash = new HashSet<Enemy>();
        Enemy pounceTarget;
        Vector2 pounceDir = Vector2.right;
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
            Vector2 moved = pos - (Vector2)cat.transform.position;
            cat.transform.position = pos;
            if (PowerArt.On) DrawArt(moved, dt);
        }

        /// <summary>Sits at her side, runs when she moves or it comes back, leaps when it pounces; faces left or right.</summary>
        void DrawArt(Vector2 moved, float dt)
        {
            if (catGlow == null) { catGlow = PowerArt.Dress(cat); cat.sortingOrder = Sorting.Player - 1; catGlow.sortingOrder = Sorting.Player; }
            float speed = dt > 0f ? moved.magnitude / dt : 0f;
            if (Mathf.Abs(moved.x) > 0.0005f) face = moved.x > 0f ? 1 : -1;
            if (state == State.Dash) face = pounceDir.x >= 0f ? 1 : -1;
            var pose = state == State.Dash || state == State.Gap ? PowerLooks.CatPose.Leap : speed > 0.6f ? PowerLooks.CatPose.Run : PowerLooks.CatPose.Sit;
            poseT += dt;
            cat.transform.rotation = Quaternion.identity;
            float hop = pose == PowerLooks.CatPose.Leap ? 0.12f : 0f;
            PowerLooks.Cat(cat, catGlow, pose, face, poseT, pos, hop, dt);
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
            pounceTarget = target;
            pounceDir = dir;
            // Pass-through (mode 2+) overshoots the target; single-target modes stop on it.
            dashEnd = Mode >= 2 ? target.Pos + dir * Overshoot : target.Pos;
            hitThisDash.Clear();
            poundsLeft--;
            state = State.Dash;
            cat.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            return true;
        }

        /// <summary>
        /// Pounce mode from the level's `pierce`: 0 = hits only its target, 1 = hits its target and slashes
        /// enemies up to `radius` behind it for `splashPercent` damage, 2+ = passes through everything on its path.
        /// </summary>
        int Mode => Current.pierce;

        void DashStep(float dt)
        {
            var lvl = Current;
            float damage = Damage(lvl.damage);
            if (Mode < 2 && pounceTarget != null && pounceTarget.Alive) dashEnd = pounceTarget.Pos; // home in on the target
            pos = Vector2.MoveTowards(pos, dashEnd, lvl.speed * dt);

            if (Mode >= 2)
            {
                RunContext.Enemies.Query(pos, Def.projectileSize * 0.5f * AreaScale, hits);
                foreach (var e in hits)
                {
                    if (!hitThisDash.Add(e)) continue;
                    e.TakeDamage(new DamageInfo { amount = damage, knockbackDir = dashEnd - pos });
                    if (PowerArt.On) PowerLooks.Slash(e.Pos, pounceDir);
                }
            }

            bool arrived = (pos - dashEnd).sqrMagnitude < 0.0004f;
            if (Mode < 2 && pounceTarget != null && pounceTarget.Alive)
            {
                float reach = pounceTarget.Radius + Def.projectileSize * 0.5f * AreaScale;
                if ((pounceTarget.Pos - pos).sqrMagnitude <= reach * reach) arrived = true;
            }

            if (arrived && Mode < 2) StrikeTarget(lvl, damage);
            if (arrived)
            {
                cat.transform.rotation = Quaternion.identity;
                if (poundsLeft > 0) { state = State.Gap; gapTimer = PounceGap; }
                else state = State.Return;
            }
        }

        /// <summary>Single-target hit, plus the level-2 slash through the 2 u strip behind the target.</summary>
        void StrikeTarget(WeaponLevel lvl, float damage)
        {
            var target = pounceTarget;
            pounceTarget = null;
            if (target == null || !target.Alive) return;
            Vector2 origin = target.Pos;
            target.TakeDamage(new DamageInfo { amount = damage, knockbackDir = pounceDir });
            if (PowerArt.On) PowerLooks.Slash(origin, pounceDir);
            if (Mode < 1 || lvl.splashPercent <= 0f || lvl.radius <= 0f) return;

            float reach = lvl.radius, halfWidth = 0.6f;
            RunContext.Enemies.Query(origin + pounceDir * (reach * 0.5f), reach * 0.5f + halfWidth, hits);
            foreach (var e in hits)
            {
                if (e == target) continue;
                Vector2 d = e.Pos - origin;
                float along = Vector2.Dot(d, pounceDir);
                float across = Mathf.Abs(d.x * pounceDir.y - d.y * pounceDir.x);
                if (along > 0f && along <= reach && across <= halfWidth + e.Radius)
                    e.TakeDamage(new DamageInfo { amount = damage * lvl.splashPercent, knockbackDir = pounceDir });
            }
        }
    }
}
