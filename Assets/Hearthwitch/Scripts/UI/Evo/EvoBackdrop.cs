using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// The evolution reveal's backdrop, on the unshaken Under layer: the ink darkness falling over the frozen run
    /// (stepping darker at Charge and HitStop, pure ink for the 2-frame cut at Impact), a baked pixel vignette in
    /// 3 hard bands of deeper ink, two faint dithered fog banks in the family's dark accent drifting at the top and
    /// bottom of the column, and her lantern: a small stepped gold glow below the forge that pulses during Charge,
    /// flares one step at Impact and settles.
    /// Everything is one static point-filtered atlas (one texture, so the 4 images batch into one draw call),
    /// baked once; Tick only swaps sprites, colours and snapped positions, all as functions of c.T.
    /// </summary>
    public sealed class EvoBackdrop : EvoLayer
    {
        // ---------------------------------------------------------------- the look

        // darkness alpha per beat ("the world goes darker so her forge burns brighter"): steps, never lerps, after Open
        const float OpenAlpha = 0.88f, ChargeAlpha = 0.96f, HitStopAlpha = 0.97f, SettleAlpha = 0.96f;
        // the ink cut at Impact (shared with EvoImpact): the run underneath is fully hidden for 2 frames
        const float InkCutSeconds = 2f / 60f;

        // fog: alpha (<= 0.12 at its peak; the banks never overlap), drift and the Impact push, in reference units
        const float FogBase = 0.04f, FogSwell = 0.02f, FogBreath = 0.012f;
        const float FogInSeconds = 0.5f, FogSwellSeconds = 0.6f, FogBreathPeriod = 4.8f;
        const float FogDrift = 56f, FogPush = 16f;
        const float TopFogY = 352f, BottomFogY = 1568f;

        // the lantern: frame 0 dim .. 2 bright, 3 = the Impact flare
        static readonly Vector2 ScreenCenter = new Vector2(540f, 960f);
        static readonly Vector2 GlowCenter = new Vector2(540f, 1000f);
        const float FlareSeconds = 0.25f, IdlePeriod = 2.4f, IdleBright = 0.6f;
        static readonly float[] GlowWhite = { 0f, 0f, 0.9f, 2.0f };
        static readonly float[] GlowCore = { 1.5f, 2.5f, 3.0f, 4.0f };
        static readonly float[] GlowMid = { 3.5f, 4.5f, 6.0f, 7.5f };
        static readonly float[] GlowOut = { 6.5f, 8.5f, 11.0f, 14.5f };

        // ---------------------------------------------------------------- atlas layout (texels, y up)

        const int DarkW = 135, DarkH = 240, DarkScale = 8;   // 1080 x 1920 units
        const int FogW = 152, FogH = 88, FogScale = 8;       // 1216 x 704 units (68 units of drift margin each side)
        const int GlowS = 32, GlowScale = 4, GlowFrames = 4; // 128 x 128 units, 1 texel = 1 art pixel
        const int Gap = 2;
        const int FogX = DarkW + Gap;
        const int FogTopY = 0, FogBottomY = FogH + Gap;
        const int GlowY = 2 * (FogH + Gap);
        const int AtlasW = FogX + FogW, AtlasH = DarkH;

        static Texture2D atlas;
        static Sprite darkSprite, fogTopSprite, fogBottomSprite;
        static readonly Sprite[] glowSprites = new Sprite[GlowFrames];

        static readonly int[] bayer4 = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        static float Bay(int x, int y) => (bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

        // ---------------------------------------------------------------- per play

        Image dark, fogTop, fogBottom, glow;
        Vector2 lastTop, lastBottom;

        public override void Build(EvoContext c)
        {
            EnsureAtlas();
            var under = c.Under;
            if (under == null) return;

            dark = EvoContext.NewImage(under, "Darkness", darkSprite, new Color(1f, 1f, 1f, 0f));
            EvoContext.At(dark.rectTransform, ScreenCenter, DarkW * DarkScale, DarkH * DarkScale);

            fogTop = EvoContext.NewImage(under, "FogTop", fogTopSprite, Color.clear);
            fogBottom = EvoContext.NewImage(under, "FogBottom", fogBottomSprite, Color.clear);
            fogTop.enabled = fogBottom.enabled = false;
            lastTop = lastBottom = new Vector2(-9999f, -9999f);

            glow = EvoContext.NewImage(under, "Lantern", glowSprites[1], new Color(1f, 1f, 1f, 0f));
            EvoContext.At(glow.rectTransform, GlowCenter, GlowS * GlowScale, GlowS * GlowScale);

            Apply(c);
        }

        public override void Tick(EvoContext c) => Apply(c);

        // the conductor has already set c.T to Settle: the state functions land on the settled look (no flash)
        public override void SkipToSettle(EvoContext c) => Apply(c);

        void Apply(EvoContext c)
        {
            if (dark == null || fogTop == null || fogBottom == null || glow == null) return;
            float t = c.T;
            float open = EvoContext.EaseOut(c.Phase(EvoBeat.Open, EvoBeat.Present));

            // ---- darkness (the vignette bands are baked into the same texture)
            dark.color = new Color(1f, 1f, 1f, DarkAlpha(c, t, open));

            // ---- fog banks: in from Charge, swelling and blown back at Impact, breathing on Settle
            float fogIn = EvoContext.EaseOut(c.Phase(EvoBeat.Charge, EvoBeat.Charge + FogInSeconds));
            float swell = 0f;
            if (t >= EvoBeat.Impact)
            {
                float k = 1f - c.Phase(EvoBeat.Impact, EvoBeat.Impact + FogSwellSeconds);
                swell = k * k;
            }
            float breathe = t >= EvoBeat.Settle && !c.ReduceFlashing
                ? Mathf.Sin((t - EvoBeat.Settle) * (Mathf.PI * 2f / FogBreathPeriod))
                : 0f;
            float fa = fogIn * (FogBase + FogSwell * swell + FogBreath * breathe);
            bool fogOn = fa > 0.002f;
            fogTop.enabled = fogOn;
            fogBottom.enabled = fogOn;
            if (fogOn)
            {
                var acc = c.AccentDark;
                var fc = new Color(acc.r, acc.g, acc.b, fa);
                fogTop.color = fc;
                fogBottom.color = fc;

                float d = DriftClock(t);
                float push = c.ReduceFlashing ? 0f : FogPush * swell;
                Move(fogTop.rectTransform, ref lastTop,
                    new Vector2(540f + FogDrift * Mathf.Sin(0.40f * d + 0.3f), TopFogY - push));
                Move(fogBottom.rectTransform, ref lastBottom,
                    new Vector2(540f - FogDrift * Mathf.Sin(0.31f * d + 1.1f), BottomFogY + push));
            }

            // ---- her lantern
            glow.color = new Color(1f, 1f, 1f, open);
            glow.sprite = glowSprites[GlowFrame(c, t)];
        }

        static float DarkAlpha(EvoContext c, float t, float open)
        {
            if (t < EvoBeat.Present) return OpenAlpha * open;
            if (t < EvoBeat.Charge) return OpenAlpha;
            if (t < EvoBeat.HitStop) return ChargeAlpha;
            if (t < EvoBeat.Impact) return HitStopAlpha;
            if (t < EvoBeat.Impact + InkCutSeconds && !c.Skipped) return 1f;
            if (t < EvoBeat.Settle) return HitStopAlpha;
            return SettleAlpha;
        }

        static int GlowFrame(EvoContext c, float t)
        {
            bool calm = c.ReduceFlashing;
            if (t < EvoBeat.Charge) return 1;
            if (t < EvoBeat.HitStop)
            {
                if (calm) return 1;
                // 12 fps steps, the beat quickening (about 1.8 -> 3.5 pulses a second) as the charge builds;
                // the dim dips stop halfway so the light only climbs towards the burst
                float u = Mathf.Floor((t - EvoBeat.Charge) * 12f) / 12f;
                float s = Mathf.Sin(u * (1.8f + 1.2f * u) * Mathf.PI * 2f);
                if (s > 0.3f) return 2;
                if (s < -0.3f && u < 0.45f) return 0;
                return 1;
            }
            if (t < EvoBeat.Impact) return 2;                                 // held breath: brightest, frozen
            if (t < EvoBeat.Impact + FlareSeconds) return calm ? 2 : 3;       // one step brighter
            if (t < EvoBeat.Settle) return 2;
            if (calm) return 1;
            return (t - EvoBeat.Settle) % IdlePeriod < IdleBright ? 2 : 1;    // a slow idle breath
        }

        // the fog freezes with everything else during the hit-stop
        static float DriftClock(float t) =>
            t < EvoBeat.HitStop ? t : t < EvoBeat.Impact ? EvoBeat.HitStop : t - (EvoBeat.Impact - EvoBeat.HitStop);

        static void Move(RectTransform rt, ref Vector2 last, Vector2 p)
        {
            p = EvoContext.Snap(p);
            if (p == last) return;
            last = p;
            EvoContext.At(rt, p, FogW * FogScale, FogH * FogScale);
        }

        // ---------------------------------------------------------------- baking (once per session)

        static void EnsureAtlas()
        {
            if (atlas != null && darkSprite != null && fogTopSprite != null && fogBottomSprite != null && glowSprites[GlowFrames - 1] != null) return;

            var px = new Color32[AtlasW * AtlasH]; // transparent gutters
            PaintDark(px);
            PaintFog(px, FogX, FogTopY, true, 11);
            PaintFog(px, FogX, FogBottomY, false, 47);
            for (int f = 0; f < GlowFrames; f++) PaintGlow(px, FogX + f * (GlowS + Gap), GlowY, f);

            atlas = EvoContext.NewTexture(AtlasW, AtlasH, "EvoBackdropAtlas");
            atlas.hideFlags = HideFlags.HideAndDontSave;
            atlas.SetPixels32(px);
            atlas.Apply(false, true);

            darkSprite = MakeSprite(0, 0, DarkW, DarkH, "EvoDarkness");
            fogTopSprite = MakeSprite(FogX, FogTopY, FogW, FogH, "EvoFogTop");
            fogBottomSprite = MakeSprite(FogX, FogBottomY, FogW, FogH, "EvoFogBottom");
            for (int f = 0; f < GlowFrames; f++) glowSprites[f] = MakeSprite(FogX + f * (GlowS + Gap), GlowY, GlowS, GlowS, "EvoLantern" + f);
        }

        static Sprite MakeSprite(int x, int y, int w, int h, string name)
        {
            var s = Sprite.Create(atlas, new Rect(x, y, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = name;
            s.hideFlags = HideFlags.HideAndDontSave;
            return s;
        }

        // writes local (lx, ly), y down, of the region whose bottom-left texel is (rx, ry) and height rh
        static void Put(Color32[] px, int rx, int ry, int rh, int lx, int ly, Color32 col) =>
            px[(ry + rh - 1 - ly) * AtlasW + rx + lx] = col;

        /// <summary>Ink over the whole column, with 3 hard bands of deeper ink towards the edges, centred on the forge;
        /// 4x4 Bayer dither only where two bands meet.</summary>
        static void PaintDark(Color32[] px)
        {
            var bands = new Color32[]
            {
                new Color32(0x1A, 0x14, 0x16, 0xFF), // ink
                new Color32(0x13, 0x0E, 0x10, 0xFF),
                new Color32(0x0C, 0x09, 0x0A, 0xFF),
                new Color32(0x06, 0x04, 0x05, 0xFF),
            };
            float[] edges = { 0.66f, 0.84f, 1.0f };
            const float w = 0.035f;
            float cx = DarkW * 0.5f, cy = EvoContext.Center.y / DarkScale; // the forge
            for (int y = 0; y < DarkH; y++)
            for (int x = 0; x < DarkW; x++)
            {
                float dx = (x + 0.5f - cx) / 74f;
                float dyRaw = y + 0.5f - cy;
                float dy = dyRaw / (dyRaw < 0f ? 118f : 150f);
                // a superellipse: a soft-cornered rectangle that fits the tall column
                float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), 2.4f) + Mathf.Pow(Mathf.Abs(dy), 2.4f), 1f / 2.4f);
                int band = 0;
                for (int i = 0; i < edges.Length; i++)
                {
                    float s = (d - edges[i] + w) / (2f * w);
                    if (s >= 1f || (s > 0f && s > Bay(x, y))) band = i + 1;
                }
                Put(px, 0, 0, DarkH, x, y, bands[band]);
            }
        }

        /// <summary>A fog bank: white texels (tinted by the image colour) at full or half alpha, wispy and
        /// horizontally stretched, thick at the screen edge and thinning to nothing towards the forge.</summary>
        static void PaintFog(Color32[] px, int rx, int ry, bool top, int seed)
        {
            var full = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
            var half = new Color32(0xFF, 0xFF, 0xFF, 0x99);
            var none = new Color32(0, 0, 0, 0);
            for (int y = 0; y < FogH; y++)
            for (int x = 0; x < FogW; x++)
            {
                float e = (y + 0.5f) / FogH;
                if (top) e = 1f - e;
                e = Mathf.SmoothStep(0f, 1f, e);
                float v = 0.62f * Noise(x / 18f, y / 7f, seed) + 0.38f * Noise(x / 8f, y / 3.5f, seed + 7);
                float density = v * e * 1.35f;
                Color32 col = none;
                if (density > 0.62f) col = full;
                else if (density > 0.34f && (density - 0.34f) / 0.28f > Bay(x, y)) col = half;
                Put(px, rx, ry, FogH, x, y, col);
            }
        }

        /// <summary>One lantern frame: an octagonal glow in hard bands (flame white, gold light, gold, gold dark),
        /// dithered on the outermost band only, the dither anchored to screen art pixels.</summary>
        static void PaintGlow(Color32[] px, int rx, int ry, int f)
        {
            int ax = Mathf.RoundToInt((GlowCenter.x - GlowS * GlowScale * 0.5f) / UIKit.Px);
            int ay = Mathf.RoundToInt((GlowCenter.y - GlowS * GlowScale * 0.5f) / UIKit.Px);
            Color32 white = UIKit.FlameWhite, light = UIKit.GoldLight, gold = UIKit.HearthGold, deep = UIKit.GoldDark;
            var none = new Color32(0, 0, 0, 0);
            float half = GlowS * 0.5f;
            for (int y = 0; y < GlowS; y++)
            for (int x = 0; x < GlowS; x++)
            {
                float ox = Mathf.Abs(x + 0.5f - half), oy = Mathf.Abs(y + 0.5f - half);
                float d = Mathf.Max(Mathf.Max(ox, oy), (ox + oy) * 0.7071f);
                Color32 col = none;
                if (d < GlowWhite[f]) col = white;
                else if (d < GlowCore[f]) col = light;
                else if (d < GlowMid[f]) col = gold;
                else if (d < GlowOut[f])
                {
                    float s = (d - GlowMid[f]) / (GlowOut[f] - GlowMid[f]);
                    if (s < 0.45f || (1f - s) / 0.55f > Bay(ax + x, ay + y)) col = deep;
                }
                Put(px, rx, ry, GlowS, x, y, col);
            }
        }

        static float Noise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Mathf.Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), fx);
            float b = Mathf.Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), fx);
            return Mathf.Lerp(a, b, fy);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
