using System.Collections.Generic;
using UnityEngine;
using static Hearthwitch.PowerArt;

namespace Hearthwitch
{
    /// <summary>
    /// The core loop's feel, drawn as the art engine draws it (world.js Run, fx.js): hit sparks, the kill burn, ichor
    /// drips and stains, gems and pickups, the Spitter's spore, her light pool, healing and level-up.
    /// Visual only: hits, kills, pickups and XP still happen exactly as before. Toggle: BalanceConfig.useCoreFx.
    /// </summary>
    public static class CoreLooks
    {
        public static bool On => RunContext.Cfg != null && RunContext.Cfg.useCoreFx;

        const string Sheet = "fx_core";
        public static readonly Color Ichor = new Color32(0x11, 0x0D, 0x12, 0xFF), IchorHi = new Color32(0x3A, 0x1A, 0x40, 0xFF);
        public static readonly Color Vio = new Color32(0x82, 0x00, 0x9C, 0xFF), VioCore = new Color32(0xD4, 0x5C, 0xFF, 0xFF);
        static readonly Color Bone = new Color32(0xB8, 0xAE, 0x96, 0xFF), BoneTip = new Color32(0xE8, 0xE0, 0xC8, 0xFF);
        static readonly Color[] Ash = { new Color32(0x2e, 0x2b, 0x30, 0xFF), new Color32(0x4a, 0x45, 0x4b, 0xFF), new Color32(0x6b, 0x64, 0x68, 0xFF) };
        static readonly Color SmokeCol = new Color32(0x2a, 0x22, 0x30, 0xFF);
        static readonly Color[] Rot = { new Color32(0x1c, 0x1a, 0x16, 0xFF), new Color32(0x3a, 0x34, 0x2a, 0xFF), new Color32(0x5e, 0x55, 0x44, 0xFF) };
        static readonly Color[] Blight = { new Color32(0x4A, 0x0A, 0x5A, 0xFF), new Color32(0x82, 0x00, 0x9C, 0xFF), new Color32(0xB0, 0x40, 0xE0, 0xFF) };
        static FxClip C(string name) => Clip(Sheet, name);
        static Vector2 Px2(float x, float yDown) => new Vector2(x, -yDown) * PxU;

        // ------------------------------------------------------------------ hit sparks (Run.hitSpark)
        static int hitFrame = -1, hitsThisFrame;
        const int MaxHitsPerFrame = 6;

        /// <summary>Where a hit lands on an enemy: mid-body, on the side it came from.</summary>
        public static Vector2 HitPoint(Enemy e, Vector2 dir)
        {
            float h = BodyHeight(e);
            Vector2 d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            return e.Pos + new Vector2(0f, h * 0.5f) - d * (e.Radius * 0.6f);
        }

        static float BodyHeight(Enemy e)
        {
            var s = e.Sr != null ? e.Sr.sprite : null;
            if (e.Art != null && s != null) return Mathf.Max(0.2f, (s.rect.height - s.pivot.y) / s.pixelsPerUnit);
            return e.Radius * 2f;
        }

        /// <summary>A hit: the lopsided cross round a white diamond, sparks, ichor torn out, a short light.</summary>
        public static void Hit(Enemy e, Vector2 dir)
        {
            if (Time.frameCount != hitFrame) { hitFrame = Time.frameCount; hitsThisFrame = 0; }
            if (++hitsThisFrame > MaxHitsPerFrame) return;
            Vector2 at = HitPoint(e, dir), d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            FxShots.Get().Play(C("hit"), Dir(d, 16), at, 1f, Sorting.Projectiles + 3);
            float a = Mathf.Atan2(d.y, d.x), floor = (at.y - e.Pos.y) * 35f;
            for (int i = 0; i < 5; i++)
            {
                float b = a + R(-0.7f, 0.7f), v = R(110f, 240f);
                Ps.Spawn(Px.Spark, at, Mathf.Cos(b) * v, -Mathf.Sin(b) * v - 40f, R(0.18f, 0.36f), Color.white, 1f, floor + R(-2f, 4f));
            }
            for (int i = 0; i < 3; i++)
            {
                float b = a + R(-1f, 1f);
                Ps.Bit(Px.Drip, at, Mathf.Cos(b) * R(40f, 110f), -Mathf.Sin(b) * R(40f, 90f) - R(60f, 120f), 2f, Ichor, IchorHi, 1f, floor + R(-2f, 4f), stain: Chance(0.5f));
            }
            Ps.Light(at, 16f, Hearth[4], 0.32f, 0.14f);
        }

        // ------------------------------------------------------------------ the kill burn (Run.kill + drawBurn)
        class Burn
        {
            public SpriteRenderer Sr, GlowHit, GlowBody;
            public MaterialPropertyBlock Mpb;
            public Texture2D Keys;
            public readonly List<Vector3> Px = new List<Vector3>(512); // world x, y and key
            public readonly List<bool> Gone = new List<bool>(512);
            public float Age, Dur;
            public bool Big;
            public Vector2 Hit, Body;
        }

        const int MaxBurns = 40, KeySize = 64, BigKeySize = 256;
        static readonly List<Burn> burns = new List<Burn>(MaxBurns);
        static readonly Stack<Burn> freeBurns = new Stack<Burn>(), freeBig = new Stack<Burn>();
        static readonly Dictionary<Texture2D, Color32[]> texels = new Dictionary<Texture2D, Color32[]>();
        static Material burnMat;
        static Transform burnRoot;
        static readonly byte[] keyBytes = new byte[KeySize * KeySize], bigKeyBytes = new byte[BigKeySize * BigKeySize];
        static readonly int RectId = Shader.PropertyToID("_Rect"), FrontId = Shader.PropertyToID("_Front"), FrameId = Shader.PropertyToID("_Frame"),
            AgeId = Shader.PropertyToID("_Age"), KeyId = Shader.PropertyToID("_KeyTex"), KeySizeId = Shader.PropertyToID("_KeySize");

        static Material BurnMat
        {
            get
            {
                if (burnMat != null) return burnMat;
                var sh = Resources.Load<Shader>("Shaders/SpriteBurn");
                if (sh == null) return null;
                burnMat = new Material(sh) { name = "Burn" };
                burnMat.SetColor("_White", Color.white); burnMat.SetColor("_Flame", Hearth[5]); burnMat.SetColor("_GoldL", Hearth[4]);
                burnMat.SetColor("_Gold", Hearth[3]); burnMat.SetColor("_Ichor", Ichor); burnMat.SetColor("_Char", new Color32(0x2a, 0x1a, 0x1c, 0xFF));
                return burnMat;
            }
        }

        static Color32[] Texels(Texture2D tex)
        {
            if (tex == null || !tex.isReadable) return null;
            if (!texels.TryGetValue(tex, out var px)) texels[tex] = px = tex.GetPixels32();
            return px;
        }

        /// <summary>A kill: the body burns away from the wound, ichor and bone fly, a stain stays; Sporelings burst.</summary>
        public static void Kill(Enemy e, bool drops)
        {
            if (e.Def == null || e.Def.behavior == EnemyBehavior.Boss) return;
            Vector2 dir = e.LastHitDir, at = HitPoint(e, dir), pos = e.Pos;
            bool brute = e.Def.id == "rotbrute", spore = e.Def.id == "sporeling";
            float a = Mathf.Atan2(dir.y, dir.x), floor = (at.y - pos.y) * 35f;
            bool busy = Ps.Load > 0.7f;

            if (spore)
            {
                // a Sporeling bursts: rot and Blight chunks, violet vapour, a violet flash
                for (int i = 0; i < (busy ? 7 : 14); i++)
                {
                    float b = R(0f, Mathf.PI * 2f), v = R(30f, 110f);
                    var ramp = i % 3 != 0 ? Rot : Blight;
                    Ps.Bit(Px.Chunk, pos + Px2(0f, -5f), Mathf.Cos(b) * v, Mathf.Sin(b) * v * 0.7f - 30f, R(0.5f, 0.9f), ramp[Random.Range(0, ramp.Length)], ramp[ramp.Length - 1], R(0.9f, 1.8f), 5f + R(-3f, 5f), R(0f, 6.28f), R(-14f, 14f));
                }
                for (int i = 0; i < (busy ? 8 : 16); i++)
                {
                    float b = R(0f, Mathf.PI * 2f), v = R(20f, 70f);
                    Ps.Spawn(Px.Vapour, pos + Px2(0f, -5f), Mathf.Cos(b) * v, Mathf.Sin(b) * v * 0.6f, R(0.4f, 0.9f), Vio, 3f);
                }
                Ps.Light(pos + Px2(0f, -5f), 50f, Blight[1], 1f, 0.3f);
                RunContext.CameraRig?.Shake(0.08f, 0.04f);
            }

            StartBurn(e, at, pos);
            Ps.Light(at + Px2(0f, -6f), 32f, Hearth[4], 0.3f, 0.35f); // engine 0.45: the burn's own glows sit on top of it here
            // black ichor torn out of the body, thrown wide; bone shards
            int drips = busy ? (brute ? 10 : 4) : (brute ? 22 : 9);
            for (int i = 0; i < drips; i++)
            {
                float b = a + R(-1.4f, 1.4f);
                Ps.Bit(Px.Drip, at + Px2(R(-3f, 3f), R(-3f, 3f)), Mathf.Cos(b) * R(50f, 150f), -Mathf.Sin(b) * R(30f, 90f) - R(90f, 180f), 2f, Ichor, IchorHi, 1f, floor + R(-4f, 6f), stain: true);
            }
            for (int i = 0; i < (busy ? 2 : 5); i++)
            {
                float b = R(0f, Mathf.PI * 2f);
                Ps.Bit(Px.Shard, at, Mathf.Cos(b) * R(40f, 110f), -R(60f, 160f), R(0.8f, 1.4f), Bone, BoneTip, R(2f, 3.5f), floor + R(-3f, 4f), R(0f, 6.28f), R(-20f, 20f), 0.3f);
            }
            FxStains.Add(pos, brute ? 7f : 4f);
        }

        static void StartBurn(Enemy e, Vector2 hit, Vector2 pos)
        {
            if (e.Art != null) BurnSprite(e.Sr, hit, pos, 0.42f, false);
        }

        /// <summary>
        /// Burns a sprite away from the hit point. The horde reads its pixels (a readable sheet); a big body (the Stag,
        /// whose sheet stays unreadable) burns its whole rect by distance alone, and throws particles from a sparse sample.
        /// </summary>
        public static void BurnSprite(SpriteRenderer src, Vector2 hit, Vector2 pos, float dur, bool big)
        {
            var s = src != null ? src.sprite : null;
            if (s == null || BurnMat == null || (!big && burns.Count >= MaxBurns)) return;
            var px = Texels(s.texture);
            if (px == null && !big) return;
            var rect = s.textureRect;
            int size = big ? BigKeySize : KeySize;
            int rx = Mathf.RoundToInt(rect.x), ry = Mathf.RoundToInt(rect.y), w = Mathf.RoundToInt(rect.width), h = Mathf.RoundToInt(rect.height);
            if (w > size || h > size) return;

            var b = big ? (freeBig.Count > 0 ? freeBig.Pop() : NewBurn(BigKeySize)) : (freeBurns.Count > 0 ? freeBurns.Pop() : NewBurn(KeySize));
            b.Px.Clear(); b.Gone.Clear();
            int tw = s.texture.width;
            Vector2 pivot = s.pivot;
            float maxD = 1f;
            var bytes = big ? bigKeyBytes : keyBytes;
            for (int n = 0; n < bytes.Length; n++) bytes[n] = 255;
            for (int pass = 0; pass < 2; pass++)
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                    {
                        bool solid = px != null ? px[(ry + j) * tw + rx + i].a >= 8 : true;
                        if (!solid) continue;
                        var wp = pos + new Vector2(i + 0.5f - pivot.x, j + 0.5f - pivot.y) * PxU;
                        float dd = Mathf.Sqrt(Sq((wp.x - hit.x) * 35f) + Sq((wp.y - hit.y) * 35f * 0.8f));
                        if (pass == 0) { if (dd > maxD) maxD = dd; continue; }
                        float key = dd / maxD + 0.12f * (Random.value - 0.5f) + 0.08f * (Mathf.PerlinNoise(j * 0.4f, 2.3f) * 2f - 1f);
                        bytes[j * size + i] = (byte)Mathf.Clamp(Mathf.RoundToInt((key + 0.25f) / 1.5f * 255f), 0, 255);
                        // particles: every pixel of a horde body; a sparse sample inside a big body's ellipse
                        if (px == null)
                        {
                            float ex = (i + 0.5f) / w * 2f - 1f, ey = (j + 0.5f) / h * 2f - 1f;
                            if (ex * ex + ey * ey > 0.8f || Random.value > 0.05f) continue;
                        }
                        b.Px.Add(new Vector3(wp.x, wp.y, key)); b.Gone.Add(false);
                    }
            b.Keys.SetPixelData(bytes, 0); b.Keys.Apply(false, false);

            b.Sr.sprite = s;
            b.Sr.transform.position = pos;
            b.Sr.sortingOrder = src.sortingOrder;
            b.Sr.spriteSortPoint = src.spriteSortPoint;
            b.Sr.gameObject.SetActive(true);
            b.Sr.GetPropertyBlock(b.Mpb);
            b.Mpb.SetTexture(KeyId, b.Keys);
            b.Mpb.SetFloat(KeySizeId, size);
            b.Mpb.SetVector(RectId, new Vector4(rx, ry, w, h));
            b.Age = 0f; b.Dur = dur; b.Big = big; b.Hit = hit; b.Body = pos + Px2(0f, big ? -40f : -10f);
            Front(b);
            burns.Add(b);
            BurnRunner.Ensure();
        }

        static float Sq(float x) => x * x;

        /// <summary>The run's objects are gone (scene change): forget the pooled burns.</summary>
        internal static void Reset() { burns.Clear(); freeBurns.Clear(); freeBig.Clear(); burnRoot = null; }

        static Burn NewBurn(int size)
        {
            if (burnRoot == null) burnRoot = new GameObject("Burns").transform;
            var b = new Burn { Mpb = new MaterialPropertyBlock() };
            b.Sr = new GameObject("burn").AddComponent<SpriteRenderer>();
            b.Sr.transform.SetParent(burnRoot, false);
            b.Sr.sharedMaterial = BurnMat;
            b.Keys = new Texture2D(size, size, TextureFormat.R8, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            b.GlowHit = MakeGlow(b.Sr.transform.parent);
            b.GlowBody = MakeGlow(b.Sr.transform.parent);
            return b;
        }

        static SpriteRenderer MakeGlow(Transform parent)
        {
            var g = new GameObject("glow").AddComponent<SpriteRenderer>();
            g.transform.SetParent(parent, false);
            g.sharedMaterial = SpriteFx.Add;
            g.sprite = FxParticles.GlowSprite;
            g.sortingOrder = Sorting.Projectiles + 1;
            return g;
        }

        static float Front(Burn b)
        {
            float x = Mathf.Clamp01((b.Age - 0.05f) / b.Dur);
            float f = -0.05f + 1.12f * (-(Mathf.Cos(Mathf.PI * x) - 1f) * 0.5f);
            b.Mpb.SetFloat(FrontId, f);
            b.Mpb.SetFloat(FrameId, Mathf.Floor(b.Age * 30f));
            b.Mpb.SetFloat(AgeId, b.Age);
            b.Sr.SetPropertyBlock(b.Mpb);
            // the wound glows while it burns
            float k = f > -0.02f && f < 1.05f ? 1f - Mathf.SmoothStep(0f, 1f, (f - 0.9f) / 0.15f) : 0f;
            float gs = b.Big ? 3f : 1f;
            SetGlow(b.GlowHit, b.Hit, 30f * gs, Hearth[4], 0.26f * k);
            SetGlow(b.GlowBody, b.Body, 18f * gs, Hearth[5], 0.16f * k);
            return f;
        }

        static void SetGlow(SpriteRenderer g, Vector2 at, float rPx, Color c, float k)
        {
            g.gameObject.SetActive(k > 0.004f);
            c.a = k; g.color = c;
            g.transform.position = at;
            float s = rPx * 2f / 32f; g.transform.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>Advances every burn: pixels behind the front go, and some throw ash, embers, fire, smoke or ichor.</summary>
        internal static void TickBurns(float dt)
        {
            bool busy = Ps.Load > 0.7f;
            for (int n = burns.Count - 1; n >= 0; n--)
            {
                var b = burns[n];
                b.Age += dt;
                float f = Front(b);
                for (int i = 0; i < b.Px.Count; i++)
                {
                    if (b.Gone[i] || b.Px[i].z >= f) continue;
                    b.Gone[i] = true;
                    float r = Random.value;
                    if (busy && r < 0.245f && Random.value < 0.5f) continue;
                    Vector2 q = b.Px[i];
                    if (r < 0.09f) Ps.Spawn(Px.Flake, q, R(-10f, 10f), R(-14f, 2f), R(0.5f, 1.3f), Ash[Random.Range(0, Ash.Length)], Chance(0.2f) ? 1.4f : 1f);
                    else if (r < 0.15f) Ps.Spawn(Px.Ember, q, R(-14f, 14f), -R(15f, 50f), R(0.5f, 1.2f), Hearth[Chance(0.3f) ? 4 : 3]);
                    else if (r < 0.19f) Ps.Spawn(Px.Fire, q, R(-6f, 6f), -R(14f, 30f), R(0.18f, 0.36f), Color.white, R(1.2f, 2.2f));
                    else if (r < 0.215f) Ps.Spawn(Px.Smoke, q + Px2(0f, -2f), R(-5f, 5f), -R(12f, 24f), R(1f, 1.6f), SmokeCol, R(2f, 3.2f));
                    else if (r < 0.245f) Ps.Bit(Px.Drip, q, R(-50f, 50f), -R(30f, 110f), 2f, Ichor, IchorHi, 1f, (q.y - b.Sr.transform.position.y) * 35f + R(-3f, 5f), stain: Chance(0.3f));
                }
                if (b.Age >= b.Dur + 0.4f)
                {
                    b.Sr.gameObject.SetActive(false); b.GlowHit.gameObject.SetActive(false); b.GlowBody.gameObject.SetActive(false);
                    burns.RemoveAt(n); (b.Big ? freeBig : freeBurns).Push(b);
                }
            }
        }

        // ------------------------------------------------------------------ gems and pickups
        public static FxClip PickupClip(PickupType type, int value)
        {
            switch (type)
            {
                case PickupType.Herb: return C("herb");
                case PickupType.Mushroom: return C("mushroom");
                case PickupType.Crystal: return C("crystal");
                case PickupType.Honey: return C("honey");
                default: return C(value >= 5 ? "gem3" : value >= 2 ? "gem2" : "gem1");
            }
        }

        /// <summary>Draws a pickup: dropped with a hop, bobbing, and the shared glint now and then.</summary>
        public static void Pickup(SpriteRenderer sr, SpriteRenderer glow, FxClip c, bool gem, Vector2 pos, float z)
        {
            float t = Time.time, x = pos.x * 35f;
            float bob = gem ? Mathf.Round(Mathf.Sin(t * 4f + x) * 1f) : Mathf.Round(Mathf.Sin(t * 2.6f + x * 1.3f) * 1f);
            bool glint = gem ? Mathf.Sin(t * 3f + x * 7f) > 0.96f : Mathf.Sin(t * 3f + x) > 0.9f;
            Show(sr, glow, c, 0, glint ? 1 : 0);
            sr.transform.position = pos + new Vector2(0f, (z + bob) * PxU);
        }

        // ------------------------------------------------------------------ the Spitter's spore
        public static void Spore(SpriteRenderer sr, SpriteRenderer glow, Vector2 pos, float age, float dt)
        {
            var c = C("spore");
            Show(sr, glow, c, 0, Mathf.FloorToInt(age * c.Fps));
            Vector2 vis = pos + new Vector2(0f, SporeLift);
            sr.transform.position = vis;
            if (Chance(dt * 30f)) Ps.Spawn(Px.Vapour, vis, R(-6f, 6f), R(-6f, 6f), R(0.3f, 0.5f), Vio, 2.2f);
        }

        /// <summary>Spores fly at her chest height (they leave the Spitter's mouth, 20 px up).</summary>
        public const float SporeLift = 19f / 35f;

        public static void SporeHit(Vector2 pos)
        {
            Vector2 at = pos + new Vector2(0f, SporeLift);
            for (int i = 0; i < 10; i++)
            {
                float a = R(0f, Mathf.PI * 2f), v = R(40f, 120f);
                Ps.Spawn(Px.Spark, at, Mathf.Cos(a) * v, Mathf.Sin(a) * v - 30f, R(0.15f, 0.3f), VioCore, 1f, SporeLift * 35f + 2f);
            }
        }
    }

    /// <summary>Per run: ticks the burns, keeps her light pool on the ground, and plays healing, XP and level-up.</summary>
    public class BurnRunner : MonoBehaviour
    {
        static BurnRunner inst;
        SpriteRenderer pool, lanternWide, lanternCore;
        float gut, swell, lastLevelFx = -9f;

        public static void Ensure()
        {
            if (inst != null) return;
            inst = new GameObject("CoreFx").AddComponent<BurnRunner>();
        }

        void Awake()
        {
            GameEvents.OnPlayerDamaged += Damaged;
            GameEvents.OnPickupCollected += Collected;
            GameEvents.OnLevelUp += LevelUp;
        }

        void OnDestroy()
        {
            CoreLooks.Reset();
            GameEvents.OnPlayerDamaged -= Damaged;
            GameEvents.OnPickupCollected -= Collected;
            GameEvents.OnLevelUp -= LevelUp;
            if (inst == this) inst = null;
        }

        void Damaged(float amount) { if (CoreLooks.On) gut = 0.5f; }

        void Collected(PickupType type, int value)
        {
            if (!CoreLooks.On || RunContext.Player == null) return;
            Vector2 w = RunContext.Player.Position;
            if (type == PickupType.Gem) { Ps.Spawn(Px.Star, w + new Vector2(0f, 12f * PxU), 0f, -20f, 0.3f, Hearth[5], 1.4f); return; }
            if (type != PickupType.Honey) return;
            // healing: her pool swells, a light, gold sparks rise, stars
            swell = 0.8f;
            Ps.Light(w + new Vector2(0f, 12f * PxU), 60f, Hearth[4], 0.45f, 0.5f);
            for (int i = 0; i < 14; i++)
            {
                float a = R(0f, Mathf.PI * 2f), r = R(4f, 14f);
                Ps.Spawn(Px.Spark, w + new Vector2(Mathf.Cos(a) * r, 6f - Mathf.Sin(a) * r * 0.4f) * PxU, Mathf.Cos(a) * 20f, -R(50f, 110f), R(0.35f, 0.7f), Chance(0.5f) ? Hearth[4] : Hearth[3], 1f, 10f);
            }
            for (int i = 0; i < 10; i++)
                Ps.Spawn(Px.Star, w + new Vector2(R(-12f, 12f), R(4f, 36f)) * PxU, R(-4f, 4f), -R(12f, 30f), R(0.6f, 1.1f), Hearth[Chance(0.5f) ? 4 : 5], R(0.6f, 1.3f));
        }

        void LevelUp(int level)
        {
            if (!CoreLooks.On || RunContext.Player == null) return;
            // many level-ups at once (a flood of gems) play one flare, not a stack of them
            if (Time.unscaledTime - lastLevelFx < 0.35f) return;
            lastLevelFx = Time.unscaledTime;
            // a gold pillar rises from her, a white-hot gold ring runs out along the floor, stars spiral up (plays under the cards)
            Vector2 w = RunContext.Player.Position;
            FxShots.Get().Play(Clip("fx_core", "levelRing"), 0, w, 1f, Sorting.Ground + 2, unscaled: true);
            FxShots.Get().Play(Clip("fx_core", "levelPillar"), 0, w, 1f, Sorting.Projectiles + 3, unscaled: true);
            Ps.Light(w + new Vector2(0f, 20f * PxU), 80f, Hearth[4], 0.4f, 0.6f, true);
            for (int i = 0; i < 22; i++)
            {
                float a = i / 22f * Mathf.PI * 2f, r = R(6f, 12f);
                Ps.Spawn(Px.Star, w + new Vector2(Mathf.Cos(a) * r, 4f - Mathf.Sin(a) * r * 0.5f) * PxU, -Mathf.Sin(a) * 30f, -R(40f, 90f), R(0.5f, 0.9f), Hearth[Chance(0.6f) ? 4 : 5], R(0.7f, 1.4f), float.NaN, true);
            }
            for (int i = 0; i < 8; i++)
                Ps.Spawn(Px.Streak, w + new Vector2(R(-6f, 6f), R(2f, 30f)) * PxU, R(-6f, 6f), -R(90f, 160f), R(0.25f, 0.45f), Hearth[4], 1f, float.NaN, true);
        }

        void LateUpdate()
        {
            CoreLooks.TickBurns(Time.deltaTime);
            DrawPool();
        }

        /// <summary>Her light: a pool on the ground from the lantern, flickering; it gutters when she is hit and swells when she heals.</summary>
        void DrawPool()
        {
            bool on = CoreLooks.On && RunContext.Player != null;
            if (pool == null)
            {
                if (!on) return;
                pool = new GameObject("LightPool").AddComponent<SpriteRenderer>();
                pool.transform.SetParent(transform, false);
                pool.sharedMaterial = SpriteFx.Add;
                pool.sortingOrder = Sorting.Ground + 1;
                lanternWide = Glow("LanternGlow"); lanternCore = Glow("LanternCore");
            }
            pool.gameObject.SetActive(on); lanternWide.gameObject.SetActive(on); lanternCore.gameObject.SetActive(on);
            if (!on) return;
            float dt = Time.deltaTime, t = Time.time;
            gut = Mathf.Max(0f, gut - dt); swell = Mathf.Max(0f, swell - dt);
            float fl = 0.9f + 0.1f * (Mathf.PerlinNoise(t * 9f, 2f) * 2f - 1f) + 0.05f * (Mathf.PerlinNoise(t * 23f, 5f) * 2f - 1f);
            float g = gut > 0f ? 0.45f + 0.55f * (1f - gut / 0.5f) : 1f;
            float sw = swell > 0f ? Mathf.Sin(Mathf.PI * (1f - swell / 0.8f)) : 0f, sg = g * (1f + 0.3f * sw);
            Vector2 w = RunContext.Player.Position, lan = WitchAnimator.LanternOffset;
            var c = Clip("fx_core", "pool");
            if (c.Ok && c.Glow >= 0) pool.sprite = c.S.Get(c.Glow, 0, 0);
            pool.transform.position = w + new Vector2(lan.x * 0.4f, -2f * PxU);
            pool.transform.localScale = new Vector3(sg, sg, 1f);
            pool.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.4f * fl * g + 0.18f * sw));
            Vector2 l = w + lan;
            Place(lanternWide, l, 34f, Hearth[4], 0.4f * fl * g);
            Place(lanternCore, l, 9f, Hearth[5], 0.55f * fl);
        }

        SpriteRenderer Glow(string name)
        {
            var g = new GameObject(name).AddComponent<SpriteRenderer>();
            g.transform.SetParent(transform, false);
            g.sharedMaterial = SpriteFx.Add;
            g.sprite = FxParticles.GlowSprite;
            g.sortingOrder = Sorting.Player + 1;
            return g;
        }

        static void Place(SpriteRenderer g, Vector2 at, float rPx, Color c, float k)
        {
            c.a = Mathf.Clamp01(k); g.color = c;
            g.transform.position = at;
            float s = rPx * 2f / 32f; g.transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
