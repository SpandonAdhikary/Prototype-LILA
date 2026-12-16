using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Evolution reveal, Back layer: the forged sigil under the plates.
    /// Two concentric 1 px rings, chamfered keystones at top and bottom (each with a rivet and a tooth pointing at the forge),
    /// chamfered medallions left and right holding the ingredient silhouettes (weapon gold, passive teal), gauge ticks,
    /// diagonal braces with rivets. One 180 x 180 art-px texture shown at x4, recoloured on 12 fps steps only while its look
    /// changes (trace, charge, impact cool-down, settle fade). The settled orbit is five 1 px Images moved on 12 fps steps,
    /// so the idle costs no uploads.
    /// - Present: traces itself clockwise from the top; a flame-white pen head, the newest arc gold light, the one before gold.
    /// - Charge: lines step gold dark -> gold; silhouettes pulse brighter, faster as it builds; a gold streak (from the weapon)
    ///   and a teal streak (from the passive) chase round the rings, accelerating and lengthening. HitStop holds the peak.
    /// - Impact: one frame of gold light, then cools in steps to gold dark at alpha 0.5.
    /// - Settle: silhouettes fade to 0.35; a short bright segment orbits the outer ring.
    /// </summary>
    public sealed class EvoSigil : EvoLayer
    {
        const int N = 180;                   // texture size, art px
        const float Half = N * 0.5f;         // the ring centre (a pixel corner, so the sigil is exactly symmetric)
        const float RO = 84f, RI = 70f;      // ring radii, art px (outer 336 units)
        const int RM = 77;                   // the medallions sit midway between the rings
        const int IconSize = 16;
        const float Step = 1f / 12f;
        const float TwoPi = Mathf.PI * 2f;
        const float PenPx = 3f;              // the white-hot pen head, art px of arc
        const float OrbitPeriod = 8f;        // seconds per lap of the settled orbit
        const float SettleFade = 0.5f;       // silhouettes fade to 0.35 over this, after Settle

        const byte KLine = 1, KStud = 2, KFrom = 3, KPassive = 4;
        const int SegHidden = 0, SegTrace = 1, SegCharge = 2, SegHold = 3, SegFlare = 4, SegCooled = 5, SegFade = 6, SegSettled = 7;

        static readonly Color[] OrbitColors =
        {
            UIKit.GoldLight, UIKit.HearthGold, UIKit.HearthGold, UIKit.WithAlpha(UIKit.GoldDark, 0.85f), UIKit.WithAlpha(UIKit.GoldDark, 0.6f)
        };

        Texture2D tex;
        Image img;
        Color32[] buf;
        int[] pIdx;        // the drawn pixels only (compact), with their angle (turns, clockwise from the top), radius and kind
        float[] pAng, pRad;
        byte[] pKind;
        int[] orbit;       // outer ring pixels, sorted clockwise
        Image[] orbiter;
        Vector2 origin;    // the texture's top-left corner, reference units
        int lastKey = int.MinValue;
        int orbitStep = -1;
        bool orbitOn;

        public override void Build(EvoContext c)
        {
            var mask = new byte[N * N];
            var outer = new bool[N * N];
            Ring(mask, outer, RO);
            Ring(mask, null, RI);

            // gauge: short ticks hanging off the outer ring and lone dots inside the inner ring every 15 degrees,
            // full braces with a rivet on the diagonals; the cardinals belong to the keystones and medallions
            for (int deg = 15; deg < 360; deg += 15)
            {
                if (deg % 90 == 0) continue;
                float th = deg * Mathf.Deg2Rad;
                if (deg % 45 == 0)
                {
                    Spoke(mask, th, RI, RO, KLine);
                    Diamond(mask, th, RM);
                }
                else
                {
                    Spoke(mask, th, RO - 3f, RO, KLine);
                    Dot(mask, th, RI - 4f, KLine);
                }
            }

            // keystones, top and bottom (mirrored about the centre corner)
            const int kx0 = N / 2 - 6, kx1 = N / 2 + 5, ky0 = N / 2 + 65, ky1 = N / 2 + 87;
            Box(mask, kx0, ky0, kx1, ky1, 3);
            Box(mask, kx0, N - 1 - ky1, kx1, N - 1 - ky0, 3);
            const int rivetY = (ky0 + ky1) / 2;
            Rivet(mask, N / 2 - 1, rivetY);
            Rivet(mask, N / 2 - 1, N - 2 - rivetY);
            for (int d = 1; d <= 2; d++)
            {
                Set(mask, N / 2 - 1, ky0 - d, KLine); Set(mask, N / 2, ky0 - d, KLine);
                Set(mask, N / 2 - 1, N - 1 - (ky0 - d), KLine); Set(mask, N / 2, N - 1 - (ky0 - d), KLine);
            }

            // medallions, left and right, then the silhouettes inside them
            const int my0 = N / 2 - 11, my1 = N / 2 + 10, lx0 = N / 2 - RM - 11, lx1 = N / 2 - RM + 10;
            Box(mask, lx0, my0, lx1, my1, 4);
            Box(mask, N - 1 - lx1, my0, N - 1 - lx0, my1, 4);
            if (c.From != null) Silhouette(mask, c.From.id, N / 2 - RM - IconSize / 2, N / 2 - IconSize / 2, KFrom);
            if (c.Passive != null) Silhouette(mask, c.Passive.id, N / 2 + RM - IconSize / 2, N / 2 - IconSize / 2, KPassive);

            // compact the drawn pixels with their polar coordinates; collect the outer ring for the orbit
            int n = 0;
            for (int i = 0; i < mask.Length; i++) if (mask[i] != 0) n++;
            pIdx = new int[n]; pAng = new float[n]; pRad = new float[n]; pKind = new byte[n];
            var ringIdx = new List<int>();
            var ringAng = new List<float>();
            int o = 0;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int i = y * N + x;
                    if (mask[i] == 0) continue;
                    float u = x + 0.5f - Half, v = y + 0.5f - Half;
                    float a = Mathf.Atan2(u, v) / TwoPi;
                    if (a < 0f) a += 1f;
                    pIdx[o] = i; pAng[o] = a; pRad[o] = Mathf.Max(4f, Mathf.Sqrt(u * u + v * v)); pKind[o] = mask[i];
                    o++;
                    if (outer[i] && mask[i] == KLine) { ringIdx.Add(i); ringAng.Add(a); }
                }
            orbit = ringIdx.ToArray();
            float[] keys = ringAng.ToArray();
            System.Array.Sort(keys, orbit);

            tex = c.Own(EvoContext.NewTexture(N, N, "EvoSigil"));
            buf = new Color32[N * N];
            Sprite sprite = c.Own(EvoContext.NewSprite(tex));
            img = EvoContext.NewImage(c.Back, "Sigil", sprite, Color.white);
            Vector2 ctr = EvoContext.Center;
            UIKit.Place(img.rectTransform, ctr.x, ctr.y, N * UIKit.Px, N * UIKit.Px);
            img.enabled = false;
            origin = new Vector2(ctr.x - Half * UIKit.Px, ctr.y - Half * UIKit.Px);

            orbiter = new Image[OrbitColors.Length];
            for (int j = 0; j < orbiter.Length; j++)
            {
                orbiter[j] = EvoContext.NewImage(c.Back, "SigilOrbit" + j, null, OrbitColors[j]);
                UIKit.Place(orbiter[j].rectTransform, ctr.x, ctr.y, UIKit.Px, UIKit.Px);
                orbiter[j].enabled = false;
            }
        }

        public override void Tick(EvoContext c)
        {
            if (tex == null || img == null) return;
            int seg = SegOf(c, out int s);
            int key = seg * 1000 + s;
            if (key != lastKey) { lastKey = key; Render(c, seg, s); }
            UpdateOrbit(c);
        }

        public override void SkipToSettle(EvoContext c)
        {
            lastKey = int.MinValue;
            orbitStep = -1;
            Tick(c);
        }

        // ---------------------------------------------------------------- state = f(T), on 12 fps steps

        static int Steps(float t) => Mathf.FloorToInt(t * 12f + 0.0001f);

        /// <summary>Which look the sigil has at c.T, and the 12 fps step within it (0 where the look is constant).</summary>
        static int SegOf(EvoContext c, out int s)
        {
            float t = c.T;
            s = 0;
            if (t < EvoBeat.Present) return SegHidden;
            if (t < EvoBeat.Charge) { s = Steps(t - EvoBeat.Present); return SegTrace; }
            if (t < EvoBeat.HitStop) { s = Steps(t - EvoBeat.Charge); return SegCharge; }
            if (t < EvoBeat.Impact) return SegHold;
            if (t < EvoBeat.Settle)
            {
                s = Steps(t - EvoBeat.Impact);
                if (s < 4) return SegFlare;
                s = 0;
                return SegCooled;
            }
            if (c.Skipped) return SegSettled;
            s = Steps(t - EvoBeat.Settle);
            if (s * Step < SettleFade) return SegFade;
            s = 0;
            return SegSettled;
        }

        void Render(EvoContext c, int seg, int s)
        {
            if (seg == SegHidden) { img.enabled = false; return; }
            img.enabled = true;
            bool rf = c.ReduceFlashing;

            Color line = UIKit.GoldDark, stud = UIKit.HearthGold, from = UIKit.HearthGold, pass = UIKit.WitchTeal;
            float aL = 1f, aS = 0.85f;
            float dTurn = Step / (EvoBeat.Charge - EvoBeat.Present);
            bool pen = false, run = false;
            float p = 1f, head = 0f, len = 0f;

            switch (seg)
            {
                case SegTrace:
                    pen = true;
                    p = Mathf.Clamp01((s + 1) * dTurn);
                    break;
                case SegCharge:
                case SegHold:
                {
                    float kStep = Step / (EvoBeat.HitStop - EvoBeat.Charge);
                    float k = seg == SegHold ? 1f : Mathf.Clamp01((s + 1) * kStep);
                    line = k < 0.4f ? UIKit.GoldDark : UIKit.HearthGold;
                    stud = k < 0.4f ? UIKit.HearthGold : UIKit.GoldLight;
                    aS = 1f;
                    bool bright;
                    if (seg == SegHold) bright = true;
                    else if (rf) bright = k >= 0.5f;
                    else
                    {
                        int period = k < 0.4f ? 4 : (k < 0.75f ? 3 : 2);
                        bright = s % period == period - 1;
                    }
                    if (bright) { from = UIKit.GoldLight; pass = UIKit.TealLight; }
                    run = true;
                    head = EvoContext.EaseIn(k);
                    len = Mathf.Max(head - EvoContext.EaseIn(k - kStep), 0.015f);
                    break;
                }
                default:
                {
                    int cs = seg == SegFlare ? s : 4;
                    if (cs == 0 && rf) cs = 1;
                    if (cs == 0) { line = UIKit.GoldLight; stud = UIKit.GoldLight; from = UIKit.GoldLight; pass = UIKit.TealLight; aS = 1f; }
                    else if (cs == 1) { line = UIKit.HearthGold; stud = UIKit.GoldLight; aL = 0.85f; aS = 0.85f; }
                    else if (cs == 2) { line = UIKit.HearthGold; aL = 0.7f; aS = 0.8f; }
                    else if (cs == 3) { aL = 0.6f; aS = 0.75f; }
                    else { aL = 0.5f; aS = 0.7f; }
                    if (seg == SegFade) aS = Mathf.Lerp(0.7f, 0.35f, Mathf.Clamp01((s + 1) * Step / SettleFade));
                    else if (seg == SegSettled) aS = 0.35f;
                    break;
                }
            }

            Color32 cLine = Tint(line, aL), cStud = Tint(stud, aL), cFrom = Tint(from, aS), cPass = Tint(pass, aS);
            Color32 hotW = Tint(UIKit.FlameWhite, 1f), hotL = Tint(UIKit.GoldLight, 1f), hotG = Tint(UIKit.HearthGold, 1f);
            Color32 tealL = Tint(UIKit.TealLight, 1f), tealM = Tint(UIKit.WitchTeal, 1f);

            System.Array.Clear(buf, 0, buf.Length);
            for (int i = 0; i < pIdx.Length; i++)
            {
                byte k = pKind[i];
                float a = pAng[i];
                if (pen && a > p) continue; // not traced yet
                bool sil = k >= KFrom;
                Color32 col = k == KLine ? cLine : k == KStud ? cStud : k == KFrom ? cFrom : cPass;
                if (pen)
                {
                    float behind = p - a;
                    if (behind * TwoPi * pRad[i] < PenPx) col = hotW;
                    else if (behind < dTurn) col = k == KPassive ? tealL : hotL;
                    else if (!sil && behind < 2f * dTurn) col = hotG;
                }
                else if (run && !sil)
                {
                    float b1 = Frac(0.75f + head - a), b2 = Frac(0.25f + head - a);
                    if (b1 < len) col = b1 * TwoPi * pRad[i] < PenPx ? hotW : (b1 < len * 0.5f ? hotL : hotG);
                    else if (b2 < len) col = b2 * TwoPi * pRad[i] < PenPx ? hotW : (b2 < len * 0.5f ? tealL : tealM);
                }
                buf[pIdx[i]] = col;
            }
            tex.SetPixels32(buf);
            tex.Apply(false);
        }

        void UpdateOrbit(EvoContext c)
        {
            if (orbiter == null) return;
            bool on = c.T >= EvoBeat.Settle && orbit != null && orbit.Length > 0;
            if (!on)
            {
                if (orbitOn) { orbitOn = false; for (int j = 0; j < orbiter.Length; j++) orbiter[j].enabled = false; }
                return;
            }
            int step = Steps(c.T - EvoBeat.Settle);
            if (orbitOn && step == orbitStep) return;
            if (!orbitOn) { orbitOn = true; for (int j = 0; j < orbiter.Length; j++) orbiter[j].enabled = true; }
            orbitStep = step;

            int n = orbit.Length;
            int headIdx = Mathf.FloorToInt(Frac(step * Step / OrbitPeriod) * n) % n;
            for (int j = 0; j < orbiter.Length; j++)
            {
                int idx = orbit[((headIdx - j) % n + n) % n];
                float x = origin.x + (idx % N + 0.5f) * UIKit.Px;
                float y = origin.y + (N - 1 - idx / N + 0.5f) * UIKit.Px;
                UIKit.Place(orbiter[j].rectTransform, x, y, UIKit.Px, UIKit.Px);
            }
        }

        // ---------------------------------------------------------------- baking

        static float Frac(float x) => x - Mathf.Floor(x);

        static Color32 Tint(Color col, float a)
        {
            Color32 c32 = col;
            c32.a = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
            return c32;
        }

        static void Set(byte[] mask, int x, int y, byte k)
        {
            if (x < 0 || y < 0 || x >= N || y >= N) return;
            mask[y * N + x] = k;
        }

        /// <summary>A clean 1 px ring about the centre corner: one pixel per column (top and bottom octants)
        /// and per row (side octants), mirrored four ways so it is exactly symmetric.</summary>
        static void Ring(byte[] mask, bool[] mark, float r)
        {
            for (int i = 0; i < N / 2; i++)
            {
                float u = i + 0.5f;
                int j = Mathf.FloorToInt(Mathf.Sqrt(Mathf.Max(0f, r * r - u * u)));
                if (j < i) break;
                Quad(mask, mark, i, j);
                Quad(mask, mark, j, i);
            }
        }

        static void Quad(byte[] mask, bool[] mark, int i, int j)
        {
            Plot(mask, mark, N / 2 + i, N / 2 + j);
            Plot(mask, mark, N / 2 - 1 - i, N / 2 + j);
            Plot(mask, mark, N / 2 + i, N / 2 - 1 - j);
            Plot(mask, mark, N / 2 - 1 - i, N / 2 - 1 - j);
        }

        static void Plot(byte[] mask, bool[] mark, int x, int y)
        {
            if (x < 0 || y < 0 || x >= N || y >= N) return;
            mask[y * N + x] = KLine;
            if (mark != null) mark[y * N + x] = true;
        }

        /// <summary>A pixel at radius r, angle th (radians, clockwise from the top; texture y is up).</summary>
        static void Dot(byte[] mask, float th, float r, byte k) =>
            Set(mask, Mathf.FloorToInt(Half + r * Mathf.Sin(th)), Mathf.FloorToInt(Half + r * Mathf.Cos(th)), k);

        static void Spoke(byte[] mask, float th, float r0, float r1, byte k)
        {
            for (float r = r0; r <= r1 + 0.001f; r += 0.4f) Dot(mask, th, r, k);
        }

        static void Diamond(byte[] mask, float th, float r)
        {
            int x = Mathf.FloorToInt(Half + r * Mathf.Sin(th)), y = Mathf.FloorToInt(Half + r * Mathf.Cos(th));
            Set(mask, x, y, KStud); Set(mask, x - 1, y, KStud); Set(mask, x + 1, y, KStud); Set(mask, x, y - 1, KStud); Set(mask, x, y + 1, KStud);
        }

        static void Rivet(byte[] mask, int x, int y)
        {
            Set(mask, x, y, KStud); Set(mask, x + 1, y, KStud); Set(mask, x, y + 1, KStud); Set(mask, x + 1, y + 1, KStud);
        }

        /// <summary>A chamfered 1 px frame over [x0..x1] x [y0..y1]; whatever was inside (ring lines) is cleared.</summary>
        static void Box(byte[] mask, int x0, int y0, int x1, int y1, int ch)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int ex = Mathf.Min(x - x0, x1 - x), ey = Mathf.Min(y - y0, y1 - y);
                    if (ex + ey < ch) continue; // the cut corner
                    bool edge = ex == 0 || ey == 0 || ex + ey == ch;
                    Set(mask, x, y, edge ? KLine : (byte)0);
                }
        }

        /// <summary>A flat 16 x 16 silhouette of an item icon at (x0, y0), texture coordinates. Reads a copy of the
        /// shared icon texture's pixels; never writes into it.</summary>
        static void Silhouette(byte[] mask, string id, int x0, int y0, byte k)
        {
            if (string.IsNullOrEmpty(id)) return;
            try
            {
                Sprite s = ItemIcons.Big(id);
                if (s == null) return;
                Texture2D src = s.texture;
                if (src == null || !src.isReadable) return;
                Rect r = s.textureRect;
                int rx = Mathf.RoundToInt(r.x), ry = Mathf.RoundToInt(r.y);
                int rw = Mathf.Max(1, Mathf.RoundToInt(r.width)), rh = Mathf.Max(1, Mathf.RoundToInt(r.height));
                Color32[] px = src.GetPixels32();
                int sw = src.width;
                for (int j = 0; j < IconSize; j++)
                    for (int i = 0; i < IconSize; i++)
                    {
                        int si = (ry + j * rh / IconSize) * sw + rx + i * rw / IconSize;
                        if (si < 0 || si >= px.Length) continue;
                        if (px[si].a > 127) Set(mask, x0 + i, y0 + j, k);
                    }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"EvoSigil: no silhouette for '{id}': {e.Message}");
            }
        }
    }
}
