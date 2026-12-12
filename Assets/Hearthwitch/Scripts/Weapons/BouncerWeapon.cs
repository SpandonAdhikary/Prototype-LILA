using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Bramble Ball: one massive spiked ball, always out, bouncing off the edges of the visible screen
    /// and hitting every enemy it touches (each enemy at most once per `tickInterval`).
    /// Level data: `radius` = ball radius (grows by level, times Area), `speed` = u/s, `damage` per hit.
    /// With `cloudDamage` above 0 (Thornwake Boulder) it leaves a trail of patches that last `duration`
    /// seconds and deal `cloudDamage` every 0.5 s to enemies overlapping them.
    /// </summary>
    public class BouncerWeapon : Weapon
    {
        const float TrailDropInterval = 0.15f;
        static readonly Color TrailColor = new Color(0.45f, 0.36f, 0.2f, 0.38f);

        Transform ball, spikes;
        SpriteRenderer body, art, artGlow; // art: the baked ball, rolled by frame instead of spun
        float roll;
        Vector2 pos, vel;
        bool placed;
        float trailTimer;
        readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
        readonly List<Enemy> hits = new List<Enemy>(32);
        readonly List<Enemy> stale = new List<Enemy>(32);

        public BouncerWeapon(WeaponDef def) : base(def) { }

        void EnsureBall()
        {
            if (ball != null) return;
            body = ShapeLibrary.MakeSprite("BrambleBall", ShapeType.Circle, Def.projectileColor, 1f, Sorting.Projectiles);
            body.sprite = ShapeLibrary.GetOutlined(ShapeType.Circle);
            ball = body.transform;
            // Spikes: a ring of small triangles around the body, spinning as it rolls.
            spikes = new GameObject("Spikes").transform;
            spikes.SetParent(ball, false);
            var spikeColor = Color.Lerp(Def.projectileColor, Color.black, 0.35f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var s = ShapeLibrary.MakeSprite("Spike", ShapeType.Triangle, spikeColor, 0.32f, Sorting.Projectiles - 1, spikes);
                var dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                s.transform.localPosition = dir * 0.52f;
                s.transform.localRotation = Quaternion.Euler(0, 0, a - 90f);
            }
        }

        public override void Tick(float dt)
        {
            EnsureBall();
            var lvl = Current;
            float r = lvl.radius * AreaScale;
            if (!placed)
            {
                placed = true;
                pos = RunContext.Player.Position;
                float a = Random.Range(20f, 70f) + 90f * Random.Range(0, 4); // a diagonal start
                vel = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            }

            // Move, keeping the speed for the current level, and bounce off the visible screen edges.
            vel = vel.sqrMagnitude > 0.0001f ? vel.normalized * lvl.speed : Vector2.right * lvl.speed;
            pos += vel * dt;
            if (RunContext.CameraRig != null)
            {
                RunContext.CameraRig.ViewBounds(out var c, out var half);
                float minX = c.x - half.x + r, maxX = c.x + half.x - r;
                float minY = c.y - half.y + r, maxY = c.y + half.y - r;
                if (pos.x < minX) { pos.x = minX; vel.x = Mathf.Abs(vel.x); }
                else if (pos.x > maxX) { pos.x = maxX; vel.x = -Mathf.Abs(vel.x); }
                if (pos.y < minY) { pos.y = minY; vel.y = Mathf.Abs(vel.y); }
                else if (pos.y > maxY) { pos.y = maxY; vel.y = -Mathf.Abs(vel.y); }
            }
            ball.position = pos;
            ball.localScale = new Vector3(r * 2f, r * 2f, 1f);
            spikes.Rotate(0f, 0f, -lvl.speed * 60f * dt);
            bool drawArt = PowerArt.On;
            body.enabled = !drawArt; spikes.gameObject.SetActive(!drawArt);
            if (drawArt)
            {
                if (art == null)
                {
                    art = new GameObject("BallArt").AddComponent<SpriteRenderer>();
                    art.sortingOrder = Sorting.Enemies; art.spriteSortPoint = SpriteSortPoint.Pivot;
                    artGlow = PowerArt.Dress(art);
                }
                art.gameObject.SetActive(true);
                art.transform.position = pos;
                // it rolls the way it travels: the engine's rot += |v| / core * 0.5 rad/s
                roll += lvl.speed / Mathf.Max(0.1f, r * 0.6f) * 0.5f * Mathf.Sign(vel.x == 0f ? 1f : vel.x) * dt;
                PowerLooks.Ball(art, artGlow, Def.isEvolution, pos, r, roll, dt);
            }
            else if (art != null) art.gameObject.SetActive(false);

            // Hit everything it overlaps, each enemy at most once per tickInterval.
            float now = Time.time, gap = lvl.tickInterval > 0f ? lvl.tickInterval : 0.5f;
            float damage = Damage(lvl.damage);
            RunContext.Enemies.Query(pos, r, hits);
            foreach (var e in hits)
            {
                if (lastHit.TryGetValue(e, out float last) && now - last < gap) continue;
                lastHit[e] = now;
                e.TakeDamage(new DamageInfo { amount = damage, knockbackDir = e.Pos - pos, knockback = 0.3f });
                if (drawArt) PowerLooks.BallHit(e.Pos);
            }
            if (lastHit.Count > 300)
            {
                stale.Clear();
                foreach (var kv in lastHit) if (!kv.Key.Alive || now - kv.Value > 2f) stale.Add(kv.Key);
                foreach (var e in stale) lastHit.Remove(e);
            }

            // Evolution: drop a trail of damaging patches behind the ball.
            if (lvl.cloudDamage > 0f && lvl.duration > 0f)
            {
                trailTimer -= dt;
                if (trailTimer <= 0f)
                {
                    trailTimer = TrailDropInterval;
                    RunContext.Combat.SpawnCloud(pos, lvl.cloudRadius * AreaScale, lvl.duration, 0.5f, Damage(lvl.cloudDamage), TrailColor,
                        look: PowerLooks.Area.Stakes, heading: vel);
                }
            }
        }

        protected override bool TryFire() => false; // driven entirely by Tick

        public override void OnRemoved()
        {
            if (ball != null) Object.Destroy(ball.gameObject);
            if (art != null) Object.Destroy(art.gameObject);
        }
    }
}
