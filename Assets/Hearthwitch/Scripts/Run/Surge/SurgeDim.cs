using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Darkness before the light: the world goes dark while she glows. A flat ink quad over the ground, pickups and
    /// the horde (under her, her aura and her HP bar), a dithered ink vignette centred on her body, and letterbox
    /// bars over everything. Alpha moves in hard steps derived from the surge clock, so a skip lands right. The
    /// hit-stop is the darkest frame (the impact is darkness, never white). Mini: nothing.
    /// </summary>
    public sealed class SurgeDim : SurgeLayer
    {
        // Darkness levels (ink alpha) per beat.
        const float RampTime = 0.4f;
        const int RampSteps = 4;
        const float Still = 0.70f, AtTier2 = 0.78f, AtTier3 = 0.86f;
        const float AtHitStop = 1.0f, AtHitStopReduced = 0.8f;
        const float AtRelease = 0.4f, ReleaseHold = 0.25f, SettleTail = 0.6f;
        const int OutSteps = 4;

        // Letterbox bars.
        const float BarFrac = 0.08f;          // of the view height, each
        const float BarIn = 0.25f, BarOut = 0.3f;
        const float BarStepPx = 4f;           // art px per step

        // Vignette (baked once).
        const float ClearFrac = 0.2f;         // clear radius: of the view's shorter side

        SpriteRenderer flat, vig, top, bottom;
        readonly SpriteRenderer[] edge = new SpriteRenderer[4];
        float hu, cy;   // vignette half-size (u) and its centre height above her feet (u)
        bool built;

        public override void Build(SurgeContext ctx)
        {
            if (ctx.Mini) return;
            var px = ctx.Pixel;
            Color ink = SurgeContext.Ink;

            flat = ctx.Renderer("SurgeDimFlat", ctx.Screen, px, SurgeOrder.Dim);
            flat.color = ink;

            // ---- vignette: clear disc round her, three Bayer bands (25/50/75 %), solid beyond ----
            float vhh = ctx.ViewHalfHeight > 0f ? ctx.ViewHalfHeight : 6f;
            float vhw = ctx.ViewHalfWidth > 0f ? ctx.ViewHalfWidth : 6f * 0.5625f;
            float shortSide = 2f * Mathf.Min(vhh, vhw);
            int r0 = Mathf.Clamp(Mathf.RoundToInt(ClearFrac * shortSide * SurgeContext.Ppu), 28, 70);
            int band = Mathf.Clamp(r0 / 5, 12, 24);
            int r1 = r0 + band, r2 = r0 + 2 * band, r3 = r0 + 3 * band;
            int half = r3 + 2;
            int size = half * 2;
            var pix = new Color32[size * size];
            Color32 solid = SurgeContext.Ink;
            Color32 clear = new Color32(solid.r, solid.g, solid.b, 0);
            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - half;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    int thr = d < r0 ? 0 : d < r1 ? 4 : d < r2 ? 8 : d < r3 ? 12 : 16;
                    pix[y * size + x] = SurgeContext.Bayer(x, y) < thr ? solid : clear;
                }
            }
            var vigSprite = ctx.Bake(size, size, pix, new Vector2(0.5f, 0.5f), "SurgeVignette");
            hu = half * SurgeContext.Px;
            cy = SurgeContext.Snap(ctx.BodyCentre.y);

            vig = ctx.Renderer("SurgeVignette", ctx.Follow, vigSprite, SurgeOrder.Dim);
            vig.transform.localPosition = new Vector3(0f, cy, 0f);
            vig.color = ink;
            for (int i = 0; i < edge.Length; i++)
            {
                edge[i] = ctx.Renderer("SurgeVignetteEdge", ctx.Follow, px, SurgeOrder.Dim);
                edge[i].color = ink;
            }

            // ---- letterbox bars, over everything in the world (HP bar included) ----
            top = ctx.Renderer("SurgeBarTop", ctx.Screen, px, SurgeOrder.Screen);
            bottom = ctx.Renderer("SurgeBarBottom", ctx.Screen, px, SurgeOrder.Screen);
            top.color = ink;
            bottom.color = ink;

            built = true;
            Apply(ctx);
        }

        public override void Tick(SurgeContext ctx)
        {
            if (!built) return;
            Apply(ctx);
        }

        public override void Skip(SurgeContext ctx)
        {
            if (!built) return;
            Apply(ctx); // the clock is already at HitStop: everything follows from ctx.T
        }

        public override void End(SurgeContext ctx)
        {
            if (!built) return;
            built = false;
            Hide(flat); Hide(vig); Hide(top); Hide(bottom);
            for (int i = 0; i < edge.Length; i++) Hide(edge[i]);
        }

        /// <summary>World darkness (ink alpha) at the current clock, in hard steps.</summary>
        static float Darkness(SurgeContext ctx)
        {
            var B = ctx.B;
            float t = ctx.T;
            float a;
            if (t >= B.Release)
            {
                float from = B.Release + ReleaseHold, to = B.Settle + SettleTail;
                if (t < from) a = AtRelease;
                else
                {
                    float p = to <= from ? 1f : Mathf.Clamp01((t - from) / (to - from));
                    a = AtRelease * (1f - Mathf.Ceil(p * OutSteps) / OutSteps);
                }
            }
            else if (t >= B.HitStop) a = ctx.ReduceFlashing ? AtHitStopReduced : AtHitStop;
            else if (t >= B.Tier3) a = AtTier3;
            else if (t >= B.Tier2) a = AtTier2;
            else
            {
                float p = Mathf.Clamp01(t / RampTime);
                a = Still * Mathf.Ceil(p * RampSteps) / RampSteps;
            }
            if (ctx.ReduceFlashing) a = Mathf.Min(a, AtHitStopReduced);
            return a;
        }

        void Apply(SurgeContext ctx)
        {
            if (flat == null || vig == null || top == null || bottom == null) return;
            float vhh = ctx.ViewHalfHeight > 0f ? ctx.ViewHalfHeight : 6f;
            float vhw = ctx.ViewHalfWidth > 0f ? ctx.ViewHalfWidth : 6f * 0.5625f;

            // ---- darkness and vignette ----
            float d = Darkness(ctx);
            bool dark = d > 0.001f;
            Color c = SurgeContext.Ink;
            c.a = d;

            flat.enabled = dark;
            vig.enabled = dark;
            for (int i = 0; i < edge.Length; i++) if (edge[i] != null) edge[i].enabled = dark;
            if (dark)
            {
                // flat quad: 3x the current view, centred on the camera (it shakes and zooms)
                float w = 6f * vhw, h = 6f * vhh;
                SetRect(flat, -0.5f * w, -0.5f * h, w, h);
                flat.color = c;

                // vignette: same strength; solid edges round the baked square reach far past the view
                vig.color = c;
                float e = 3f * Mathf.Max(vhh, vhw) + 2f;
                if (e < hu + 1f) e = hu + 1f;
                float side = e - hu;
                if (edge[0] != null) { SetRect(edge[0], -e, cy - e, side, 2f * e); edge[0].color = c; }
                if (edge[1] != null) { SetRect(edge[1], hu, cy - e, side, 2f * e); edge[1].color = c; }
                if (edge[2] != null) { SetRect(edge[2], -hu, cy - e, 2f * hu, side); edge[2].color = c; }
                if (edge[3] != null) { SetRect(edge[3], -hu, cy + hu, 2f * hu, side); edge[3].color = c; }
            }

            // ---- letterbox bars: slide in from Clench, out from Release, in 4-art-px steps ----
            var B = ctx.B;
            float fin = SurgeContext.EaseOut(ctx.Phase(B.Clench, B.Clench + BarIn));
            float fout = SurgeContext.EaseIn(ctx.Phase(B.Release, B.Release + BarOut));
            float f = fin * (1f - fout);
            float barPx = BarFrac * 2f * vhh * SurgeContext.Ppu;
            int steps = Mathf.Max(1, Mathf.CeilToInt(barPx / BarStepPx));
            int k = Mathf.RoundToInt(f * steps);
            float vis = Mathf.Min(barPx, k * BarStepPx) * SurgeContext.Px;
            bool bars = vis > 0f;
            top.enabled = bars;
            bottom.enabled = bars;
            if (bars)
            {
                float bw = 6f * vhw;
                SetRect(top, -0.5f * bw, vhh - vis, bw, vis + vhh);       // runs off the top edge
                SetRect(bottom, -0.5f * bw, -2f * vhh, bw, vhh + vis);    // runs off the bottom edge
            }
        }

        /// <summary>Places a one-pixel (bottom-left pivot) renderer as a local rectangle in units.</summary>
        static void SetRect(SpriteRenderer r, float x, float y, float w, float h)
        {
            var tr = r.transform;
            tr.localPosition = new Vector3(x, y, 0f);
            tr.localScale = new Vector3(w * SurgeContext.Ppu, h * SurgeContext.Ppu, 1f);
        }

        static void Hide(SpriteRenderer r)
        {
            if (r != null) r.enabled = false;
        }
    }
}
