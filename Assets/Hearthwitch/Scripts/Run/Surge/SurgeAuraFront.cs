using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The aura IN FRONT of her (design/art/surge/surge-direction.md): low flame licks over the outer 2-3 px of the
    /// shared body mask and in front of her legs and skirt hem, so the back aura's flames seem to wrap round her; and
    /// wisps that pinch off the tongue tips and rise, shrinking and cooling (flame white, gold, teal, dark teal).
    /// Licks: 6 baked frames per tier (T1 teal at 8 fps, T2 gold/teal at 12, T3 white/gold at 15), a thin sustain
    /// after the release until Settle, then out in two steps. Coverage of the body mask is held under ~22 %.
    /// Wisps: a pool of struct wisps on tiny baked blobs, stepped every 1/12 s; a ring of them flung out at Release.
    /// Mini: four wisps rising from her for ~0.6 s, no licks.
    /// </summary>
    public sealed class SurgeAuraFront : SurgeLayer
    {
        // ---------- Canvas (art px): her feet at row FootY, centre column edge at Cx ----------
        const int W = 48, H = 84, FootY = 4;
        const float Cx = 24f;
        // shared body mask: ellipse centred 31 px above her feet, half-width 11, half-height 31
        const float EllCy = 31f, EllA = 11f, EllB = 31f;
        /// <summary>Below this height (px above her feet) licks may cross her body: legs and skirt hem.</summary>
        const int HemTop = 14;
        const int Frames = 6;
        /// <summary>Most of the mask's area the licks may cover in one frame (she stays readable).</summary>
        const float CoverMax = 0.22f * Mathf.PI * EllA * EllB;

        // ---------- Timing ----------
        const float Step = 1f / 12f;      // wisp step
        const float OutStep = 0.12f;      // each of the two fade-out steps after Settle
        static readonly float[] Fps = { 8f, 12f, 15f, 12f }; // T1, T2, T3, sustain
        /// <summary>Back-aura tongue height above her head per tier (wisps pinch off up there).</summary>
        static readonly float[] AboveHead = { 14f, 24f, 40f };

        // ---------- Wisps ----------
        const int Pool = 24, ChargeCap = 8;
        // blob shapes, big to small (row 0 is the bottom; pointed top)
        static readonly string[][] BlobRows =
        {
            new[] { ".X.", "XXX", "XXX", ".X.", ".X." }, // 3x5
            new[] { ".X.", "XXX", "XXX", ".X." },        // 3x4
            new[] { "XX", "XX", "X." },                  // 2x3
            new[] { "XX", "XX" },                        // 2x2
            new[] { "X", "X" },                          // 1x2
            new[] { "X" },                               // 1x1
        };
        const int Smallest = 5;

        struct Wisp
        {
            public bool On, Charge, Ring;
            public int X, Y, Vx, Vy, Age, Life, Size0;
        }

        struct Spec
        {
            public int Side, SideH, SideW, Climb, Hem, HemH, HemW, Top, TopH, Band;
            public Color32 Core, Mid, Edge;
        }

        Sprite[][] sets;      // 0..2 tiers, 3 sustain; Frames each
        Sprite[] outs;        // the two fade-out steps
        SpriteRenderer licks;
        int curSet = -2;
        float lickClock;
        Sprite shown;

        Wisp[] wisps;
        SpriteRenderer[] wr;
        Sprite[] blobs;
        int[] blobW;
        Color[] ramp;
        float stepAcc;
        int stepCount, miniSpawned;

        // bake scratch (Build only)
        int[] rank;
        Color32[] px;

        // =====================================================================================================
        public override void Build(SurgeContext ctx)
        {
            // ---- licks (the Mini never shows them: no bake) ----
            if (!ctx.Mini)
            {
                rank = new int[W * H];
                px = new Color32[W * H];
                sets = new Sprite[4][];
                var pivot = new Vector2(Cx / W, FootY / (float)H);
                for (int s = 0; s < 4; s++)
                {
                    var sp = MakeSpec(s);
                    sets[s] = new Sprite[Frames];
                    for (int f = 0; f < Frames; f++)
                        sets[s][f] = BakeFrame(ctx, sp, f, 1f, 101 + s * 37, pivot, "SurgeFront" + s + "_" + f);
                }
                var sus = MakeSpec(3);
                outs = new[]
                {
                    BakeFrame(ctx, sus, 1, 0.55f, 101 + 3 * 37, pivot, "SurgeFrontOut0"),
                    BakeFrame(ctx, sus, 3, 0.25f, 101 + 3 * 37, pivot, "SurgeFrontOut1"),
                };
                rank = null;
                px = null;
            }

            licks = ctx.Renderer("AuraFrontLicks", ctx.Follow, null, SurgeOrder.AuraFront);
            licks.enabled = false;

            // ---- wisps ----
            blobs = new Sprite[BlobRows.Length];
            blobW = new int[BlobRows.Length];
            for (int b = 0; b < BlobRows.Length; b++)
            {
                var rows = BlobRows[b];
                int bw = rows[0].Length, bh = rows.Length;
                var bp = new Color32[bw * bh];
                for (int y = 0; y < bh; y++)
                    for (int x = 0; x < bw; x++)
                        bp[y * bw + x] = rows[y][x] == 'X' ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                blobs[b] = ctx.Bake(bw, bh, bp, Vector2.zero, "SurgeWisp" + b);
                blobW[b] = bw;
            }
            ramp = new Color[] { SurgeContext.FlameWhite, SurgeContext.Gold, SurgeContext.Teal, SurgeContext.TealDark };

            wisps = new Wisp[Pool];
            wr = new SpriteRenderer[Pool];
            for (int i = 0; i < Pool; i++)
            {
                wr[i] = ctx.Renderer("AuraFrontWisp", ctx.Follow, blobs[0], SurgeOrder.AuraFront);
                wr[i].enabled = false;
            }
        }

        static Spec MakeSpec(int s)
        {
            switch (s)
            {
                case 0: // T1: small, teal
                    return new Spec { Side = 3, SideH = 4, SideW = 2, Climb = 10, Hem = 3, HemH = 5, HemW = 3, Top = 1, TopH = 5, Band = 2,
                        Core = SurgeContext.TealLight, Mid = SurgeContext.Teal, Edge = SurgeContext.Teal };
                case 1: // T2: x1.4, gold over teal
                    return new Spec { Side = 4, SideH = 6, SideW = 3, Climb = 13, Hem = 4, HemH = 8, HemW = 3, Top = 2, TopH = 8, Band = 3,
                        Core = SurgeContext.Gold, Mid = SurgeContext.Gold, Edge = SurgeContext.Teal };
                case 2: // T3: x2, white-hot
                    return new Spec { Side = 5, SideH = 9, SideW = 4, Climb = 16, Hem = 5, HemH = 12, HemW = 4, Top = 2, TopH = 12, Band = 3,
                        Core = SurgeContext.FlameWhite, Mid = SurgeContext.GoldLight, Edge = SurgeContext.Gold };
                default: // sustain after the release: T1 size, thin, gold cores in teal
                    return new Spec { Side = 2, SideH = 4, SideW = 2, Climb = 10, Hem = 2, HemH = 4, HemW = 3, Top = 1, TopH = 4, Band = 2,
                        Core = SurgeContext.Gold, Mid = SurgeContext.Teal, Edge = SurgeContext.Teal };
            }
        }

        // ---------- Baking ----------
        Sprite BakeFrame(SurgeContext ctx, Spec sp, int f, float hs, int seed, Vector2 pivot, string name)
        {
            float fit = 1f;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Draw(sp, f, hs, fit, seed);
                RemoveOrphans();
                if (Coverage() <= CoverMax) break;
                fit *= 0.85f;
            }
            var clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < px.Length; i++)
            {
                int r = rank[i];
                px[i] = r == 0 ? sp.Core : r == 1 ? sp.Mid : r == 2 ? sp.Edge : clear;
            }
            return ctx.Bake(W, H, px, pivot, name);
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        /// <summary>Half-width of the body mask at a height (px above her feet).</summary>
        static float HalfWidth(float yr)
        {
            float e = (yr - EllCy) / EllB;
            float k = 1f - e * e;
            return k > 0f ? EllA * Mathf.Sqrt(k) : 0f;
        }

        /// <summary>Approximate signed distance (px) to the body mask's edge: negative inside.</summary>
        static float SignedDist(float dx, float yr)
        {
            float ex = dx / EllA, ey = (yr - EllCy) / EllB;
            float r = Mathf.Sqrt(ex * ex + ey * ey);
            if (r < 0.0001f) return -EllA;
            float gx = ex / EllA, gy = ey / EllB;
            float g = Mathf.Sqrt(gx * gx + gy * gy) / r;
            return (r - 1f) / g;
        }

        /// <summary>One frame of licks into rank[] (0 core, 1 mid, 2 edge, 9 empty). The slots come from a fixed seed,
        /// so every frame and every fitting attempt draws the same tongues at a different loop phase.</summary>
        void Draw(Spec sp, int f, float hs, float fit, int seed)
        {
            for (int i = 0; i < rank.Length; i++) rank[i] = 9;
            var rng = new System.Random(seed);
            float p = f / (float)Frames;

            // side licks: climb the silhouette's edge, growing then shrinking as they go (loop-safe, no pop)
            const float yMin = 12f, yMax = 54f;
            float spacing = (yMax - sp.Climb - yMin) / Mathf.Max(1, sp.Side);
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < sp.Side; k++)
                {
                    float seedK = (float)rng.NextDouble();
                    float o = (float)rng.NextDouble() * 1.5f;
                    int wv = rng.Next(2);
                    float q = Frac(seedK + p);
                    float baseY = yMin + spacing * (k + (s > 0 ? 0.75f : 0.25f));
                    int y0 = Mathf.RoundToInt(baseY + q * sp.Climb);
                    float env = Mathf.Sin(Mathf.PI * q);
                    int h = Mathf.RoundToInt(sp.SideH * hs * (0.3f + 0.7f * env));
                    float w = Mathf.Max(1f, (sp.SideW - wv * 0.5f) * fit);
                    SideTongue(s, y0, h, w, o - sp.Band * 0.5f, sp.Band, f + k);
                }

            // hem licks: rooted at her feet, in front of her legs, leaning in
            for (int k = 0; k < sp.Hem; k++)
            {
                float seedK = (float)rng.NextDouble();
                float xj = (float)rng.NextDouble();
                int speed = 1 + (k & 1);
                float q = Frac(seedK + p * speed);
                float x0 = -8f + 16f * (k + 0.5f) / sp.Hem + (xj - 0.5f) * 2f;
                float env = Mathf.Sin(Mathf.PI * q);
                int h = Mathf.RoundToInt(sp.HemH * hs * fit * (0.35f + 0.65f * env));
                int wig = Mathf.RoundToInt(Mathf.Sin(2f * Mathf.PI * q));
                float w = Mathf.Max(1f, sp.HemW * Mathf.Sqrt(fit));
                UpTongue(x0 + wig, 0, h, w, x0 >= 0f ? -0.2f : 0.2f, sp.Band);
            }

            // top licks: off the top of the mask (hat and shoulders), climbing a little; wisps pinch off near here
            for (int k = 0; k < sp.Top; k++)
            {
                float seedK = (float)rng.NextDouble();
                float xj = (float)rng.NextDouble();
                float q = Frac(seedK + p);
                float x0 = (k == 0 ? -3f : 3f) + (xj - 0.5f) * 2f;
                float env = Mathf.Sin(Mathf.PI * q);
                int h = Mathf.RoundToInt(sp.TopH * hs * (0.35f + 0.65f * env));
                int y0 = 57 + Mathf.RoundToInt(q * 3f);
                UpTongue(x0, y0, h, Mathf.Max(1f, (sp.SideW - 1) * fit + 1f), x0 >= 0f ? -0.3f : 0.3f, sp.Band);
            }
        }

        /// <summary>A lick hugging the mask's side s (-1 left, +1 right): it follows the contour upward, tapering to a point.</summary>
        void SideTongue(int s, int y0, int h, float w, float off, int band, int wiggleSeed)
        {
            for (int j = 0; j < h; j++)
            {
                int yr = y0 + j;
                float v = (j + 0.5f) / h;
                float halfW = Mathf.Max(0.5f, w * 0.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - v)));
                float edge = HalfWidth(yr + 0.5f);
                // a 1 px flicker in the upper half
                int wig = v > 0.5f && ((wiggleSeed + j) % 3 == 0) ? 1 : 0;
                float c = s * (edge + off + wig);
                Span(c, halfW, yr, v, band);
            }
        }

        /// <summary>A lick rising straight up from (x0, y0), leaning by lean px per row.</summary>
        void UpTongue(float x0, int y0, int h, float w, float lean, int band)
        {
            for (int j = 0; j < h; j++)
            {
                float v = (j + 0.5f) / h;
                float halfW = Mathf.Max(0.5f, w * 0.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - v)));
                Span(x0 + lean * j, halfW, y0 + j, v, band);
            }
        }

        /// <summary>One row of a tongue: centre c and half-width (px from her centreline), row yr above her feet.</summary>
        void Span(float c, float halfW, int yr, float v, int band)
        {
            int y = yr + FootY;
            if (y < 0 || y >= H) return;
            int x0 = Mathf.FloorToInt(Cx + c - halfW), x1 = Mathf.CeilToInt(Cx + c + halfW);
            for (int x = x0; x <= x1; x++)
            {
                if (x < 0 || x >= W) continue;
                float dx = x + 0.5f - Cx;
                float u = Mathf.Abs(dx - c) / halfW;
                if (u > 1f) continue;
                // never over her face or centre: inside the mask only its outer band, or the legs and hem
                if (yr >= HemTop && SignedDist(dx, yr + 0.5f) < -band) continue;
                int r = Rank(u, v, x, y);
                int i = y * W + x;
                if (r < rank[i]) rank[i] = r;
            }
        }

        /// <summary>Hard stepped bands: core, mid, edge; Bayer-dithered only on the core/mid seam; tips are edge colour.</summary>
        static int Rank(float u, float v, int x, int y)
        {
            if (v > 0.86f) return 2;
            float d = (SurgeContext.Bayer(x, y) / 15f - 0.5f) * 0.2f;
            if (u < 0.55f + d && v < 0.66f) return 0;
            if (u < 0.85f) return 1;
            return 2;
        }

        void RemoveOrphans()
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (rank[i] >= 9) continue;
                    bool n = (x > 0 && rank[i - 1] < 9) || (x < W - 1 && rank[i + 1] < 9)
                          || (y > 0 && rank[i - W] < 9) || (y < H - 1 && rank[i + W] < 9);
                    if (!n) rank[i] = 9;
                }
        }

        /// <summary>Filled pixels inside the body mask.</summary>
        int Coverage()
        {
            int n = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (rank[y * W + x] < 9 && SignedDist(x + 0.5f - Cx, y - FootY + 0.5f) < 0f) n++;
            return n;
        }

        // =====================================================================================================
        public override void Tick(SurgeContext ctx)
        {
            var B = ctx.B;
            if (!ctx.Mini && ctx.Crossed(B.Release)) ReleaseRing();
            if (ctx.Mini) MiniSpawns(ctx);

            stepAcc += ctx.FxDt;
            for (int guard = 0; stepAcc >= Step && guard < 4; guard++)
            {
                stepAcc -= Step;
                StepWisps(ctx);
            }
            if (stepAcc >= Step) stepAcc = 0f;

            UpdateLicks(ctx);
        }

        public override void Skip(SurgeContext ctx)
        {
            // the clock is at the hit-stop: show the T3 licks at once and a few T3 wisps caught mid-rise (held)
            curSet = -2;
            stepCount = 0;
            for (int k = 0; k < 4; k++)
            {
                int i = SpawnCharge(3);
                for (int a = 0; a < k && i >= 0; a++) Advance(i);
            }
        }

        public override void End(SurgeContext ctx)
        {
            if (licks != null) licks.enabled = false;
            if (wr != null)
                for (int i = 0; i < wr.Length; i++)
                    if (wr[i] != null) wr[i].enabled = false;
        }

        // ---------- Licks ----------
        void UpdateLicks(SurgeContext ctx)
        {
            var B = ctx.B;
            float t = ctx.T;
            int set;
            if (ctx.Mini || t < B.Tier1 || ctx.InHitStop) set = -1;
            else if (t < B.Release) set = Mathf.Clamp(ctx.Tier, 1, 3) - 1;
            else if (t < B.Settle) set = 3;
            else if (t < B.Settle + OutStep) set = 4;
            else if (t < B.Settle + 2f * OutStep) set = 5;
            else set = -1;

            if (set != curSet) { curSet = set; lickClock = 0f; }
            else lickClock += ctx.FxDt;

            Sprite spr;
            if (set < 0) spr = null;
            else if (set >= 4) spr = outs[set - 4];
            else spr = sets[set][(int)(lickClock * Fps[set]) % Frames];

            if (spr != shown)
            {
                shown = spr;
                licks.sprite = spr;
                licks.enabled = spr != null;
            }
        }

        // ---------- Wisps ----------
        void StepWisps(SurgeContext ctx)
        {
            for (int i = 0; i < Pool; i++)
                if (wisps[i].On) Advance(i);

            // charge: 1-2 per lick loop at T1/T2, more at T3 (live charge wisps capped)
            var B = ctx.B;
            if (!ctx.Mini && ctx.T >= B.Tier1 && ctx.T < B.HitStop)
            {
                int tier = Mathf.Clamp(ctx.Tier, 1, 3);
                stepCount++;
                int every = tier == 1 ? 6 : tier == 2 ? 4 : 2;
                if (stepCount % every == 0)
                {
                    SpawnCharge(tier);
                    if (UnityEngine.Random.value < (tier == 3 ? 0.5f : 0.25f)) SpawnCharge(tier);
                }
            }
        }

        void Advance(int i)
        {
            ref Wisp w = ref wisps[i];
            w.Age++;
            if (w.Age >= w.Life)
            {
                w.On = false;
                wr[i].enabled = false;
                return;
            }
            w.X += w.Vx;
            w.Y += w.Vy;
            if (w.Ring)
            {
                // flung hard, then slowing; flames still rise
                if (w.Age >= 2) { w.Vx = w.Vx * 2 / 3; w.Vy = Mathf.Max(2, w.Vy * 2 / 3); }
            }
            else if (UnityEngine.Random.value < 0.25f) w.X += UnityEngine.Random.value < 0.5f ? -1 : 1;
            Apply(i);
        }

        void Apply(int i)
        {
            ref Wisp w = ref wisps[i];
            int size = w.Size0 + (Smallest - w.Size0) * w.Age / Mathf.Max(1, w.Life - 1);
            if (size > Smallest) size = Smallest;
            int col = Mathf.Min(ramp.Length - 1, w.Age * ramp.Length / Mathf.Max(1, w.Life));
            var r = wr[i];
            r.sprite = blobs[size];
            r.color = ramp[col];
            r.transform.localPosition = new Vector3((w.X - blobW[size] / 2) * SurgeContext.Px, w.Y * SurgeContext.Px, 0f);
            r.enabled = true;
        }

        int Spawn(int x, int y, int vx, int vy, int life, int size0, bool charge, bool ring)
        {
            for (int i = 0; i < Pool; i++)
            {
                if (wisps[i].On) continue;
                wisps[i] = new Wisp { On = true, Charge = charge, Ring = ring, X = x, Y = y, Vx = vx, Vy = vy, Age = 0, Life = life, Size0 = size0 };
                Apply(i);
                return i;
            }
            return -1;
        }

        int LiveCharge()
        {
            int n = 0;
            for (int i = 0; i < Pool; i++) if (wisps[i].On && wisps[i].Charge) n++;
            return n;
        }

        /// <summary>A wisp pinching off a tongue tip: mostly above her head, sometimes off a side lick.</summary>
        int SpawnCharge(int tier)
        {
            if (LiveCharge() >= ChargeCap) return -1;
            int x, y;
            if (UnityEngine.Random.value < 0.7f)
            {
                x = UnityEngine.Random.Range(-7, 8);
                y = 62 + Mathf.RoundToInt(AboveHead[tier - 1] * UnityEngine.Random.Range(0.3f, 0.8f));
            }
            else
            {
                int s = UnityEngine.Random.value < 0.5f ? -1 : 1;
                y = UnityEngine.Random.Range(28, 52);
                x = s * (Mathf.RoundToInt(HalfWidth(y + 0.5f)) + UnityEngine.Random.Range(1, 4));
            }
            int size0 = tier >= 3 ? UnityEngine.Random.Range(0, 2) : UnityEngine.Random.Range(1, 3); // 3x5..2x3
            return Spawn(x, y, 0, UnityEngine.Random.Range(3, 5), 6, size0, true, false);
        }

        /// <summary>The release: 10-14 wisps flung out and up from her outline, twice as fast as the charge's.</summary>
        void ReleaseRing()
        {
            int n = UnityEngine.Random.Range(10, 15);
            for (int k = 0; k < n; k++)
            {
                float deg = Mathf.Lerp(-25f, 205f, (k + 0.5f) / n) + UnityEngine.Random.Range(-6f, 6f);
                float a = deg * Mathf.Deg2Rad;
                float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                int x = Mathf.RoundToInt(cs * (EllA + 1f));
                int y = Mathf.RoundToInt(EllCy + sn * (EllB + 1f));
                float speed = UnityEngine.Random.Range(7f, 8.5f);
                int vx = Mathf.RoundToInt(cs * speed);
                int vy = Mathf.RoundToInt(sn * speed) + 2;
                Spawn(x, y, vx, vy, UnityEngine.Random.Range(6, 8), UnityEngine.Random.Range(0, 2), false, true);
            }
        }

        /// <summary>Mini: four wisps rise off her, staggered, all gone by ~0.6 s.</summary>
        void MiniSpawns(SurgeContext ctx)
        {
            while (miniSpawned < 4 && ctx.T >= miniSpawned * 0.08f)
            {
                int s = (miniSpawned & 1) == 0 ? -1 : 1;
                int y = 34 + miniSpawned * 6;
                int x = s * (Mathf.RoundToInt(HalfWidth(y + 0.5f)) - 1);
                Spawn(x, y, 0, UnityEngine.Random.Range(3, 5), 4, 1 + (miniSpawned & 1), true, false);
                miniSpawned++;
            }
        }
    }
}
