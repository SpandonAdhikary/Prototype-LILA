using System;
using System.Collections.Generic;
using UnityEngine;
using static Hearthwitch.PowerArt;

namespace Hearthwitch
{
    /// <summary>
    /// A small CPU canvas in engine px (y down) for effects drawn pixel by pixel, as the art engine draws them: the brew's
    /// column of fire, the tendrils, what is torn out of the infected. Each frame: Begin, Px / Dot / Glow, End.
    /// Glows are additive sprites on top (the engine's light buffer).
    /// </summary>
    public sealed class PixelLayer
    {
        readonly Texture2D tex;
        readonly Color32[] buf;
        readonly int w, h, x0, y0, order;
        readonly float glowScale;
        readonly SpriteRenderer body;
        readonly Transform parent;
        readonly Func<float, float, Vector2> map;
        readonly List<SpriteRenderer> glows = new List<SpriteRenderer>();
        int used;

        /// <summary>Covers engine px [x0, x0 + w) x [y0, y0 + h); `map` turns engine px into the parent's local units.</summary>
        public PixelLayer(string name, Transform parent, Func<float, float, Vector2> map, float vu, int x0, int y0, int w, int h, int order)
        {
            this.parent = parent; this.map = map; this.x0 = x0; this.y0 = y0; this.w = w; this.h = h; this.order = order;
            glowScale = 35f / vu / 16f; // the glow sprite: radius 16 px at 35 px per unit
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            buf = new Color32[w * h];
            body = EnvLooks.Renderer(name, parent, order);
            body.sharedMaterial = SpriteFx.Fx;
            body.sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 1f), vu, 0, SpriteMeshType.FullRect);
            body.transform.localPosition = map(x0, y0);
            body.enabled = false;
        }

        public void Begin() { Array.Clear(buf, 0, buf.Length); used = 0; }

        public void Px(int x, int y, Color32 c)
        {
            int ix = x - x0, iy = y - y0;
            if (ix < 0 || iy < 0 || ix >= w || iy >= h) return;
            c.a = 255;
            buf[(h - 1 - iy) * w + ix] = c;
        }

        /// <summary>A translucent pixel, laid over what is there.</summary>
        public void Dot(float fx, float fy, Color32 c, float a)
        {
            int ix = Mathf.RoundToInt(fx) - x0, iy = Mathf.RoundToInt(fy) - y0;
            if (ix < 0 || iy < 0 || ix >= w || iy >= h || a <= 0f) return;
            int i = (h - 1 - iy) * w + ix;
            var d = buf[i];
            float da = d.a / 255f, oa = a + da * (1f - a);
            if (oa <= 0f) return;
            float k = a / oa;
            buf[i] = new Color32((byte)(c.r * k + d.r * (1f - k)), (byte)(c.g * k + d.g * (1f - k)), (byte)(c.b * k + d.b * (1f - k)), (byte)(oa * 255f));
        }

        /// <summary>A soft light: radius in px, strength k.</summary>
        public void Glow(float x, float y, float r, Color col, float k)
        {
            if (k <= 0f || r <= 0f) return;
            if (used >= glows.Count)
            {
                var g = EnvLooks.Renderer("Glow", parent, order + 1, true);
                g.sprite = FxParticles.GlowSprite;
                glows.Add(g);
            }
            var s = glows[used++];
            s.enabled = true;
            s.transform.localPosition = map(x, y);
            float sc = r * glowScale;
            s.transform.localScale = new Vector3(sc, sc, 1f);
            col.a = Mathf.Clamp01(k);
            s.color = col;
        }

        public void End()
        {
            tex.SetPixels32(buf);
            tex.Apply(false);
            for (int i = used; i < glows.Count; i++) glows[i].enabled = false;
            body.enabled = true;
        }

        public void Hide()
        {
            body.enabled = false;
            foreach (var g in glows) g.enabled = false;
        }
    }

    /// <summary>
    /// The refuge's two big moments, ported from the art engine's village scene:
    /// the brew (she throws in herb, mushroom and crystal, the pot builds and roars gold-white, tendrils of light reach each
    /// villager being cured, the Blight is torn out of them as black ichor and violet embers that burn to gold, and they drop to
    /// their knees, cured, then get up and go to work), and the rebuild flare (a building goes up a level: it lands white-hot
    /// and cools into its new look, her level-up ring and pillar, dust, gold sparks; a ruin's old char breaks off).
    /// </summary>
    public partial class VillageLooks
    {
        // the brew's colours, in the order the baker writes them (env_village_layout.json "pal")
        enum BP { Herb3, Herb4, BoneD, Parch, Stone3, TealL, Teal, White, H3, H4, H5, Flame, GoldL, Ichor, IchorHi, Bl1, Bl2, Bl3, Stone2, Gold }

        sealed class Brewer { public Folk F; public float Hit; public bool Done; public Material Def; }
        sealed class Bit { public int K; public float X, Y, Vx, Vy, Life; }
        sealed class Raise { public House H; public float T; public Material Def; public Vector2 At; }

        const float BS = 0.4f, CONV = 1.3f, COLL = 0.5f, KNEEL = 1.4f, Flight = 0.45f;
        static readonly float[] IngAt = { 0f, 0.5f, 1.0f };
        static readonly Color Dust = Hex("4a443c"), Char = Hex("1a1614"), AshC = Hex("3a3633");

        Color32[] bpal;
        Transform caulRoot;
        SpriteRenderer caulPool;
        PixelLayer layer;
        Material brewFlash;
        readonly List<Brewer> brewers = new List<Brewer>();
        readonly List<Bit> bits = new List<Bit>();
        readonly List<Raise> raises = new List<Raise>();
        float bt = -1f, roar, brewEnd;
        Action brewDone;

        /// <summary>Camera shake the village should apply (engine shake units: ~10 px per 1).</summary>
        public float Shake;
        public bool Brewing => bt >= 0f;
        /// <summary>The Cauldron's foot, in this object's local units.</summary>
        public Vector2 CauldronAt => cauldron;

        Color32 Cb(BP b) => bpal[(int)b];
        Color Cc(BP b) => bpal[(int)b];
        // brew coordinates: the art engine's village px, the pot's foot at (0, 8)
        float OX => L.cauldron[0];
        float OY => L.cauldron[1] - 8f;
        Vector2 B2L(float x, float y) => P(OX + x, OY + y);
        Vector2 L2B(Vector2 p) => new Vector2(p.x * vu - OX, -p.y * vu - OY);

        bool BrewReady()
        {
            if (bpal == null && L.pal != null && L.pal.Length >= 20)
            {
                bpal = new Color32[L.pal.Length];
                for (int i = 0; i < bpal.Length; i++) { ColorUtility.TryParseHtmlString("#" + L.pal[i], out var c); bpal[i] = c; }
            }
            if (bpal == null || caulRoot == null) return false;
            if (layer == null) layer = new PixelLayer("Brew", root, B2L, vu, -170, -230, 340, 360, Sorting.Player + 8);
            if (brewFlash == null)
            {
                var sh = Resources.Load<Shader>("Shaders/SpriteFlash");
                if (sh != null)
                {
                    brewFlash = new Material(sh) { name = "BrewFlash" };
                    brewFlash.SetColor("_FlashA", Cc(BP.Flame));
                    brewFlash.SetColor("_FlashB", Cc(BP.Bl1));
                    brewFlash.SetColor("_Frozen", Color.white);
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- the brew

        /// <summary>Plays the brew at the Cauldron, curing `cured` of the infected waiting there (their sprites must already
        /// be up: SyncFolk with the count before the brew). `done` runs when it ends or is skipped.</summary>
        public void PlayBrew(int cured, Action done)
        {
            if (Brewing) FinishBrew();
            if (!BrewReady()) { done?.Invoke(); return; }
            brewers.Clear(); bits.Clear();
            var inf = new List<Folk>();
            foreach (var f in folk) if (f.Inf) inf.Add(f);
            inf.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            int n = Mathf.Min(cured, inf.Count);
            roar = BS + 2.4f;
            // one after another, a third of a second apart; a crowd is squeezed into 1.6 s
            float sp = n > 1 ? Mathf.Min(0.35f, 1.6f / (n - 1)) : 0f;
            for (int i = 0; i < n; i++)
            {
                inf[i].Brew = true;
                brewers.Add(new Brewer { F = inf[i], Hit = roar + 0.2f + i * sp, Def = inf[i].R.sharedMaterial });
            }
            brewEnd = Mathf.Max(roar + 3.2f, n > 0 ? brewers[n - 1].Hit + CONV + COLL + KNEEL + 0.5f : 0f);
            bt = 0f;
            brewDone = done;
        }

        public void SkipBrew() { if (Brewing) FinishBrew(); }

        void FinishBrew()
        {
            foreach (var b in brewers) Release(b);
            brewers.Clear(); bits.Clear();
            bt = -1f; Shake = 0f;
            caulRoot.localPosition = cauldron;
            if (caulPool != null) caulPool.color = new Color(1f, 1f, 1f, 0.5f);
            layer?.Hide();
            var d = brewDone; brewDone = null;
            d?.Invoke();
        }

        // cured: up off their knees and off to work
        void Release(Brewer b)
        {
            if (b.Done) return;
            b.Done = true;
            var f = b.F;
            f.Brew = false; f.Inf = false;
            f.R.sharedMaterial = b.Def; f.R.color = Color.white;
            f.R.gameObject.name = "Villager";
            f.Target = Open(); f.Wait = R(0.2f, 1.2f);
        }

        float Heat(float T)
        {
            float s0 = T - BS;
            if (s0 < 1.5f) return Mathf.Max(0f, s0) * 0.12f;
            if (T < roar) return 0.18f + (T - roar + 0.9f) / 0.9f * 0.5f;
            if (T < roar + 2.2f) return 1f;
            return Mathf.Max(0f, 1f - (T - roar - 2.2f) / 1.2f);
        }

        void StepBrew(float dt)
        {
            Shake = Mathf.Max(0f, Shake - dt * 1.5f);
            if (bt < 0f) return;
            float T0 = bt;
            bt += dt;
            float T = bt;
            var ps = Ps;
            // each ingredient lands with a spit of embers (the crystal's teal) and a puff
            for (int i = 0; i < 3; i++)
            {
                float t0 = BS + IngAt[i] + Flight;
                if (T0 < t0 && T >= t0)
                {
                    for (int n = 0; n < 7; n++) { ps.Spawn(Px.Ember, B2L(R(-6f, 6f), -30f), R(-30f, 30f), R(-60f, -25f), R(0.3f, 0.6f), i == 2 ? Cc(BP.TealL) : Cc(BP.GoldL)); Over(); }
                    ps.Spawn(Px.Vapour, B2L(0f, -34f), 0f, -14f, 1.2f, Cc(BP.Parch), 5f); Over();
                }
            }
            // the roar
            if (T0 < roar && T >= roar)
            {
                Shake = 0.35f;
                for (int n = 0; n < 14; n++) { ps.Spawn(Px.Vapour, B2L(R(-20f, 20f), R(-40f, -28f)), R(-40f, 40f), R(-30f, -5f), R(1f, 1.8f), Cc(BP.Parch), R(4f, 7f)); Over(); }
            }
            if (T > roar && T < roar + 2.2f && Chance(dt * 30f)) { ps.Spawn(Px.Ember, B2L(R(-6f, 6f), R(-60f, -40f)), R(-20f, 20f), R(-90f, -50f), R(0.5f, 1f), Cc(BP.GoldL)); Over(); }
            // the Blight torn out of each of them
            foreach (var b in brewers)
            {
                if (b.Done) continue;
                Vector2 p = L2B(b.F.Pos);
                float u = T - b.Hit;
                if (u > 0f && u < CONV)
                {
                    if (Chance(dt * 34f)) bits.Add(new Bit { K = 0, X = p.x + R(-4f, 4f), Y = p.y - R(8f, 20f), Vx = R(-40f, 40f), Vy = R(-80f, -40f), Life = 1.6f });
                    if (Chance(dt * 16f)) bits.Add(new Bit { K = 1, X = p.x + R(-5f, 5f), Y = p.y - R(6f, 22f), Vx = R(-10f, 10f), Vy = R(-26f, -12f), Life = R(1f, 1.8f) });
                    if (Chance(dt * 12f)) bits.Add(new Bit { K = 2, X = p.x + R(-3f, 3f), Y = p.y - R(10f, 18f), Vx = R(-8f, 8f), Vy = R(-30f, -18f), Life = 0.9f });
                }
                if (T0 < b.Hit + CONV && T >= b.Hit + CONV)
                {
                    Shake = Mathf.Max(Shake, 0.12f);
                    for (int n = 0; n < 8; n++) { ps.Spawn(Px.Ember, B2L(p.x, p.y - 10f), R(-30f, 30f), R(-50f, -10f), R(0.4f, 0.8f), Cc(BP.GoldL)); Over(); }
                }
                ShowBrewer(b, p, u, T);
                if (u > CONV + COLL + KNEEL + 0.3f) Release(b);
            }
            // the ichor is sucked into the fire; ash drifts; violet embers burn to gold
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var q = bits[i];
                q.Life -= dt;
                if (q.K == 0)
                {
                    float cx = 0f, cy = -50f - q.X * 0.3f;
                    q.Vx += ((cx - q.X) * 3.2f - q.Vx * 0.8f) * dt;
                    q.Vy += ((cy - q.Y) * 3.2f - q.Vy * 0.8f) * dt + 50f * dt;
                    if (Mathf.Abs(q.X) < 7f && q.Y < -30f) { ps.Spawn(Px.Ember, B2L(q.X, q.Y), R(-10f, 10f), R(-40f, -20f), 0.5f, Cc(BP.GoldL)); Over(); q.Life = 0f; }
                }
                else q.Vx += Mathf.Sin(T * 3f + i) * 10f * dt;
                q.X += q.Vx * dt; q.Y += q.Vy * dt;
                if (q.Life <= 0f) bits.RemoveAt(i);
            }
            // the pot shudders as it builds
            float hj = T > BS + 1.5f && T < roar + 0.4f ? Mathf.Round(Mathf.Sin(T * 70f) * (T < roar ? (T - BS - 1.5f) * 1.4f : 1f)) : 0f;
            caulRoot.localPosition = cauldron + new Vector2(hj / vu, 0f);
            float H = Heat(T);
            if (caulPool != null) caulPool.color = new Color(1f, 1f, 1f, 0.5f + 0.35f * H);
            DrawBrew(T, H);
            if (T >= brewEnd) FinishBrew();
        }

        Sprite FolkSpr(string name, int dir)
        {
            int ci = S.ClipIndex("folk_" + name);
            return ci < 0 ? null : S.Get(ci, dir, 0);
        }

        // one villager through the cure: waiting, convulsing in the light, a white flash as they drop to their knees, kneeling, up
        void ShowBrewer(Brewer b, Vector2 p, float u, float T)
        {
            var f = b.F;
            string k = Kinds[f.Kind];
            int dir = f.Right ? 0 : 1;
            Sprite inf = FolkSpr(k + "_inf", dir), st = FolkSpr(k + "_stand", dir), kn = FolkSpr(k + "_kneel", dir) ?? st;
            float ox = 0f, dy = 0f;
            f.R.sharedMaterial = b.Def; f.R.color = Color.white;
            if (u < 0f) { f.R.sprite = inf; ox = Mathf.Round(Mathf.Sin(T * 1.7f + f.Slot)); }
            else if (u < CONV)
            {
                ox = Mathf.Round(Mathf.Sin(T * 61f + f.Slot * 3f) * 2f);
                dy = -Mathf.Round(Mathf.Abs(Mathf.Sin(T * 37f + f.Slot)) * 2f);
                f.R.sprite = inf;
                bool fl = Mathf.FloorToInt(T * 14f) % 2 == 1;
                // flickering between Flame White and the Blight's violet
                if (brewFlash != null) { f.R.sharedMaterial = brewFlash; f.R.color = new Color(fl ? 0.8f : 0.78f, 1f, fl ? 0f : 1f, 1f); }
                layer.Glow(p.x, p.y - 14f, 14f, Cc(BP.Bl1), 0.3f * (1f - u / CONV));
            }
            else
            {
                float c = u - CONV;
                if (c < COLL)
                {
                    float kk = c / COLL;
                    f.R.sprite = kk < 0.5f ? inf : kn;
                    dy = 3f;
                    f.R.sharedMaterial = SpriteFx.Witch;
                    f.R.color = new Color(1f - 0.5f * (1f - kk), 1f, 1f, 1f);
                    float rr = 4f + kk * 18f;
                    for (float a2 = 0f; a2 < Mathf.PI * 2f; a2 += 0.2f)
                        layer.Dot(p.x + Mathf.Cos(a2) * rr, p.y - 10f + Mathf.Sin(a2) * rr * 0.6f, Cb(BP.GoldL), 0.8f * (1f - kk));
                }
                else if (c < COLL + KNEEL) { f.R.sprite = kn; dy = Mathf.Max(0f, 3f - Mathf.Round((c - COLL) * 15f)); }
                else f.R.sprite = st;
            }
            f.R.transform.localPosition = f.Pos + new Vector2(ox / vu, -dy / vu);
        }

        void DrawBrew(float T, float H)
        {
            layer.Begin();
            // the brew heating: bubbles boiling up, a stronger light over the pot
            if (H > 0.15f)
                for (int b = 0; b < 3 + H * 8; b++)
                {
                    int bx = Mathf.RoundToInt(Mathf.Sin(b * 2.4f + Mathf.Floor(T * 9f) * 1.7f) * 16f);
                    int r = 1 + Mathf.RoundToInt(H * 2f * Mathf.Abs(Mathf.Sin(T * 7f + b))), lift = Mathf.RoundToInt(H * 2f);
                    for (int yy = -r; yy <= 0; yy++)
                        for (int xx = -r; xx <= r; xx++)
                            if (xx * xx + yy * yy <= r * r) layer.Px(bx + xx, -23 + yy - lift, yy == -r ? Cb(BP.White) : Cb(BP.H5));
                }
            if (H > 0f) { layer.Glow(0f, -24f, 50f + H * 16f, Cc(BP.GoldL), 0.25f * H); layer.Glow(0f, -24f, 20f + H * 6f, Cc(BP.Parch), 0.2f * H); }

            // herb, mushroom, crystal: an arc from her hand to the pot
            Vector2 hand = witch != null ? L2B(witch.localPosition) + new Vector2(6f, -26f) : new Vector2(-42f, 8f);
            for (int i = 0; i < 3; i++)
            {
                float u = (T - BS - IngAt[i]) / Flight;
                if (u < 0f || u >= 1f) continue;
                Ing(i, Mathf.RoundToInt(hand.x + (0f - hand.x) * u), Mathf.RoundToInt(hand.y + (-32f - hand.y) * u - Mathf.Sin(u * Mathf.PI) * 26f));
            }

            // the roar: a jagged column of gold-white fire out of the pot
            float cu = T - roar;
            if (cu > 0f && cu < 3f)
            {
                float grow = Mathf.Min(1f, cu / 0.22f), fade = cu < 2.2f ? 1f : 1f - (cu - 2.2f) / 0.8f;
                int Hc = Mathf.RoundToInt(150f * grow * (0.7f + 0.3f * fade)), row = Mathf.FloorToInt(T * 18f);
                for (int j = 0; j < Hc; j++)
                {
                    int y = -30 - j;
                    float v = j / (float)Hc;
                    float wd = (5f + 6f * (1f - v) + (EnvLooks.Hash(j, row, 5) - 0.5f) * 5f + Mathf.Sin(j * 0.4f - T * 20f) * 1.5f) * fade;
                    float sway = Mathf.Sin(j * 0.07f + T * 3f) * 3f * v;
                    int cw = Mathf.CeilToInt(wd);
                    for (int x = -cw; x <= cw; x++)
                    {
                        float e = Mathf.Abs(x) / Mathf.Max(1f, wd);
                        if (e > 1f) continue;
                        layer.Px(Mathf.RoundToInt(x + sway), y, e < 0.35f ? Cb(BP.White) : e < 0.65f ? (v > 0.7f ? Cb(BP.H5) : Cb(BP.Flame)) : e < 0.85f ? Cb(BP.H5) : Cb(BP.H4));
                    }
                    if (EnvLooks.Hash(j, row, 9) > 0.93f)
                    {
                        int sd = EnvLooks.Hash(j, row, 8) < 0.5f ? -1 : 1;
                        for (int k2 = 0; k2 < 4; k2++) layer.Px(Mathf.RoundToInt(sway + sd * (wd + k2)), y - k2, Cb(BP.H4));
                    }
                }
                for (int j = 0; j < Hc; j += 16) layer.Glow(0f, -30f - j, 18f * fade, Cc(BP.GoldL), 0.22f * fade);
                if (cu < 0.6f) { float f = 1f - cu / 0.6f; layer.Glow(0f, -40f, 110f, Cc(BP.GoldL), 0.3f * f); layer.Glow(0f, -40f, 44f, Cc(BP.Flame), 0.45f * f); }
            }

            // tendrils of light from the pot to each villager being cured
            foreach (var b in brewers)
            {
                if (b.Done) continue;
                Vector2 p = L2B(b.F.Pos);
                float u = T - b.Hit + 0.15f;
                if (u < 0f || u > CONV + 0.2f) continue;
                float reach = Mathf.Min(1f, u / 0.15f), outK = u > CONV ? 1f - (u - CONV) / 0.2f : 1f;
                float x0 = (p.x < 0f ? -1f : 1f) * 12f, y0 = -32f, x1 = p.x, y1 = p.y - 15f;
                float len = Mathf.Max(1f, Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)));
                int n = Mathf.RoundToInt(len * reach), tick = Mathf.FloorToInt(T * 40f);
                for (int d = Mathf.RoundToInt(len * (1f - outK)); d < n; d++)
                {
                    float v = d / len;
                    float x = x0 + (x1 - x0) * v, y = y0 + (y1 - y0) * v - Mathf.Sin(v * Mathf.PI) * 16f + Mathf.Sin(v * 14f - T * 30f) * 2f * Mathf.Sin(v * Mathf.PI);
                    int xi = Mathf.RoundToInt(x), yi = Mathf.RoundToInt(y);
                    layer.Px(xi, yi, (d + tick) % 5 == 0 ? Cb(BP.H5) : Cb(BP.White));
                    layer.Px(xi, yi + 1, Cb(BP.H4));
                }
                if (reach >= 1f) layer.Glow(x1, y1, 12f, Cc(BP.GoldL), 0.3f * outK);
            }

            // what is torn out: black ichor, ash, violet embers burning to gold
            foreach (var q in bits)
            {
                int x = Mathf.RoundToInt(q.X), y = Mathf.RoundToInt(q.Y);
                if (q.K == 0)
                {
                    int sx = q.Vx >= 0f ? 1 : -1, sy = q.Vy >= 0f ? 1 : -1;
                    var ic = Cb(BP.Ichor);
                    layer.Px(x, y, ic); layer.Px(x + 1, y, ic); layer.Px(x - 1, y, ic); layer.Px(x, y + 1, ic); layer.Px(x, y - 1, ic);
                    layer.Px(x + 1, y + 1, ic); layer.Px(x - sx, y + sy * 2, ic);
                    layer.Px(x, y - 1, Cb(BP.IchorHi)); layer.Px(x - 1, y - 1, Cb(BP.Bl1));
                }
                else if (q.K == 1) layer.Dot(x, y, Cb(BP.Stone2), Mathf.Min(1f, q.Life));
                else
                {
                    bool g = q.Life < 0.45f;
                    layer.Px(x, y, g ? Cb(BP.GoldL) : Cb(BP.Bl3));
                    if (!g) layer.Glow(x, y, 6f, Cc(BP.Bl2), 0.4f);
                }
            }
            layer.End();
        }

        // the three ingredients, as the engine draws them
        void Ing(int k, int x, int y)
        {
            if (k == 0)
            {
                for (int j = 0; j < 6; j++) layer.Px(x, y - j, Cb(BP.Herb3));
                int[] o = { -1, -2, 1, -3, -2, -3, 2, -4, -1, -5, 1, -6 };
                for (int i = 0; i < o.Length; i += 2) layer.Px(x + o[i], y + o[i + 1], Cb(BP.Herb4));
            }
            else if (k == 1)
            {
                layer.Px(x, y, Cb(BP.BoneD)); layer.Px(x, y - 1, Cb(BP.BoneD));
                for (int i = -2; i <= 2; i++) layer.Px(x + i, y - 2, Cb(BP.Parch));
                for (int i = -1; i <= 1; i++) layer.Px(x + i, y - 3, Cb(BP.Parch));
                layer.Px(x - 1, y - 2, Cb(BP.Stone3));
            }
            else
            {
                for (int j = 0; j < 5; j++) { int hw = j < 4 ? 1 : 0; for (int i = -hw; i <= hw; i++) layer.Px(x + i, y - j, i < 0 ? Cb(BP.TealL) : Cb(BP.Teal)); }
                layer.Px(x, y - 5, Cb(BP.White));
                layer.Glow(x, y - 2, 8f, Cc(BP.Teal), 0.5f);
            }
        }

        // ---------------------------------------------------------------- the rebuild flare

        /// <summary>A building just went up to `level` (1 = rebuilt from its ruin): call after SetHouse has the new look.</summary>
        public void PlayRaise(int i, int level)
        {
            if (houses == null || i < 0 || i >= houses.Length) return;
            var h = houses[i];
            var m = h.M;
            Vector2 at = P(h.B.x, h.B.y);
            float bw = m != null ? (m.bw > 0 ? m.bw : m.w - 20) : 90f, top = m != null && m.top > 0 ? m.top : 80f;
            raises.RemoveAll(r => { if (r.H != h) return false; EndRaise(r); return true; });
            raises.Add(new Raise { H = h, T = 0f, Def = h.Body.sharedMaterial, At = at });
            var ps = Ps;
            // her level-up ring runs out round its footing and her pillar rises through it
            var ring = Clip("fx_core", "levelRing");
            var pillar = Clip("fx_core", "levelPillar");
            Vector2 wat = root.TransformPoint(at);
            if (ring.Ok) FxShots.Get().Play(ring, 0, wat, bw / 64f, Sorting.Background + 4);
            if (pillar.Ok) FxShots.Get().Play(pillar, 0, wat, 1.4f, Sorting.Player + 6);
            ps.Light(at + Px2(0f, -top * 0.4f), 120f, Hearth[4], 0.55f, 0.8f);
            // the dust it throws as it lands
            for (int k = 0; k < 20; k++)
            {
                float a = k / 20f * Mathf.PI * 2f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                ps.Spawn(Px.Vapour, at + Px2(c * bw * 0.5f, 2f + s * 6f), c * R(30f, 60f), s * R(6f, 14f) - 6f, R(0.8f, 1.5f), Dust, R(3f, 5f)); Over();
            }
            // gold off the new roof
            for (int k = 0; k < 18; k++) { ps.Spawn(Px.Star, at + Px2(R(-bw * 0.45f, bw * 0.45f), -R(top * 0.3f, top * 0.95f)), R(-6f, 6f), -R(20f, 50f), R(0.7f, 1.3f), Hearth[Chance(0.6f) ? 4 : 5], R(0.7f, 1.4f)); Over(); }
            for (int k = 0; k < 8; k++) { ps.Spawn(Px.Streak, at + Px2(R(-bw * 0.4f, bw * 0.4f), -R(4f, top * 0.6f)), R(-6f, 6f), -R(90f, 160f), R(0.25f, 0.45f), Hearth[4]); Over(); }
            // a ruin rebuilt: the old char breaks off and falls
            if (level == 1)
                for (int k = 0; k < 12; k++)
                {
                    float hy = R(10f, top * 0.7f);
                    ps.Bit(Px.Chunk, at + Px2(R(-bw * 0.45f, bw * 0.45f), -hy), R(-70f, 70f), R(-110f, -40f), R(0.7f, 1.1f), Char, AshC, R(1f, 2f), hy, R(0f, 6f), R(-12f, 12f), 0.3f);
                    Over();
                }
            Shake = Mathf.Max(Shake, 0.15f);
        }

        void StepRaise(float dt)
        {
            for (int i = raises.Count - 1; i >= 0; i--)
            {
                var r = raises[i];
                r.T += dt;
                var h = r.H;
                // lands glowing Flame White and cools into its new look, dropping the last few px with a small bounce
                float k = Mathf.Clamp01(r.T / 0.4f);
                h.Body.sharedMaterial = SpriteFx.Witch;
                h.Body.color = new Color(Mathf.Lerp(0.5f, 1f, k * k), 1f, 0f, 1f);
                float drop = r.T < 0.16f ? 5f * (1f - r.T / 0.16f) : r.T < 0.3f ? Mathf.Sin((r.T - 0.16f) / 0.14f * Mathf.PI) : 0f;
                h.Root.localPosition = r.At + new Vector2(0f, Mathf.Round(drop) / vu);
                if (r.T >= 0.6f) { EndRaise(r); raises.RemoveAt(i); }
            }
        }

        void EndRaise(Raise r)
        {
            r.H.Body.sharedMaterial = r.Def;
            r.H.Body.color = Color.white;
            r.H.Root.localPosition = r.At;
        }
    }
}
