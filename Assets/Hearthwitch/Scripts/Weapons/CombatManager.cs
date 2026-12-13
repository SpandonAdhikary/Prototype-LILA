using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Owns every pooled bolt, flask and area cloud and updates them in one loop.
    /// Hits are distance checks against EnemyManager's grid. Each enemy is hit once per bolt.
    /// </summary>
    public class CombatManager : MonoBehaviour
    {
        class Bolt
        {
            public SpriteRenderer Sr;
            public Vector2 Pos, Dir;
            public float Damage, Speed, Life, Radius;
            public int PierceLeft;
            public float EndBlastRadius, EndBlastDamage; // fragments of evolved missiles explode where they stop
            public Color EndBlastColor;
            public float EndCloudRadius, EndCloudLife, EndCloudTick, EndCloudDamage; // ...and leave a damaging puddle
            public Color EndCloudColor;
            public readonly List<Enemy> Hit = new List<Enemy>(4);
            // art (PowerLooks): the light child and which look; None keeps the placeholder
            public SpriteRenderer Glow;
            public PowerLooks.Bolt Look;
            public PowerLooks.Area EndCloudLook;
        }

        /// <summary>Spore Missile: homes on its target, detonates on contact or at max range, then bursts into fragments.</summary>
        class Missile
        {
            public SpriteRenderer Sr;
            public WeaponDef Def;
            public Enemy Target;
            public Vector2 Pos, Dir;
            public float Speed, RangeLeft, LockRange;
            public float BlastRadius, BlastDamage;
            public int Fragments;
            public float FragmentDamage, FragmentRange, ClusterRadius, ClusterDamage;
            public float PuddleRadius, PuddleLife, PuddleTick, PuddleDamage;
            public SpriteRenderer Glow; // art: Spore Missile / Blightbane Barrage
            public bool Evo;
        }

        const float MissileTurnDegPerSec = 540f;
        const float MissileHitRadius = 0.25f;
        const float FragmentSpeed = 9f;
        Pool<Missile> missilePool;
        readonly List<Missile> missiles = new List<Missile>(16);

        class Flask
        {
            public SpriteRenderer Sr;
            public Vector2 From, To;
            public float T, Duration, BaseSize;
            public float CloudRadius, CloudLife, CloudTick, CloudDamage, CloudSlow, CloudFreeze;
            public Color CloudColor;
            public bool Explosive;
            public float BlastRadius, BlastDamage;
            public Color BlastColor;
            public SpriteRenderer Glow; // art: Frostdew / Rimefrost vial
            public PowerLooks.Area Look;
            public float Elapsed;
        }

        class Cloud
        {
            public SpriteRenderer Sr;
            public Vector2 Pos;
            public float Radius, Life, MaxLife, TickInterval, TickTimer, Damage, Slow;
            public Color Color;
            public SpriteRenderer Glow; // art: ice sheet, spore cloud or the boulder's stakes
            public PowerLooks.Area Look;
            public PowerLooks.AreaArt Extra;
        }

        class Ring
        {
            public SpriteRenderer Sr;
            public float Radius, Age, Duration;
            public Color Color;
            public bool Follow;    // Dawn Nova rings follow the witch; blasts stay where they landed
            public bool Filled;    // filled flash instead of an outline ring
            public Vector2 Pos;
            public SpriteRenderer Glow; // art: Dawn Nova's pulse
            public bool Art;
        }

        readonly List<Ring> rings = new List<Ring>(8);
        Pool<Ring> ringPool;

        /// <summary>Enemy spore shot: only checks the witch.</summary>
        class Shot
        {
            public SpriteRenderer Sr;
            public Vector2 Pos, Vel;
            public float Damage, Life, Age;
            public SpriteRenderer Glow;
        }

        static readonly Color ShotColor = new Color32(0xB3, 0xE0, 0x4A, 0xFF);
        readonly List<Shot> shots = new List<Shot>(64);
        Pool<Shot> shotPool;

        public void FireEnemyShot(Vector2 from, Vector2 dir, float speed, float damage, float life)
        {
            if (shotPool == null)
                shotPool = new Pool<Shot>(
                    () => new Shot { Sr = ShapeLibrary.MakeSprite("Spore", ShapeType.Circle, ShotColor, 0.3f, Sorting.Projectiles, root) },
                    s => s.Sr.gameObject.SetActive(true), s => s.Sr.gameObject.SetActive(false));
            var shot = shotPool.Get();
            shot.Sr.sprite = ShapeLibrary.GetOutlined(ShapeType.Circle);
            shot.Age = 0f;
            if (CoreLooks.On) { if (shot.Glow == null) shot.Glow = PowerArt.Dress(shot.Sr); else PowerArt.Redress(shot.Sr, shot.Glow); }
            else if (shot.Glow != null) { PowerArt.Undress(shot.Sr, shot.Glow); shot.Glow = null; }
            shot.Pos = from; shot.Vel = dir.normalized * speed; shot.Damage = damage; shot.Life = life;
            shot.Sr.transform.position = from;
            shots.Add(shot);
        }

        /// <summary>Toxic puddle that damages only the witch (boss spore mines).</summary>
        class Hazard
        {
            public SpriteRenderer Sr;
            public Vector2 Pos;
            public float Radius, Life, MaxLife, TickTimer, Damage;
        }

        static readonly Color HazardColor = new Color32(0x8A, 0x5F, 0xB0, 0x66);
        readonly List<Hazard> hazards = new List<Hazard>(32);
        Pool<Hazard> hazardPool;

        public void SpawnHazard(Vector2 pos, float radius, float life, float tickDamage)
        {
            if (hazardPool == null)
                hazardPool = new Pool<Hazard>(
                    () => new Hazard { Sr = ShapeLibrary.MakeSprite("ToxicPuddle", ShapeType.Circle, HazardColor, 1f, Sorting.Ground, root) },
                    h => h.Sr.gameObject.SetActive(true), h => h.Sr.gameObject.SetActive(false));
            var z = hazardPool.Get();
            z.Pos = pos; z.Radius = radius; z.Life = z.MaxLife = life; z.TickTimer = 0.25f; z.Damage = tickDamage;
            z.Sr.transform.position = pos;
            z.Sr.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            z.Sr.enabled = !StagLooks.On; // StagLooks draws the blast and the toxic pool
            if (StagLooks.On) StagLooks.Mine(pos, radius, life);
            hazards.Add(z);
        }

        void UpdateHazards(float dt)
        {
            if (RunContext.Player == null) return;
            Vector2 player = RunContext.Player.Position;
            for (int i = hazards.Count - 1; i >= 0; i--)
            {
                var z = hazards[i];
                z.Life -= dt;
                z.TickTimer -= dt;
                if (z.TickTimer <= 0f)
                {
                    z.TickTimer += 0.5f;
                    float reach = z.Radius + RunContext.Cfg.witchHitRadius;
                    if ((player - z.Pos).sqrMagnitude < reach * reach) RunContext.Health.TakeDamage(z.Damage);
                }
                var c = HazardColor; c.a *= Mathf.Clamp01(z.Life / 0.5f) * Mathf.Clamp01((z.MaxLife - z.Life) / 0.2f);
                z.Sr.color = c;
                if (z.Life <= 0f) { RemoveAt(hazards, i); hazardPool.Release(z); }
            }
        }

        /// <summary>Charge telegraph: a thin red line from `from` along `dir` for `length` u. Returns it so the boss can hide it.</summary>
        public SpriteRenderer TelegraphLine(Vector2 from, Vector2 dir, float length, float width)
        {
            var line = ShapeLibrary.MakeSprite("ChargeLine", ShapeType.Square, new Color32(0xE0, 0x40, 0x40, 0x80), 1f, Sorting.Ground + 1, root);
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            line.transform.position = from + dir * (length * 0.5f);
            line.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            line.transform.localScale = new Vector3(length, width, 1f);
            return line;
        }

        void UpdateShots(float dt)
        {
            if (RunContext.Player == null) return;
            Vector2 player = RunContext.Player.Position;
            float reach = 0.15f + RunContext.Cfg.witchHitRadius;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                s.Life -= dt;
                s.Pos += s.Vel * dt;
                s.Sr.transform.position = s.Pos;
                s.Age += dt;
                if (s.Glow != null) CoreLooks.Spore(s.Sr, s.Glow, s.Pos, s.Age, dt);
                bool hit = (s.Pos - player).sqrMagnitude < reach * reach;
                if (hit) { RunContext.Health.TakeDamage(s.Damage); if (s.Glow != null) CoreLooks.SporeHit(s.Pos); }
                if (hit || s.Life <= 0f) { RemoveAt(shots, i); shotPool.Release(s); }
            }
        }

        readonly List<Bolt> bolts = new List<Bolt>(64);
        readonly List<Flask> flasks = new List<Flask>(16);
        readonly List<Cloud> clouds = new List<Cloud>(32);
        readonly List<Enemy> hits = new List<Enemy>(64);
        Pool<Bolt> boltPool;
        Pool<Flask> flaskPool;
        Pool<Cloud> cloudPool;
        Transform root;

        void Awake()
        {
            root = new GameObject("Combat").transform;
            boltPool = new Pool<Bolt>(
                () => new Bolt { Sr = ShapeLibrary.MakeSprite("Bolt", ShapeType.Diamond, Color.white, 0.3f, Sorting.Projectiles, root) },
                b => b.Sr.gameObject.SetActive(true), b => b.Sr.gameObject.SetActive(false));
            flaskPool = new Pool<Flask>(
                () => new Flask { Sr = ShapeLibrary.MakeSprite("Flask", ShapeType.Circle, Color.white, 0.3f, Sorting.Projectiles, root) },
                f => f.Sr.gameObject.SetActive(true), f => f.Sr.gameObject.SetActive(false));
            cloudPool = new Pool<Cloud>(
                () => new Cloud { Sr = ShapeLibrary.MakeSprite("Cloud", ShapeType.Circle, Color.white, 1f, Sorting.Ground, root) },
                c => c.Sr.gameObject.SetActive(true), c => c.Sr.gameObject.SetActive(false));
            missilePool = new Pool<Missile>(
                () => new Missile { Sr = ShapeLibrary.MakeSprite("Missile", ShapeType.Triangle, Color.white, 0.3f, Sorting.Projectiles, root) },
                m => m.Sr.gameObject.SetActive(true), m => m.Sr.gameObject.SetActive(false));
            ringPool = new Pool<Ring>(
                () => new Ring { Sr = ShapeLibrary.MakeSprite("NovaRing", ShapeType.Ring, Color.white, 1f, Sorting.Overhead, root) },
                r => r.Sr.gameObject.SetActive(true), r => r.Sr.gameObject.SetActive(false));
        }

        /// <summary>Dawn Nova visual: a ring that expands to the radius over `duration` while following the witch.</summary>
        public void PulseRing(Vector2 center, float radius, float duration, Color color)
        {
            AddRing(center, radius, duration, color, true, false);
        }

        void AddRing(Vector2 pos, float radius, float duration, Color color, bool follow, bool filled)
        {
            var r = ringPool.Get();
            r.Radius = radius; r.Age = 0f; r.Duration = Mathf.Max(0.05f, duration); r.Color = color;
            r.Follow = follow; r.Filled = filled; r.Pos = pos;
            r.Sr.sprite = ShapeLibrary.Get(filled ? ShapeType.Circle : ShapeType.Ring);
            r.Sr.color = color;
            r.Sr.transform.position = pos;
            r.Sr.transform.localScale = Vector3.zero;
            r.Art = follow && PowerArt.On;
            if (r.Art) { if (r.Glow == null) r.Glow = PowerArt.Dress(r.Sr); else PowerArt.Redress(r.Sr, r.Glow); r.Sr.sortingOrder = Sorting.Ground + 1; r.Glow.sortingOrder = Sorting.Ground + 2; }
            else if (r.Glow != null) { PowerArt.Undress(r.Sr, r.Glow); r.Sr.sortingOrder = Sorting.Overhead; }
            rings.Add(r);
        }

        /// <summary>Explosion visual: a quick filled flash plus an expanding ring at the impact point.</summary>
        public void BlastEffect(Vector2 pos, float radius, Color color)
        {
            var flash = color; flash.a = 0.55f;
            AddRing(pos, radius, 0.18f, flash, false, true);
            var ring = color; ring.a = 0.9f;
            AddRing(pos, radius, 0.3f, ring, false, false);
        }

        void UpdateRings(float dt)
        {
            Vector2 c = RunContext.Player != null ? RunContext.Player.Position : Vector2.zero;
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                r.Age += dt;
                float t = Mathf.Clamp01(r.Age / r.Duration);
                // Filled flashes pop to full size at once; rings expand.
                r.Sr.transform.position = r.Follow ? c : r.Pos;
                if (r.Art)
                {
                    PowerLooks.NovaPulse(r.Sr, r.Glow, r.Age, r.Radius);
                    if (r.Age >= r.Duration) { RemoveAt(rings, i); ringPool.Release(r); }
                    continue;
                }
                float d = r.Radius * 2f * (r.Filled ? Mathf.Lerp(0.6f, 1f, t) : t);
                r.Sr.transform.localScale = new Vector3(d, d, 1f);
                var col = r.Color; col.a = r.Color.a * (1f - t * (r.Filled ? 1f : 0.6f)); r.Sr.color = col;
                if (r.Age >= r.Duration) { RemoveAt(rings, i); ringPool.Release(r); }
            }
        }

        /// <summary>
        /// Explosive flask: explodes on landing for `blastDamage` in `blastRadius`. With cloudDamage
        /// above 0 it also leaves a lingering cloud (the evolution).
        /// </summary>
        public void ThrowExplosive(WeaponDef def, Vector2 from, Vector2 to, float travel, float blastRadius, float blastDamage,
            float cloudRadius, float cloudLife, float cloudTick, float cloudDamage)
        {
            var f = flaskPool.Get();
            f.From = from; f.To = to; f.T = 0f; f.Duration = Mathf.Max(0.05f, travel);
            f.BaseSize = def.projectileSize;
            f.Explosive = true; f.BlastRadius = blastRadius; f.BlastDamage = blastDamage; f.BlastColor = def.projectileColor;
            f.CloudRadius = cloudRadius; f.CloudLife = cloudLife; f.CloudTick = cloudTick; f.CloudDamage = cloudDamage;
            f.CloudSlow = 0f; f.CloudFreeze = 0f; f.CloudColor = def.areaColor;
            f.Look = PowerLooks.Area.None;
            if (f.Glow != null) { PowerArt.Undress(f.Sr, f.Glow); f.Glow = null; }
            f.Sr.sprite = ShapeLibrary.Get(def.projectileShape);
            f.Sr.color = def.projectileColor;
            f.Sr.transform.position = from;
            flasks.Add(f);
        }

        void Explode(Flask f)
        {
            enemiesHit.Clear();
            RunContext.Enemies.Query(f.To, f.BlastRadius, enemiesHit);
            for (int k = 0; k < enemiesHit.Count; k++)
            {
                var e = enemiesHit[k];
                e.TakeDamage(new DamageInfo { amount = f.BlastDamage, knockbackDir = e.Pos - f.To, knockback = 0.4f });
            }
            BlastEffect(f.To, f.BlastRadius, f.BlastColor);
            RunContext.CameraRig?.Shake(0.08f, 0.05f);
            if (f.CloudDamage > 0f && f.CloudLife > 0f)
                SpawnCloud(f.To, f.CloudRadius, f.CloudLife, f.CloudTick, f.CloudDamage, f.CloudColor);
        }

        readonly List<Enemy> enemiesHit = new List<Enemy>(64);

        void ClusterBlast(Vector2 pos, float radius, float damage, Color color)
        {
            RunContext.Enemies.Query(pos, radius, enemiesHit);
            for (int k = 0; k < enemiesHit.Count; k++)
                enemiesHit[k].TakeDamage(new DamageInfo { amount = damage, knockbackDir = enemiesHit[k].Pos - pos, knockback = 0.2f });
            if (PowerArt.On) PowerLooks.Gas(pos, radius, true, true); else BlastEffect(pos, radius, color);
        }

        public void Prewarm(int boltCount, int cloudCount)
        {
            boltPool.Prewarm(boltCount);
            cloudPool.Prewarm(cloudCount);
            flaskPool.Prewarm(8);
            missilePool.Prewarm(4);
        }

        public void FireMissile(WeaponDef def, Vector2 from, Enemy target, float speed, float lockRange,
            float blastRadius, float blastDamage, int fragments, float fragmentDamage, float fragmentRange,
            float clusterRadius, float clusterDamage,
            float puddleRadius = 0f, float puddleLife = 0f, float puddleTick = 0.5f, float puddleDamage = 0f)
        {
            var m = missilePool.Get();
            m.PuddleRadius = puddleRadius; m.PuddleLife = puddleLife; m.PuddleTick = puddleTick; m.PuddleDamage = puddleDamage;
            m.Def = def; m.Target = target; m.Pos = from;
            m.Dir = target != null && (target.Pos - from).sqrMagnitude > 0.0001f ? (target.Pos - from).normalized : Vector2.up;
            m.Speed = Mathf.Max(1f, speed); m.LockRange = lockRange; m.RangeLeft = lockRange * 1.5f;
            m.BlastRadius = blastRadius; m.BlastDamage = blastDamage;
            m.Fragments = fragments; m.FragmentDamage = fragmentDamage; m.FragmentRange = fragmentRange;
            m.ClusterRadius = clusterRadius; m.ClusterDamage = clusterDamage;
            m.Sr.sprite = ShapeLibrary.Get(def.projectileShape);
            m.Sr.color = def.projectileColor;
            m.Sr.transform.localScale = new Vector3(def.projectileSize * 0.7f, def.projectileSize * 1.4f, 1f);
            m.Sr.transform.position = from;
            m.Evo = PowerLooks.Evolved(def);
            if (PowerArt.On) { if (m.Glow == null) m.Glow = PowerArt.Dress(m.Sr); else PowerArt.Redress(m.Sr, m.Glow); }
            else if (m.Glow != null) { PowerArt.Undress(m.Sr, m.Glow); m.Glow = null; }
            missiles.Add(m);
        }

        void UpdateMissiles(float dt)
        {
            var enemies = RunContext.Enemies;
            for (int i = missiles.Count - 1; i >= 0; i--)
            {
                var m = missiles[i];
                // Lost the target: pick the nearest one around the missile, or keep flying straight.
                if (m.Target == null || !m.Target.Alive) m.Target = enemies.GetNearest(m.Pos, m.LockRange * 0.75f);
                if (m.Target != null)
                {
                    Vector2 want = m.Target.Pos - m.Pos;
                    if (want.sqrMagnitude > 0.0001f)
                    {
                        float cur = Mathf.Atan2(m.Dir.y, m.Dir.x) * Mathf.Rad2Deg;
                        float tgt = Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg;
                        float a = Mathf.MoveTowardsAngle(cur, tgt, MissileTurnDegPerSec * dt) * Mathf.Deg2Rad;
                        m.Dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    }
                }
                float step = m.Speed * dt;
                m.Pos += m.Dir * step;
                m.RangeLeft -= step;
                var t = m.Sr.transform;
                if (m.Glow != null)
                {
                    Vector2 vis = m.Pos + new Vector2(0f, PowerArt.Lift);
                    t.position = vis; t.rotation = Quaternion.identity; t.localScale = Vector3.one;
                    PowerLooks.Missile(m.Sr, m.Glow, m.Evo, vis, m.Dir, m.Speed, dt);
                }
                else
                {
                    t.position = m.Pos;
                    t.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(m.Dir.y, m.Dir.x) * Mathf.Rad2Deg - 90f);
                }

                enemies.Query(m.Pos, MissileHitRadius, hits);
                if (hits.Count > 0 || m.RangeLeft <= 0f)
                {
                    Detonate(m);
                    RemoveAt(missiles, i);
                    missilePool.Release(m);
                }
            }
        }

        void Detonate(Missile m)
        {
            RunContext.Enemies.Query(m.Pos, m.BlastRadius, enemiesHit);
            for (int k = 0; k < enemiesHit.Count; k++)
            {
                var e = enemiesHit[k];
                e.TakeDamage(new DamageInfo { amount = m.BlastDamage, knockbackDir = e.Pos - m.Pos, knockback = 0.4f });
            }
            if (m.Glow != null) PowerLooks.Gas(m.Pos, m.BlastRadius, m.Evo, false); else BlastEffect(m.Pos, m.BlastRadius, m.Def.projectileColor);
            RunContext.CameraRig?.Shake(0.08f, 0.05f);

            // Fragments burst out in a full circle (random start angle) and pierce everything on their path.
            if (m.Fragments <= 0 || m.FragmentRange <= 0f) return;
            float start = Random.Range(0f, 360f);
            float life = m.FragmentRange / FragmentSpeed;
            for (int k = 0; k < m.Fragments; k++)
            {
                float a = (start + 360f * k / m.Fragments) * Mathf.Deg2Rad;
                FireBolt(m.Def, m.Pos, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), m.FragmentDamage, FragmentSpeed, life, 999, 0.22f);
                var b = bolts[bolts.Count - 1];
                b.EndBlastRadius = m.ClusterRadius; b.EndBlastDamage = m.ClusterDamage; b.EndBlastColor = m.Def.projectileColor;
                b.EndCloudRadius = m.PuddleRadius; b.EndCloudLife = m.PuddleLife; b.EndCloudTick = m.PuddleTick;
                b.EndCloudDamage = m.PuddleDamage; b.EndCloudColor = m.Def.areaColor;
                b.EndCloudLook = m.Glow != null ? PowerLooks.Area.Spore : PowerLooks.Area.None;
            }
        }

        public void FireBolt(WeaponDef def, Vector2 from, Vector2 dir, float damage, float speed, float life, int pierce, float size)
        {
            var b = boltPool.Get();
            b.Pos = from; b.Dir = dir; b.Damage = damage; b.Speed = speed; b.Life = life;
            b.PierceLeft = pierce; b.Radius = size * 0.5f;
            b.EndBlastRadius = 0f; b.EndBlastDamage = 0f;
            b.EndCloudRadius = 0f; b.EndCloudLife = 0f; b.EndCloudDamage = 0f;
            b.Hit.Clear();
            b.Sr.sprite = ShapeLibrary.Get(def.projectileShape);
            b.Sr.color = def.projectileColor;
            var t = b.Sr.transform;
            t.position = from;
            t.localScale = new Vector3(size * 0.7f, size * 1.3f, 1f); // a slim thorn
            t.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            b.Look = PowerLooks.BoltLook(def);
            b.EndCloudLook = PowerLooks.Area.None;
            if (b.Look != PowerLooks.Bolt.None)
            {
                if (b.Glow == null) b.Glow = PowerArt.Dress(b.Sr); else PowerArt.Redress(b.Sr, b.Glow);
                t.localScale = Vector3.one; t.rotation = Quaternion.identity; t.position = from + new Vector2(0f, PowerArt.Lift);
                PowerLooks.BoltStart(b.Sr, b.Glow, b.Look, dir);
            }
            else if (b.Glow != null) { PowerArt.Undress(b.Sr, b.Glow); b.Glow = null; }
            bolts.Add(b);
        }

        public void ThrowFlask(WeaponDef def, Vector2 from, Vector2 to, float travel, float radius, float life, float tick, float damage,
            float slow = 0f, float freeze = 0f)
        {
            var f = flaskPool.Get();
            f.From = from; f.To = to; f.T = 0f; f.Duration = Mathf.Max(0.05f, travel);
            f.BaseSize = def.projectileSize;
            f.CloudRadius = radius; f.CloudLife = life; f.CloudTick = tick; f.CloudDamage = damage;
            f.CloudSlow = slow; f.CloudFreeze = freeze;
            f.Explosive = false;
            f.CloudColor = def.areaColor;
            f.Sr.sprite = ShapeLibrary.Get(def.projectileShape);
            f.Sr.color = def.projectileColor;
            f.Sr.transform.position = from;
            f.Elapsed = 0f;
            f.Look = !PowerArt.On ? PowerLooks.Area.None : def.id == "rimefrost_vial" ? PowerLooks.Area.Rime : def.id == "frostdew_vial" ? PowerLooks.Area.Frost : PowerLooks.Area.None;
            if (f.Look != PowerLooks.Area.None) { if (f.Glow == null) f.Glow = PowerArt.Dress(f.Sr); else PowerArt.Redress(f.Sr, f.Glow); }
            else if (f.Glow != null) { PowerArt.Undress(f.Sr, f.Glow); f.Glow = null; }
            flasks.Add(f);
        }

        public void SpawnCloud(Vector2 pos, float radius, float life, float tick, float damage, Color color, float slow = 0f, float freeze = 0f,
            PowerLooks.Area look = PowerLooks.Area.None, Vector2 heading = default)
        {
            var c = cloudPool.Get();
            c.Look = PowerArt.On ? look : PowerLooks.Area.None;
            if (c.Look != PowerLooks.Area.None)
            {
                if (c.Glow == null) c.Glow = PowerArt.Dress(c.Sr); else PowerArt.Redress(c.Sr, c.Glow);
                bool stands = c.Look == PowerLooks.Area.Spore || c.Look == PowerLooks.Area.Stakes;
                c.Sr.sortingOrder = stands ? Sorting.Enemies : Sorting.Ground; c.Glow.sortingOrder = c.Sr.sortingOrder + 1;
                c.Sr.spriteSortPoint = stands ? SpriteSortPoint.Pivot : SpriteSortPoint.Center;
                if (c.Look == PowerLooks.Area.Stakes) PowerLooks.AreaHeading(ref c.Extra, heading);
                PowerLooks.AreaHide(c.Extra, true);
            }
            else if (c.Glow != null) { PowerArt.Undress(c.Sr, c.Glow); c.Glow = null; c.Sr.sortingOrder = Sorting.Ground; c.Sr.spriteSortPoint = SpriteSortPoint.Center; PowerLooks.AreaHide(c.Extra, false); }
            c.Pos = pos; c.Radius = radius; c.Life = c.MaxLife = life; c.TickInterval = Mathf.Max(0.05f, tick);
            c.TickTimer = 0f; c.Damage = damage; c.Color = color; c.Slow = slow;
            if (freeze > 0f)
            {
                RunContext.Enemies.Query(pos, radius, hits);
                foreach (var e in hits) e.Freeze(freeze);
            }
            if (c.Look == PowerLooks.Area.None)
            {
                c.Sr.color = color;
                c.Sr.transform.position = pos;
                c.Sr.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            }
            else PowerLooks.AreaDraw(c.Sr, c.Glow, ref c.Extra, c.Look, pos, radius, 0f, life, 0f);
            clouds.Add(c);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || RunContext.Enemies == null) return;
            UpdateBolts(dt);
            UpdateMissiles(dt);
            UpdateFlasks(dt);
            UpdateClouds(dt);
            UpdateRings(dt);
            UpdateShots(dt);
            UpdateHazards(dt);
        }

        void UpdateBolts(float dt)
        {
            var enemies = RunContext.Enemies;
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var b = bolts[i];
                b.Life -= dt;
                b.Pos += b.Dir * (b.Speed * dt);
                bool art = b.Look != PowerLooks.Bolt.None;
                Vector2 vis = art ? b.Pos + new Vector2(0f, PowerArt.Lift) : b.Pos;
                b.Sr.transform.position = vis;
                if (art) PowerLooks.BoltFly(b.Look, vis, b.Dir, b.Speed, dt);
                bool done = b.Life <= 0f;
                if (done && b.EndBlastRadius > 0f) ClusterBlast(b.Pos, b.EndBlastRadius, b.EndBlastDamage, b.EndBlastColor);
                if (done && b.EndCloudRadius > 0f && b.EndCloudLife > 0f && b.EndCloudDamage > 0f)
                    SpawnCloud(b.Pos, b.EndCloudRadius, b.EndCloudLife, b.EndCloudTick, b.EndCloudDamage, b.EndCloudColor, look: b.EndCloudLook);
                if (!done)
                {
                    enemies.Query(b.Pos, b.Radius, hits);
                    foreach (var e in hits)
                    {
                        if (b.Hit.Contains(e)) continue;
                        b.Hit.Add(e);
                        e.TakeDamage(new DamageInfo { amount = b.Damage, knockbackDir = b.Dir });
                        bool last = --b.PierceLeft < 0;
                        if (art) PowerLooks.BoltHit(b.Look, vis, b.Dir, b.Speed, last);
                        if (last) { done = true; break; }
                    }
                }
                if (done) { RemoveAt(bolts, i); boltPool.Release(b); }
            }
        }

        void UpdateFlasks(float dt)
        {
            for (int i = flasks.Count - 1; i >= 0; i--)
            {
                var f = flasks[i];
                f.T += dt / f.Duration;
                float t = Mathf.Clamp01(f.T);
                Vector2 p = Vector2.Lerp(f.From, f.To, t);
                float arc = Mathf.Sin(t * Mathf.PI);
                f.Sr.transform.position = p + Vector2.up * (arc * 0.6f);
                if (f.Look != PowerLooks.Area.None)
                {
                    // drawn from her lantern height down to the floor, spinning end over end
                    f.Elapsed += dt;
                    Vector2 vis = p + Vector2.up * (arc * 0.6f + (1f - t) * 0.63f);
                    f.Sr.transform.position = vis; f.Sr.transform.localScale = Vector3.one;
                    PowerLooks.Vial(f.Sr, f.Glow, f.Look == PowerLooks.Area.Rime, vis, f.Elapsed, dt);
                }
                else
                {
                    float s = f.BaseSize * (1f + arc * 0.5f);
                    f.Sr.transform.localScale = new Vector3(s, s, 1f);
                }
                if (f.T >= 1f)
                {
                    if (f.Explosive) Explode(f);
                    else
                    {
                        if (f.Look != PowerLooks.Area.None) PowerLooks.VialLand(f.To, f.Look == PowerLooks.Area.Rime);
                        SpawnCloud(f.To, f.CloudRadius, f.CloudLife, f.CloudTick, f.CloudDamage, f.CloudColor, f.CloudSlow, f.CloudFreeze, f.Look);
                    }
                    RemoveAt(flasks, i);
                    flaskPool.Release(f);
                }
            }
        }

        void UpdateClouds(float dt)
        {
            var enemies = RunContext.Enemies;
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                var c = clouds[i];
                c.Life -= dt;
                c.TickTimer -= dt;
                if (c.TickTimer <= 0f)
                {
                    c.TickTimer += c.TickInterval;
                    enemies.Query(c.Pos, c.Radius, hits);
                    for (int k = 0; k < hits.Count; k++)
                    {
                        var e = hits[k];
                        if (c.Slow > 0f) e.ApplySlow(c.Slow, 0.6f); // refreshed each tick, strongest wins
                        e.TakeDamage(new DamageInfo { amount = c.Damage });
                    }
                }
                // Fade in over 0.15 s and out over the last 0.4 s.
                float age = c.MaxLife - c.Life;
                if (c.Look != PowerLooks.Area.None) PowerLooks.AreaDraw(c.Sr, c.Glow, ref c.Extra, c.Look, c.Pos, c.Radius, age, c.MaxLife, dt);
                else
                {
                    float a = c.Color.a * Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01(c.Life / 0.4f);
                    var col = c.Color; col.a = a; c.Sr.color = col;
                }
                if (c.Life <= 0f) { PowerLooks.AreaHide(c.Extra, false); RemoveAt(clouds, i); cloudPool.Release(c); }
            }
        }

        static void RemoveAt<T>(List<T> list, int i)
        {
            int last = list.Count - 1;
            list[i] = list[last];
            list.RemoveAt(last);
        }
    }
}
