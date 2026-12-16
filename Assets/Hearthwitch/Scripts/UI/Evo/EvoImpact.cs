using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Evolution reveal layer: the impact frames (Top and Front). See EvoStage.cs for the contract and
    /// design/art/evolution/evolution-direction.md for the brief.
    /// - HitStop: one rendered frame of a thin flame-white glint across the core.
    /// - Impact: the ink cut (Top): ~2 frames of ink over everything except a flame-white stepped core and a long
    ///   thin 4-point star; then the core and ink vanish and the star lingers, stepping white, gold light, gold, gone,
    ///   its spikes retracting (baked frames, never scaled). This is the reveal's only bright flash: darkness is the flash.
    /// - Shockwaves (Front): a 7-frame baked ring at 12 fps (white lead, gold trail, accent late, breaking into dashes
    ///   then dots), a fainter, slower gold-dark depth ring, plus family twists (Moon: halo ring; Frost: saw-tooth rime).
    /// - Shake at Impact (8 art px decaying), skipped with ReduceFlashing (which also drops the cut and the glint).
    /// Everything is baked in Build or kept in static caches; Tick only swaps sprites and toggles objects.
    /// </summary>
    public sealed class EvoImpact : EvoLayer
    {
        // timing (seconds after EvoBeat.Impact unless stated)
        const float GlintAt = EvoBeat.HitStop + 0.5f * (EvoBeat.Impact - EvoBeat.HitStop);
        const float CutSeconds = 0.035f;   // ~2 frames at 60 fps; at least one rendered frame is always shown
        const float CutLimit = 0.12f;      // a hitch must never leave the screen ink later than this
        const float StarStep = 0.04f;      // 3 linger steps = 0.12 s
        const float RingFps = 12f, DepthFps = 8f;
        const float HaloDelay = 0.1f, DepthDelay = 0.15f;
        const float ShakeUnits = 32f, ShakeSeconds = 0.35f;

        // shapes (art pixels)
        const int StarPx = 175;            // x4 = 700 units tip to tip
        const float CoreR = 42f;           // core 85 px = 340 units across (well under 20 % of the screen)
        const int GlintW = 97, GlintH = 3;
        const float RingMax = 110f, DepthMax = 96f;
        const int RingFrames = 7, Dashes = 14, RimeTeeth = 28;

        static readonly int[] RingThick = { 3, 3, 2, 2, 1, 1, 1 };
        static readonly int[] DepthThick = { 2, 2, 2, 1, 1, 1, 1 };
        static readonly int[] RimeHeight = { 0, 2, 3, 3, 2, 2, 1 };
        static readonly float[] DashDuty = { 1f, 1f, 1f, 1f, 0.5f, 0.28f, 0f }; // 0 = lone 2 px dots

        // accent-independent bakes, shared across plays
        static Sprite[] starSprites;   // 0 = the cut (star + core), 1..3 = linger (white, gold light, gold)
        static Sprite[] glintSprites;
        static Sprite[] depthSprites;  // white, tinted gold dark

        Sprite[] ringSprites;          // per play (accent), owned by the context
        Image ink, star, glint, ring, halo, depth;
        bool off, glintDone, shook, cutDone;
        int cutFrames;

        public override void Build(EvoContext c)
        {
            if (c == null || c.Front == null || c.Top == null) { off = true; return; }
            BakeShared();

            string fam = c.From != null ? c.From.id : "";
            bool moon = fam == "moonlight_wisps";
            bool frost = fam == "frostdew_vial";
            ringSprites = BakeMainRing(c, frost);

            // Front, back to front: depth ring, main ring, halo
            Color depthTint = UIKit.GoldDark;
            depthTint.a = 0.55f;
            depth = Layer(c.Back, "ImpactDepthRing", depthSprites, depthTint);
            ring = Layer(c.Back, "ImpactRing", ringSprites, Color.white);
            if (moon) halo = Layer(c.Back, "ImpactHaloRing", ringSprites, Color.white);

            // Top, back to front: ink, star (+ core), glint. Ink overhangs so the shake never shows an edge.
            ink = EvoContext.NewImage(c.Top, "ImpactInkCut", null, UIKit.Ink);
            UIKit.Stretch(ink.rectTransform, -64f, -64f, -64f, -64f);
            star = Layer(c.Top, "ImpactStar", starSprites, Color.white);
            glint = Layer(c.Top, "ImpactGlint", glintSprites, Color.white);

            HideAll();
        }

        public override void Tick(EvoContext c)
        {
            if (off) return;
            if (c.Skipped || c.Closing) { HideAll(); off = true; return; }
            float t = c.T;
            const float impact = EvoBeat.Impact;

            // hit-stop glint: exactly one rendered frame
            bool glintOn = false;
            if (!glintDone && t >= GlintAt && t < impact) { glintDone = true; glintOn = false; /* cut: one bright rise per reveal (flash safety) */ }
            Show(glint, glintOn);

            // shake (owned here)
            if (!shook && t >= impact)
            {
                shook = true;
                if (!c.ReduceFlashing) c.Shake(ShakeUnits, ShakeSeconds);
            }

            // the ink cut: time-driven, but never fewer than one rendered frame
            bool cutOn = false;
            if (!cutDone && t >= impact)
            {
                float since = t - impact;
                if (!c.ReduceFlashing && since < CutLimit && (since < CutSeconds || cutFrames == 0)) { cutOn = true; cutFrames++; }
                else cutDone = true;
            }
            Show(ink, cutOn);

            // the star: the cut frame (with core), then 3 linger steps, then gone
            int sf = -1;
            if (cutOn) sf = 0;
            else if (cutFrames > 0)
            {
                int k = Mathf.FloorToInt((t - impact - CutSeconds) / StarStep);
                if (k < 0) k = 0;
                if (k < 3) sf = 1 + k;
            }
            SetFrame(star, starSprites, sf);

            // shockwaves
            Play(ring, ringSprites, t - impact, RingFps);
            Play(halo, ringSprites, t - impact - HaloDelay, RingFps);
            Play(depth, depthSprites, t - impact - DepthDelay, DepthFps);
        }

        public override void SkipToSettle(EvoContext c) { HideAll(); off = true; }

        public override void Close(EvoContext c) { HideAll(); off = true; }

        // ------------------------------------------------------------------ objects

        void HideAll()
        {
            Show(ink, false); Show(star, false); Show(glint, false);
            Show(ring, false); Show(halo, false); Show(depth, false);
        }

        static Image Layer(RectTransform parent, string name, Sprite[] frames, Color tint)
        {
            Sprite first = frames != null && frames.Length > 0 ? frames[0] : null;
            var img = EvoContext.NewImage(parent, name, first, tint);
            float w = UIKit.Px, h = UIKit.Px;
            if (first != null && first.texture != null) { w = first.texture.width * UIKit.Px; h = first.texture.height * UIKit.Px; }
            EvoContext.At(img.rectTransform, EvoContext.Center, w, h);
            return img;
        }

        static void Show(Image img, bool on)
        {
            if (img == null) return;
            var go = img.gameObject;
            if (go.activeSelf != on) go.SetActive(on);
        }

        static void Play(Image img, Sprite[] frames, float since, float fps)
        {
            if (img == null) return;
            SetFrame(img, frames, since < 0f ? -1 : Mathf.FloorToInt(since * fps));
        }

        /// <summary>Swaps to a baked frame (resizing the rect to the frame's baked size: never a scale), or hides on -1.</summary>
        static void SetFrame(Image img, Sprite[] frames, int i)
        {
            if (img == null) return;
            bool on = frames != null && i >= 0 && i < frames.Length && frames[i] != null;
            if (on && img.sprite != frames[i])
            {
                img.sprite = frames[i];
                var tex = frames[i].texture;
                if (tex != null) img.rectTransform.sizeDelta = new Vector2(tex.width * UIKit.Px, tex.height * UIKit.Px);
            }
            Show(img, on);
        }

        // ------------------------------------------------------------------ bakes

        static bool Alive(Sprite[] s)
        {
            if (s == null) return false;
            for (int i = 0; i < s.Length; i++) if (s[i] == null || s[i].texture == null) return false;
            return true;
        }

        static Sprite Keep(Texture2D tex)
        {
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var s = EvoContext.NewSprite(tex);
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        static Texture2D Upload(Color32[] px, int w, int h, string name)
        {
            var tex = EvoContext.NewTexture(w, h, name);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static void BakeShared()
        {
            Color32 w = UIKit.FlameWhite, gl = UIKit.GoldLight, g = UIKit.HearthGold, gd = UIKit.GoldDark;
            if (!Alive(starSprites))
            {
                starSprites = new[]
                {
                    Keep(BakeStar(1f, w, gl, g, true, true, "EvoImpactCut")),
                    Keep(BakeStar(1f, w, gl, g, true, false, "EvoImpactStar0")),
                    Keep(BakeStar(0.8f, gl, g, gd, true, false, "EvoImpactStar1")),
                    Keep(BakeStar(0.55f, g, gd, gd, false, false, "EvoImpactStar2")),
                };
            }
            if (!Alive(glintSprites)) glintSprites = new[] { Keep(BakeGlint(w, gl)) };
            if (!Alive(depthSprites))
            {
                var white = new Color32(255, 255, 255, 255);
                depthSprites = new Sprite[RingFrames];
                for (int i = 0; i < RingFrames; i++)
                    depthSprites[i] = Keep(BakeRing(RingRadius(DepthMax, i), DepthThick[i], white, white, DashDuty[i], i >= 4, 0, white, "EvoImpactDepth" + i));
            }
        }

        static Sprite[] BakeMainRing(EvoContext c, bool frost)
        {
            Color32 w = UIKit.FlameWhite, gl = UIKit.GoldLight, g = UIKit.HearthGold;
            Color32 al = c.AccentLight, a = c.Accent, ad = c.AccentDark;
            var lead = new[] { w, w, gl, gl, a, a, ad };
            var trail = new[] { gl, gl, g, g, a, a, ad };
            var sprites = new Sprite[RingFrames];
            for (int i = 0; i < RingFrames; i++)
            {
                int rime = frost ? RimeHeight[i] : 0;
                var tex = c.Own(BakeRing(RingRadius(RingMax, i), RingThick[i], lead[i], trail[i], DashDuty[i], i >= 4, rime, i < 4 ? al : a, "EvoImpactRing" + i));
                sprites[i] = c.Own(EvoContext.NewSprite(tex));
            }
            return sprites;
        }

        /// <summary>r = rMax * (1 - (1 - t)^2), t = (step + 1) / 7.</summary>
        static float RingRadius(float rMax, int step)
        {
            float t = (step + 1f) / RingFrames;
            return rMax * (1f - (1f - t) * (1f - t));
        }

        /// <summary>A 1-row-per-pixel ring: row 0 (outermost) = lead, inner rows = trail; optional dashes and
        /// a saw-tooth rime outside the lead row. Sized to fit this radius only (frames differ in size).</summary>
        static Texture2D BakeRing(float r, int thick, Color32 lead, Color32 trail, float duty, bool dashed, int rime, Color32 rimeCol, string name)
        {
            int ri = Mathf.Max(1, Mathf.RoundToInt(r));
            int half = ri + rime + 1;
            int size = half * 2 + 1;
            var px = new Color32[size * size];
            float period = 2f * Mathf.PI * ri / Dashes;
            float dashPx = duty > 0f ? period * duty : 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int dx = x - half, dy = y - half;
                int row = ri - Mathf.RoundToInt(Mathf.Sqrt(dx * dx + dy * dy));
                if (row >= thick || row < -rime) continue;
                float a01 = Mathf.Repeat(Mathf.Atan2(dy, dx) / (2f * Mathf.PI), 1f);
                if (dashed && Mathf.Repeat(a01 * Dashes + 0.25f, 1f) * period >= dashPx) continue;
                Color32 col;
                if (row < 0)
                {
                    int h = Mathf.Min(rime, Mathf.FloorToInt(Mathf.Repeat(a01 * RimeTeeth, 1f) * (rime + 1)));
                    if (-row > h) continue;
                    col = rimeCol;
                }
                else col = row == 0 ? lead : trail;
                px[y * size + x] = col;
            }
            return Upload(px, size, size, name);
        }

        /// <summary>The 4-point star: 1 px spine on each cardinal spike (tip in the edge colour), gold edges near the
        /// centre, a small hub; optionally the flame-white stepped core (gold-light rim) composited on top.</summary>
        static Texture2D BakeStar(float lenFrac, Color32 spine, Color32 e1, Color32 e2, bool hasE2, bool withCore, string name)
        {
            int half = StarPx / 2;
            float len = half * lenFrac;
            Color32 white = UIKit.FlameWhite, rim = UIKit.GoldLight;
            var px = new Color32[StarPx * StarPx];
            for (int y = 0; y < StarPx; y++)
            for (int x = 0; x < StarPx; x++)
            {
                int dx = Mathf.Abs(x - half), dy = Mathf.Abs(y - half);
                int i = y * StarPx + x;
                if (withCore)
                {
                    int core = CoreAt(dx, dy);
                    if (core > 0) { px[i] = core == 2 ? white : rim; continue; }
                }
                int rank = Mathf.Max(SpikeRank(dx, dy, len, hasE2), SpikeRank(dy, dx, len, hasE2));
                int hub = dx + dy;
                if (hub <= 3) rank = 3;
                else if (hub <= 5 && rank < 2) rank = 2;
                if (rank == 3) px[i] = spine;
                else if (rank == 2) px[i] = e1;
                else if (rank == 1) px[i] = e2;
            }
            return Upload(px, StarPx, StarPx, name);
        }

        static int SpikeRank(int along, int across, float len, bool hasE2)
        {
            if (along > len) return 0;
            if (across == 0) return along > 0.85f * len ? 2 : 3;
            if (across == 1 && along <= 0.5f * len) return 2;
            if (across == 2 && hasE2 && along <= 0.2f * len) return 1;
            return 0;
        }

        /// <summary>A fat diamond with 4 concave, needle-sharp points (abs offsets in art px).</summary>
        static bool InCore(int dx, int dy)
        {
            if (dx + dy <= 30) return true;
            if (dx > CoreR || dy > CoreR) return false;
            return Mathf.Pow(dx / CoreR, 0.6f) + Mathf.Pow(dy / CoreR, 0.6f) <= 1f;
        }

        /// <summary>0 = outside, 1 = rim (gold light), 2 = flame-white fill.</summary>
        static int CoreAt(int dx, int dy)
        {
            if (!InCore(dx, dy)) return 0;
            bool edge = !InCore(dx + 1, dy) || !InCore(dx, dy + 1) || (dx > 0 && !InCore(dx - 1, dy)) || (dy > 0 && !InCore(dx, dy - 1));
            return edge ? 1 : 2;
        }

        /// <summary>A 1 px flame-white line with a gold-light fringe on its middle third.</summary>
        static Texture2D BakeGlint(Color32 w, Color32 gl)
        {
            var px = new Color32[GlintW * GlintH];
            int mid = GlintW / 2;
            for (int x = 0; x < GlintW; x++)
            {
                px[GlintW + x] = w;
                if (Mathf.Abs(x - mid) <= GlintW / 6) { px[x] = gl; px[2 * GlintW + x] = gl; }
            }
            return Upload(px, GlintW, GlintH, "EvoImpactGlint");
        }
    }
}
