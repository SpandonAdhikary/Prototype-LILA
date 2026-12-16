using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The evolution's payoff in the world as play resumes (design/art/evolution/evolution-direction.md, "World" row):
    /// a gold light pillar rising from her, a thin pixel ring shockwave (never filled, ≤ 20 % fill) that breaks into
    /// dashes, one knock-back, a burst of embers and a faint stepped gold ground cast. Runs on scaled game time,
    /// grows nothing by scale (baked frames are swapped) and destroys itself when done.
    /// World art pixels: 35 per unit (the PowerArt / FxParticles bake), so positions snap to 1/35 u.
    /// </summary>
    public static class EvoWorld
    {
        // ---------- Tuning (seconds = scaled game time, px = world art pixels) ----------
        internal const float Ppu = 35f;
        internal const float PillarRise = 0.12f, PillarFade = 0.5f;
        const int PillarWidth = 24, PillarHeight = 160, PillarTaper = 8;
        internal const float RingTime = 0.4f;
        internal const int RingSteps = 7;
        const float RingRadiusU = 3.5f;
        const int RingDashes = 16, DashFromStep = 4;
        static readonly int[] RingThick = { 2, 2, 2, 2, 2, 1, 1 };
        internal const float CastTime = 0.5f;
        internal const int CastSteps = 5;
        const int CastRadiusPx = 40;
        const float PushDistance = 4f;
        const float ShakeSeconds = 0.2f, ShakeStrength = 0.1f;
        internal const int Embers = 14;
        internal const float EmberSpeedMin = 80f, EmberSpeedMax = 140f, EmberLifeMin = 0.35f, EmberLifeMax = 0.8f;
        internal const float EmberLift = 20f, EmberDrag = 0.95f;

        // ---------- Palette (art bible; no red, no violet) ----------
        static readonly Color32 FlameWhite = new Color32(0xFF, 0xF2, 0xD6, 0xFF);
        static readonly Color32 GoldLight = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        static readonly Color32 Gold = new Color32(0xFF, 0xC8, 0x57, 0xFF);
        static readonly Color32 GoldDark = new Color32(0xB9, 0x86, 0x2E, 0xFF);
        internal static readonly Color[] GoldRamp = { FlameWhite, GoldLight, Gold, GoldDark };

        static readonly int[] Bayer4 = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        /// <summary>Plays the burst at `pos` (world units) for the evolved weapon, tinted by the family accent.</summary>
        public static void Play(Vector2 pos, WeaponDef evolved, Color accentLight, Color accent, Color accentDark)
        {
            // Called from RunController.AfterPick before her invulnerability grace: never let the FX break that.
            try
            {
                var go = new GameObject("EvoWorld");
                go.transform.position = new Vector3(Snap(pos.x), Snap(pos.y), 0f);
                go.AddComponent<EvoWorldRun>().Init(RingFrames(accent, accentDark), accentLight, accent, accentDark);
            }
            catch (System.Exception e) { Debug.LogException(e); }

            if (RunContext.Enemies != null) RunContext.Enemies.PushAway(pos, PushDistance);
            if (RunContext.CameraRig != null) RunContext.CameraRig.Shake(ShakeSeconds, ShakeStrength);
        }

        internal static float Snap(float v) => Mathf.Round(v * Ppu) / Ppu;
        static int Bayer(int x, int y) => Bayer4[(y & 3) * 4 + (x & 3)];

        static Sprite Bake(int w, int h, Color32[] px, Vector2 pivot)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "EvoWorld",
                hideFlags = HideFlags.DontUnloadUnusedAsset
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, Ppu, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        // ---------- Pillar: 4 rise lengths at full width, then 3 narrower fade frames (static cache) ----------
        static Sprite[] pillar;

        /// <summary>0-3: rise (20/40/60/80 px tall, 12 wide); 4-6: fade (80 tall, 8/4/2 wide). Pivot at the bottom centre.</summary>
        internal static Sprite PillarSprite(int i)
        {
            if (pillar == null || pillar[0] == null)
            {
                pillar = new Sprite[7];
                for (int k = 0; k < 4; k++) pillar[k] = Pillar(PillarWidth, PillarHeight * (k + 1) / 4);
                pillar[4] = Pillar(16, PillarHeight);
                pillar[5] = Pillar(8, PillarHeight);
                pillar[6] = Pillar(4, PillarHeight);
            }
            return pillar[i];
        }

        static Sprite Pillar(int w, int h)
        {
            var px = new Color32[w * h];
            float half = w * 0.5f;
            for (int y = 0; y < h; y++)
            {
                int fromTop = h - 1 - y;
                float hw = fromTop < PillarTaper ? half * (fromTop + 1f) / PillarTaper : half;
                hw = Mathf.Max(1f, Mathf.Ceil(hw));
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Abs(x + 0.5f - half);
                    if (cx > hw) continue;
                    Color32 c;
                    if (w >= 8 && cx < 1f) c = FlameWhite;                 // 2 px spine
                    else if (cx < half * 0.3f || w <= 4 && cx < 1f) c = GoldLight; // light core
                    else if (w >= 8 && cx > hw - 2f)                       // dithered gold-dark edge
                    {
                        if (Bayer(x, y) >= 8) continue;
                        c = GoldDark;
                    }
                    else c = Gold;
                    px[y * w + x] = c;
                }
            }
            return Bake(w, h, px, new Vector2(0.5f, 0f));
        }

        // ---------- Ground cast: 3 stepped gold bands, alpha ≤ 0.15, Bayer-dithered outer band (static cache) ----------
        static Sprite cast;

        internal static Sprite CastSprite
        {
            get
            {
                if (cast != null) return cast;
                int n = CastRadiusPx * 2;
                var px = new Color32[n * n];
                float r = CastRadiusPx;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = x + 0.5f - r, dy = y + 0.5f - r;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        byte a;
                        if (d < r * 0.4f) a = 38;        // 0.15
                        else if (d < r * 0.7f) a = 26;   // 0.10
                        else if (d < r && Bayer(x, y) < 8) a = 15; // 0.06, dithered
                        else continue;
                        px[y * n + x] = new Color32(Gold.r, Gold.g, Gold.b, a);
                    }
                return cast = Bake(n, n, px, new Vector2(0.5f, 0.5f));
            }
        }

        // ---------- Ember dot: 1 art px, pivot bottom-left so integer positions stay on the grid ----------
        static Sprite dot;

        internal static Sprite Dot
        {
            get
            {
                if (dot != null) return dot;
                return dot = Bake(1, 1, new[] { new Color32(255, 255, 255, 255) }, Vector2.zero);
            }
        }

        // ---------- Ring: one quadrant per step, mirrored 4 ways; cached per family accent ----------
        static readonly Dictionary<long, Sprite[]> ringCache = new Dictionary<long, Sprite[]>(8);

        static int Pack(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        static Sprite[] RingFrames(Color accent, Color accentDark)
        {
            Color32 m = accent, d = accentDark;
            long key = ((long)Pack(m) << 32) | (uint)Pack(d);
            if (ringCache.TryGetValue(key, out var f) && f != null && f[0] != null && f[RingSteps - 1] != null) return f;
            f = new Sprite[RingSteps];
            float rMax = RingRadiusU * Ppu;
            for (int k = 0; k < RingSteps; k++)
            {
                float u = (k + 1f) / RingSteps;
                float r = rMax * (1f - (1f - u) * (1f - u)); // ease-out radius
                RingColours(k, m, d, out var lead, out var trail);
                f[k] = RingQuadrant(r, RingThick[k], lead, trail, RingDuty(k, r));
            }
            ringCache[key] = f;
            return f;
        }

        /// <summary>Flame-white lead, gold body, accent trailing row; late steps go accent and break up.</summary>
        static void RingColours(int k, Color32 mid, Color32 dark, out Color32 lead, out Color32 trail)
        {
            switch (k)
            {
                case 0: lead = FlameWhite; trail = GoldLight; break;
                case 1: lead = FlameWhite; trail = Gold; break;
                case 2: lead = GoldLight; trail = Gold; break;
                case 3: lead = Gold; trail = mid; break;
                case 4: lead = Gold; trail = mid; break;
                case 5: lead = mid; trail = mid; break;
                default: lead = dark; trail = dark; break;
            }
        }

        /// <summary>Lit fraction of each dash period: solid, then long dashes, short dashes, lone 2 px dots.</summary>
        static float RingDuty(int k, float r)
        {
            if (k < DashFromStep) return 1f;
            float period = 2f * Mathf.PI * r / RingDashes;
            float dashPx = k == DashFromStep ? period * 0.55f : k == DashFromStep + 1 ? period * 0.3f : 2f;
            return Mathf.Clamp01(dashPx / period);
        }

        /// <summary>The upper-right quadrant of the ring; the ring's centre is the texture's bottom-left corner.</summary>
        static Sprite RingQuadrant(float r, int thick, Color32 lead, Color32 trail, float duty)
        {
            int n = Mathf.CeilToInt(r) + 1;
            var px = new Color32[n * n];
            float perRad = RingDashes / (2f * Mathf.PI);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f, dy = y + 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r || d <= r - thick) continue;
                    if (duty < 1f)
                    {
                        // dashes centred on the axes (N divisible by 4), so the 4 mirrored quadrants line up
                        float a = Mathf.Atan2(dy, dx) * perRad;
                        float fr = a - Mathf.Floor(a);
                        if (Mathf.Min(fr, 1f - fr) > duty * 0.5f) continue;
                    }
                    px[y * n + x] = r - d < 1f ? lead : trail;
                }
            return Bake(n, n, px, Vector2.zero);
        }
    }

    /// <summary>Drives one EvoWorld burst on scaled time, then destroys itself. Textures are EvoWorld's static caches.</summary>
    sealed class EvoWorldRun : MonoBehaviour
    {
        struct Ember { public Vector2 P, V; public float Age, Life; public bool Accent; }

        SpriteRenderer pillar, cast;
        readonly SpriteRenderer[] ring = new SpriteRenderer[4];
        SpriteRenderer[] emberR;
        Ember[] embers;
        Sprite[] ringFrames;
        Color[] accentRamp;
        float t, end;
        int pillarStep = -1, ringStep = -1, castStep = -1;

        internal void Init(Sprite[] frames, Color accentLight, Color accent, Color accentDark)
        {
            ringFrames = frames;
            accentRamp = new[] { accentLight, accent, accentDark };

            cast = Make("cast", EvoWorld.CastSprite, Sorting.Ground + 3);
            for (int i = 0; i < 4; i++)
            {
                ring[i] = Make("ring", frames[0], Sorting.Ground + 4);
                // a static mirror (not a tween): each renderer draws one quadrant of the same baked frame
                ring[i].transform.localScale = new Vector3((i & 1) == 0 ? 1f : -1f, (i & 2) == 0 ? 1f : -1f, 1f);
            }
            pillar = Make("pillar", EvoWorld.PillarSprite(0), Sorting.Player - 1); // she stands in front of her light

            embers = new Ember[EvoWorld.Embers];
            emberR = new SpriteRenderer[EvoWorld.Embers];
            float longest = 0f;
            for (int i = 0; i < embers.Length; i++)
            {
                float a = (i + Random.value * 0.6f) / embers.Length * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                embers[i] = new Ember
                {
                    P = dir * 4f,
                    V = dir * Random.Range(EvoWorld.EmberSpeedMin, EvoWorld.EmberSpeedMax),
                    Life = Random.Range(EvoWorld.EmberLifeMin, EvoWorld.EmberLifeMax),
                    Accent = i % 3 == 2 // one in three carries the family accent
                };
                longest = Mathf.Max(longest, embers[i].Life);
                emberR[i] = Make("ember", EvoWorld.Dot, Sorting.Overhead);
            }

            end = Mathf.Max(Mathf.Max(EvoWorld.PillarRise + EvoWorld.PillarFade, EvoWorld.RingTime), Mathf.Max(EvoWorld.CastTime, longest));
            Apply(0f);
        }

        SpriteRenderer Make(string name, Sprite s, int order)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            r.sprite = s;
            r.sortingOrder = order;
            return r;
        }

        void Update()
        {
            float dt = Time.deltaTime; // scaled: freezes with the run if another card comes up
            if (dt <= 0f) return;
            t += dt;
            if (t >= end) { Destroy(gameObject); return; }
            Apply(dt);
        }

        void Apply(float dt)
        {
            // Pillar: shoots up by swapping baked lengths, then steps narrower and fainter.
            int ps;
            if (t < EvoWorld.PillarRise) ps = Mathf.Min(3, Mathf.FloorToInt(t / EvoWorld.PillarRise * 4f));
            else ps = 3 + Mathf.FloorToInt((t - EvoWorld.PillarRise) / EvoWorld.PillarFade * 4f); // 3..6, 7 = gone
            if (ps != pillarStep)
            {
                pillarStep = ps;
                if (ps > 6) pillar.enabled = false;
                else
                {
                    pillar.sprite = EvoWorld.PillarSprite(ps);
                    float a = ps <= 3 ? 1f : ps == 4 ? 0.85f : ps == 5 ? 0.7f : 0.5f;
                    pillar.color = new Color(1f, 1f, 1f, a);
                }
            }

            // Ring: one baked frame per step, then gone.
            int rs = Mathf.FloorToInt(t / EvoWorld.RingTime * EvoWorld.RingSteps);
            if (rs != ringStep)
            {
                ringStep = rs;
                bool on = rs < EvoWorld.RingSteps;
                for (int i = 0; i < 4; i++)
                {
                    if (on) ring[i].sprite = ringFrames[rs];
                    ring[i].enabled = on;
                }
            }

            // Ground cast: stepped fade (its baked alpha is already ≤ 0.15).
            int cs = Mathf.FloorToInt(t / EvoWorld.CastTime * EvoWorld.CastSteps);
            if (cs != castStep)
            {
                castStep = cs;
                if (cs >= EvoWorld.CastSteps) cast.enabled = false;
                else cast.color = new Color(1f, 1f, 1f, 1f - cs / (float)EvoWorld.CastSteps);
            }

            // Embers: burst out, drag, drift up, step down the ramp and shrink 2 px -> 1 px.
            float drag = Mathf.Pow(EvoWorld.EmberDrag, dt * 60f);
            for (int i = 0; i < embers.Length; i++)
            {
                ref Ember e = ref embers[i];
                var r = emberR[i];
                if (!r.enabled) continue;
                e.Age += dt;
                if (e.Age >= e.Life) { r.enabled = false; continue; }
                e.V *= drag;
                e.V.y += EvoWorld.EmberLift * dt;
                e.P += e.V * dt;
                float f = e.Age / e.Life;
                var tr = r.transform;
                tr.localPosition = new Vector3(Mathf.Round(e.P.x) / EvoWorld.Ppu, Mathf.Round(e.P.y) / EvoWorld.Ppu, 0f);
                float size = f < 0.5f ? 2f : 1f;
                tr.localScale = new Vector3(size, size, 1f);
                r.color = e.Accent
                    ? accentRamp[Mathf.Min(accentRamp.Length - 1, (int)(f * accentRamp.Length))]
                    : EvoWorld.GoldRamp[Mathf.Min(EvoWorld.GoldRamp.Length - 1, (int)(f * EvoWorld.GoldRamp.Length))];
            }
        }
    }
}
