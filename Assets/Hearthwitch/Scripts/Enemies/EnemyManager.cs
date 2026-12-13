using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Registry of live enemies. Rebuilds a 1 u spatial hash each frame, steers each enemy at the witch,
    /// separates neighbours, relocates stragglers and checks contact damage by distance (no physics).
    /// </summary>
    public class EnemyManager : MonoBehaviour
    {
        public readonly List<Enemy> Active = new List<Enemy>(256);
        public int AliveCount => Active.Count;
        public Enemy Boss { get; private set; }

        readonly Dictionary<EnemyDef, Pool<Enemy>> pools = new Dictionary<EnemyDef, Pool<Enemy>>();
        readonly Dictionary<int, List<Enemy>> grid = new Dictionary<int, List<Enemy>>(512);
        readonly List<int> usedCells = new List<int>(512);
        readonly Stack<List<Enemy>> spareLists = new Stack<List<Enemy>>();
        Transform root;
        float maxRadius = 0.5f;

        const float CellSize = 1f;
        static readonly Color FrozenTint = new Color32(0xB8, 0xE8, 0xFF, 0xFF);

        void Awake() => root = new GameObject("Enemies").transform;

        public void Prewarm(EnemyDef def, int count) => GetPool(def).Prewarm(count);

        Pool<Enemy> GetPool(EnemyDef def)
        {
            if (pools.TryGetValue(def, out var p)) return p;
            p = new Pool<Enemy>(
                () =>
                {
                    var sr = ShapeLibrary.MakeSprite(def.id, def.shape, def.color, def.size, Sorting.Enemies, root);
                    sr.sprite = ShapeLibrary.GetOutlined(def.shape);
                    var e = new Enemy { Def = def, Go = sr.gameObject, Tr = sr.transform, Sr = sr };
                    EnemyArt.Setup(e);
                    return e;
                },
                e => e.Go.SetActive(true),
                e => e.Go.SetActive(false));
            pools[def] = p;
            if (def.behavior != EnemyBehavior.Boss) maxRadius = Mathf.Max(maxRadius, def.Radius);
            return p;
        }

        /// <summary>Spawns with HP and contact damage scaled by run minutes. The boss is not scaled.</summary>
        public Enemy Spawn(EnemyDef def, Vector2 pos, float minutes)
        {
            var cfg = RunContext.Cfg;
            var e = GetPool(def).Get();
            bool boss = def.behavior == EnemyBehavior.Boss;
            // Per-minute growth (not the boss), times the witch-level bonus above level 10 (everyone, boss too).
            int witchLevel = RunContext.XP != null ? RunContext.XP.Level : 1;
            float hpMul = (boss ? 1f : 1f + cfg.hpScalePerMinute * minutes) * cfg.LevelHpMultiplier(witchLevel);
            float dmgMul = boss ? 1f : 1f + cfg.damageScalePerMinute * minutes;
            e.MaxHp = e.Hp = def.maxHP * hpMul;
            e.ContactDamage = def.contactDamage * dmgMul;
            e.Speed = def.moveSpeed;
            e.Radius = def.Radius;
            e.Knock = Vector2.zero;
            e.Flash = 0f;
            e.SlowFactor = 1f; e.SlowTimer = 0f; e.FreezeTimer = 0f;
            e.ShotTimer = def.shotInterval * Random.Range(0.5f, 1f); // stagger the first shots
            e.Sr.color = e.Art != null ? SpriteFx.None : def.color;
            EnemyArt.OnSpawn(e);
            e.Alive = true;
            e.CustomMovement = boss;
            e.Pos = pos;
            e.Index = Active.Count;
            Active.Add(e);
            if (boss) Boss = e;
            return e;
        }

        /// <summary>Removes an enemy. With drops, it counts as a kill (XP, ingredients, kill counter).</summary>
        public void Kill(Enemy e, bool drops)
        {
            if (!e.Alive) return;
            e.Alive = false;
            Vector2 pos = e.Pos;
            RemoveActive(e);
            if (CoreLooks.On)
            {
                if (e == Boss) StagLooks.Death(e);
                else if (drops || (RunContext.Run != null && RunContext.Run.BossDefeated)) CoreLooks.Kill(e, drops); // its death cures the rest
            }
            bool wasBoss = e == Boss;
            if (wasBoss) Boss = null;
            GetPool(e.Def).Release(e);
            if (drops) GameEvents.EnemyKilled(e.Def, pos);
            if (wasBoss) GameEvents.BossDefeated();
        }

        void RemoveActive(Enemy e)
        {
            int i = e.Index, last = Active.Count - 1;
            if (i < 0 || i > last || Active[i] != e)
            {
                i = Active.IndexOf(e);
                if (i < 0) return;
            }
            Active[i] = Active[last];
            Active[i].Index = i;
            Active.RemoveAt(last);
            e.Index = -1;
        }

        /// <summary>Cures every remaining infected at once with no drops (boss death).</summary>
        public void CureAll()
        {
            for (int i = Active.Count - 1; i >= 0; i--) Kill(Active[i], false);
        }

        /// <summary>Cures every regular enemy (not the boss), with drops, when the boss arena forms.</summary>
        public void CureAllExceptBoss()
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var e = Active[i];
                if (e != Boss) Kill(e, true);
            }
        }

        /// <summary>Knocks enemies within 5 u away from a point (revive).</summary>
        public void PushAway(Vector2 center, float distance)
        {
            foreach (var e in Active)
            {
                if (e.CustomMovement) continue;
                Vector2 d = e.Pos - center;
                if (d.sqrMagnitude > 25f) continue;
                Vector2 dir = d.sqrMagnitude > 0.0001f ? d.normalized : Random.insideUnitCircle.normalized;
                e.Knock += dir * (distance / 0.05f) * (1f - e.Def.knockbackResist);
            }
        }

        // ---------- Queries. Call only when a weapon is ready to fire, never every frame. ----------

        /// <summary>Weapons only target enemies the player can see.</summary>
        static bool Targetable(Enemy e)
        {
            var rig = RunContext.CameraRig;
            return rig == null || rig.IsOnScreen(e.Pos);
        }

        public Enemy GetNearest(Vector2 pos, float range)
        {
            Enemy best = null;
            float bestD = range * range;
            foreach (var e in Active)
            {
                float d = (e.Pos - pos).sqrMagnitude;
                if (d <= bestD && Targetable(e)) { bestD = d; best = e; }
            }
            return best;
        }

        /// <summary>Fills results with up to `count` targetable enemies within range, nearest first.</summary>
        public void GetNearestN(Vector2 pos, float range, int count, List<Enemy> results)
        {
            results.Clear();
            if (count <= 0) return;
            float r2 = range * range;
            foreach (var e in Active)
            {
                float d = (e.Pos - pos).sqrMagnitude;
                if (d > r2 || !Targetable(e)) continue;
                // Keep the list sorted and at most `count` long (count is tiny, so insertion is cheap).
                int at = results.Count;
                while (at > 0 && (results[at - 1].Pos - pos).sqrMagnitude > d) at--;
                if (at >= count) continue;
                results.Insert(at, e);
                if (results.Count > count) results.RemoveAt(count);
            }
        }

        public Enemy GetRandom(Vector2 pos, float range)
        {
            Enemy pick = null;
            int seen = 0;
            float r2 = range * range;
            foreach (var e in Active)
            {
                if ((e.Pos - pos).sqrMagnitude > r2 || !Targetable(e)) continue;
                seen++;
                if (Random.Range(0, seen) == 0) pick = e; // reservoir sample: uniform over those in range
            }
            return pick;
        }

        /// <summary>Fills results with every enemy whose body overlaps the circle.</summary>
        public void Query(Vector2 pos, float radius, List<Enemy> results)
        {
            results.Clear();
            int reach = Mathf.CeilToInt((radius + maxRadius) / CellSize);
            int cx = Cell(pos.x), cy = Cell(pos.y);
            for (int y = cy - reach; y <= cy + reach; y++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                if (!grid.TryGetValue(Key(x, y), out var list)) continue;
                foreach (var e in list)
                {
                    float r = radius + e.Radius;
                    if (e.Alive && (e.Pos - pos).sqrMagnitude <= r * r) results.Add(e);
                }
            }
            if (Boss != null && Boss.Alive)
            {
                float r = radius + Boss.Radius;
                if ((Boss.Pos - pos).sqrMagnitude <= r * r) results.Add(Boss);
            }
        }

        static int Cell(float v) => Mathf.FloorToInt(v / CellSize);
        static int Key(int x, int y) => ((x + 32768) & 0xFFFF) | (((y + 32768) & 0xFFFF) << 16);

        void RebuildGrid()
        {
            foreach (var k in usedCells)
            {
                var l = grid[k];
                l.Clear();
                spareLists.Push(l);
                grid.Remove(k);
            }
            usedCells.Clear();
            foreach (var e in Active)
            {
                if (e.CustomMovement) continue; // the boss is checked separately
                Vector2 p = e.Pos;
                int k = Key(Cell(p.x), Cell(p.y));
                if (!grid.TryGetValue(k, out var list))
                {
                    list = spareLists.Count > 0 ? spareLists.Pop() : new List<Enemy>(8);
                    grid[k] = list;
                    usedCells.Add(k);
                }
                list.Add(e);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || RunContext.Player == null) return;
            RebuildGrid();

            var cfg = RunContext.Cfg;
            Vector2 player = RunContext.Player.Position;
            var health = RunContext.Health;
            bool canHurt = health != null && health.IsAlive;
            float relocate2 = cfg.relocateDistance * cfg.relocateDistance;
            float decay = Mathf.Exp(-dt / 0.05f);

            for (int i = 0; i < Active.Count; i++)
            {
                var e = Active[i];
                Vector2 pos = e.Pos;

                if (e.Art != null)
                {
                    // character art: EnemyArt sets sprite and colour (flash, frost) from these timers
                    if (e.Flash > 0f) e.Flash -= dt;
                    if (e.SlowTimer > 0f) e.SlowTimer -= dt;
                    if (e.FreezeTimer > 0f) e.FreezeTimer -= dt;
                }
                else
                {
                    if (e.Flash > 0f)
                    {
                        e.Flash -= dt;
                        if (e.Flash <= 0f) e.Sr.color = e.Def.color;
                    }
                    if (e.SlowTimer > 0f) e.SlowTimer -= dt;
                    if (e.FreezeTimer > 0f)
                    {
                        e.FreezeTimer -= dt;
                        // Frozen enemies are tinted icy blue; the tint clears when the freeze ends.
                        if (e.Flash <= 0f) e.Sr.color = e.FreezeTimer > 0f ? Color.Lerp(e.Def.color, FrozenTint, 0.65f) : e.Def.color;
                    }
                }

                if (!e.CustomMovement)
                {
                    Vector2 toPlayer = player - pos;
                    float dist2 = toPlayer.sqrMagnitude;
                    if (dist2 > relocate2 && !RunContext.ArenaActive)
                    {
                        e.Pos = RunContext.Run.RandomRingPoint();
                        continue;
                    }
                    Vector2 move = dist2 > 0.0001f ? toPlayer / Mathf.Sqrt(dist2) * (e.Speed * e.MoveFactor) : Vector2.zero;
                    if (e.Def.behavior == EnemyBehavior.Ranged)
                    {
                        // Spitter: approach to preferredRange, stop, and fire a spore every shotInterval.
                        float range = e.Def.preferredRange;
                        if (dist2 <= range * range) move = Vector2.zero;
                        if (e.FreezeTimer <= 0f)
                        {
                            e.ShotTimer -= dt;
                            if (e.ShotTimer <= 0f && dist2 <= (range + 1f) * (range + 1f))
                            {
                                e.ShotTimer = e.Def.shotInterval;
                                RunContext.Combat?.FireEnemyShot(pos, toPlayer, e.Def.shotSpeed, e.Def.shotDamage, e.Def.shotLife);
                            }
                        }
                    }
                    // Separation resolves half the overlap each frame (position push, capped to avoid jitter).
                    Vector2 sep = Vector2.ClampMagnitude(Separation(e, pos) * 0.5f, 0.12f);
                    if (e.Art != null) EnemyArt.Tick(e, move, toPlayer, dt);
                    pos += move * dt + e.Knock * dt + sep;
                    e.Knock *= decay;
                    if (RunContext.ArenaActive) pos = RunContext.ClampToArena(pos, e.Radius);
                    e.Pos = pos;
                }

                // Contact damage by distance. The witch's invulnerability frames limit the rate.
                if (canHurt)
                {
                    float reach = e.Radius + cfg.witchHitRadius;
                    if ((player - pos).sqrMagnitude < reach * reach) health.TakeDamage(e.ContactDamage);
                }
            }
        }

        Vector2 Separation(Enemy e, Vector2 pos)
        {
            Vector2 push = Vector2.zero;
            float gap = RunContext.Cfg != null ? RunContext.Cfg.enemyMinGap : 0f;
            int cx = Cell(pos.x), cy = Cell(pos.y);
            for (int y = cy - 1; y <= cy + 1; y++)
            for (int x = cx - 1; x <= cx + 1; x++)
            {
                if (!grid.TryGetValue(Key(x, y), out var list)) continue;
                foreach (var o in list)
                {
                    if (o == e) continue;
                    Vector2 d = pos - o.Pos;
                    // Bodies plus a minimum gap, so there are lanes between enemies.
                    float min = e.Radius + o.Radius + gap;
                    float m2 = d.sqrMagnitude;
                    if (m2 >= min * min) continue;
                    if (m2 < 0.000001f) { push += Random.insideUnitCircle * 0.05f; continue; }
                    float m = Mathf.Sqrt(m2);
                    push += d / m * (min - m); // overlap distance, in u
                }
            }
            return push;
        }
    }
}
