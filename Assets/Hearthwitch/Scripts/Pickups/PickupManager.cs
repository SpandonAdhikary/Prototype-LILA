using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// XP gems, ingredients and honey jars. Inside the magnet radius a pickup flies to the witch,
    /// accelerating from 4 to 12 u/s, and is collected within 0.3 u. Pickups never expire.
    /// Past the gem cap (500), the oldest uncollected gem disappears (no merging, no auto-attract).
    /// </summary>
    public class PickupManager : MonoBehaviour
    {
        public class Pickup
        {
            public PickupType Type;
            public int Value;
            public SpriteRenderer Sr;
            public bool Attracted;
            public float Speed;
            public Vector2 Pos;
            // CoreLooks: the baked sprite's light, which clip, and the drop hop (px above the floor)
            public SpriteRenderer Glow;
            public PowerArt.FxClip Clip;
            public float Z, Vz;
        }

        static readonly Color GemColor = new Color32(0x4F, 0xA3, 0xFF, 0xFF);

        readonly List<Pickup> active = new List<Pickup>(512);
        readonly List<Pickup> gems = new List<Pickup>(320); // spawn order, oldest first
        readonly Dictionary<PickupType, Pool<Pickup>> pools = new Dictionary<PickupType, Pool<Pickup>>();
        Transform root;

        public int GemCount => gems.Count;

        void Awake()
        {
            root = new GameObject("Pickups").transform;
            GameEvents.OnEnemyKilled += DropFor;
        }

        void OnDestroy() => GameEvents.OnEnemyKilled -= DropFor;

        Pool<Pickup> GetPool(PickupType type)
        {
            if (pools.TryGetValue(type, out var p)) return p;
            p = new Pool<Pickup>(
                () =>
                {
                    Look(type, out var shape, out var color, out var size);
                    return new Pickup { Type = type, Sr = ShapeLibrary.MakeSprite(type.ToString(), shape, color, size, Sorting.Pickups, root) };
                },
                k => k.Sr.gameObject.SetActive(true),
                k => k.Sr.gameObject.SetActive(false));
            pools[type] = p;
            return p;
        }

        public void Prewarm(int gemCount) => GetPool(PickupType.Gem).Prewarm(gemCount);

        static void Look(PickupType t, out ShapeType shape, out Color color, out float size)
        {
            switch (t)
            {
                case PickupType.Herb: shape = ShapeType.Circle; color = UIKit.HerbColor; size = 0.3f; return;
                case PickupType.Mushroom: shape = ShapeType.Circle; color = UIKit.MushroomColor; size = 0.3f; return;
                case PickupType.Crystal: shape = ShapeType.Diamond; color = UIKit.CrystalColor; size = 0.3f; return;
                case PickupType.Honey: shape = ShapeType.Square; color = UIKit.Gold; size = 0.35f; return;
                default: shape = ShapeType.Diamond; color = GemColor; size = 0.25f; return;
            }
        }

        static float GemSize(int value) => value >= 5 ? 0.5f : value >= 2 ? 0.35f : 0.25f;

        /// <summary>XP gem plus ingredient and honey rolls (ingredient chances scale with Foraging).</summary>
        void DropFor(EnemyDef def, Vector2 pos)
        {
            if (def.xpValue > 0) SpawnGem(pos, def.xpValue);
            float forage = RunContext.Stats != null ? RunContext.Stats.Get(StatType.Foraging) : 1f;
            if (Random.value < def.herbChance * forage) Spawn(PickupType.Herb, pos + Jitter(), 1);
            if (Random.value < def.mushroomChance * forage) Spawn(PickupType.Mushroom, pos + Jitter(), 1);
            if (Random.value < def.crystalChance * forage) Spawn(PickupType.Crystal, pos + Jitter(), 1);
            if (Random.value < def.honeyChance) Spawn(PickupType.Honey, pos + Jitter(), 1);
        }

        static Vector2 Jitter() => Random.insideUnitCircle * 0.3f;

        public void SpawnGem(Vector2 pos, int value)
        {
            if (gems.Count >= RunContext.Cfg.maxGems) RemoveOldestGem();
            var g = Spawn(PickupType.Gem, pos, value);
            gems.Add(g);
        }

        public Pickup Spawn(PickupType type, Vector2 pos, int value)
        {
            var k = GetPool(type).Get();
            k.Value = value; k.Attracted = false; k.Speed = 0f; k.Pos = pos;
            k.Sr.transform.position = pos;
            if (CoreLooks.On)
            {
                if (k.Glow == null) k.Glow = PowerArt.Dress(k.Sr); else PowerArt.Redress(k.Sr, k.Glow);
                k.Sr.sortingOrder = Sorting.Pickups; k.Glow.sortingOrder = Sorting.Pickups + 1;
                k.Clip = CoreLooks.PickupClip(type, value);
                k.Z = 0f; k.Vz = 50f; // dropped with a little hop
            }
            else if (type == PickupType.Gem) SetGemSize(k);
            active.Add(k);
            return k;
        }

        static void SetGemSize(Pickup g)
        {
            float s = GemSize(g.Value);
            g.Sr.transform.localScale = new Vector3(s * 0.8f, s, 1f);
        }

        /// <summary>
        /// Over the gem cap, the oldest gem that isn't already flying to the witch disappears and its XP
        /// is lost. (Merging built jackpot gems; auto-attracting was disabled after playtests.)
        /// </summary>
        void RemoveOldestGem()
        {
            foreach (var g in gems)
            {
                if (g.Attracted) continue;
                Remove(g);
                return;
            }
        }

        void Remove(Pickup k)
        {
            active.Remove(k);
            if (k.Type == PickupType.Gem) gems.Remove(k);
            GetPool(k.Type).Release(k);
        }

        /// <summary>Pulls every pickup on the field to the witch (boss death).</summary>
        public void AttractAll()
        {
            foreach (var k in active) if (!k.Attracted) { k.Attracted = true; k.Speed = RunContext.Cfg.pickupStartSpeed; }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || RunContext.Player == null) return;
            var cfg = RunContext.Cfg;
            Vector2 player = RunContext.Player.Position;
            float magnet = RunContext.Stats.Get(StatType.Magnet);
            float magnet2 = magnet * magnet;
            float collect2 = cfg.collectRadius * cfg.collectRadius;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (i >= active.Count) continue;
                var k = active[i];
                Vector2 to = player - k.Pos;
                float d2 = to.sqrMagnitude;
                if (!k.Attracted && d2 <= magnet2) { k.Attracted = true; k.Speed = cfg.pickupStartSpeed; }
                if (!k.Attracted) continue;
                if (d2 <= collect2) { Collect(k); continue; }
                k.Speed = Mathf.Min(cfg.pickupMaxSpeed, k.Speed + cfg.pickupAccel * dt);
                float step = k.Speed * dt;
                float dist = Mathf.Sqrt(d2);
                k.Pos += to / dist * Mathf.Min(step, dist);
                k.Sr.transform.position = k.Pos;
            }
            if (CoreLooks.On) DrawArt(dt);
        }

        /// <summary>The baked pickups: the drop hop (gravity 500 px/s^2, bounce 0.35), the bob, the glint.</summary>
        void DrawArt(float dt)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var k = active[i];
                if (k.Glow == null) continue;
                if (k.Vz != 0f || k.Z > 0f)
                {
                    k.Vz -= 500f * dt; k.Z += k.Vz * dt;
                    if (k.Z <= 0f) { k.Z = 0f; k.Vz = -k.Vz * 0.35f; if (k.Vz < 12f) k.Vz = 0f; }
                }
                CoreLooks.Pickup(k.Sr, k.Glow, k.Clip, k.Type == PickupType.Gem, k.Pos, k.Z);
            }
        }

        void Collect(Pickup k)
        {
            var type = k.Type;
            int value = k.Value;
            Remove(k);
            switch (type)
            {
                case PickupType.Gem: RunContext.XP.Add(value); break;
                case PickupType.Honey: RunContext.Health.Heal(RunContext.Cfg.honeyHeal); break;
                default: RunContext.Run.AddIngredient(type, value); break;
            }
            GameEvents.PickupCollected(type, value);
        }
    }
}
