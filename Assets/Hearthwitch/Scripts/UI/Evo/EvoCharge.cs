using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Evolution reveal, Mid layer: the energy gathering from Charge to Impact (see EvoStage.cs for the contract and
    /// design/art/evolution/evolution-direction.md for the beats).
    /// - The core: a hard-banded 4-point star-glow (gold dark / gold / gold light, a flame-white heart and a 1 px star
    ///   cross; Bayer dither on the outer band only). Six baked growth steps swapped at 12 fps, hotter as they grow;
    ///   at HitStop the largest, brightest frame, held.
    /// - Motes: 36 pooled squares (gold from the weapon on the left, teal light from the passive on the right) spiralling
    ///   in with accelerating speed, each with a 1-2 px streak, stepping up their ramp to flame white as the core takes them.
    ///   The rate rises across Charge; they freeze at HitStop.
    /// - Crackle: 6 baked jagged 1 px arcs, 2-3 shown at a time, re-picked every 1/12 s in the last third of Charge.
    /// Everything hides at Impact (EvoImpact / EvoForge take over). All textures live in one per-play atlas, so the
    /// layer costs 2 batches (motes on the white texture, core + arcs on the atlas). State is a function of c.T
    /// (schedules are baked in Build from a fixed seed), so captures repeat exactly and nothing is allocated per frame.
    /// </summary>
    public sealed class EvoCharge : EvoLayer
    {
        // ------------------------------------------------------------------ tuning
        const int Seed = 1145;

        const int CoreSteps = 6;                                   // growth frames; frame CoreSteps is the HitStop frame
        static readonly int[] CoreSizes = { 9, 15, 21, 27, 33, 41, 41 }; // art px, odd so the star has a centre pixel
        const float StarP = 0.8f;                                  // superellipse exponent < 1: a 4-point star, not a round blob

        const int ArcCount = 6;
        const int ArcSize = 49;                                    // art px, odd; the arc starts at the centre pixel
        const int CrackleSlots = 24;
        const int MaxArcsShown = 3;

        const int MoteCount = 36;
        const int MaxFlights = 8;
        const float SpawnRMin = 380f, SpawnRMax = 520f;            // reference units
        const float EndR = 8f;
        const float Swirl = 1.7f;                                  // radians swept on the way in (clockwise on screen)
        const float ReducedPace = 0.65f;                           // mote clock rate when c.ReduceFlashing

        const float StepFps = 12f;

        // The core's centre pixel: odd-sized sprites need their centre on a pixel centre (grid + 2 units), so their
        // edges land on the 4-unit grid. EvoContext.At would put the centre on a grid line and shear them by half a pixel.
        static float CoreX => EvoContext.Snap(EvoContext.Center.x) + UIKit.Px * 0.5f;
        static float CoreY => EvoContext.Snap(EvoContext.Center.y) + UIKit.Px * 0.5f;
        static float CrackleFrom => EvoBeat.Charge + (EvoBeat.HitStop - EvoBeat.Charge) * (2f / 3f);

        // ------------------------------------------------------------------ state
        Sprite[] coreFrames, arcFrames;
        Image core;
        RectTransform coreRt;
        bool coreOn;
        int coreShown = -1;

        Image[] arcs;
        bool[] arcOn;
        int[] arcShown;
        int[] crackleCount, crackleIdx;

        Image[] head, trail;
        RectTransform[] headRt, trailRt;
        bool[] headOn, trailOn;
        int[] headPx, flights, cursor;
        float[] fStart, fDur, fAng, fRad;

        bool hidden;

        // ------------------------------------------------------------------ build

        public override void Build(EvoContext c)
        {
            var rng = new System.Random(Seed);
            BakeAtlas(c, rng);
            BakeCrackle(rng);
            BakeMotes(rng);

            // draw order on Mid (after EvoFusion's plates): mote streaks, motes, arcs, then the core over everything,
            // so motes vanish into it and the arcs leave from its edge
            head = new Image[MoteCount];
            trail = new Image[MoteCount];
            headRt = new RectTransform[MoteCount];
            trailRt = new RectTransform[MoteCount];
            headOn = new bool[MoteCount];
            trailOn = new bool[MoteCount];
            for (int i = 0; i < MoteCount; i++)
            {
                trail[i] = EvoContext.NewImage(c.Mid, "ChargeStreak", null, UIKit.GoldDark);
                trailRt[i] = trail[i].rectTransform;
                UIKit.Place(trailRt[i], CoreX, CoreY, UIKit.Px, UIKit.Px);
            }
            for (int i = 0; i < MoteCount; i++)
            {
                head[i] = EvoContext.NewImage(c.Mid, "ChargeMote", null, UIKit.HearthGold);
                headRt[i] = head[i].rectTransform;
                float hs = headPx[i] * UIKit.Px;
                UIKit.Place(headRt[i], CoreX, CoreY, hs, hs);
            }

            arcs = new Image[MaxArcsShown];
            arcOn = new bool[MaxArcsShown];
            arcShown = new int[MaxArcsShown];
            for (int k = 0; k < MaxArcsShown; k++)
            {
                arcs[k] = EvoContext.NewImage(c.Mid, "ChargeCrackle", arcFrames[k], Color.white);
                arcShown[k] = k;
                UIKit.Place(arcs[k].rectTransform, CoreX, CoreY, ArcSize * UIKit.Px, ArcSize * UIKit.Px);
            }

            core = EvoContext.NewImage(c.Mid, "ChargeCore", coreFrames[0], Color.white);
            coreRt = core.rectTransform;
            coreShown = 0;
            UIKit.Place(coreRt, CoreX, CoreY, CoreSizes[0] * UIKit.Px, CoreSizes[0] * UIKit.Px);

            // everything starts hidden (the flags track the real enabled state so Tick only touches what changes)
            core.enabled = false;
            coreOn = false;
            for (int k = 0; k < MaxArcsShown; k++) { arcs[k].enabled = false; arcOn[k] = false; }
            for (int i = 0; i < MoteCount; i++) { head[i].enabled = false; trail[i].enabled = false; }
            hidden = true;
        }

        /// <summary>One atlas: row 0 the 6 arcs, row 1 the 6 growth steps plus the HitStop frame (1 px gutters).</summary>
        void BakeAtlas(EvoContext c, System.Random rng)
        {
            int arcRowW = ArcCount * (ArcSize + 1);
            int coreRowW = 0, coreRowH = 0;
            for (int f = 0; f < CoreSizes.Length; f++) { coreRowW += CoreSizes[f] + 1; coreRowH = Mathf.Max(coreRowH, CoreSizes[f]); }
            int w = Mathf.Max(arcRowW, coreRowW);
            int coreY0 = ArcSize + 1;
            int h = coreY0 + coreRowH;

            var px = new Color32[w * h]; // transparent
            var tex = c.Own(EvoContext.NewTexture(w, h, "EvoChargeAtlas"));

            arcFrames = new Sprite[ArcCount];
            for (int a = 0; a < ArcCount; a++)
            {
                int ox = a * (ArcSize + 1);
                PaintArc(px, w, ox, 0, rng, a);
                arcFrames[a] = c.Own(Sprite.Create(tex, new Rect(ox, 0, ArcSize, ArcSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect));
            }

            coreFrames = new Sprite[CoreSizes.Length];
            int x = 0;
            for (int f = 0; f < CoreSizes.Length; f++)
            {
                int s = CoreSizes[f];
                if (f < CoreSteps)
                {
                    // hotter as it grows: the heart and the light band eat into the gold, the star cross lengthens
                    float t = f / (float)(CoreSteps - 1);
                    PaintCore(px, w, x, coreY0, s, 0.10f + 0.14f * t, 0.32f + 0.16f * t, 0.60f + 0.10f * t, 0.50f + 0.30f * t);
                }
                else
                {
                    // the held breath: brightest, the white heart wide and the cross running to the tips
                    PaintCore(px, w, x, coreY0, s, 0.36f, 0.64f, 0.84f, 1.0f);
                }
                coreFrames[f] = c.Own(Sprite.Create(tex, new Rect(x, coreY0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect));
                x += s + 1;
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
        }

        /// <summary>
        /// A 4-point star-glow in hard bands. m is a superellipse "radius" (exponent StarP &lt; 1, so the sides are concave):
        /// flame white heart, gold light, gold, then gold dark dithered out (4x4 Bayer anchored to screen art pixels),
        /// with a 1 px flame-white / gold-light cross along the axes.
        /// </summary>
        static void PaintCore(Color32[] px, int w, int ox, int oy, int s, float heart, float light, float gold, float cross)
        {
            Color32 fw = UIKit.FlameWhite, gl = UIKit.GoldLight, hg = UIKit.HearthGold, gd = UIKit.GoldDark;
            int ctr = s / 2;
            float norm = ctr + 0.5f;
            // the sprite's top-left art pixel on screen, so the dither stays put while the core grows
            int leftPx = Mathf.RoundToInt((CoreX - s * UIKit.Px * 0.5f) / UIKit.Px);
            int topPx = Mathf.RoundToInt((CoreY - s * UIKit.Px * 0.5f) / UIKit.Px);
            for (int j = 0; j < s; j++)
            {
                for (int i = 0; i < s; i++)
                {
                    int dx = Mathf.Abs(i - ctr), dy = Mathf.Abs(j - ctr);
                    float m = Mathf.Pow(Mathf.Pow(dx, StarP) + Mathf.Pow(dy, StarP), 1f / StarP) / norm;
                    bool axis = dx == 0 || dy == 0;
                    Color32 col;
                    if (m < heart) col = fw;
                    else if (axis && m <= cross) col = m <= cross * 0.6f ? fw : gl;
                    else if (m < light) col = gl;
                    else if (m < gold) col = hg;
                    else if (m < 1f)
                    {
                        int sx = leftPx + i, sy = topPx + (s - 1 - j); // texture rows run bottom-up, screen rows top-down
                        if (UIKit.Bayer(sx, sy) <= (m - gold) / (1f - gold)) continue;
                        col = gd;
                    }
                    else continue;
                    px[(oy + j) * w + ox + i] = col;
                }
            }
        }

        /// <summary>A jagged 1 px bolt from near the centre pixel outward, mostly towards the star's concave diagonals
        /// (the axes are covered by the core's cross), with an optional gold fork. Drawn in screen space (y down).</summary>
        static void PaintArc(Color32[] px, int w, int ox, int oy, System.Random rng, int a)
        {
            Color32 fw = UIKit.FlameWhite, gl = UIKit.GoldLight, hg = UIKit.HearthGold;
            int ctr = ArcSize / 2;
            float deg = a < 4 ? 45f + 90f * a + Range(rng, -24f, 24f) : 45f + 90f * rng.Next(4) + Range(rng, -38f, 38f);
            float ang = deg * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            var perp = new Vector2(-dir.y, dir.x);
            int segs = 4 + rng.Next(2);
            float r0 = 4f, r1 = Range(rng, 17f, 22f);
            var vx = new int[segs + 1];
            var vy = new int[segs + 1];
            for (int k = 0; k <= segs; k++)
            {
                float r = Mathf.Lerp(r0, r1, k / (float)segs);
                float jit = k == 0 ? 0f : Range(rng, -2.6f, 2.6f) * (k == segs ? 0.5f : 1f);
                Vector2 p = new Vector2(ctr, ctr) + dir * r + perp * jit;
                vx[k] = Mathf.Clamp(Mathf.RoundToInt(p.x), 0, ArcSize - 1);
                vy[k] = Mathf.Clamp(Mathf.RoundToInt(p.y), 0, ArcSize - 1);
            }

            if (rng.NextDouble() < 0.6)
            {
                float fa = ang + (rng.Next(2) == 0 ? -1f : 1f) * Range(rng, 0.5f, 0.85f);
                float fl = Range(rng, 4f, 7f);
                int ex = Mathf.Clamp(Mathf.RoundToInt(vx[2] + Mathf.Cos(fa) * fl), 0, ArcSize - 1);
                int ey = Mathf.Clamp(Mathf.RoundToInt(vy[2] + Mathf.Sin(fa) * fl), 0, ArcSize - 1);
                Line(px, w, ox, oy, vx[2], vy[2], ex, ey, hg);
            }
            for (int k = 0; k < segs; k++) Line(px, w, ox, oy, vx[k], vy[k], vx[k + 1], vy[k + 1], gl);
            Put(px, w, ox, oy, vx[1], vy[1], fw);       // a hot kink
            Put(px, w, ox, oy, vx[segs], vy[segs], fw); // and a hot tip
        }

        /// <summary>8-connected Bresenham: a line exactly 1 art pixel wide.</summary>
        static void Line(Color32[] px, int w, int ox, int oy, int x0, int y0, int x1, int y1, Color32 col)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            for (int guard = 0; guard < 256; guard++)
            {
                Put(px, w, ox, oy, x0, y0, col);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        /// <summary>Writes an arc-cell pixel given in screen orientation (y down).</summary>
        static void Put(Color32[] px, int w, int ox, int oy, int x, int y, Color32 col)
        {
            if (x < 0 || y < 0 || x >= ArcSize || y >= ArcSize) return;
            px[(oy + (ArcSize - 1 - y)) * w + ox + x] = col;
        }

        /// <summary>Which arcs show on each 1/12 s crackle step: 2 or 3 distinct ones out of 6.</summary>
        void BakeCrackle(System.Random rng)
        {
            crackleCount = new int[CrackleSlots];
            crackleIdx = new int[CrackleSlots * MaxArcsShown];
            var pool = new int[ArcCount];
            for (int k = 0; k < ArcCount; k++) pool[k] = k;
            for (int s = 0; s < CrackleSlots; s++)
            {
                for (int k = 0; k < MaxArcsShown; k++)
                {
                    int r = k + rng.Next(ArcCount - k);
                    int tmp = pool[k]; pool[k] = pool[r]; pool[r] = tmp;
                    crackleIdx[s * MaxArcsShown + k] = pool[k];
                }
                crackleCount[s] = 2 + rng.Next(2);
            }
        }

        /// <summary>Each pooled mote flies a baked sequence of flights: staggered starts over the first half of Charge
        /// and ever shorter flights, so the stream thickens and quickens towards HitStop.</summary>
        void BakeMotes(System.Random rng)
        {
            headPx = new int[MoteCount];
            flights = new int[MoteCount];
            cursor = new int[MoteCount];
            fStart = new float[MoteCount * MaxFlights];
            fDur = new float[MoteCount * MaxFlights];
            fAng = new float[MoteCount * MaxFlights];
            fRad = new float[MoteCount * MaxFlights];
            float span = EvoBeat.HitStop - EvoBeat.Charge;
            for (int i = 0; i < MoteCount; i++)
            {
                headPx[i] = i % 3 == 0 ? 2 : 1;
                bool teal = (i & 1) == 1;
                float t = EvoBeat.Charge + span * 0.5f * (i + (float)rng.NextDouble() * 0.8f) / MoteCount;
                int n = 0;
                while (n < MaxFlights && t < EvoBeat.HitStop)
                {
                    float p = Mathf.Clamp01((t - EvoBeat.Charge) / span);
                    float dur = Mathf.Lerp(0.52f, 0.24f, p) * (0.85f + 0.3f * (float)rng.NextDouble());
                    int f = i * MaxFlights + n;
                    fStart[f] = t;
                    fDur[f] = dur;
                    fAng[f] = (teal ? 0f : Mathf.PI) + Range(rng, -1.15f, 1.15f); // passive right, weapon left
                    fRad[f] = Range(rng, SpawnRMin, SpawnRMax);
                    n++;
                    t += dur + (float)rng.NextDouble() * 0.05f;
                }
                flights[i] = n;
            }
        }

        static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        // ------------------------------------------------------------------ tick

        public override void Tick(EvoContext c)
        {
            if (head == null || core == null) return;
            if (c.Skipped || c.T < EvoBeat.Charge || c.T >= EvoBeat.Impact) { HideAll(); return; }
            hidden = false;
            float te = Mathf.Min(c.T, EvoBeat.HitStop); // the held breath: motes and crackle freeze
            TickCore(c);
            TickMotes(c, te);
            TickCrackle(c, te);
        }

        void TickCore(EvoContext c)
        {
            int frame;
            if (c.T >= EvoBeat.HitStop) frame = CoreSteps;
            else
            {
                float tq = Mathf.Floor(c.T * StepFps) / StepFps;
                float p = Mathf.Clamp01((tq - EvoBeat.Charge) / (EvoBeat.HitStop - EvoBeat.Charge));
                frame = Mathf.Min(CoreSteps - 1, Mathf.FloorToInt(Mathf.Pow(p, 1.35f) * CoreSteps));
            }
            if (frame != coreShown)
            {
                coreShown = frame;
                core.sprite = coreFrames[frame];
                float s = CoreSizes[frame] * UIKit.Px;
                coreRt.sizeDelta = new Vector2(s, s); // centre is fixed (CoreX, CoreY); odd sizes keep the edges on the grid
            }
            SetOn(core, ref coreOn, true);
        }

        void TickMotes(EvoContext c, float te)
        {
            float tm = c.ReduceFlashing ? EvoBeat.Charge + (te - EvoBeat.Charge) * ReducedPace : te;
            for (int i = 0; i < MoteCount; i++)
            {
                int baseF = i * MaxFlights;
                int k = cursor[i];
                while (k < flights[i] && tm >= fStart[baseF + k] + fDur[baseF + k]) k++;
                cursor[i] = k;
                if (k >= flights[i] || tm < fStart[baseF + k])
                {
                    SetOn(head[i], ref headOn[i], false);
                    SetOn(trail[i], ref trailOn[i], false);
                    continue;
                }

                int f = baseF + k;
                bool teal = (i & 1) == 1;
                float u = (tm - fStart[f]) / fDur[f];
                Vector2 pos = MotePos(f, u);
                Vector2 hp = SnapPx(pos, headPx[i]);
                headRt[i].anchoredPosition = new Vector2(hp.x, -hp.y);
                head[i].color = HeadColor(teal, u);
                SetOn(head[i], ref headOn[i], true);

                // the streak: 1-2 px along the dominant axis of where the mote was 1/24 s ago, butted to the head
                Vector2 back = MotePos(f, Mathf.Max(0f, u - (1f / 24f) / fDur[f])) - pos;
                float ax = Mathf.Abs(back.x), ay = Mathf.Abs(back.y);
                float len = Mathf.Max(ax, ay);
                int n = len < 3f ? 0 : (len < 7f ? 1 : 2);
                if (n == 0 || u < 0.18f)
                {
                    SetOn(trail[i], ref trailOn[i], false);
                    continue;
                }
                bool horiz = ax >= ay;
                float sgn = horiz ? Mathf.Sign(back.x) : Mathf.Sign(back.y);
                float along = sgn * (headPx[i] * UIKit.Px * 0.5f + n * UIKit.Px * 0.5f);
                float across = headPx[i] == 2 ? -UIKit.Px * 0.5f : 0f; // a 1 px streak on one row of a 2 px mote
                float tl = n * UIKit.Px;
                RectTransform tr = trailRt[i];
                if (horiz)
                {
                    tr.anchoredPosition = new Vector2(hp.x + along, -(hp.y + across));
                    tr.sizeDelta = new Vector2(tl, UIKit.Px);
                }
                else
                {
                    tr.anchoredPosition = new Vector2(hp.x + across, -(hp.y + along));
                    tr.sizeDelta = new Vector2(UIKit.Px, tl);
                }
                trail[i].color = TrailColor(teal, u);
                SetOn(trail[i], ref trailOn[i], true);
            }
        }

        void TickCrackle(EvoContext c, float te)
        {
            int count = 0, slot = 0;
            if (!c.ReduceFlashing && te >= CrackleFrom)
            {
                int step = Mathf.FloorToInt(te * StepFps) - Mathf.FloorToInt(CrackleFrom * StepFps);
                slot = ((step % CrackleSlots) + CrackleSlots) % CrackleSlots;
                count = crackleCount[slot];
            }
            for (int k = 0; k < MaxArcsShown; k++)
            {
                if (k < count)
                {
                    int idx = crackleIdx[slot * MaxArcsShown + k];
                    if (arcShown[k] != idx) { arcShown[k] = idx; arcs[k].sprite = arcFrames[idx]; }
                    SetOn(arcs[k], ref arcOn[k], true);
                }
                else SetOn(arcs[k], ref arcOn[k], false);
            }
        }

        /// <summary>Spiral in: radius and sweep both ease in (u squared), so the motes accelerate into the core.</summary>
        Vector2 MotePos(int f, float u)
        {
            float e = u * u;
            float r = Mathf.Lerp(fRad[f], EndR, e);
            float a = fAng[f] + Swirl * e;
            return new Vector2(CoreX + Mathf.Cos(a) * r, CoreY + Mathf.Sin(a) * r);
        }

        /// <summary>Centre of an n-art-pixel square nearest p, with its edges on the 4-unit grid.</summary>
        static Vector2 SnapPx(Vector2 p, int n)
        {
            float half = n * UIKit.Px * 0.5f;
            return new Vector2(
                Mathf.Floor((p.x - half) / UIKit.Px + 0.5f) * UIKit.Px + half,
                Mathf.Floor((p.y - half) / UIKit.Px + 0.5f) * UIKit.Px + half);
        }

        // stepped ramps, no alpha fades: they arrive dim, burn in their own colour, then go white-hot at the core
        static Color HeadColor(bool teal, float u)
        {
            if (teal) return u < 0.18f ? UIKit.WitchTeal : u < 0.8f ? UIKit.TealLight : UIKit.FlameWhite;
            return u < 0.18f ? UIKit.GoldDark : u < 0.62f ? UIKit.HearthGold : u < 0.86f ? UIKit.GoldLight : UIKit.FlameWhite;
        }

        static Color TrailColor(bool teal, float u)
        {
            if (teal) return u < 0.8f ? UIKit.WitchTeal : UIKit.TealLight;
            return u < 0.62f ? UIKit.GoldDark : u < 0.86f ? UIKit.HearthGold : UIKit.GoldLight;
        }

        static void SetOn(Image img, ref bool flag, bool on)
        {
            if (flag == on) return;
            flag = on;
            img.enabled = on;
        }

        void HideAll()
        {
            if (hidden) return;
            hidden = true;
            SetOn(core, ref coreOn, false);
            for (int k = 0; k < MaxArcsShown; k++) SetOn(arcs[k], ref arcOn[k], false);
            for (int i = 0; i < MoteCount; i++)
            {
                SetOn(head[i], ref headOn[i], false);
                SetOn(trail[i], ref trailOn[i], false);
            }
        }

        public override void SkipToSettle(EvoContext c)
        {
            if (head == null || core == null) return;
            HideAll();
        }

        public override void Close(EvoContext c) { }
    }
}
