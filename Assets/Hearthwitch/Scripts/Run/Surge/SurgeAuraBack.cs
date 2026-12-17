using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The flame aura behind her body (design/art/surge/surge-direction.md, "SurgeAuraBack"): a stepped, banded
    /// teardrop that hugs the shared body mask (an ellipse 31 px above her feet, 11 x 31 px half-axes), thin at the
    /// feet with a ground flare, widest at the shoulders, with sharp side licks and 5-7 tongues that lean inward and
    /// rise above her hat. Every frame is pre-baked once (static pixel cache, so later surges only upload): 6-frame
    /// loops per tier (T1 teal, T2 gold with a white rim, T3 white-hot core), ignition frames at 130 % / 115 % per
    /// tier crossing, a brightened hit-stop hold, the release flare, a 60 % sustain loop and three out steps.
    /// Tick only picks a sprite from the clock (one renderer, under Follow, sorting SurgeOrder.AuraBack).
    /// </summary>
    public sealed class SurgeAuraBack : SurgeLayer
    {
        // ---------- Canvas (art px; row Foot is her feet, column W/2 her centre line) ----------
        const int W = 92, H = 160, Foot = 2, Loop = 6;
        const float BodyA = 11f, BodyB = 31f, BodyCy = 31f, HeadY = 62f;

        // ---------- Timing (seconds on the surge clock) ----------
        const float Fps1 = 8f, Fps2 = 12f, Fps3 = 15f, FpsSustain = 8f, FpsMini = 12f;
        const float IgnStep = 1f / 15f;            // one ignition frame (shortened for short tiers)
        const float FlareTime = 0.15f;             // release flare before the sustain
        const float OutStep = 0.1f;                // 3 steps out after Settle
        const float SputterLead = 0.3f;            // the aura sputters this long before Tier 1
        const float MiniHold = 0.35f, MiniOutStep = 0.1f;

        // ---------- Frame layout ----------
        const int FT1 = 0, FT2 = 6, FT3 = 12, FSus = 18, FIgn = 24, FHit = 33, FOut = 34, FSput = 37, FullCount = 39;
        const int MLoop = 0, MFlare = 6, MOut = 8, MiniCount = 10;

        static Color32[][] fullCache, miniCache;

        SpriteRenderer sr;
        Sprite[] frames;
        Sprite shown;
        int jitter;

        // ---------- Styles ----------
        sealed class Style
        {
            public float S, Ht, Scale = 1f;
            public int N, Scroll, Seed;
            public float Wob = 1.5f, Lick = 0.5f, Tw = 1.5f, MinW = 5f, Lean = 0.35f, Sway = 0.6f, Vt = 0.75f, Dig = 0.8f;
            public bool Wisps = true, Bright;
            /// <summary>Pixels nearer the body than this take band 0 (a 1 px rim); 0 = no rim.</summary>
            public float Rim;
            public Color32[] Bands;
            /// <summary>Band k holds t below Cuts[k] (t: 0 at the body, 1 at the outer edge; inside the body t = -1).</summary>
            public float[] Cuts;
            /// <summary>Band indices of the gold/teal seam (dithered); -1 = none.</summary>
            public int Gold = -1, Teal = -1;

            public Style With(float scale, bool bright)
            {
                var s = (Style)MemberwiseClone();
                s.Scale = scale;
                s.Bright = bright;
                return s;
            }
        }

        static readonly Style T1 = new Style
        {
            S = 4f, Ht = 14f, N = 6, Scroll = 2, Seed = 1, Wob = 1.6f, Tw = 1.1f, MinW = 4f, Lean = 0.35f,
            Bands = new[] { SurgeContext.TealLight, SurgeContext.Teal }, Cuts = new[] { 0.34f, 1f },
        };
        static readonly Style T2 = new Style
        {
            S = 7f, Ht = 24f, N = 6, Scroll = 3, Seed = 2, Wob = 1.6f, MinW = 6f, Lean = 0.35f, Rim = 1.2f,
            Bands = new[] { SurgeContext.FlameWhite, SurgeContext.Gold, SurgeContext.Teal }, Cuts = new[] { 0f, 0.5f, 1f },
            Gold = 1, Teal = 2,
        };
        static readonly Style T3 = new Style
        {
            S = 10f, Ht = 40f, N = 7, Scroll = 4, Seed = 3, Wob = 2f, MinW = 7f, Lean = 0.5f,
            Bands = new[] { SurgeContext.FlameWhite, SurgeContext.GoldLight, SurgeContext.Gold, SurgeContext.Teal },
            Cuts = new[] { 0.24f, 0.42f, 0.64f, 1f }, Gold = 2, Teal = 3,
        };
        /// <summary>The hit-stop hero frame: the T3 flame inverted, black with a gold edge, round her white-hot silhouette
        /// on the black world (SurgeDim at full ink, SurgeRim's FlameWhite body).</summary>
        static readonly Style HitInk = new Style
        {
            S = 10f, Ht = 40f, N = 7, Scroll = 4, Seed = 3, Wob = 2f, MinW = 7f, Lean = 0.5f, Wisps = false,
            Bands = new[] { SurgeContext.Ink, SurgeContext.Gold, SurgeContext.GoldLight }, Cuts = new[] { 0.8f, 0.93f, 1f },
        };
        static readonly Style Sustain = new Style
        {
            S = 5f, Ht = 18f, N = 6, Scroll = 2, Seed = 4, Wob = 1.4f, MinW = 6f, Rim = 1.2f,
            Bands = new[] { SurgeContext.GoldLight, SurgeContext.Gold, SurgeContext.Teal }, Cuts = new[] { 0f, 0.46f, 1f },
            Gold = 1, Teal = 2,
        };
        static readonly Style Mini = new Style
        {
            S = 5f, Ht = 18f, N = 6, Scroll = 3, Seed = 5, Wob = 1.4f, MinW = 6f, Rim = 1.2f,
            Bands = new[] { SurgeContext.FlameWhite, SurgeContext.Gold, SurgeContext.Teal }, Cuts = new[] { 0f, 0.5f, 1f },
            Gold = 1, Teal = 2,
        };
        static readonly Style Out1 = new Style
        {
            S = 4f, Ht = 11f, N = 5, Scroll = 2, Seed = 4, Wob = 1f, MinW = 5f, Rim = 1.2f, Wisps = false,
            Bands = new[] { SurgeContext.Gold, SurgeContext.Teal }, Cuts = new[] { 0f, 1f },
        };
        static readonly Style Out2 = new Style
        {
            S = 3f, Ht = 6f, N = 4, Scroll = 2, Seed = 4, Wob = 0.8f, MinW = 4f, Wisps = false,
            Bands = new[] { SurgeContext.Teal }, Cuts = new[] { 1f },
        };
        static readonly Style Out3 = new Style
        {
            S = 2f, Ht = 3f, N = 3, Scroll = 2, Seed = 4, Wob = 0.5f, MinW = 3f, Wisps = false,
            Bands = new[] { SurgeContext.TealDark }, Cuts = new[] { 1f },
        };
        static readonly Style Sputter = new Style
        {
            S = 2.5f, Ht = 5f, N = 4, Scroll = 2, Seed = 6, Wob = 0.8f, Tw = 1.1f, MinW = 3f, Wisps = false,
            Bands = new[] { SurgeContext.TealLight, SurgeContext.Teal }, Cuts = new[] { 0.3f, 1f },
        };

        // ---------- Layer ----------
        public override void Build(SurgeContext ctx)
        {
            Color32[][] px;
            if (ctx.Mini) { if (miniCache == null) miniCache = BakeMini(); px = miniCache; }
            else { if (fullCache == null) fullCache = BakeFull(); px = fullCache; }

            var pivot = new Vector2(0.5f, Foot / (float)H);
            frames = new Sprite[px.Length];
            for (int k = 0; k < px.Length; k++) frames[k] = ctx.Bake(W, H, px[k], pivot, "SurgeAuraBack");

            sr = ctx.Renderer("SurgeAuraBack", ctx.Follow, null, SurgeOrder.AuraBack);
            sr.enabled = false;
            shown = null;
            jitter = 0;
        }

        public override void Tick(SurgeContext ctx)
        {
            if (sr == null || frames == null) return;
            int jit;
            int idx = ctx.Mini ? PickMini(ctx, out jit) : Pick(ctx, out jit);
            Sprite s = idx >= 0 ? frames[idx] : null;
            if (s != shown)
            {
                shown = s;
                sr.sprite = s;
                sr.enabled = s != null;
            }
            if (jit != jitter)
            {
                jitter = jit;
                sr.transform.localPosition = new Vector3(jit * SurgeContext.Px, 0f, 0f);
            }
        }

        public override void End(SurgeContext ctx)
        {
            if (sr != null)
            {
                sr.enabled = false;
                sr.sprite = null;
            }
            shown = null;
        }

        /// <summary>Frame index for Full / Repeat from the clock (-1 = nothing). jit: whole-pixel x jitter.</summary>
        int Pick(SurgeContext ctx, out int jit)
        {
            jit = 0;
            var B = ctx.B;
            float t = ctx.T;
            bool calm = ctx.ReduceFlashing;

            if (t < B.Tier1)
            {
                // the lantern gutters: a tiny aura sputters on and off just before it catches
                float lead = Mathf.Min(SputterLead, (B.Tier1 - B.Gather) * 0.5f);
                if (t < B.Tier1 - lead) return -1;
                int k = Mathf.FloorToInt(t * 12f);
                return k % 3 == 2 ? -1 : FSput + (k & 1);
            }

            if (t < B.HitStop)
            {
                int tier = t >= B.Tier3 ? 3 : t >= B.Tier2 ? 2 : 1;
                float start = tier == 3 ? B.Tier3 : tier == 2 ? B.Tier2 : B.Tier1;
                float end = tier == 3 ? B.HitStop : tier == 2 ? B.Tier3 : B.Tier2;
                float step = Mathf.Min(IgnStep, Mathf.Max(0.01f, (end - start) / 6f));
                float r = t - start;
                if (r < 3f * step && !ctx.Skipped)
                {
                    int k = Mathf.Min(2, Mathf.FloorToInt(r / step));
                    jit = k == 0 ? 1 : k == 1 ? -1 : 0;
                    return FIgn + (tier - 1) * 3 + (calm ? 2 : k);
                }
                float fps = tier == 3 ? Fps3 : tier == 2 ? Fps2 : Fps1;
                int baseIdx = tier == 3 ? FT3 : tier == 2 ? FT2 : FT1;
                return baseIdx + Mathf.FloorToInt(t * fps) % Loop;
            }

            // hit-stop: one T3 frame held, white-hot
            if (t < B.Release) return calm ? FT3 + 2 : FHit;

            float rr = t - B.Release;
            if (rr < FlareTime)
            {
                int k = Mathf.FloorToInt(rr * 15f) & 1;
                jit = k == 0 ? 1 : -1;
                return FIgn + 6 + (calm ? 2 : k);
            }
            if (t < B.Settle) return FSus + Mathf.FloorToInt(t * FpsSustain) % Loop;

            float ro = t - B.Settle;
            if (ro < 3f * OutStep) return FOut + Mathf.Min(2, Mathf.FloorToInt(ro / OutStep));
            return -1;
        }

        /// <summary>Mini: a sustain-sized flare in T2 colours (2 flared frames first), then out in 2 steps.</summary>
        int PickMini(SurgeContext ctx, out int jit)
        {
            jit = 0;
            float r = ctx.T - ctx.B.Release;
            if (r < 0f) return -1;
            if (r < 2f * IgnStep)
            {
                int k = Mathf.Min(1, Mathf.FloorToInt(r / IgnStep));
                jit = k == 0 ? 1 : -1;
                return ctx.ReduceFlashing ? MLoop + k : MFlare + k;
            }
            if (r < MiniHold) return MLoop + Mathf.FloorToInt(ctx.T * FpsMini) % Loop;
            float ro = r - MiniHold;
            if (ro < 2f * MiniOutStep) return MOut + Mathf.Min(1, Mathf.FloorToInt(ro / MiniOutStep));
            return -1;
        }

        // ---------- Bake ----------
        static Color32[][] BakeFull()
        {
            var o = new Color32[FullCount][];
            for (int f = 0; f < Loop; f++)
            {
                o[FT1 + f] = Frame(T1, f);
                o[FT2 + f] = Frame(T2, f);
                o[FT3 + f] = Frame(T3, f);
                o[FSus + f] = Frame(Sustain, f);
            }
            Style[] tiers = { T1, T2, T3 };
            for (int k = 0; k < 3; k++)
            {
                o[FIgn + k * 3] = Frame(tiers[k].With(1.3f, true), 0);
                o[FIgn + k * 3 + 1] = Frame(tiers[k].With(1.3f, true), 3);
                o[FIgn + k * 3 + 2] = Frame(tiers[k].With(1.15f, false), 1);
            }
            o[FHit] = Frame(HitInk, 2);
            o[FOut] = Frame(Out1, 0);
            o[FOut + 1] = Frame(Out2, 0);
            o[FOut + 2] = Frame(Out3, 0);
            o[FSput] = Frame(Sputter, 0);
            o[FSput + 1] = Frame(Sputter, 3);
            return o;
        }

        static Color32[][] BakeMini()
        {
            var o = new Color32[MiniCount][];
            for (int f = 0; f < Loop; f++) o[MLoop + f] = Frame(Mini, f);
            o[MFlare] = Frame(Mini.With(1.3f, true), 0);
            o[MFlare + 1] = Frame(Mini.With(1.3f, true), 3);
            o[MOut] = Frame(Out1, 0);
            o[MOut + 1] = Frame(Out2, 0);
            return o;
        }

        // scratch (Build time only)
        static float[] tb;
        static sbyte[] band;
        static bool[] outside;
        static int[] stack;

        static Color32[] Frame(Style st, int f)
        {
            if (tb == null)
            {
                tb = new float[W * H];
                band = new sbyte[W * H];
                outside = new bool[W * H];
                stack = new int[4 * W * H + 2 * (W + H)];
            }
            var px = new Color32[W * H];
            Render(st, f);
            Finish(st, px);
            return px;
        }

        /// <summary>Fills tb with the band coordinate t per pixel (9 = empty) for loop frame f.</summary>
        static void Render(Style st, int f)
        {
            float S = st.S * (1f + (st.Scale - 1f) * 0.6f), Ht = st.Ht * st.Scale;
            for (int p = 0; p < W * H; p++) tb[p] = 9f;

            // noise and licks scroll up st.Scroll px a frame and repeat after Loop frames
            int per = Loop * st.Scroll;
            const int cellsY = 3;
            float cellH = per / (float)cellsY;
            float lickPeriod = per / 2f;

            // 1. the body-hugging teardrop
            int halfX = Mathf.Min(W / 2, Mathf.CeilToInt(BodyA + S * 2f + 3f));
            int topJ = Mathf.Min(H - 1, Mathf.CeilToInt(HeadY + S * 1.6f + 4f) + Foot);
            for (int j = Foot; j <= topJ; j++)
            {
                float y = j - Foot + 0.5f;
                for (int i = W / 2 - halfX; i < W / 2 + halfX; i++)
                {
                    float x = i + 0.5f - W * 0.5f;
                    float bd = BodyDist(x, y);
                    float t;
                    if (bd < 0f) t = -1f;
                    else
                    {
                        // thin at the feet, full at the shoulders, thinner over the head (the tongues own the top)
                        float reach = (2.5f + (S - 2.5f) * Smooth(y / 42f)) * (1f - 0.5f * Smooth((y - 54f) / 12f));
                        // side licks: sawtooth bulges that climb (sharp at their tops)
                        float lv = (y - st.Scroll * f) / lickPeriod + (x < 0f ? 0.13f : 0.61f);
                        int li = Mathf.FloorToInt(lv);
                        float lk = lv - li;
                        float la = 0.4f + 0.8f * Hash(st.Seed * 3 + (x < 0f ? 1 : 2), ((li % 2) + 2) % 2);
                        float lick = Mathf.Abs(x) > 4f ? st.Lick * S * la * lk * lk * Smooth((y - 6f) / 24f) : 0f;
                        // streaky noise, stronger toward the edge so the inner bands stay clean
                        float t0 = Mathf.Clamp01(bd / reach);
                        float wob = (VNoise(x / 3.5f + 40f, (y - st.Scroll * f) / cellH, cellsY, st.Seed) - 0.5f)
                                    * 2f * st.Wob * (0.25f + 0.75f * t0);
                        t = (bd - lick + wob) / reach;
                        if (st.Rim > 0f && bd < st.Rim) t = -1f;
                    }
                    if (y < 2f)
                    {
                        // ground flare: a flat 2-row strip wider than her feet
                        float fw = 6f + S * 1.4f - (y > 1f ? 3f : 0f);
                        float ft = Mathf.Max(0.3f, Mathf.Abs(x) / fw);
                        if (ft < 1f && ft < t) t = ft;
                    }
                    tb[j * W + i] = t;
                }
            }

            // 2. tongues: each grows 2-4 px a frame, then its tip pinches off and rises as a wisp
            float half = BodyA + S * 0.55f, spacing = 2f * half / st.N;
            for (int k = 0; k < st.N; k++)
            {
                float n = Hash(st.Seed * 7 + k, 3);
                int o = Mathf.FloorToInt(Hash(st.Seed * 7 + k, 5) * Loop) % Loop;
                int g = (f + o) % Loop;
                float c = -half + spacing * (k + 0.5f) + (Hash(st.Seed, k) - 0.5f) * spacing * 0.4f;
                float u = Mathf.Abs(c) / half;
                float amp = (1f - 0.55f * u * u) * (0.7f + 0.3f * n * n);
                int ci = Mathf.Clamp(Mathf.RoundToInt(c + W * 0.5f - 0.5f), 0, W - 1);
                int top = -1;
                for (int j = H - 1; j >= 0; j--) if (tb[j * W + ci] < 1f) { top = j - Foot; break; }
                if (top < 0) continue;

                float baseY = top - S * st.Dig - 1f;
                float tipFull = HeadY + Ht * amp;
                float L = Mathf.Max(3f, tipFull - baseY);
                float wb = Mathf.Max(st.MinW, spacing * st.Tw) * (0.85f + 0.3f * n);
                float leanPx = (c > 0f ? -1f : c < 0f ? 1f : 0f) * (Mathf.Abs(c) * st.Lean + 1f);
                float sway = (((f + k) & 1) != 0 ? 1f : -1f) * st.Sway;
                float grow = 0.5f + 0.1f * g;
                Tongue(c, baseY, L * grow, wb, leanPx * grow, sway, 0f, st.Vt);
                if (st.Wisps && g <= 1)
                {
                    float tipX = c + leanPx, tipY = baseY + L + 1f + 4f * g;
                    Tongue(tipX, tipY, S * (g == 0 ? 0.8f : 0.55f), S * (g == 0 ? 0.5f : 0.38f), 0f, 0f, 0.4f, st.Vt);
                }
            }

            // 3. quantize into hard bands
            int nb = st.Bands.Length;
            for (int p = 0; p < W * H; p++)
            {
                float t = tb[p];
                if (t >= 1f) { band[p] = -1; continue; }
                int b = nb - 1;
                for (int k = 0; k < nb; k++) if (t < st.Cuts[k]) { b = k; break; }
                band[p] = (sbyte)b;
            }
        }

        /// <summary>A flame tongue: base centre (cx, by) in px above her feet, length L, base width wb, tip offset
        /// lean (curving in), an S-curve sway. Writes the lower t (white core low and centred, teal toward the tip).</summary>
        static void Tongue(float cx, float by, float L, float wb, float lean, float sway, float tmin, float vt)
        {
            if (L <= 0.5f) return;
            int j0 = Mathf.Max(0, Mathf.FloorToInt(by + Foot)), j1 = Mathf.Min(H - 1, Mathf.CeilToInt(by + L + Foot));
            for (int j = j0; j <= j1; j++)
            {
                float y = j - Foot + 0.5f, v = (y - by) / L;
                if (v < 0f || v > 1f) continue;
                float xc = cx + lean * Mathf.Pow(v, 1.6f) + sway * Mathf.Sin(Mathf.PI * v);
                float hw = wb * 0.5f * Mathf.Pow(1f - v, 0.85f) + 0.35f;
                int i0 = Mathf.Max(0, Mathf.FloorToInt(xc - hw + W * 0.5f));
                int i1 = Mathf.Min(W - 1, Mathf.CeilToInt(xc + hw + W * 0.5f));
                for (int i = i0; i <= i1; i++)
                {
                    float x = i + 0.5f - W * 0.5f, dx = Mathf.Abs(x - xc) / hw;
                    if (dx >= 1f) continue;
                    float t = Mathf.Max(tmin, Mathf.Max(dx * 0.92f, vt * Mathf.Pow(v, 1.5f)));
                    int p = j * W + i;
                    if (t < tb[p]) tb[p] = t;
                }
            }
        }

        static int At(int i, int j) => i < 0 || j < 0 || i >= W || j >= H ? -1 : band[j * W + i];

        /// <summary>Cleans the band map (orphans, pinholes, enclosed holes), outlines it and writes colours.</summary>
        static void Finish(Style st, Color32[] px)
        {
            int nb = st.Bands.Length;

            // orphan pixels out, pinholes filled
            for (int pass = 0; pass < 2; pass++)
                for (int j = 0; j < H; j++)
                    for (int i = 0; i < W; i++)
                    {
                        int v = At(i, j), n = 0, mx = -1;
                        int w = At(i + 1, j); if (w >= 0) { n++; if (w > mx) mx = w; }
                        w = At(i - 1, j); if (w >= 0) { n++; if (w > mx) mx = w; }
                        w = At(i, j + 1); if (w >= 0) { n++; if (w > mx) mx = w; }
                        w = At(i, j - 1); if (w >= 0) { n++; if (w > mx) mx = w; }
                        if (v >= 0 && n == 0) band[j * W + i] = -1;
                        else if (v < 0 && n >= 3) band[j * W + i] = (sbyte)mx;
                    }

            // enclosed holes closed: flood the outside from the border
            for (int p = 0; p < W * H; p++) outside[p] = false;
            int sp = 0;
            for (int i = 0; i < W; i++) { stack[sp++] = i; stack[sp++] = (H - 1) * W + i; }
            for (int j = 0; j < H; j++) { stack[sp++] = j * W; stack[sp++] = j * W + W - 1; }
            while (sp > 0)
            {
                int p = stack[--sp];
                if (outside[p] || band[p] >= 0) continue;
                outside[p] = true;
                int i = p % W, j = p / W;
                if (i > 0 && !outside[p - 1]) stack[sp++] = p - 1;
                if (i < W - 1 && !outside[p + 1]) stack[sp++] = p + 1;
                if (j > 0 && !outside[p - W]) stack[sp++] = p - W;
                if (j < H - 1 && !outside[p + W]) stack[sp++] = p + W;
            }
            for (int p = 0; p < W * H; p++) if (band[p] < 0 && !outside[p]) band[p] = (sbyte)(nb - 1);

            // single-pixel band specks join a neighbouring band (outer first)
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    int v = At(i, j);
                    if (v < 0) continue;
                    bool same = false;
                    int up = -1, dn = -1;
                    for (int q = 0; q < 4; q++)
                    {
                        int w = q == 0 ? At(i + 1, j) : q == 1 ? At(i - 1, j) : q == 2 ? At(i, j + 1) : At(i, j - 1);
                        if (w == v) same = true;
                        else if (w == v + 1) up = w;
                        else if (w == v - 1) dn = w;
                    }
                    if (!same) band[j * W + i] = (sbyte)(up >= 0 ? up : dn >= 0 ? dn : v);
                }

            // 1 px dark-teal outline, Bayer seam between gold and teal, colours
            var clear = new Color32(0, 0, 0, 0);
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    int p = j * W + i, v = band[p];
                    if (v < 0) { px[p] = clear; continue; }
                    bool edge = At(i + 1, j) < 0 || At(i - 1, j) < 0 || At(i, j + 1) < 0 || (j != Foot && At(i, j - 1) < 0);
                    if (edge) { px[p] = SurgeContext.TealDark; continue; }
                    int b = v;
                    if (st.Gold >= 0 && v == st.Gold && SurgeContext.Bayer(i, j) < 8
                        && (At(i + 1, j) == st.Teal || At(i - 1, j) == st.Teal || At(i, j + 1) == st.Teal || At(i, j - 1) == st.Teal))
                        b = st.Teal;
                    Color32 c = st.Bands[b];
                    px[p] = st.Bright ? Brighter(c) : c;
                }
        }

        // ---------- Helpers ----------
        /// <summary>One step toward flame white (the hit-stop and ignition frames).</summary>
        static Color32 Brighter(Color32 c)
        {
            if (Same(c, SurgeContext.GoldLight) || Same(c, SurgeContext.TealLight)) return SurgeContext.FlameWhite;
            if (Same(c, SurgeContext.Gold)) return SurgeContext.GoldLight;
            if (Same(c, SurgeContext.GoldDark)) return SurgeContext.Gold;
            if (Same(c, SurgeContext.Teal)) return SurgeContext.TealLight;
            if (Same(c, SurgeContext.TealDark)) return SurgeContext.Teal;
            return c;
        }

        static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        /// <summary>Signed distance (px, approx.) from a point above her feet to the body ellipse; negative inside.</summary>
        static float BodyDist(float x, float y)
        {
            float ey = y - BodyCy;
            float r = Mathf.Sqrt(x * x / (BodyA * BodyA) + ey * ey / (BodyB * BodyB));
            if (r < 1e-4f) return -BodyA;
            float gx = x / (BodyA * BodyA * r), gy = ey / (BodyB * BodyB * r);
            return (r - 1f) / Mathf.Sqrt(gx * gx + gy * gy);
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Deterministic hash of two ints to 0..1.</summary>
        static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        /// <summary>Value noise, periodic in y over py cells (so the upward scroll loops).</summary>
        static float VNoise(float x, float y, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            int yA = ((y0 % py) + py) % py, yB = (yA + 1) % py;
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
            int xs = x0 + seed * 131;
            float a = Hash(xs, yA), b = Hash(xs + 1, yA), c = Hash(xs, yB), d = Hash(xs + 1, yB);
            return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
        }
    }
}
