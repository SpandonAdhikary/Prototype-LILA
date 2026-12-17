using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Power-up layer: 3/4-view stones break off the ground round her feet, lift in steps through the charge,
    /// tremble, freeze in the hit-stop and are blasted out at the release (fake height over a ground shadow,
    /// drag, gravity, one bounce, a slide, a stepped fade). All under ctx.Anchor, whole art pixels only.
    /// One baked atlas: 14 stones x 4 rotation frames (light fixed, silhouette turns) and 10 shadow widths.
    /// </summary>
    public sealed class SurgeDebris : SurgeLayer
    {
        const int Count = 20;
        const int Boulders = 4;                 // the first four are the 8-9 px boulders (and get the under-glow)
        const int Cell = 10;                    // atlas cell for a stone frame (size + 1 outline, + 1 gap)
        const int ShadowCellW = 12, ShadowRowY = 72, MaxShadow = 10;
        const int AtlasW = 128, AtlasH = 96;

        const float Gravity = 300f;             // px/s^2 on height
        const float DragPer60 = 0.92f;          // velocity kept per 1/60 s in flight
        const float SlidePer60 = 0.82f;         // velocity kept per 1/60 s while sliding on the ground
        const float BounceK = -0.3f;
        const float SpinStep = 0.1f;            // ~6 frames at 60 fps between rotation frames
        static readonly float[] TierFrac = { 0.35f, 0.6f, 0.82f, 1f }; // of max height: gather, tier 1, 2, 3

        struct Stone
        {
            public int Size, ShadowBase, Frame, Spin, Jitter, Fade, GlintFrames;
            public float Gx, Gy, Z, Vx, Vy, Vz, Dx, Dy;
            public float MaxH, Rise, Start, Phase, FadeOff, SpinT, Speed, Lift;
            public bool Shown, Bounced, Landed, Resting, Glint, Gone, GlintOn;
        }

        Stone[] st;
        SpriteRenderer[] rs, shadows, glows;
        Sprite[] frames, shadowSprites;
        Material baseMat, silMat;
        bool built, launched;
        float fx;                               // the layer's own clock: advances by FxDt, so it holds in the hit-stop

        public override void Build(SurgeContext ctx)
        {
            if (ctx.Mini) return;
            var rng = new System.Random(UnityEngine.Random.Range(1, int.MaxValue));
            var B = ctx.B;
            float pace = 1.65f / Mathf.Max(0.3f, B.HitStop - B.Gather); // Repeat compresses the charge: lift faster

            // Angle slots round the ring, shuffled so the boulders don't bunch in one sector.
            var slots = new int[Count];
            for (int i = 0; i < Count; i++) slots[i] = i;
            for (int i = Count - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = slots[i]; slots[i] = slots[j]; slots[j] = t; }
            float rot0 = (float)rng.NextDouble() * Mathf.PI * 2f;

            st = new Stone[Count];
            for (int i = 0; i < Count; i++)
            {
                var s = new Stone();
                s.Size = i < Boulders ? 8 + rng.Next(2) : 3 + rng.Next(5);
                float k = Mathf.Clamp01((s.Size - 2) / 6f); // 0 pebble .. 1 boulder

                float a = rot0 + (slots[i] + 0.15f + 0.7f * (float)rng.NextDouble()) * Mathf.PI * 2f / Count;
                float r = (0.5f + 1.2f * (float)rng.NextDouble()) * SurgeContext.Ppu; // 0.5-1.7 u, in px
                s.Dx = Mathf.Cos(a);
                s.Dy = Mathf.Sin(a);
                s.Gx = Mathf.Round(s.Dx * r);
                s.Gy = Mathf.Round(s.Dy * r * 0.5f); // 2:1 ellipse

                s.MaxH = Mathf.Clamp(Mathf.Lerp(40f, 16f, k) + ((float)rng.NextDouble() * 4f - 2f), 16f, 40f);
                s.Rise = Mathf.Lerp(46f, 16f, k) * pace;  // small pebbles lift faster
                s.Start = B.Gather + (float)rng.NextDouble() * 0.6f * Mathf.Max(0f, B.Tier1 - B.Gather);
                s.Phase = (float)rng.NextDouble() * Mathf.PI * 2f;
                s.FadeOff = (float)rng.NextDouble() * 0.2f;
                s.Speed = Mathf.Clamp(Mathf.Lerp(150f, 70f, k) + ((float)rng.NextDouble() * 20f - 10f), 60f, 150f);
                s.Lift = 40f + 60f * (1f - k) * (0.6f + 0.4f * (float)rng.NextDouble());
                s.ShadowBase = Mathf.Min(MaxShadow, s.Size + 2);
                s.Glint = i % 4 == 3;                   // 1 in 4 (sizes past the boulders are random, so it's spread)
                s.Frame = rng.Next(4);
                s.Spin = 1;
                st[i] = s;
            }

            // ---- Bake the atlas ----
            var tex = ctx.Canvas(AtlasW, AtlasH, "SurgeDebrisAtlas");
            var px = new Color32[AtlasW * AtlasH];
            frames = new Sprite[Count * 4];
            var mask = new bool[Cell * Cell];
            var vx = new float[8];
            var vy = new float[8];
            var va = new float[8];
            var vr = new float[8];
            const float Lx = -0.7071f, Ly = 0.7071f; // light from the top-left

            for (int i = 0; i < Count; i++)
            {
                int size = st[i].Size;
                int w = size + 1, h = size + 1;          // shape in x [0,size), y [1,size+1); outline column right, row 0
                float cx = size * 0.5f, cy = 1f + size * 0.5f, R = size * 0.5f;
                int nv = 5 + rng.Next(3);
                for (int v = 0; v < nv; v++)
                {
                    va[v] = (v + ((float)rng.NextDouble() - 0.5f) * 0.6f) * Mathf.PI * 2f / nv;
                    vr[v] = R * (0.7f + 0.3f * (float)rng.NextDouble()) + 0.35f;
                }

                for (int f = 0; f < 4; f++)
                {
                    float rot = f * Mathf.PI * 0.5f; // the silhouette turns; the light does not
                    for (int v = 0; v < nv; v++)
                    {
                        vx[v] = cx + Mathf.Cos(va[v] + rot) * vr[v];
                        vy[v] = cy + Mathf.Sin(va[v] + rot) * vr[v];
                    }
                    int filled = 0;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            bool inside = x < size && y >= 1 && Inside(x + 0.5f, y + 0.5f, vx, vy, nv);
                            mask[y * Cell + x] = inside;
                            if (inside) filled++;
                        }
                    if (filled == 0) mask[(int)cy * Cell + (int)cx] = true;

                    int ox = ((i % 3) * 4 + f) * Cell, oy = (i / 3) * Cell;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            Color32 c;
                            if (mask[y * Cell + x])
                            {
                                float d = ((x + 0.5f - cx) * Lx + (y + 0.5f - cy) * Ly) / Mathf.Max(0.5f, R);
                                c = d > 0.3f ? SurgeContext.Bone : d < -0.5f ? SurgeContext.IronChar : SurgeContext.Stone;
                                // she is the light: the stone's underside catches her gold
                                if (y <= 1 || !mask[(y - 1) * Cell + x]) c = SurgeContext.Gold;
                            }
                            else
                            {
                                // 1 px outline on the bottom-right only: a neighbour to the left / above / above-left is stone.
                                bool l = x > 0 && mask[y * Cell + x - 1];
                                bool u = y + 1 < h && mask[(y + 1) * Cell + x];
                                bool ul = x > 0 && y + 1 < h && mask[(y + 1) * Cell + x - 1];
                                if (!(l || u || ul)) continue;
                                c = SurgeContext.IronChar;
                            }
                            px[(oy + y) * AtlasW + ox + x] = c;
                        }
                    for (int m = 0; m < mask.Length; m++) mask[m] = false;

                    frames[i * 4 + f] = ctx.Own(Sprite.Create(tex, new Rect(ox, oy, w, h),
                        new Vector2((size / 2) / (float)w, 0f), SurgeContext.Ppu, 0, SpriteMeshType.FullRect));
                }
            }

            // Shadows: 2:1 Ink ellipses at ~50% alpha, widths 1..MaxShadow.
            shadowSprites = new Sprite[MaxShadow + 1];
            var shade = new Color32(SurgeContext.Ink.r, SurgeContext.Ink.g, SurgeContext.Ink.b, 128);
            for (int w = 1; w <= MaxShadow; w++)
            {
                int h = Mathf.Max(1, (w + 1) / 2);
                int ox = (w - 1) * ShadowCellW, oy = ShadowRowY;
                float hw = w * 0.5f, hh = h * 0.5f;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float ex = (x + 0.5f - hw) / hw, ey = (y + 0.5f - hh) / hh;
                        if (ex * ex + ey * ey <= 1.15f) px[(oy + y) * AtlasW + ox + x] = shade;
                    }
                shadowSprites[w] = ctx.Own(Sprite.Create(tex, new Rect(ox, oy, w, h),
                    new Vector2((w / 2) / (float)w, (h / 2) / (float)h), SurgeContext.Ppu, 0, SpriteMeshType.FullRect));
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);

            // ---- Renderers: 14 stones + 14 shadows + 3 glows ----
            rs = new SpriteRenderer[Count];
            shadows = new SpriteRenderer[Count];
            for (int i = 0; i < Count; i++)
            {
                shadows[i] = ctx.Renderer("StoneShadow", ctx.Anchor, shadowSprites[st[i].ShadowBase], SurgeOrder.Ground);
                shadows[i].enabled = false;
                rs[i] = ctx.Renderer("Stone", ctx.Anchor, frames[i * 4 + st[i].Frame], SurgeOrder.DebrisBack);
                rs[i].enabled = false;
            }
            baseMat = rs[0].sharedMaterial;
            silMat = SurgeContext.Silhouette;

            glows = new SpriteRenderer[Boulders];
            for (int g = 0; g < Boulders; g++)
            {
                glows[g] = ctx.Renderer("StoneGlow", ctx.Anchor, ctx.Pixel, SurgeOrder.DebrisBack, SurgeContext.Add);
                glows[g].color = SurgeContext.Teal;
                glows[g].transform.localScale = new Vector3(Mathf.Max(2, st[g].Size - 2), 1f, 1f);
                glows[g].enabled = false;
            }
            built = true;
        }

        /// <summary>Even-odd point-in-polygon.</summary>
        static bool Inside(float x, float y, float[] vx, float[] vy, int n)
        {
            bool c = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
                if ((vy[i] > y) != (vy[j] > y) && x < (vx[j] - vx[i]) * (y - vy[i]) / (vy[j] - vy[i]) + vx[i]) c = !c;
            return c;
        }

        public override void Tick(SurgeContext ctx)
        {
            if (!built) return;
            float T = ctx.T;
            var B = ctx.B;
            float fdt = ctx.FxDt;
            fx += fdt;

            if (!launched && ctx.Released) Launch();

            float feetPx = (ctx.Follow.position.y - ctx.Anchor.position.y) * SurgeContext.Ppu;

            if (!launched)
            {
                int tier = ctx.Tier;
                float frac = TierFrac[tier];
                float pJit = 0.15f + 0.08f * tier;
                for (int i = 0; i < Count; i++)
                {
                    ref Stone s = ref st[i];
                    if (!s.Shown)
                    {
                        if (T < s.Start) continue;
                        Show(i, ref s);
                    }
                    if (fdt > 0f)
                    {
                        s.Z = Mathf.MoveTowards(s.Z, s.MaxH * frac, s.Rise * fdt);
                        s.Jitter = UnityEngine.Random.value < pJit ? (UnityEngine.Random.value < 0.5f ? -1 : 1) : 0;
                    }
                    int hz = Mathf.RoundToInt(s.Z);
                    int bob = hz >= 2 ? Mathf.RoundToInt(Mathf.Sin(fx * 6f + s.Phase)) : 0;
                    int x = Mathf.RoundToInt(s.Gx), gy = Mathf.RoundToInt(s.Gy);
                    Place(i, ref s, x + s.Jitter, x, gy, hz + bob, hz, feetPx, ctx);

                    if (i < Boulders)
                    {
                        bool on = tier >= 2 && hz >= 2;
                        var g = glows[i];
                        if (g.enabled != on) g.enabled = on;
                        if (on)
                        {
                            g.sortingOrder = rs[i].sortingOrder;
                            g.transform.localPosition = new Vector3((x + s.Jitter - s.Size / 2 + 1) * SurgeContext.Px,
                                (gy + hz + bob - 1) * SurgeContext.Px, 0f);
                        }
                    }
                }
                return;
            }

            float dt = ctx.Dt;
            float drag = Mathf.Pow(DragPer60, dt * 60f);
            float slide = Mathf.Pow(SlidePer60, dt * 60f);
            for (int i = 0; i < Count; i++)
            {
                ref Stone s = ref st[i];
                if (s.Gone) continue;

                if (!s.Resting && dt > 0f)
                {
                    if (!s.Landed)
                    {
                        s.Vx *= drag; s.Vy *= drag;
                        s.Vz -= Gravity * dt;
                        s.Z += s.Vz * dt;
                        if (s.Z <= 0f)
                        {
                            s.Z = 0f;
                            if (!s.Bounced) { s.Bounced = true; s.Vz *= BounceK; }
                            else { s.Vz = 0f; s.Landed = true; }
                        }
                        s.SpinT += dt;
                        if (s.SpinT >= SpinStep) { s.SpinT -= SpinStep; s.Frame = (s.Frame + s.Spin + 4) & 3; }
                    }
                    else
                    {
                        s.Vx *= slide; s.Vy *= slide;
                        if (s.Vx * s.Vx + s.Vy * s.Vy < 9f) { s.Vx = 0f; s.Vy = 0f; s.Resting = true; }
                    }
                    s.Gx += s.Vx * dt;
                    s.Gy += s.Vy * dt;
                }

                // Fade in 3 steps, done by Settle + 1.6.
                int fade = 0;
                float f0 = B.Settle + 1.0f - s.FadeOff;
                if (T >= f0) fade = 1;
                if (T >= f0 + 0.3f) fade = 2;
                if (T >= f0 + 0.6f) fade = 3;
                if (fade >= 3)
                {
                    s.Gone = true;
                    rs[i].enabled = false;
                    shadows[i].enabled = false;
                    continue;
                }
                if (fade != s.Fade)
                {
                    s.Fade = fade;
                    float a = 1f - fade / 3f;
                    shadows[i].color = new Color(1f, 1f, 1f, a);
                }

                int hz = Mathf.RoundToInt(s.Z);
                int x = Mathf.RoundToInt(s.Gx), gy = Mathf.RoundToInt(s.Gy);
                Place(i, ref s, x, x, gy, hz, hz, feetPx, ctx);
            }
        }

        void Show(int i, ref Stone s)
        {
            s.Shown = true;
            rs[i].enabled = true;
            shadows[i].enabled = true;
        }

        /// <summary>Draws stone i: sprite at (x, gy + h), shadow at (sx, gy) shrunk by height, sorted against her feet.</summary>
        void Place(int i, ref Stone s, int x, int sx, int gy, int h, int height, float feetPx, SurgeContext ctx)
        {
            var r = rs[i];
            r.sprite = frames[i * 4 + s.Frame];
            r.transform.localPosition = new Vector3(x * SurgeContext.Px, (gy + h) * SurgeContext.Px, 0f);
            int order = gy > feetPx ? SurgeOrder.DebrisBack : SurgeOrder.Debris;
            if (r.sortingOrder != order) r.sortingOrder = order;

            float a = 1f - s.Fade / 3f;
            if (s.GlintFrames > 0)
            {
                s.GlintFrames--;
                s.GlintOn = true;
                if (silMat != null) r.sharedMaterial = silMat;
                Color g = ctx.AccentLight;
                g.a = a;
                r.color = g;
            }
            else
            {
                if (s.GlintOn)
                {
                    s.GlintOn = false;
                    r.sharedMaterial = baseMat;
                }
                r.color = new Color(1f, 1f, 1f, a);
            }

            int w = Mathf.Max(1, s.ShadowBase - Mathf.Max(0, height) / 6);
            var sh = shadows[i];
            sh.sprite = shadowSprites[w];
            sh.transform.localPosition = new Vector3(sx * SurgeContext.Px, gy * SurgeContext.Px, 0f);
        }

        void Launch()
        {
            launched = true;
            for (int i = 0; i < Count; i++)
            {
                ref Stone s = ref st[i];
                if (!s.Shown) Show(i, ref s);
                s.Jitter = 0;
                s.Vx = s.Dx * s.Speed;
                s.Vy = s.Dy * s.Speed * 0.5f;
                s.Vz = s.Lift;
                s.Spin = s.Vx >= 0f ? 1 : -1;
                s.SpinT = 0f;
                s.GlintFrames = s.Glint ? 1 : 0;
            }
            for (int g = 0; g < glows.Length; g++) glows[g].enabled = false;
        }

        /// <summary>The tap jumped the clock to the hit-stop: every stone is up, at its full height, at once.</summary>
        public override void Skip(SurgeContext ctx)
        {
            if (!built || launched) return;
            for (int i = 0; i < Count; i++)
            {
                ref Stone s = ref st[i];
                if (!s.Shown) Show(i, ref s);
                s.Z = s.MaxH;
                s.Jitter = 0;
            }
        }

        public override void End(SurgeContext ctx)
        {
            built = false; // the conductor destroys the renderers and the owned atlas
        }
    }
}
