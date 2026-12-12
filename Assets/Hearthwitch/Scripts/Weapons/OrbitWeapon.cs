using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Moonlight Wisps: wisps orbit the witch at `speed` degrees per second, active for `duration`
    /// then resting for `restTime` (0 = never rests). Each enemy is hit at most once per `tickInterval` (0.5 s).
    /// </summary>
    public class OrbitWeapon : Weapon
    {
        readonly List<SpriteRenderer> wisps = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> glows = new List<SpriteRenderer>(); // art: each wisp's light (null until dressed)
        SpriteRenderer haloBack, haloFront; // art: Full Moon Halo's ring
        readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
        readonly List<Enemy> hits = new List<Enemy>(16);
        readonly List<Enemy> stale = new List<Enemy>(16);
        Transform root;
        float angle, phaseTimer;
        bool active = true;

        public OrbitWeapon(WeaponDef def) : base(def) { }

        void EnsureWisps(int count)
        {
            if (root == null) root = new GameObject("Wisps").transform;
            while (wisps.Count < count)
            {
                wisps.Add(ShapeLibrary.MakeSprite("Wisp", Def.projectileShape, Def.projectileColor, Def.projectileSize, Sorting.Projectiles, root));
                glows.Add(null);
            }
            for (int i = 0; i < wisps.Count; i++) wisps[i].gameObject.SetActive(active && i < count);
            bool halo = PowerArt.On && active && Def.id == "full_moon_halo";
            if (halo && haloBack == null)
            {
                haloBack = new GameObject("HaloBack").AddComponent<SpriteRenderer>();
                haloFront = new GameObject("HaloFront").AddComponent<SpriteRenderer>();
                haloBack.transform.SetParent(root, false); haloFront.transform.SetParent(root, false);
                haloBack.sharedMaterial = haloFront.sharedMaterial = SpriteFx.Fx;
                haloBack.sortingOrder = Sorting.Player - 1; haloFront.sortingOrder = Sorting.Projectiles - 1;
            }
            if (haloBack != null) { haloBack.gameObject.SetActive(halo); haloFront.gameObject.SetActive(halo); }
        }

        public override void Tick(float dt)
        {
            var lvl = Current;
            int count = Mathf.Max(1, lvl.count);
            phaseTimer += dt;
            if (lvl.restTime <= 0f) { active = true; phaseTimer = 0f; } // no rest: always active (Full Moon Halo)
            else if (active && phaseTimer >= lvl.duration) { active = false; phaseTimer = 0f; }
            else if (!active && phaseTimer >= lvl.restTime) { active = true; phaseTimer = 0f; }
            EnsureWisps(count);
            if (!active) return;

            angle = Mathf.Repeat(angle + lvl.speed * dt, 360f);
            float radius = lvl.radius * AreaScale;
            float hitRadius = Def.projectileSize * 0.5f * AreaScale;
            float size = Def.projectileSize * AreaScale;
            Vector2 center = RunContext.Player.Position;
            float now = Time.time;
            float damage = Damage(lvl.damage);

            for (int i = 0; i < count; i++)
            {
                float a = (angle + 360f * i / count) * Mathf.Deg2Rad;
                Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                var t = wisps[i].transform;
                if (PowerArt.On)
                {
                    if (glows[i] == null) glows[i] = PowerArt.Dress(wisps[i]);
                    PowerLooks.Wisp(wisps[i], glows[i], Def.isEvolution, angle + 360f * i / count, p + new Vector2(0f, PowerArt.Lift), dt);
                }
                else
                {
                    t.position = p;
                    t.localScale = new Vector3(size, size, 1f);
                }
                RunContext.Enemies.Query(p, hitRadius, hits);
                foreach (var e in hits)
                {
                    if (lastHit.TryGetValue(e, out float last) && now - last < lvl.tickInterval) continue;
                    lastHit[e] = now;
                    e.TakeDamage(new DamageInfo { amount = damage, knockbackDir = p - center });
                }
            }

            if (haloBack != null && haloBack.gameObject.activeSelf) PowerLooks.Halo(haloBack, haloFront, center, radius);

            // Forget enemies that died or were recycled so the table does not grow.
            if (lastHit.Count > 200)
            {
                stale.Clear();
                foreach (var kv in lastHit) if (!kv.Key.Alive || now - kv.Value > 2f) stale.Add(kv.Key);
                foreach (var e in stale) lastHit.Remove(e);
            }
        }

        protected override bool TryFire() => false; // driven entirely by Tick

        public override void OnRemoved()
        {
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
