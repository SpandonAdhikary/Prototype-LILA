using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// After the burst she keeps burning as play resumes. At Release: a burst of sparks fired up out of her body
    /// (half fall back, half drift up as embers), left in the world where they were fired. From just before Settle to
    /// End: a small aura of her own (four baked frames), embers rising off her shoulders and a faint gold glow on the
    /// ground, all following her as she walks, stepping out over the last 1.5 s. Mini: a few slower sparks only.
    /// </summary>
    public sealed class SurgeAfterglow : SurgeLayer
    {
        // ---------- Sparks and embers (one pool of 1-2 px dots under Anchor) ----------
        const int Pool = 56;                 // 48 burst sparks + room for the rising embers (sparks die by ~1.4 s)
        const int BurstFull = 48, BurstMini = 10;
        const float Gravity = -4f, Updraft = 1f, Drag = 2f, Sway = 0.3f, SwayFreq = 6f;
        const float EmberFlicker = 0.15f;    // chance per frame an updraft ember skips drawing
        const float BlinkFps = 15f;
        const float EmberEvery = 0.1f;       // 2-3 rising embers per 0.1 s during the sustain

        const byte Faller = 0, Floater = 1, Riser = 2;

        struct Mote
        {
            public bool Alive, Accent;
            public byte Kind;
            public Vector2 Pos, Vel;
            public float Age, Life, Seed;
        }

        Mote[] motes;
        SpriteRenderer[] dots;

        // ---------- Sustain aura and ground glow (under Follow) ----------
        const int AuraW = 34, AuraH = 82, AuraFoot = 2; // canvas (art px); her feet 2 px above the bottom
        const float MaskCy = 31f, MaskA = 11f, MaskB = 31f; // the shared body mask ellipse
        const float AuraFps = 7f;
        const float AuraAlpha = 0.45f, FadeTime = 1.5f, FadeStep = 0.3f;
        const int GlowW = 30, GlowH = 15;

        static readonly float[] TongueX = { -8f, -4f, 0f, 4f, 8f };
        static readonly float[] TongueH = { 6.75f, 9.75f, 12f, 9.75f, 6.75f };
        static readonly int[] TongueOff = { 0, 2, 1, 3, 2 };
        static readonly float[] TongueCycle = { 0.55f, 0.8f, 1f, 0.7f }; // per frame; after 1.0 the tip pinches off
        const float TongueHalfW = 2.6f;

        Sprite[] auraFrames;
        SpriteRenderer aura, glow;
        float emberClock;

        public override void Build(SurgeContext ctx)
        {
            int pool = ctx.Mini ? BurstMini : Pool;   // the Mini needs only its burst
            motes = new Mote[pool];
            dots = new SpriteRenderer[pool];
            var px = ctx.Pixel;
            for (int i = 0; i < pool; i++)
            {
                dots[i] = ctx.Renderer("AfterglowDot", ctx.Anchor, px, SurgeOrder.Sparks);
                dots[i].enabled = false;
            }
            emberClock = EmberEvery;
            if (ctx.Mini) return;

            auraFrames = new Sprite[4];
            for (int f = 0; f < 4; f++) auraFrames[f] = BakeAura(ctx, f);
            aura = ctx.Renderer("AfterglowAura", ctx.Follow, auraFrames[0], SurgeOrder.AuraBack);
            aura.enabled = false;
            glow = ctx.Renderer("AfterglowGlow", ctx.Follow, BakeGlow(ctx), SurgeOrder.Ground);
            glow.enabled = false;
        }

        public override void Tick(SurgeContext ctx)
        {
            if (motes == null) return;
            if (ctx.Crossed(ctx.B.Release)) Burst(ctx);
            if (!ctx.Mini) Sustain(ctx);
            Step(ctx);
        }

        public override void End(SurgeContext ctx)
        {
            if (dots != null)
                for (int i = 0; i < dots.Length; i++)
                {
                    motes[i].Alive = false;
                    if (dots[i] != null) dots[i].enabled = false;
                }
            if (aura != null) aura.enabled = false;
            if (glow != null) glow.enabled = false;
        }

        // ---------- Burst ----------

        void Burst(SurgeContext ctx)
        {
            int n = ctx.Mini ? BurstMini : BurstFull;
            Vector2 home = Home(ctx);
            for (int i = 0; i < n; i++)
            {
                int slot = FreeSlot();
                if (slot < 0) break;
                float ang = UnityEngine.Random.Range(-60f, 60f) * Mathf.Deg2Rad;
                float sx = Mathf.Sin(ang), sy = Mathf.Cos(ang);
                float speed = ctx.Mini ? UnityEngine.Random.Range(2f, 4f) : UnityEngine.Random.Range(3f, 7f);
                // out of her body on the side it flies to
                Vector2 off = new Vector2(sx * 7f + UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(18f, 52f)) * SurgeContext.Px;

                ref Mote m = ref motes[slot];
                m.Alive = true;
                m.Kind = (i & 1) == 0 ? Faller : Floater;
                m.Accent = (i & 3) == 3;
                m.Pos = home + off;
                m.Vel = new Vector2(sx, sy) * speed;
                m.Age = 0f;
                m.Life = UnityEngine.Random.Range(0.6f, 1.4f);
                m.Seed = UnityEngine.Random.value * 6.2832f;
                float s = UnityEngine.Random.value < 0.25f ? 2f : 1f;
                dots[slot].transform.localScale = new Vector3(s, s, 1f);
            }
        }

        // ---------- Sustain: aura, glow, rising embers ----------

        void Sustain(SurgeContext ctx)
        {
            var B = ctx.B;
            float t = ctx.T;
            float start = B.Settle - 0.1f;
            float a = t < start || t >= B.End ? 0f : StepAlpha(t, B.End);
            bool on = a > 0.001f;
            aura.enabled = on;
            glow.enabled = on;
            if (!on) return;

            int f = Mathf.FloorToInt((t - start) * AuraFps) & 3;
            aura.sprite = auraFrames[f];
            aura.color = new Color(1f, 1f, 1f, a);
            glow.color = new Color(1f, 1f, 1f, a / AuraAlpha);

            float density = a / AuraAlpha; // fewer embers as she cools
            emberClock += ctx.Dt;
            while (emberClock >= EmberEvery)
            {
                emberClock -= EmberEvery;
                int n = UnityEngine.Random.value < 0.5f ? 2 : 3;
                for (int i = 0; i < n; i++)
                    if (UnityEngine.Random.value <= density) SpawnRiser(ctx);
            }
        }

        /// <summary>0.8 until the last 1.5 s, then 0.6, 0.4, 0.2, 0 in 0.3 s steps.</summary>
        static float StepAlpha(float t, float end)
        {
            float u = t - (end - FadeTime);
            if (u < 0f) return AuraAlpha;
            int k = Mathf.FloorToInt(u / FadeStep);
            return Mathf.Max(0f, AuraAlpha - 0.12f * k);   // 0.45, 0.33, 0.21, 0.09
        }

        void SpawnRiser(SurgeContext ctx)
        {
            int slot = FreeSlot();
            if (slot < 0) return;
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            Vector2 off = new Vector2(side * UnityEngine.Random.Range(4f, 9f), UnityEngine.Random.Range(42f, 50f)) * SurgeContext.Px;

            ref Mote m = ref motes[slot];
            m.Alive = true;
            m.Kind = Riser;
            m.Accent = false;
            m.Pos = Home(ctx) + off;
            m.Age = 0f;
            m.Life = UnityEngine.Random.Range(0.6f, 1.0f);
            m.Vel = new Vector2(0f, UnityEngine.Random.Range(1f, 2f) / m.Life); // rises 1-2 u over its life
            m.Seed = UnityEngine.Random.value * 6.2832f;
            dots[slot].transform.localScale = Vector3.one;
        }

        // ---------- Motion and drawing ----------

        void Step(SurgeContext ctx)
        {
            float dt = ctx.Dt;
            float drag = Mathf.Max(0f, 1f - Drag * dt);
            int tick = Mathf.FloorToInt(ctx.T * BlinkFps);
            for (int i = 0; i < motes.Length; i++)
            {
                ref Mote m = ref motes[i];
                if (!m.Alive) continue;
                var r = dots[i];
                m.Age += dt;
                if (m.Age >= m.Life) { m.Alive = false; r.enabled = false; continue; }

                float sway = Mathf.Sin(m.Age * SwayFreq + m.Seed) * Sway;
                if (m.Kind == Faller)
                {
                    m.Vel.y += Gravity * dt;
                    m.Vel *= drag;
                    m.Pos += m.Vel * dt;
                }
                else if (m.Kind == Floater)
                {
                    m.Vel.y += Updraft * dt;
                    m.Vel *= drag;
                    m.Pos += new Vector2(m.Vel.x + sway, m.Vel.y) * dt;
                }
                else m.Pos += new Vector2(sway, m.Vel.y) * dt;

                bool show = true;
                Color c;
                if (m.Kind == Riser)
                    c = ((tick + i) & 1) == 0 ? (Color)SurgeContext.Gold : (Color)SurgeContext.Teal;
                else
                {
                    float u = m.Age / m.Life;
                    if (u < 0.2f) c = SurgeContext.FlameWhite;
                    else if (u < 0.5f) c = m.Accent ? ctx.AccentLight : (Color)SurgeContext.GoldLight;
                    else if (u < 0.8f) c = m.Accent ? ctx.AccentLight : (Color)SurgeContext.Gold;
                    else { c = SurgeContext.Teal; show = ((tick + i) & 1) == 0; }
                    if (m.Kind == Floater && UnityEngine.Random.value < EmberFlicker) show = false;
                }

                r.enabled = show;
                if (!show) continue;
                r.color = c;
                r.transform.localPosition = new Vector3(SurgeContext.Snap(m.Pos.x), SurgeContext.Snap(m.Pos.y), 0f);
            }
        }

        int FreeSlot()
        {
            for (int i = 0; i < motes.Length; i++) if (!motes[i].Alive) return i;
            return -1;
        }

        /// <summary>Her feet in Anchor space.</summary>
        static Vector2 Home(SurgeContext ctx)
        {
            Vector3 d = ctx.Follow.position - ctx.Anchor.position;
            return new Vector2(d.x, d.y);
        }

        // ---------- Bakes ----------

        static float Tongue(float px, int f)
        {
            float best = 0f;
            for (int k = 0; k < TongueX.Length; k++)
            {
                float q = 1f - Mathf.Abs(px - TongueX[k]) / TongueHalfW;
                if (q <= 0f) continue;
                float h = TongueH[k] * TongueCycle[(f + TongueOff[k]) & 3] * Mathf.Pow(q, 1.4f);
                if (h > best) best = h;
            }
            return best;
        }

        /// <summary>One frame of the small aura round the shared body mask: sides 3-4 px (2 at the feet), tongues up to
        /// 8 px over her head; teal body, 1 px dark-teal outline, gold tongue tips, a gold wisp pinching off a tongue
        /// that has just peaked. The mask interior stays empty (her body covers it).</summary>
        static Sprite BakeAura(SurgeContext ctx, int f)
        {
            const byte Empty = 0, Body = 1, Aura = 2, Tip = 3, Wisp = 4;
            var state = new byte[AuraW * AuraH];
            var tongue = new float[AuraW];
            for (int x = 0; x < AuraW; x++) tongue[x] = Tongue(x + 0.5f - AuraW * 0.5f, f);

            float phase = f * Mathf.PI * 0.5f; // side ripples climb ~3 px a frame and loop over 4 frames
            for (int y = 0; y < AuraH; y++)
                for (int x = 0; x < AuraW; x++)
                {
                    float px = x + 0.5f - AuraW * 0.5f, py = y + 0.5f - AuraFoot;
                    float dy = py - MaskCy;
                    float dist = Mathf.Sqrt(px * px + dy * dy);
                    int i = y * AuraW + x;
                    if (dist < 0.001f) { state[i] = Body; continue; }
                    float cx = px / dist, cy = dy / dist;
                    float rim = 1f / Mathf.Sqrt(cx * cx / (MaskA * MaskA) + cy * cy / (MaskB * MaskB));
                    float d = dist - rim;
                    if (d <= 0f) { state[i] = Body; continue; }
                    if (py < 0f) continue;

                    float side = 3.5f + 0.5f * Mathf.Sin(py * 0.5f - phase + (px < 0f ? 1.3f : 0f));
                    if (py < 8f) side = Mathf.Lerp(2f, side, py / 8f);
                    float w = Mathf.Clamp01((cy - 0.55f) / 0.45f);
                    float tg = w * tongue[x];
                    if (d > side + tg) continue;
                    state[i] = tg > 2f && d - side > tg * 0.5f ? Tip : Aura;
                }

            // wisps: a tongue one frame past its peak leaves a 2x2 gold blob above it
            for (int k = 0; k < TongueX.Length; k++)
            {
                if (((f + TongueOff[k]) & 3) != 3) continue;
                int xw = Mathf.RoundToInt(TongueX[k] + AuraW * 0.5f) - 1;
                if (xw < 0 || xw + 1 >= AuraW) continue;
                int top = -1;
                for (int y = AuraH - 1; y >= 0 && top < 0; y--)
                {
                    byte s0 = state[y * AuraW + xw], s1 = state[y * AuraW + xw + 1];
                    if (s0 == Aura || s0 == Tip || s1 == Aura || s1 == Tip) top = y;
                }
                if (top < 0) continue;
                for (int y = top + 3; y <= top + 4 && y < AuraH; y++)
                {
                    state[y * AuraW + xw] = Wisp;
                    state[y * AuraW + xw + 1] = Wisp;
                }
            }

            var pxs = new Color32[AuraW * AuraH];
            for (int y = 0; y < AuraH; y++)
                for (int x = 0; x < AuraW; x++)
                {
                    int i = y * AuraW + x;
                    byte s = state[i];
                    if (s == Tip || s == Wisp) { pxs[i] = SurgeContext.Gold; continue; }
                    if (s != Aura) continue;
                    bool edge = x == 0 || x == AuraW - 1 || y == 0 || y == AuraH - 1
                        || state[i - 1] == Empty || state[i + 1] == Empty
                        || state[i - AuraW] == Empty || state[i + AuraW] == Empty;
                    // open at the top: no dark outline over her head, so it reads as flame, not a capsule
                    pxs[i] = edge && y < MaskCy + MaskB - 4f ? SurgeContext.TealDark : SurgeContext.Teal;
                }
            return ctx.Bake(AuraW, AuraH, pxs, new Vector2(0.5f, AuraFoot / (float)AuraH), "AfterglowAura" + f);
        }

        /// <summary>A 2:1 ellipse of gold light on the ground, alpha 0.15 inside and 0.08 outside, Bayer-dithered at the
        /// seam and the rim.</summary>
        static Sprite BakeGlow(SurgeContext ctx)
        {
            Color32 g = SurgeContext.Gold;
            var inner = new Color32(g.r, g.g, g.b, 38);
            var outer = new Color32(g.r, g.g, g.b, 20);
            var pxs = new Color32[GlowW * GlowH];
            for (int y = 0; y < GlowH; y++)
                for (int x = 0; x < GlowW; x++)
                {
                    float nx = (x + 0.5f - GlowW * 0.5f) / (GlowW * 0.5f);
                    float ny = (y + 0.5f - GlowH * 0.5f) / (GlowH * 0.5f);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    int i = y * GlowW + x;
                    int b = SurgeContext.Bayer(x, y);
                    if (r < 0.5f) pxs[i] = inner;
                    else if (r < 0.65f) pxs[i] = b < 8 ? inner : outer;
                    else if (r < 0.88f) pxs[i] = outer;
                    else if (r <= 1f && b < 8) pxs[i] = outer;
                }
            return ctx.Bake(GlowW, GlowH, pxs, new Vector2(0.5f, 0.5f), "AfterglowGlow");
        }
    }
}
