using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Evolution reveal, Front layer: the impact burst (1x3 art-px needles that die by shortening, 1 in 3 in the
    /// family accent, plus a family flourish: splinters, gas puffs, snowflakes, orbiting orbs, up-embers or stone
    /// chips) and, from just after Impact through Settle, rising embers and motes.
    /// Pooled: 60 Images, all sprites cut from one static 32x32 point-filtered atlas so they batch together.
    /// Simulated in art pixels from EvoContext.Center (y down) with c.Dt, drawn snapped to the 4-unit grid.
    /// No rotation or scale: needles pick a baked horizontal / vertical / diagonal sprite from their velocity.
    /// </summary>
    public sealed class EvoParticles : EvoLayer
    {
        const int Pool = 60;
        const int BurstSparks = 28;
        const int Extras = 6;
        const int MaxEmbers = 24;
        const float BurstDelay = 2f / 60f;   // the 2-frame ink cut comes first
        const float EmberLead = 0.45f;       // embers start as the burst thins out, so Settle is already alive
        const int Seed = 0x4E57;
        const float Tau = Mathf.PI * 2f;

        const byte KSpark = 0, KSquare = 1, KPuff = 2, KFlake = 3, KOrb = 4, KEmber = 5;

        struct P
        {
            public bool on;
            public byte kind, ramp, max;      // ramp 0 = gold, 1 = accent; max = needle length / square size in art px
            public float x, y, vx, vy;        // art px from Center, y down (orb: x = radius, y = angle, vx = radial speed, vy = angular speed)
            public float g, drag, dragY;      // drag per 1/60 s; dragY 0 = same as drag (orb: dragY decays the spin)
            public float age, life, white;    // white = life fraction spent flame white
            public float swayA, swayF, swayP; // embers: stepped sideways sway (art px, Hz, phase)
        }

        readonly P[] ps = new P[Pool];
        readonly Image[] imgs = new Image[Pool];
        readonly RectTransform[] rts = new RectTransform[Pool];
        readonly int[] lastShape = new int[Pool];
        readonly int[] lastCol = new int[Pool];
        readonly Vector2[] lastPos = new Vector2[Pool];
        readonly Color[] ramp = new Color[8];

        System.Random rng;
        bool built, burstFired, stopped, reduce;
        bool thorn, spore, frost, moon, dawn, bramble;
        float emberAcc, emberRise = 1f;
        int embersLive;

        // ------------------------------------------------------------ static atlas (never changes between plays)

        const int AtlasSize = 32, Cell = 6, Cols = 5;
        // needles: dir * 5 + (len - 1); dir 0 horizontal, 1 vertical, 2 '\' (right-down), 3 '/' (right-up); len 1 = a dot
        const int SDot = 0, SSq2 = 20, SSq3 = 21, SPlus3 = 22, SFlake5 = 23, ShapeCount = 24;
        static Texture2D atlas;
        static Sprite[] shapes;
        static readonly int[] shapeW = new int[ShapeCount];
        static readonly int[] shapeH = new int[ShapeCount];

        static void EnsureAtlas()
        {
            if (atlas != null && shapes != null && shapes[ShapeCount - 1] != null) return;
            atlas = EvoContext.NewTexture(AtlasSize, AtlasSize, "EvoParticlesAtlas");
            var px = new Color32[AtlasSize * AtlasSize];
            for (int s = 0; s < ShapeCount; s++)
            {
                int ox = (s % Cols) * Cell, oy = (s / Cols) * Cell;
                int w, h;
                if (s < 20)
                {
                    int d = s / 5, len = s % 5 + 1;
                    w = d == 1 ? 1 : len;
                    h = d == 0 ? 1 : len;
                    for (int i = 0; i < len; i++)
                    {
                        int sx = d == 1 ? 0 : i;
                        int sy = d == 0 ? 0 : (d == 3 ? len - 1 - i : i);
                        Set(px, ox, oy, h, sx, sy);
                    }
                }
                else if (s == SSq2 || s == SSq3)
                {
                    w = h = s == SSq2 ? 2 : 3;
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) Set(px, ox, oy, h, x, y);
                }
                else if (s == SPlus3)
                {
                    w = h = 3;
                    for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) if (x == 1 || y == 1) Set(px, ox, oy, h, x, y);
                }
                else
                {
                    // 5-px snowflake: a cross with four corner points
                    w = h = 5;
                    for (int y = 0; y < 5; y++)
                        for (int x = 0; x < 5; x++)
                            if (x == 2 || y == 2 || ((x == 0 || x == 4) && (y == 0 || y == 4))) Set(px, ox, oy, h, x, y);
                }
                shapeW[s] = w;
                shapeH[s] = h;
            }
            atlas.SetPixels32(px);
            atlas.Apply(false, true);

            shapes = new Sprite[ShapeCount];
            for (int s = 0; s < ShapeCount; s++)
            {
                int ox = (s % Cols) * Cell, oy = (s / Cols) * Cell;
                shapes[s] = Sprite.Create(atlas, new Rect(ox, oy, shapeW[s], shapeH[s]), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
        }

        // (sx, sy) in screen order (y down) inside a cell whose height is h
        static void Set(Color32[] px, int ox, int oy, int h, int sx, int sy) =>
            px[(oy + h - 1 - sy) * AtlasSize + ox + sx] = new Color32(255, 255, 255, 255);

        // ------------------------------------------------------------ layer contract

        public override void Build(EvoContext c)
        {
            if (c == null || c.Front == null) return;
            EnsureAtlas();
            rng = new System.Random(Seed);
            reduce = c.ReduceFlashing;

            string id = c.From != null ? c.From.id : null;
            thorn = id == "thorn_bolt";
            spore = id == "spore_flask";
            frost = id == "frostdew_vial";
            moon = id == "moonlight_wisps";
            dawn = id == "dawn_nova";
            bramble = id == "bramble_ball";

            emberRise = (reduce ? 0.6f : 1f) * (spore ? 0.7f : dawn ? 1.25f : 1f);

            ramp[0] = UIKit.FlameWhite; ramp[1] = UIKit.GoldLight; ramp[2] = UIKit.HearthGold; ramp[3] = UIKit.GoldDark;
            bool hasAccent = c.Accent.a > 0f;
            ramp[4] = UIKit.FlameWhite;
            ramp[5] = hasAccent ? c.AccentLight : UIKit.GoldLight;
            ramp[6] = hasAccent ? c.Accent : UIKit.HearthGold;
            ramp[7] = hasAccent ? c.AccentDark : UIKit.GoldDark;

            for (int i = 0; i < Pool; i++)
            {
                var img = EvoContext.NewImage(c.Front, "Particle", shapes[SDot], UIKit.FlameWhite);
                img.raycastTarget = false;
                img.type = Image.Type.Simple;
                img.preserveAspect = false;
                UIKit.Place(img.rectTransform, EvoContext.Center.x, EvoContext.Center.y, UIKit.Px, UIKit.Px);
                img.enabled = false;
                imgs[i] = img;
                rts[i] = img.rectTransform;
                lastShape[i] = -1;
                lastCol[i] = -1;
                ps[i].on = false;
            }
            built = true;
        }

        public override void Tick(EvoContext c)
        {
            if (!built) return;
            if (!burstFired && c.T >= EvoBeat.Impact + BurstDelay)
            {
                burstFired = true;
                if (!c.Skipped && !reduce) SpawnBurst();
            }
            Emit(c.Skipped || c.T >= EvoBeat.Impact + EmberLead, c.Dt);
            Step(c.Dt);
            Draw();
        }

        public override void SkipToSettle(EvoContext c)
        {
            if (!built) return;
            burstFired = true;
            for (int i = 0; i < Pool; i++) if (ps[i].on && ps[i].kind != KEmber) Kill(i);
            // land on a living column of embers, not an empty one (deterministic, no allocation)
            const float step = 1f / 30f;
            for (int s = 0; s < 27; s++) { Emit(true, step); Step(step); }
            Draw();
        }

        public override void Close(EvoContext c) => stopped = true;

        // ------------------------------------------------------------ spawning

        float Rand() => (float)rng.NextDouble();
        float Range(float a, float b) => a + (b - a) * Rand();

        int Spawn(byte kind, byte rampIdx, byte max, float life, float white)
        {
            int i = -1;
            for (int k = 0; k < Pool; k++) if (!ps[k].on) { i = k; break; }
            if (i < 0) return -1;
            ps[i] = new P { on = true, kind = kind, ramp = rampIdx, max = max, life = Mathf.Max(0.05f, life), white = white, drag = 1f };
            lastShape[i] = -1;
            lastCol[i] = -1;
            imgs[i].enabled = true;
            if (kind == KEmber) embersLive++;
            return i;
        }

        void Kill(int i)
        {
            if (!ps[i].on) return;
            if (ps[i].kind == KEmber) embersLive--;
            ps[i].on = false;
            imgs[i].enabled = false;
        }

        static void Polar(ref P p, float r, float ang, float speed)
        {
            float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            p.x = cs * r; p.y = sn * r;
            p.vx = cs * speed; p.vy = sn * speed;
        }

        void SpawnBurst()
        {
            for (int k = 0; k < BurstSparks; k++)
            {
                bool accent = k % 3 == 2;
                float ang = (k + Rand() * 0.8f) / BurstSparks * Tau;
                if (accent && spore) { SpawnPuff(ang); continue; }
                int i = Spawn(KSpark, (byte)(accent ? 1 : 0), (byte)(accent && thorn ? 5 : 3), Range(0.35f, 0.8f), accent && frost ? 0.25f : 0.15f);
                if (i < 0) return;
                ref P p = ref ps[i];
                Polar(ref p, Range(4f, 9f), ang, Range(80f, 160f));
                if (dawn) p.vy -= 30f; // the burst fans upward
                p.g = 150f;
                p.drag = 0.88f;
            }

            for (int k = 0; k < Extras; k++)
            {
                float ang = (k + Rand() * 0.7f) / Extras * Tau;
                if (thorn) SpawnSplinter(ang);
                else if (spore) { if (k < 4) SpawnPuff(ang); }
                else if (frost) { if (k < 5) SpawnFlake((k + Rand() * 0.6f) / 5f * Tau); }
                else if (moon) SpawnOrb(ang);
                else if (dawn) SpawnUpEmber();
                else if (bramble) SpawnChip(ang);
            }
        }

        void SpawnSplinter(float ang)
        {
            int i = Spawn(KSpark, 1, 5, Range(0.45f, 0.8f), 0.1f);
            if (i < 0) return;
            ref P p = ref ps[i];
            Polar(ref p, Range(6f, 10f), ang, Range(110f, 160f));
            p.g = 220f;
            p.drag = 0.9f;
        }

        void SpawnPuff(float ang)
        {
            int i = Spawn(KPuff, 1, (byte)(Rand() < 0.5f ? 3 : 2), Range(0.9f, 1.4f), 0f);
            if (i < 0) return;
            ref P p = ref ps[i];
            Polar(ref p, Range(6f, 14f), ang, Range(15f, 35f));
            p.g = -12f; // gas lifts a little
            p.drag = 0.95f;
        }

        void SpawnFlake(float ang)
        {
            int i = Spawn(KFlake, 1, 5, Range(1.0f, 1.5f), 0.3f);
            if (i < 0) return;
            ref P p = ref ps[i];
            Polar(ref p, Range(8f, 12f), ang, Range(30f, 50f));
            p.g = 12f; // drifts down slowly
            p.drag = 0.94f;
        }

        void SpawnOrb(float ang)
        {
            int i = Spawn(KOrb, 1, 2, Range(1.0f, 1.6f), 0.1f);
            if (i < 0) return;
            ref P p = ref ps[i];
            p.x = Range(6f, 10f);    // radius
            p.y = ang;               // angle
            p.vx = Range(45f, 70f);  // outward speed
            p.vy = Range(4.5f, 6f);  // spin, rad/s (all one way: a halo, not a swarm)
            p.drag = 0.93f;
            p.dragY = 0.975f;
        }

        void SpawnUpEmber()
        {
            int i = Spawn(KSquare, 1, (byte)(Rand() < 0.5f ? 2 : 1), Range(0.7f, 1.2f), 0.2f);
            if (i < 0) return;
            ref P p = ref ps[i];
            Polar(ref p, Range(4f, 8f), -Mathf.PI * 0.5f + Range(-0.95f, 0.95f), Range(70f, 130f));
            p.g = -60f;
            p.drag = 0.92f;
        }

        void SpawnChip(float ang)
        {
            int i = Spawn(KSquare, 1, 2, Range(0.5f, 0.9f), 0.1f);
            if (i < 0) return;
            ref P p = ref ps[i];
            Polar(ref p, Range(5f, 9f), ang, Range(70f, 130f));
            p.g = 420f; // stone falls hard
            p.drag = 0.9f;
        }

        void Emit(bool on, float dt)
        {
            if (stopped || !on || dt <= 0f) return;
            emberAcc += dt * (reduce ? 5f : 10f);
            int cap = reduce ? 12 : MaxEmbers;
            while (emberAcc >= 1f)
            {
                emberAcc -= 1f;
                if (embersLive < cap) SpawnEmber();
            }
        }

        void SpawnEmber()
        {
            bool gold = Rand() < 0.35f;
            byte size = (byte)(Rand() < (spore ? 0.6f : 0.4f) ? 2 : 1);
            int i = Spawn(KEmber, (byte)(gold ? 0 : 1), size, Range(1.2f, 2.0f), reduce ? 0f : 0.12f);
            if (i < 0) return;
            ref P p = ref ps[i];
            p.x = (Rand() + Rand() - 1f) * 30f;      // centred under the icon
            p.y = Range(14f, 30f);
            p.vx = Range(-4f, 4f);
            p.vy = -Range(28f, 50f) * emberRise;
            p.g = -20f * emberRise;
            p.drag = 0.95f;
            p.dragY = 0.985f;                         // lighter vertical drag so they rise past the icon
            p.swayA = Range(0.6f, 1.6f) * (moon ? 2f : 1f);
            p.swayF = Range(0.5f, 1.0f);
            p.swayP = Rand() * Tau;
        }

        // ------------------------------------------------------------ simulation and drawing

        void Step(float dt)
        {
            if (dt <= 0f) return;
            float frames = dt * 60f;
            for (int i = 0; i < Pool; i++)
            {
                if (!ps[i].on) continue;
                ref P p = ref ps[i];
                p.age += dt;
                if (p.age >= p.life) { Kill(i); continue; }
                if (p.kind == KOrb)
                {
                    p.x += p.vx * dt; p.vx *= Mathf.Pow(p.drag, frames);
                    p.y += p.vy * dt; p.vy *= Mathf.Pow(p.dragY, frames);
                }
                else
                {
                    p.vy += p.g * dt;
                    p.vx *= Mathf.Pow(p.drag, frames);
                    p.vy *= Mathf.Pow(p.dragY > 0f ? p.dragY : p.drag, frames);
                    p.x += p.vx * dt;
                    p.y += p.vy * dt;
                }
            }
        }

        void Draw()
        {
            for (int i = 0; i < Pool; i++)
            {
                if (!ps[i].on) continue;
                ref P p = ref ps[i];
                float f = p.age / p.life;
                int shape = ShapeOf(p, f);

                float ax = p.x, ay = p.y;
                if (p.kind == KOrb)
                {
                    ax = Mathf.Cos(p.y) * p.x;
                    ay = Mathf.Sin(p.y) * p.x * 0.75f; // a tilted halo
                }
                else if (p.kind == KEmber)
                {
                    float ts = Mathf.Floor(p.age * 12f) / 12f;
                    ax += Mathf.Round(p.swayA * Mathf.Sin(ts * p.swayF * Tau + p.swayP));
                }

                float wu = shapeW[shape] * UIKit.Px, hu = shapeH[shape] * UIKit.Px;
                // snap the top-left corner, so odd-sized shapes stay on the art-pixel grid too
                float left = EvoContext.Snap(EvoContext.Center.x + ax * UIKit.Px - wu * 0.5f);
                float top = EvoContext.Snap(EvoContext.Center.y + ay * UIKit.Px - hu * 0.5f);
                var pos = new Vector2(left + wu * 0.5f, -(top + hu * 0.5f));

                if (shape != lastShape[i])
                {
                    imgs[i].sprite = shapes[shape];
                    rts[i].sizeDelta = new Vector2(wu, hu);
                    rts[i].anchoredPosition = pos;
                    lastShape[i] = shape;
                    lastPos[i] = pos;
                }
                else if (pos != lastPos[i])
                {
                    rts[i].anchoredPosition = pos;
                    lastPos[i] = pos;
                }

                int col = ColourOf(p, f);
                if (col != lastCol[i])
                {
                    imgs[i].color = ramp[col];
                    lastCol[i] = col;
                }
            }
        }

        static int Steps(int max, float f) => Mathf.Clamp(Mathf.CeilToInt(max * (1f - f) * 1.25f), 1, max);

        static int ShapeOf(in P p, float f)
        {
            switch (p.kind)
            {
                case KSpark:
                {
                    // dies by shortening; a slow needle is also a short one (trail = speed / 35 px)
                    float sp = Mathf.Sqrt(p.vx * p.vx + p.vy * p.vy);
                    int len = Mathf.Min(Steps(p.max, f), Mathf.Clamp(Mathf.CeilToInt(sp / 35f), 1, p.max));
                    if (len <= 1) return SDot;
                    float ax = Mathf.Abs(p.vx), ay = Mathf.Abs(p.vy);
                    int dir;
                    if (ay < ax * 0.4142f) dir = 0;
                    else if (ax < ay * 0.4142f) dir = 1;
                    else dir = (p.vx > 0f) == (p.vy > 0f) ? 2 : 3;
                    return dir * 5 + len - 1;
                }
                case KFlake:
                    return f < 0.6f ? SFlake5 : f < 0.85f ? SPlus3 : SDot;
                case KPuff:
                {
                    int s = Steps(p.max, f);
                    return s >= 3 ? SPlus3 : s == 2 ? SSq2 : SDot;
                }
                default:
                {
                    int s = Steps(p.max, f);
                    return s >= 3 ? SSq3 : s == 2 ? SSq2 : SDot;
                }
            }
        }

        // flame white for the first `white` of life, then light, mid, dark in equal steps, then gone
        static int ColourOf(in P p, float f)
        {
            int b = p.ramp * 4;
            if (f < p.white) return b;
            float k = (f - p.white) / Mathf.Max(0.0001f, 1f - p.white);
            return b + 1 + Mathf.Min(2, (int)(k * 3f));
        }
    }
}
