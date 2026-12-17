using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The column of light that shoots from her to the sky at the release (design/art/surge/surge-direction.md).
    /// Tier 3: a thin flickering streak rises off the top of her aura. Release: the beam rises from her feet past the
    /// top of the view in 3 baked lengths, holds, then steps thinner (28, 20, 12, 6, 2 px) and fainter, with sparkle
    /// crosses popping beside it, and a 2:1 base flare in front of her feet. World-fixed (under Anchor): it stays
    /// where she stood. The beam body is a baked 16 px tile drawn in Tiled mode, so its height follows the current
    /// view (zoom included) without re-baking or stretching pixels; an 8 px baked taper caps it.
    /// </summary>
    public sealed class SurgeBeam : SurgeLayer
    {
        // ---------- Tuning (seconds on the surge clock, px = art pixels at 35/u) ----------
        const float Px = SurgeContext.Px, Ppu = SurgeContext.Ppu;

        // Tier-3 pre-beam: a 2 px streak off the top of her aura, swapped at 15 fps (holds in the hit-stop).
        const float PreY = 2.0f, PreFps = 15f;
        const int PreFrames = 6, PreMaxLen = 52;
        static readonly int[] PreLen = { 20, 44, 30, 52, 18, 38 };   // 0.57 .. 1.49 u
        static readonly int[] PreOrder = { 0, 3, 1, 5, 2, 4 };        // shuffled, never the same twice in a row
        static readonly int[] PreJitter = { 0, 1, 0, -1 };            // 1 px sideways wobble

        // Release beam: rise in 3 baked lengths, hold, then 4 thinner, fainter steps, then gone.
        const float Rise = 0.05f, Hold = 0.12f, Thin = 0.45f;
        const int RiseSteps = 3, ThinSteps = 4;
        static readonly int[] Widths = { 28, 20, 12, 6, 2 };
        static readonly float[] ThinAlpha = { 1f, 0.85f, 0.7f, 0.5f };
        const int TileH = 16, Taper = 8;
        const float SkyMargin = 2f;                                   // height = view height + 2 u (recomputed)

        // Mini: a 6 px beam 1.6 u tall for 0.15 s, then 2 steps out.
        const float MiniHeight = 1.6f, MiniHold = 0.15f, MiniStep = 0.075f;
        const int MiniWidth = 3, MiniThinWidth = 4;                   // indices into Widths (6 px, 2 px)
        static readonly float[] MiniAlpha = { 0.85f, 0.5f };

        // Base flare: 2:1 ground ellipses, stepped smaller as the beam thins.
        static readonly Vector2Int[] FlareSize = { new Vector2Int(40, 20), new Vector2Int(28, 14), new Vector2Int(20, 10), new Vector2Int(12, 6) };
        const int MiniFlare = 2;

        // Sparkle crosses popping beside the beam as it thins.
        const int SparkMax = 6;
        const float SparkLife = 0.06f;                                // 5 px frame, then 3 px frame
        const float SparkY0 = 2.2f;                                   // above her head

        // ---------- State (all allocated in Build) ----------
        Sprite[] preSprites, bodySprites, capSprites, flareSprites;
        Sprite sparkBig, sparkSmall;
        SpriteRenderer preR, bodyR, capR, flareR;
        readonly SpriteRenderer[] sparkR = new SpriteRenderer[SparkMax];
        readonly float[] sparkAt = new float[SparkMax];
        readonly float[] sparkYFrac = new float[SparkMax];
        readonly int[] sparkX = new int[SparkMax];
        int sparkCount;
        float preY;
        int miniPx;
        int preStep = -1, lastW = -1, lastH = -1, lastFlare = -2;
        float lastA = -1f;

        // ---------- Build ----------
        public override void Build(SurgeContext ctx)
        {
            bool reduce = ctx.ReduceFlashing;
            Color32 hot = reduce ? SurgeContext.GoldLight : SurgeContext.FlameWhite;

            bool mini = ctx.Mini;
            miniPx = Mathf.RoundToInt(MiniHeight * Ppu);

            // Pre-beam streaks (Full / Repeat only).
            if (!mini)
            {
                preSprites = new Sprite[PreFrames];
                for (int f = 0; f < PreFrames; f++) preSprites[f] = Streak(ctx, f, reduce);
                preY = SurgeContext.Snap(PreY);
                preR = ctx.Renderer("BeamPre", ctx.Anchor, preSprites[0], SurgeOrder.Beam);
                preR.enabled = false;
            }

            // Beam tiles and tapers, one per width (Mini bakes only its 6 px and 2 px steps).
            int firstW = mini ? MiniWidth : 0;
            bodySprites = new Sprite[Widths.Length];
            capSprites = new Sprite[Widths.Length];
            for (int i = firstW; i < Widths.Length; i++)
            {
                bodySprites[i] = Body(ctx, Widths[i], hot);
                capSprites[i] = Cap(ctx, Widths[i], hot);
            }
            // Behind her body: she stands in front of her own light.
            bodyR = ctx.Renderer("BeamBody", ctx.Anchor, bodySprites[firstW], SurgeOrder.AuraBack - 1);
            bodyR.drawMode = SpriteDrawMode.Tiled;
            bodyR.tileMode = SpriteTileMode.Continuous;
            bodyR.size = new Vector2(Widths[firstW] * Px, TileH * Px);
            bodyR.enabled = false;
            capR = ctx.Renderer("BeamCap", ctx.Anchor, capSprites[firstW], SurgeOrder.AuraBack - 1);
            capR.enabled = false;

            // Base flare in front of her feet (Mini uses only its two small frames).
            int firstF = mini ? MiniFlare : 0;
            flareSprites = new Sprite[FlareSize.Length];
            for (int i = firstF; i < FlareSize.Length; i++) flareSprites[i] = Flare(ctx, FlareSize[i].x, FlareSize[i].y, hot, i);
            flareR = ctx.Renderer("BeamFlare", ctx.Anchor, flareSprites[firstF], SurgeOrder.Beam);
            flareR.enabled = false;

            // Sparkle crosses (Full / Repeat only).
            sparkCount = 0;
            if (mini) return;
            sparkBig = Cross(ctx, 5, hot);
            sparkSmall = Cross(ctx, 3, hot);
            sparkCount = UnityEngine.Random.Range(4, SparkMax + 1);
            float slot = Thin / Mathf.Max(1, sparkCount);
            for (int i = 0; i < SparkMax; i++)
            {
                sparkR[i] = ctx.Renderer("BeamSpark", ctx.Anchor, sparkBig, SurgeOrder.Beam);
                sparkR[i].enabled = false;
                if (i >= sparkCount) continue;
                float at = Rise + Hold + (i + UnityEngine.Random.Range(0.1f, 0.6f)) * slot;
                sparkAt[i] = at;
                sparkYFrac[i] = UnityEngine.Random.value;
                // centre column beside the beam's width at the pop (1 px clear of it, give or take 2 px)
                int wi = 0;
                State(false, at, out wi, out _, out _, out _);
                int half = Widths[wi] / 2;
                int gap = UnityEngine.Random.Range(-2, 3);
                sparkX[i] = (i & 1) == 0 ? half + 3 + gap : -half - 4 - gap;
            }
        }

        // ---------- Tick ----------
        public override void Tick(SurgeContext ctx)
        {
            float r = ctx.T - ctx.B.Release;

            // Tier-3 pre-beam: frames derive from the clock, frozen at the hit-stop.
            bool pre = !ctx.Mini && r < 0f && ctx.T >= ctx.B.Tier3;
            if (pre)
            {
                int k = Mathf.FloorToInt((Mathf.Min(ctx.T, ctx.B.HitStop) - ctx.B.Tier3) * PreFps);
                if (k < 0) k = 0;
                if (k != preStep)
                {
                    preStep = k;
                    preR.sprite = preSprites[PreOrder[k % PreFrames]];
                    preR.transform.localPosition = new Vector3(PreJitter[k & 3] * Px, preY, 0f);
                }
            }
            SetOn(preR, pre);

            // Release beam.
            bool on = State(ctx.Mini, r, out int wi, out float alpha, out int rise, out int flare);
            if (on)
            {
                int full = ctx.Mini ? miniPx : SkyPx(ctx);
                int h = Mathf.Max(Taper + 1, full * rise / RiseSteps);
                if (wi != lastW || h != lastH)
                {
                    if (wi != lastW)
                    {
                        bodyR.sprite = bodySprites[wi];
                        capR.sprite = capSprites[wi];
                    }
                    lastW = wi;
                    lastH = h;
                    int bodyPx = h - Taper;
                    bodyR.size = new Vector2(Widths[wi] * Px, bodyPx * Px);
                    capR.transform.localPosition = new Vector3(0f, bodyPx * Px, 0f);
                }
                if (alpha != lastA)
                {
                    lastA = alpha;
                    var c = new Color(1f, 1f, 1f, alpha);
                    bodyR.color = c;
                    capR.color = c;
                }
            }
            SetOn(bodyR, on);
            SetOn(capR, on);

            // Base flare: steps smaller with the beam.
            bool flareOn = on && flare >= 0;
            if (flareOn && flare != lastFlare) flareR.sprite = flareSprites[flare];
            lastFlare = flareOn ? flare : -2;
            SetOn(flareR, flareOn);

            // Sparkle crosses: 5 px, then 3 px, then gone.
            float yRange = Mathf.Max(0.5f, ctx.ViewHalfHeight - 1.6f);
            for (int i = 0; i < sparkCount; i++)
            {
                var sr = sparkR[i];
                float d = r - sparkAt[i];
                bool v = d >= 0f && d < SparkLife * 2f;
                if (v)
                {
                    bool big = d < SparkLife;
                    var s = big ? sparkBig : sparkSmall;
                    if (sr.sprite != s) sr.sprite = s;
                    int half = big ? 2 : 1;
                    int cy = Mathf.RoundToInt((SparkY0 + sparkYFrac[i] * yRange) * Ppu);
                    sr.transform.localPosition = new Vector3((sparkX[i] - half) * Px, (cy - half) * Px, 0f);
                }
                SetOn(sr, v);
            }
        }

        public override void End(SurgeContext ctx)
        {
            SetOn(preR, false);
            SetOn(bodyR, false);
            SetOn(capR, false);
            SetOn(flareR, false);
            for (int i = 0; i < SparkMax; i++) SetOn(sparkR[i], false);
        }

        // ---------- Timing ----------
        /// <summary>The beam at r seconds after Release: width index, alpha, rise step (1..3, 3 = full height) and
        /// flare frame (-1 = none). False when the beam is not showing.</summary>
        static bool State(bool mini, float r, out int wi, out float alpha, out int rise, out int flare)
        {
            wi = 0; alpha = 1f; rise = RiseSteps; flare = -1;
            if (r < 0f) return false;
            if (r < Rise) rise = Mathf.Min(RiseSteps, 1 + Mathf.FloorToInt(r / Rise * RiseSteps));

            if (mini)
            {
                wi = MiniWidth;
                if (r < MiniHold) { flare = MiniFlare; return true; }
                int k = Mathf.FloorToInt((r - MiniHold) / MiniStep);
                if (k >= MiniAlpha.Length) return false;
                wi = MiniThinWidth;
                alpha = MiniAlpha[k];
                flare = k == 0 ? MiniFlare + 1 : -1;
                return true;
            }

            if (r < Rise + Hold) { flare = 0; return true; }
            int s = Mathf.FloorToInt((r - Rise - Hold) / (Thin / ThinSteps));
            if (s >= ThinSteps) return false;
            wi = s + 1;
            alpha = ThinAlpha[s];
            flare = wi < FlareSize.Length ? wi : -1;
            return true;
        }

        /// <summary>Full beam height in px: from her feet past the top of the current view (zoom included).</summary>
        static int SkyPx(SurgeContext ctx) => Mathf.CeilToInt((Mathf.Max(ctx.ViewHalfHeight, 3f) * 2f + SkyMargin) * Ppu);

        static void SetOn(SpriteRenderer r, bool on)
        {
            if (r != null && r.enabled != on) r.enabled = on;
        }

        // ---------- Baking ----------
        /// <summary>One beam pixel at distance cx (px, from the centre line) inside half-width hw. Teal 1 px fringe,
        /// dithered gold-dark edge band, gold body, gold-light core, white-hot spine.</summary>
        static bool BeamPx(float cx, float hw, int x, int y, Color32 hot, out Color32 c)
        {
            c = default;
            if (cx > hw) return false;
            int w = Mathf.RoundToInt(hw * 2f);
            int edge = w >= 20 ? 3 : w >= 12 ? 2 : 0;
            float spineHalf = w >= 20 ? 2f : 1f;                   // 4 px spine on the wide steps, else 2
            float coreHalf = Mathf.Max(spineHalf + 1f, hw * 0.4f);
            if (w >= 4 && cx > hw - 1f) { c = SurgeContext.Teal; return true; }
            if (edge > 0 && cx > hw - 1f - edge)
            {
                // ramp across the band: outer pixels mostly gold-dark, inner mostly gold
                int band = Mathf.FloorToInt(cx - (hw - 1f - edge));  // 0 = innermost
                int threshold = (band + 1) * 16 / (edge + 1);
                c = SurgeContext.Bayer(x, y) < threshold ? SurgeContext.GoldDark : SurgeContext.Gold;
                return true;
            }
            if (cx < spineHalf) { c = hot; return true; }
            if (cx < coreHalf) { c = SurgeContext.GoldLight; return true; }
            c = SurgeContext.Gold;
            return true;
        }

        /// <summary>A vertically repeating 16 px slice of the beam (wrap Repeat, drawn Tiled). Pivot bottom centre.</summary>
        static Sprite Body(SurgeContext ctx, int w, Color32 hot)
        {
            var px = new Color32[w * TileH];
            float hw = w * 0.5f;
            for (int y = 0; y < TileH; y++)
                for (int x = 0; x < w; x++)
                    if (BeamPx(Mathf.Abs(x + 0.5f - hw), hw, x, y, hot, out var c)) px[y * w + x] = c;
            var s = ctx.Bake(w, TileH, px, new Vector2(0.5f, 0f), "SurgeBeamBody");
            s.texture.wrapMode = TextureWrapMode.Repeat;
            return s;
        }

        /// <summary>The 8 px taper on top of the beam: each row narrower, colours following the narrowed width.</summary>
        static Sprite Cap(SurgeContext ctx, int w, Color32 hot)
        {
            var px = new Color32[w * Taper];
            float hw = w * 0.5f;
            for (int y = 0; y < Taper; y++)
            {
                int fromTop = Taper - 1 - y;
                float rowHw = Mathf.Max(1f, Mathf.Ceil(hw * (fromTop + 1f) / Taper));
                for (int x = 0; x < w; x++)
                    if (BeamPx(Mathf.Abs(x + 0.5f - hw), rowHw, x, y, hot, out var c)) px[y * w + x] = c;
            }
            return ctx.Bake(w, Taper, px, new Vector2(0.5f, 0f), "SurgeBeamCap");
        }

        /// <summary>A 2 px flickering streak, white-hot dashes in gold light with 1 px gaps, tip thinned to 1 px.</summary>
        static Sprite Streak(SurgeContext ctx, int f, bool reduce)
        {
            const int w = 2;
            var px = new Color32[w * PreMaxLen];
            Color32 hot = reduce ? SurgeContext.GoldLight : SurgeContext.FlameWhite;
            Color32 body = reduce ? SurgeContext.Gold : SurgeContext.GoldLight;
            int len = PreLen[f];
            for (int y = 0; y < len; y++)
            {
                int h = (y * 7 + f * 13) % 11;
                if (h == 0) continue;                                // a 1 px break in the streak
                Color32 c = h < 5 ? hot : body;
                for (int x = 0; x < w; x++)
                {
                    if (y >= len - 3 && x != (f & 1)) continue;      // 1 px tip
                    if (y < 3 && x == (f & 1)) continue;             // 1 px root, so it lifts off the aura
                    px[y * w + x] = c;
                }
            }
            return ctx.Bake(w, PreMaxLen, px, new Vector2(0.5f, 0f), "SurgeBeamPre");
        }

        /// <summary>A 2:1 ground ellipse: white-hot core, gold-light ring, dithered gold rim. Pivot centre.</summary>
        static Sprite Flare(SurgeContext ctx, int w, int h, Color32 hot, int step)
        {
            var px = new Color32[w * h];
            float a = w * 0.5f, b = h * 0.5f;
            float coreR = step == 0 ? 0.45f : 0.35f;                  // the core shrinks as the beam thins
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - a) / a, dy = (y + 0.5f - b) / b;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1f) continue;
                    Color32 c;
                    if (d < coreR) c = hot;
                    else if (d < 0.75f) c = SurgeContext.GoldLight;
                    else if (SurgeContext.Bayer(x, y) < 10) c = SurgeContext.Gold;
                    else continue;
                    px[y * w + x] = c;
                }
            return ctx.Bake(w, h, px, new Vector2(0.5f, 0.5f), "SurgeBeamFlare");
        }

        /// <summary>A plus-shaped sparkle (n = 5 or 3 px): white-hot centre and inner arms, gold-light tips.
        /// Pivot bottom-left so integer positions stay on the pixel grid.</summary>
        static Sprite Cross(SurgeContext ctx, int n, Color32 hot)
        {
            var px = new Color32[n * n];
            int m = n / 2;
            for (int i = 0; i < n; i++)
            {
                int dist = Mathf.Abs(i - m);
                Color32 c = dist == 0 || (n == 5 && dist == 1) ? hot : SurgeContext.GoldLight;
                px[m * n + i] = c;
                px[i * n + m] = c;
            }
            return ctx.Bake(n, n, px, Vector2.zero, "SurgeBeamSpark");
        }
    }
}
