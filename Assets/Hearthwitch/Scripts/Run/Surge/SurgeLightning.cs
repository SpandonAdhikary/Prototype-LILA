using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Pixel arcs crackling through and around her aura (design/art/surge/surge-direction.md). One 140x140 canvas
    /// on her body, redrawn on a 14 fps clock from one reused buffer. Each arc is a midpoint-displaced polyline
    /// (4-5 levels): a 1 px Flame White core with a 4-neighbour Teal Light halo (Teal when fading, Gold Light on
    /// some Tier 3 arcs), 30% with one short darker branch. Arcs live 1-3 redraws and get a new path every redraw.
    /// None before Tier 1, a rare flicker at Tier 1, 1-2 at Tier 2, 3-5 at Tier 3 plus a big 2 u arc every ~6
    /// redraws. The hit-stop holds the last drawing; the release throws 8 radial bolts, then sparse crackle.
    /// </summary>
    public sealed class SurgeLightning : SurgeLayer
    {
        const int W = 140, H = 140;
        /// <summary>Redraws per second (anime "on twos").</summary>
        const float Rate = 14f;
        const int MaxArcs = 16;
        const int MaxLevels = 5;
        const int MaxPts = (1 << MaxLevels) + 1;
        const float TwoPi = Mathf.PI * 2f;

        // the shared body mask (art px): ellipse centred 31 px above her feet, half 11 x 31, grown by the tier thickness
        const float MaskHalfW = 11f, MaskHalfH = 31f, MaskLift = 31f;
        const float BigMin = 56f, BigMax = 70f;   // the big arc, about 2 u
        const float BurstLen = 68f;               // release bolts reach about 2 u from her centre
        const int BurstCount = 8, BurstLife = 3;
        const int MiniCount = 3, MiniLife = 2;
        const float CrackleChance = 0.15f, CrackleTail = 0.5f;
        const float Tier1Chance = 0.2f, BranchChance = 0.3f, GoldChance = 0.3f;

        struct Arc
        {
            public bool Live, Gold;
            public float Ax, Ay, Bx, By;
            public int Age, Life;
        }

        Texture2D tex;
        SpriteRenderer sr;
        Color32[] buf;
        /// <summary>Per pixel: 0 empty, 1 halo, 2 core (a halo never covers a core).</summary>
        byte[] lay;
        readonly Arc[] arcs = new Arc[MaxArcs];
        readonly float[] xs = new float[MaxPts], ys = new float[MaxPts];
        readonly float[] bxs = new float[MaxPts], bys = new float[MaxPts];

        int lastStep = int.MinValue;
        int bigIn = 2;
        bool burstPending;
        bool empty = true;
        float ecx, ecy;   // mask ellipse centre in canvas px (pixel p covers [p, p+1))
        int feetRow;

        public override void Build(SurgeContext ctx)
        {
            buf = new Color32[W * H];
            lay = new byte[W * H];
            tex = ctx.Canvas(W, H, "SurgeLightning");
            tex.SetPixels32(buf);   // a new texture's contents are undefined: start clear
            tex.Apply(false);

            int bodyPx = Mathf.Clamp(Mathf.RoundToInt(ctx.BodyCentre.y * SurgeContext.Ppu), 0, H / 2 - 8);
            feetRow = H / 2 - bodyPx;
            ecx = W * 0.5f;
            ecy = feetRow + MaskLift;

            sr = ctx.Renderer("Lightning", ctx.Follow, ctx.SpriteOf(tex, new Vector2(0.5f, 0.5f)), SurgeOrder.Lightning, SpriteFx.Fx);
            sr.transform.localPosition = new Vector3(0f, bodyPx * SurgeContext.Px, 0f);
        }

        public override void Tick(SurgeContext ctx)
        {
            if (tex == null) return;
            var B = ctx.B;
            bool force = false, climax = false;

            if (ctx.Crossed(B.Release))
            {
                KillAll();
                burstPending = true;
                force = true;
            }
            else if (!ctx.Mini && !ctx.Skipped && ctx.Crossed(B.HitStop))
            {
                // the frame the hit-stop will hold: load it to full Tier 3 density
                force = true;
                climax = true;
            }

            int step = Mathf.FloorToInt(ctx.T * Rate);
            if (!force && (ctx.InHitStop || step == lastStep)) return;
            lastStep = step;
            Redraw(ctx, climax);
        }

        public override void Skip(SurgeContext ctx)
        {
            if (tex == null || ctx.Mini) return;
            // the clock is at the hit-stop: draw a Tier 3 frame now so the hold has something to hold
            KillAll();
            bigIn = 0;
            lastStep = Mathf.FloorToInt(ctx.T * Rate);
            Redraw(ctx, true);
        }

        public override void End(SurgeContext ctx)
        {
            KillAll();
            tex = null;
            sr = null;
        }

        // ---------- Spawning ----------

        void Redraw(SurgeContext ctx, bool climax)
        {
            for (int i = 0; i < MaxArcs; i++)
            {
                if (!arcs[i].Live) continue;
                arcs[i].Age++;
                if (arcs[i].Age >= arcs[i].Life) arcs[i].Live = false;
            }
            Spawn(ctx, climax);
            Draw();
        }

        void Spawn(SurgeContext ctx, bool climax)
        {
            var B = ctx.B;
            int cap = ctx.ReduceFlashing ? 2 : MaxArcs;
            int tier = ctx.Tier;
            float thick = Thick(tier);

            if (ctx.Released)
            {
                if (burstPending)
                {
                    burstPending = false;
                    if (ctx.Mini) Radial(Mathf.Min(MiniCount, cap), MiniLife, thick, true);
                    else Radial(Mathf.Min(BurstCount, cap), BurstLife, thick, false);
                    return;
                }
                if (!ctx.Mini && ctx.T < B.Settle + CrackleTail && Live() == 0 && Random.value < CrackleChance)
                    SpawnCharge(thick, false, 1);
                return;
            }

            if (tier <= 0) return;
            if (tier == 1)
            {
                if (Live() == 0 && Random.value < Tier1Chance) SpawnHop(thick);
                return;
            }

            float c2 = ctx.Charge * ctx.Charge;
            int target = tier == 2
                ? 1 + (Random.value < c2 ? 1 : 0)
                : 3 + Mathf.Min(2, (int)(Random.value * 3f * c2));
            if (climax) target = 5;
            target = Mathf.Min(target, cap);

            int guard = 0;
            while (Live() < target && guard++ < 8) SpawnCharge(thick, tier >= 3 && Random.value < GoldChance, Random.Range(1, 4));

            if (tier >= 3 && !ctx.ReduceFlashing)
            {
                bigIn--;
                if (bigIn <= 0 || climax)
                {
                    SpawnBig(thick);
                    bigIn = Random.Range(5, 8);
                }
            }
        }

        /// <summary>A charge arc: half jump across her (through the aura), half hop round the outline.</summary>
        void SpawnCharge(float thick, bool gold, int life)
        {
            float th1 = Random.value * TwoPi, th2, r1, r2;
            if (Random.value < 0.5f)
            {
                th2 = th1 + Mathf.PI + Random.Range(-1f, 1f);
                r1 = Random.Range(0.95f, 1.1f);
                r2 = Random.Range(0.95f, 1.1f);
            }
            else
            {
                th2 = th1 + Sign() * Random.Range(0.5f, 1.3f);
                r1 = Random.Range(1f, 1.25f);
                r2 = Random.Range(1f, 1.25f);
            }
            Outline(th1, r1, thick, out float ax, out float ay);
            Outline(th2, r2, thick, out float bx, out float by);
            Add(ax, ay, bx, by, life, gold);
        }

        /// <summary>Tier 1's flicker: one short hop on the outline, a single redraw.</summary>
        void SpawnHop(float thick)
        {
            float th1 = Random.value * TwoPi;
            float th2 = th1 + Sign() * Random.Range(0.3f, 0.6f);
            Outline(th1, Random.Range(1f, 1.15f), thick, out float ax, out float ay);
            Outline(th2, Random.Range(1f, 1.15f), thick, out float bx, out float by);
            Add(ax, ay, bx, by, 1, false);
        }

        /// <summary>The big Tier 3 arc (about 2 u): out from her upper outline, or from the ground at one side up
        /// across to the opposite shoulder.</summary>
        void SpawnBig(float thick)
        {
            float ax, ay, bx, by;
            if (Random.value < 0.5f)
            {
                Outline(Random.Range(0.35f, Mathf.PI - 0.35f), 1f, thick, out ax, out ay);
                float dx = ax - ecx, dy = ay - ecy;
                float l = Mathf.Sqrt(dx * dx + dy * dy);
                if (l < 0.001f) { dx = 0f; dy = 1f; } else { dx /= l; dy /= l; }
                float a = Random.Range(-0.6f, 0.6f), c = Mathf.Cos(a), s = Mathf.Sin(a);
                float len = Random.Range(BigMin, BigMax);
                bx = ax + (dx * c - dy * s) * len;
                by = ay + (dx * s + dy * c) * len;
            }
            else
            {
                float side = Sign();
                ax = ecx + side * Random.Range(26f, 40f);
                ay = feetRow - Random.Range(0f, 6f);
                Outline(Mathf.PI * 0.5f + side * Random.Range(0.2f, 0.9f), 1.05f, thick, out bx, out by);
            }
            Add(Clamp(ax, W), Clamp(ay, H), Clamp(bx, W), Clamp(by, H), 2, Random.value < 0.5f);
        }

        /// <summary>Bolts thrown out radially from her outline: the release (long) or the Mini level-up (short).</summary>
        void Radial(int count, int life, float thick, bool small)
        {
            if (count <= 0) return;
            float rot = Random.value * TwoPi;
            float stepA = TwoPi / count;
            for (int k = 0; k < count; k++)
            {
                float phi = rot + k * stepA + Random.Range(-0.2f, 0.2f) * stepA;
                float dx = Mathf.Cos(phi), dy = Mathf.Sin(phi);
                // where the ray from her centre leaves the grown mask ellipse
                float hw = MaskHalfW + thick, hh = MaskHalfH + thick;
                float q = (dx / hw) * (dx / hw) + (dy / hh) * (dy / hh);
                float t = q > 0f ? 1f / Mathf.Sqrt(q) : hw;
                float ax = ecx + dx * t, ay = ecy + dy * t;
                float bx, by;
                if (small)
                {
                    float len = Random.Range(14f, 22f);
                    bx = ax + dx * len;
                    by = ay + dy * len;
                }
                else
                {
                    float len = Mathf.Max(BurstLen * Random.Range(0.85f, 1f), t + 8f);
                    bx = ecx + dx * len;
                    by = ecy + dy * len;
                }
                Add(ax, ay, Clamp(bx, W), Clamp(by, H), life, (k & 1) == 1);
            }
        }

        void Add(float ax, float ay, float bx, float by, int life, bool gold)
        {
            for (int i = 0; i < MaxArcs; i++)
            {
                if (arcs[i].Live) continue;
                ref Arc a = ref arcs[i];
                a.Live = true;
                a.Gold = gold;
                a.Ax = ax; a.Ay = ay; a.Bx = bx; a.By = by;
                a.Age = 0;
                a.Life = Mathf.Max(1, life);
                return;
            }
        }

        void Outline(float th, float r, float thick, out float x, out float y)
        {
            x = ecx + Mathf.Cos(th) * (MaskHalfW + thick) * r;
            y = ecy + Mathf.Sin(th) * (MaskHalfH + thick) * r;
        }

        int Live()
        {
            int n = 0;
            for (int i = 0; i < MaxArcs; i++) if (arcs[i].Live) n++;
            return n;
        }

        void KillAll()
        {
            for (int i = 0; i < MaxArcs; i++) arcs[i].Live = false;
        }

        static float Thick(int tier) => tier >= 3 ? 8f : tier == 2 ? 6f : 4f;
        static float Sign() => Random.value < 0.5f ? -1f : 1f;
        static float Clamp(float v, int size) => Mathf.Clamp(v, 1f, size - 2f);

        // ---------- Drawing ----------

        void Draw()
        {
            if (Live() == 0)
            {
                if (!empty)
                {
                    System.Array.Clear(buf, 0, buf.Length);
                    tex.SetPixels32(buf);
                    tex.Apply(false);
                    empty = true;
                }
                return;
            }

            System.Array.Clear(buf, 0, buf.Length);
            System.Array.Clear(lay, 0, lay.Length);

            for (int i = 0; i < MaxArcs; i++)
            {
                if (!arcs[i].Live) continue;
                Arc a = arcs[i];
                bool fading = a.Life > 1 && a.Age == a.Life - 1;
                Color32 core, halo, bCore, bHalo;
                if (a.Gold)
                {
                    core = fading ? SurgeContext.GoldLight : SurgeContext.FlameWhite;
                    halo = fading ? SurgeContext.Gold : SurgeContext.GoldLight;
                    bCore = fading ? SurgeContext.Gold : SurgeContext.GoldLight;
                    bHalo = fading ? SurgeContext.GoldDark : SurgeContext.Gold;
                }
                else
                {
                    core = fading ? SurgeContext.TealLight : SurgeContext.FlameWhite;
                    halo = fading ? SurgeContext.Teal : SurgeContext.TealLight;
                    bCore = fading ? SurgeContext.Teal : SurgeContext.TealLight;
                    bHalo = fading ? SurgeContext.TealDark : SurgeContext.Teal;
                }

                float dx = a.Bx - a.Ax, dy = a.By - a.Ay;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                int levels = len < 30f ? 4 : MaxLevels;
                int n = Displace(xs, ys, levels, a.Ax, a.Ay, a.Bx, a.By, len);
                Poly(xs, ys, n, core, halo);

                if (Random.value < BranchChance)
                {
                    int k = Random.Range(n / 4, 3 * n / 4 + 1);
                    float tx = xs[k + 1] - xs[k - 1], ty = ys[k + 1] - ys[k - 1];
                    float tl = Mathf.Sqrt(tx * tx + ty * ty);
                    if (tl < 0.001f) { tx = dx; ty = dy; tl = Mathf.Max(len, 0.001f); }
                    tx /= tl; ty /= tl;
                    float ang = Sign() * Random.Range(25f, 40f) * Mathf.Deg2Rad;
                    float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                    float rx = tx * c - ty * s, ry = tx * s + ty * c;
                    float bl = len * Random.Range(0.3f, 0.5f);
                    int bn = Displace(bxs, bys, levels - 1, xs[k], ys[k], xs[k] + rx * bl, ys[k] + ry * bl, bl);
                    Poly(bxs, bys, bn, bCore, bHalo);
                }
            }

            tex.SetPixels32(buf);
            tex.Apply(false);
            empty = false;
        }

        /// <summary>Midpoint displacement: fills px/py[0..2^levels] between a and b, each level pushing midpoints along
        /// the local normal by up to r (r starts at a quarter of the length and halves). Returns the segment count.</summary>
        static int Displace(float[] px, float[] py, int levels, float ax, float ay, float bx, float by, float len)
        {
            int n = 1 << levels;
            px[0] = ax; py[0] = ay;
            px[n] = bx; py[n] = by;
            float r = 0.25f * len;
            for (int s = n; s > 1; s >>= 1)
            {
                int h = s >> 1;
                for (int i = 0; i < n; i += s)
                {
                    float x0 = px[i], y0 = py[i], x1 = px[i + s], y1 = py[i + s];
                    float dx = x1 - x0, dy = y1 - y0;
                    float l = Mathf.Sqrt(dx * dx + dy * dy);
                    float nx = 0f, ny = 0f;
                    if (l > 0.001f) { nx = -dy / l; ny = dx / l; }
                    float o = Random.Range(-r, r);
                    px[i + h] = (x0 + x1) * 0.5f + nx * o;
                    py[i + h] = (y0 + y1) * 0.5f + ny * o;
                }
                r *= 0.5f;
            }
            return n;
        }

        void Poly(float[] px, float[] py, int n, Color32 core, Color32 halo)
        {
            for (int i = 0; i < n; i++)
                Line(Mathf.FloorToInt(px[i]), Mathf.FloorToInt(py[i]), Mathf.FloorToInt(px[i + 1]), Mathf.FloorToInt(py[i + 1]), core, halo);
        }

        /// <summary>Bresenham: a 1 px core with its 4-neighbour halo.</summary>
        void Line(int x0, int y0, int x1, int y1, Color32 core, Color32 halo)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            while (true)
            {
                Core(x0, y0, core);
                Halo(x0 + 1, y0, halo);
                Halo(x0 - 1, y0, halo);
                Halo(x0, y0 + 1, halo);
                Halo(x0, y0 - 1, halo);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        void Core(int x, int y, Color32 c)
        {
            if ((uint)x >= W || (uint)y >= H) return;
            int i = y * W + x;
            buf[i] = c;
            lay[i] = 2;
        }

        void Halo(int x, int y, Color32 c)
        {
            if ((uint)x >= W || (uint)y >= H) return;
            int i = y * W + x;
            if (lay[i] >= 2) return;
            buf[i] = c;
            lay[i] = 1;
        }
    }
}
