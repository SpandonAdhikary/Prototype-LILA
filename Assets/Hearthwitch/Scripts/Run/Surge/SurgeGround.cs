using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The ground breaks under her (design/art/surge/surge-direction.md, SurgeGround row). Top-down 3/4 view, so every
    /// ground shape is a 2:1 ellipse. Six jagged radial trunks with branches (random walks, 2 px at the trunk, 1 px at the
    /// tips) with a dark IronChar core and a 1 px lit lip on the lower, camera-facing edge. Every crack pixel gets a
    /// growth stage once in Build (1-6 from Gather to Tier3, 7-8 the extension at Release); one canvas texture is redrawn
    /// only when the visible stage or the palette step changes. From Tier2 the core glows teal (pulse by palette swap at
    /// 6 fps, held in the hit-stop); at Release 2 white-hot frames, a crater opens under her, then everything cools to
    /// IronChar over 2.5 s and fades out in 3 alpha steps by End. Dust puffs pop at new tips (a small renderer pool).
    /// Mini: nothing.
    /// </summary>
    public sealed class SurgeGround : SurgeLayer
    {
        // ---------- Tuning (art px; seconds on the surge clock) ----------
        const int W = 216, H = 112, Cx = W / 2, Cy = H / 2;   // canvas; (Cx, Cy) bottom-left corner = her feet
        const int Trunks = 6;
        const float TrunkMin = 55f, TrunkMax = 80f;            // half-extent on X: 110-160 px across, 55-80 deep (2:1)
        const float Extend = 1.3f;                             // the Release extension reaches 30 % further
        const float Jag = 0.45f, HeadingPull = 0.3f, BranchChance = 0.18f;
        const int GrowStages = 6;
        const float Frame = 1f / 12f;                          // one animation frame (twos)
        const float PulseFps = 6f;
        const float CoolTime = 1.8f;
        const float MinFade = 0.6f;
        const int CraterA = 30, CraterB = 15;                  // 60 x 30
        const int MaxLines = 48, Puffs = 20;

        // ---------- Pixel kinds (palette columns) ----------
        const byte KCore = 1, KCentre = 2, KJoint = 3, KLipBone = 4, KLipStone = 5;
        const byte KFloor = 6, KWallN = 7, KWallS = 8, KWallSLit = 9, KRim = 10, KOutline = 11;
        const byte KRubble = 12, KRubbleBone = 13, KGlow = 14, KGlowEdge = 15;
        const int Kinds = 16;

        // ---------- Palette steps (rows) ----------
        const int PDark = 0, PEnergyA = 1, PEnergyB = 2, PFlash = 3, PCool1 = 4, PCool2 = 5, PCool3 = 6;
        const int Pals = 7;

        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        // ---------- Baked data ----------
        byte[] crackStage, crackKind, craterKind;
        int[] lit;
        int litCount;
        Color32[] buf;
        Color32[] table;
        int[] tips;          // [stage * MaxLines + line] = pixel index of that line's tip at the end of that stage, or -1
        int lines;
        System.Random rng;

        Texture2D tex;
        SpriteRenderer canvas;
        int shownStage = -1, shownPal = -1;
        float shownAlpha = -1f;
        int lastStage;

        // dust puffs
        Sprite[] puffFrames;
        SpriteRenderer[] puffR;
        float[] puffAge;
        int[] puffFrame;
        int puffNext;

        bool built;

        public override void Build(SurgeContext ctx)
        {
            if (ctx.Mini) return;

            int n = W * H;
            crackStage = new byte[n];
            crackKind = new byte[n];
            craterKind = new byte[n];
            buf = new Color32[n];
            tips = new int[(GrowStages + 3) * MaxLines];
            for (int i = 0; i < tips.Length; i++) tips[i] = -1;
            rng = new System.Random(9173 + WitchSurge.PlayedThisRun * 7919);

            BakeCracks();
            BakeLips();
            BakeCrater();

            lit = new int[n];
            litCount = 0;
            for (int i = 0; i < n; i++)
                if (crackStage[i] != 0 || craterKind[i] != 0) lit[litCount++] = i;

            BuildPalette();

            tex = ctx.Canvas(W, H, "SurgeGround");
            // pivot on the top edge with the Pivot sort point: in the Y-sorted Ground order the cracks draw first,
            // so puffs, rings and dust of the same order land on top of them
            var sprite = ctx.SpriteOf(tex, new Vector2((float)Cx / W, 1f));
            canvas = ctx.Renderer("SurgeCracks", ctx.Anchor, sprite, SurgeOrder.Ground);
            canvas.spriteSortPoint = SpriteSortPoint.Pivot;
            canvas.transform.localPosition = new Vector3(0f, (H - Cy) * SurgeContext.Px, 0f);
            Redraw(0, PDark);
            shownStage = 0;
            shownPal = PDark;
            canvas.enabled = false;

            BuildPuffs(ctx);
            built = true;
        }

        public override void Tick(SurgeContext ctx)
        {
            if (!built) return;

            int stage = StageAt(ctx);
            int pal = PaletteAt(ctx);
            if (stage != shownStage || pal != shownPal)
            {
                Redraw(stage, pal);
                shownStage = stage;
                shownPal = pal;
                canvas.enabled = stage > 0;
            }

            float a = AlphaAt(ctx);
            if (a != shownAlpha)
            {
                shownAlpha = a;
                canvas.color = new Color(1f, 1f, 1f, a);
            }

            if (stage > lastStage)
            {
                // one pop per stage reached on its own (a skip lands quietly: Skip() raises lastStage)
                if (stage - lastStage == 1 || stage >= 7) PopPuffs(ctx, stage);
                lastStage = stage;
            }
            TickPuffs(ctx);
        }

        public override void Skip(SurgeContext ctx)
        {
            if (!built) return;
            // the clock jumped to HitStop: stage 6 with the Tier2+ glow follows from the clock; no burst of puffs
            if (lastStage < GrowStages) lastStage = GrowStages;
            for (int p = 0; p < Puffs; p++) HidePuff(p);
        }

        public override void End(SurgeContext ctx)
        {
            if (!built) return;
            for (int p = 0; p < Puffs; p++) HidePuff(p);
            if (canvas != null) canvas.enabled = false;
            built = false;
            canvas = null;
            tex = null;
            puffR = null;
        }

        // ---------- State from the clock ----------

        static int StageAt(SurgeContext ctx)
        {
            var B = ctx.B;
            float t = ctx.T;
            if (t >= B.Release + Frame) return GrowStages + 2;
            if (t >= B.Release) return GrowStages + 1;
            if (t < B.Gather) return 0;
            int s = 1 + Mathf.FloorToInt(ctx.Phase(B.Gather, B.Tier3) * (GrowStages - 1));
            return Mathf.Clamp(s, 1, GrowStages);
        }

        static int PaletteAt(SurgeContext ctx)
        {
            var B = ctx.B;
            float t = ctx.T;
            if (t >= B.Release)
            {
                float r = t - B.Release;
                if (r < 2f * Frame) return ctx.ReduceFlashing ? PCool1 : PFlash;
                r -= 2f * Frame;
                if (r >= CoolTime) return PDark;
                int k = Mathf.Clamp(Mathf.FloorToInt(r / CoolTime * 3f), 0, 2);
                return PCool1 + k;
            }
            if (t < B.Tier1) return PDark;
            if (t < B.Tier2) return PCool3;      // Tier 1: a dim teal glow wakes in the cracks
            float tp = Mathf.Min(t, B.HitStop); // hit-stop: the pulse holds
            return (Mathf.FloorToInt(tp * PulseFps) & 1) == 0 ? PEnergyA : PEnergyB;
        }

        static float AlphaAt(SurgeContext ctx)
        {
            var B = ctx.B;
            float coolEnd = B.Release + 2f * Frame + CoolTime;
            float fadeStart = Mathf.Min(coolEnd, B.End - MinFade);
            if (ctx.T < fadeStart) return 1f;
            int k = Mathf.Clamp(Mathf.FloorToInt(ctx.Phase(fadeStart, B.End) * 3f), 0, 3);
            return 1f - k / 3f;
        }

        // ---------- Redraw (only on a stage or palette change) ----------

        void Redraw(int stage, int pal)
        {
            int pb = pal * Kinds;
            bool crater = stage > GrowStages;
            for (int n = 0; n < litCount; n++)
            {
                int i = lit[n];
                int k = 0;
                if (crater && craterKind[i] != 0) k = craterKind[i];
                else
                {
                    int s = crackStage[i];
                    if (s != 0 && s <= stage) k = crackKind[i];
                }
                buf[i] = k == 0 ? Clear : table[pb + k];
            }
            tex.SetPixels32(buf);
            tex.Apply(false, false);
        }

        // ---------- Bake: cracks ----------

        float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static int PX(float ux) => Cx + Mathf.RoundToInt(ux);
        static int PY(float uy) => Cy + Mathf.RoundToInt(uy * 0.5f);   // 2:1 squash
        static bool In(int x, int y) => x >= 0 && x < W && y >= 0 && y < H;

        static byte StageOf(float ratio)
        {
            if (ratio > 1.15f) return (byte)(GrowStages + 2);
            if (ratio > 1f) return (byte)(GrowStages + 1);
            int s = 1 + Mathf.FloorToInt(ratio * GrowStages - 1e-4f);
            return (byte)Mathf.Clamp(s, 1, GrowStages);
        }

        void BakeCracks()
        {
            float spin = Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < Trunks; i++)
            {
                float ang = spin + i * Mathf.PI * 2f / Trunks + Range(-0.3f, 0.3f);
                float len = Range(TrunkMin, TrunkMax);
                Walk(0f, 0f, ang, 0f, len * Extend, len, 2, 0);
            }
            // the knot under her feet
            for (int y = Cy - 1; y <= Cy; y++)
                for (int x = Cx - 1; x <= Cx; x++) PlotCrack(x, y, 1, KJoint);
        }

        /// <summary>One jagged random-walk polyline (a trunk or a branch), in unsquashed px from the centre.</summary>
        void Walk(float ux, float uy, float ang, float startDist, float maxDist, float trunkLen, int w, int depth)
        {
            int line = lines < MaxLines ? lines++ : -1;
            float heading = ang;
            float d = 0f;
            int x0 = PX(ux), y0 = PY(uy);
            while (d < maxDist)
            {
                float step = Range(2f, 3f);
                if (d + step > maxDist) step = maxDist - d;
                if (step < 0.75f) break;
                ang += Range(-Jag, Jag);
                ang += (heading - ang) * HeadingPull;
                float nx = ux + Mathf.Cos(ang) * step, ny = uy + Mathf.Sin(ang) * step;
                d += step;
                byte stage = StageOf((startDist + d) / trunkLen);
                int width = w >= 2 && d < maxDist * 0.75f ? 2 : 1;
                int x1 = PX(nx), y1 = PY(ny);
                Line(x0, y0, x1, y1, width, stage);
                if (line >= 0 && In(x1, y1)) tips[stage * MaxLines + line] = y1 * W + x1;

                if (depth < 2 && lines < MaxLines && d > 4f && rng.NextDouble() < BranchChance)
                {
                    float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                    float bang = ang + side * Range(0.5f, 0.9f);
                    float room = trunkLen * Extend - (startDist + d);
                    float blen = Mathf.Min(maxDist * 0.5f * Range(0.6f, 1f), room);
                    PlotCrack(x1, y1, stage, KJoint);
                    if (blen > 3f) Walk(nx, ny, bang, startDist + d, blen, trunkLen, Mathf.Max(1, width - 1), depth + 1);
                }
                ux = nx; uy = ny; x0 = x1; y0 = y1;
            }
        }

        void Line(int x0, int y0, int x1, int y1, int w, byte stage)
        {
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            bool flat = dx >= -dy;
            while (true)
            {
                PlotCrack(x0, y0, stage, w >= 2 ? KCentre : KCore);
                if (w >= 2)
                {
                    // the second pixel goes up (or right), so the lit lip stays on the lower edge
                    if (flat) PlotCrack(x0, y0 + 1, stage, KCore);
                    else PlotCrack(x0 + 1, y0, stage, KCore);
                }
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        void PlotCrack(int x, int y, byte stage, byte kind)
        {
            if (!In(x, y)) return;
            int i = y * W + x;
            byte s = crackStage[i];
            if (s == 0 || stage < s) crackStage[i] = stage;
            if (kind > crackKind[i] || crackKind[i] >= KLipBone) crackKind[i] = kind;
        }

        /// <summary>A 1 px lit lip under every core pixel (the camera-facing edge), Bone on about half, Stone elsewhere.</summary>
        void BakeLips()
        {
            for (int y = 1; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    byte k = crackKind[i];
                    if (k == 0 || k >= KLipBone) continue;
                    int j = i - W;
                    byte kj = crackKind[j];
                    if (kj != 0 && kj < KLipBone) continue; // the pixel below is crack
                    byte s = crackStage[i];
                    if (kj == 0 || s < crackStage[j]) crackStage[j] = s;
                    crackKind[j] = (Hash(x, y - 1) & 1) == 0 ? KLipBone : KLipStone;
                }
        }

        static int Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)(h ^ (h >> 16));
            }
        }

        // ---------- Bake: crater (shown from Release) ----------

        void BakeCrater()
        {
            const float fa = 20f, fb = 9f, fdy = -2f;   // the floor ellipse, shifted south: the far wall reads deep
            const float ga = 9f, gb = 4.5f;             // the glowing centre
            for (int y = Cy - CraterB - 2; y <= Cy + CraterB + 2; y++)
                for (int x = Cx - CraterA - 2; x <= Cx + CraterA + 2; x++)
                {
                    if (!In(x, y)) continue;
                    float dx = x + 0.5f - Cx, dy = y + 0.5f - Cy;
                    int i = y * W + x;
                    if (InsideCrater(x, y))
                    {
                        float ef = (dx / fa) * (dx / fa) + ((dy - fdy) / fb) * ((dy - fdy) / fb);
                        if (ef <= 1f)
                        {
                            float eg = (dx / ga) * (dx / ga) + ((dy - fdy) / gb) * ((dy - fdy) / gb);
                            craterKind[i] = eg <= 1f ? KGlow
                                : eg <= 2.2f && SurgeContext.Bayer(x, y) < 8 ? KGlowEdge
                                : KFloor;
                        }
                        else if (dy > fdy + 1f) craterKind[i] = KWallN;
                        else if (dy > fdy - 1f) craterKind[i] = SurgeContext.Bayer(x, y) < 8 ? KWallN : KWallS; // the seam
                        else
                        {
                            float e = (dx / CraterA) * (dx / CraterA) + (dy / CraterB) * (dy / CraterB);
                            craterKind[i] = e > 0.78f ? KWallSLit : KWallS;
                        }
                    }
                    else if (InsideCrater(x - 1, y) || InsideCrater(x + 1, y) || InsideCrater(x, y - 1) || InsideCrater(x, y + 1))
                        craterKind[i] = dy > 1f ? KRim : KOutline;  // lit rim on the north outer edge, dark lip south
                }

            int rubble = 6 + rng.Next(5); // 6-10
            for (int r = 0; r < rubble; r++)
            {
                float th = Range(0f, Mathf.PI * 2f), k = Range(1.15f, 1.5f);
                int x = Cx + Mathf.FloorToInt(Mathf.Cos(th) * CraterA * k);
                int y = Cy + Mathf.FloorToInt(Mathf.Sin(th) * CraterB * k);
                if (!In(x, y)) continue;
                int i = y * W + x;
                if (craterKind[i] != 0) continue;
                craterKind[i] = rng.NextDouble() < 0.4 ? KRubbleBone : KRubble;
            }
        }

        static bool InsideCrater(int x, int y)
        {
            float dx = x + 0.5f - Cx, dy = y + 0.5f - Cy;
            return (dx / CraterA) * (dx / CraterA) + (dy / CraterB) * (dy / CraterB) <= 1f;
        }

        // ---------- Palette table ----------

        void BuildPalette()
        {
            table = new Color32[Pals * Kinds];
            var FW = SurgeContext.FlameWhite; var GL = SurgeContext.GoldLight; var G = SurgeContext.Gold; var GD = SurgeContext.GoldDark;
            var TL = SurgeContext.TealLight; var T = SurgeContext.Teal; var TD = SurgeContext.TealDark;
            var I = SurgeContext.Ink; var C = SurgeContext.IronChar; var S = SurgeContext.Stone; var Bo = SurgeContext.Bone;

            //        kind          Dark EnergyA EnergyB Flash Cool1 Cool2 Cool3
            Set(KCore,        C,  T,  TL, FW, TL, T,  TD);
            Set(KCentre,      C,  FW, FW, FW, FW, TL, T);
            Set(KJoint,       C,  G,  GL, GL, GL, G,  GD);
            Set(KLipBone,     Bo, Bo, Bo, GL, Bo, Bo, Bo);
            Set(KLipStone,    S,  S,  S,  GL, S,  S,  S);
            Set(KFloor,       C,  C,  C,  C,  C,  C,  C);
            Set(KWallN,       I,  I,  I,  I,  I,  I,  I);
            Set(KWallS,       S,  S,  S,  G,  S,  S,  S);
            Set(KWallSLit,    Bo, Bo, Bo, GL, Bo, Bo, Bo);
            Set(KRim,         Bo, Bo, Bo, GL, Bo, Bo, Bo);
            Set(KOutline,     C,  C,  C,  C,  C,  C,  C);
            Set(KRubble,      S,  S,  S,  S,  S,  S,  S);
            Set(KRubbleBone,  Bo, Bo, Bo, GL, Bo, Bo, Bo);
            Set(KGlow,        C,  T,  TL, FW, TL, T,  TD);
            Set(KGlowEdge,    C,  TD, T,  GL, T,  TD, C);
        }

        void Set(byte kind, Color32 dark, Color32 a, Color32 b, Color32 flash, Color32 c1, Color32 c2, Color32 c3)
        {
            table[PDark * Kinds + kind] = dark;
            table[PEnergyA * Kinds + kind] = a;
            table[PEnergyB * Kinds + kind] = b;
            table[PFlash * Kinds + kind] = flash;
            table[PCool1 * Kinds + kind] = c1;
            table[PCool2 * Kinds + kind] = c2;
            table[PCool3 * Kinds + kind] = c3;
        }

        // ---------- Dust puffs at new tips ----------

        void BuildPuffs(SurgeContext ctx)
        {
            var bo = SurgeContext.Bone; var st = SurgeContext.Stone;
            // 5 x 3, the tip sits under pixel (2, 0)
            puffFrames = new Sprite[3];
            var f = new Color32[15];
            f[0 * 5 + 2] = bo; f[1 * 5 + 2] = bo; f[0 * 5 + 1] = st;
            puffFrames[0] = ctx.Bake(5, 3, f, new Vector2(0.4f, 0f), "SurgeGroundPuff0");
            f = new Color32[15];
            f[1 * 5 + 1] = bo; f[1 * 5 + 3] = bo; f[2 * 5 + 2] = st;
            puffFrames[1] = ctx.Bake(5, 3, f, new Vector2(0.4f, 0f), "SurgeGroundPuff1");
            f = new Color32[15];
            f[2 * 5 + 0] = st; f[2 * 5 + 4] = st;
            puffFrames[2] = ctx.Bake(5, 3, f, new Vector2(0.4f, 0f), "SurgeGroundPuff2");

            puffR = new SpriteRenderer[Puffs];
            puffAge = new float[Puffs];
            puffFrame = new int[Puffs];
            for (int p = 0; p < Puffs; p++)
            {
                puffR[p] = ctx.Renderer("SurgeGroundPuff", ctx.Anchor, puffFrames[0], SurgeOrder.Ground);
                puffR[p].enabled = false;
                puffFrame[p] = -1;
            }
        }

        void PopPuffs(SurgeContext ctx, int stage)
        {
            int row = stage * MaxLines;
            for (int l = 0; l < lines; l++)
            {
                int i = tips[row + l];
                if (i < 0) continue;
                int x = i % W, y = i / W;
                int p = puffNext;
                puffNext = (puffNext + 1) % Puffs;
                var r = puffR[p];
                r.transform.localPosition = new Vector3((x - Cx) * SurgeContext.Px, (y - Cy) * SurgeContext.Px, 0f);
                r.sprite = puffFrames[0];
                r.enabled = true;
                puffAge[p] = 0f;
                puffFrame[p] = 0;
            }
        }

        void TickPuffs(SurgeContext ctx)
        {
            float dt = ctx.FxDt;
            for (int p = 0; p < Puffs; p++)
            {
                if (puffFrame[p] < 0) continue;
                puffAge[p] += dt;
                int fr = Mathf.FloorToInt(puffAge[p] / Frame);
                if (fr >= 3) { HidePuff(p); continue; }
                if (fr != puffFrame[p])
                {
                    puffFrame[p] = fr;
                    puffR[p].sprite = puffFrames[fr];
                }
            }
        }

        void HidePuff(int p)
        {
            puffFrame[p] = -1;
            if (puffR != null && puffR[p] != null) puffR[p].enabled = false;
        }
    }
}
