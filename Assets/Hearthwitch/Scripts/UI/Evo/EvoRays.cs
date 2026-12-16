using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// The god-ray star behind the evolved weapon (draws on Back): 8 tapered wedges, 4 long cardinals and 4 short
    /// diagonals (the evolution's 4-point star scaled up), gold bodies in hard bands, a 1 art-px flame-white spine,
    /// accent tips, and the outer 40 % dithered away (4x4 Bayer, anchored to screen art pixels) so they fade without alpha.
    /// Behind them, a faint wider counter-star at the 22.5 degree offsets, for depth.
    ///
    /// No rotation or scale is ever tweened: every look is a baked, point-filtered frame (polar mask per art pixel),
    /// and the animation is frame swaps plus a slow crossfade between two Images.
    /// - Hidden until Impact, then snaps open over ~0.17 s: short (white-hot) -> mid -> overshoot -> rest.
    /// - From Settle: breathing. 3 phase frames (a bright pulse travelling out along each ray, cardinals and diagonals
    ///   breathing in counter-phase by 2 px, the dither edge creeping) crossfaded one step per 1.1 s, never faster.
    /// - Close: pulls back into the icon (mid -> short -> tiny -> gone) over CloseSeconds.
    /// - ReduceFlashing: no hot frames, no breathing; the rest frame fades in at Impact and stays still.
    /// Textures: 8 per play (~0.8 MB RGBA32 total, CPU copies released), registered with c.Own. Nothing per frame.
    /// </summary>
    public sealed class EvoRays : EvoLayer
    {
        // ---------------------------------------------------------------- geometry (art pixels)
        const float CardLen = 140f;        // cardinal ray length at rest
        const float DiagRatio = 0.72f;    // diagonals are this much of a cardinal
        const float CardWidth = 12f;     // half-width at the root
        const float DiagWidth = 8f;
        const float CounterLen = 58f;     // the faint counter-star
        const float CounterWidth = 8f;

        // ---------------------------------------------------------------- timing (seconds, relative to the beats)
        const float SnapShort = 1f / 30f; // after Impact: short until here
        const float SnapMid = 1f / 12f;   // mid until here
        const float SnapOver = 1f / 6f;   // overshoot until here, then rest
        const float PhaseSeconds = 1.1f;  // one breathing step (flash safety: >= 0.5 s)
        const float FadePart = 0.6f;      // share of a step spent crossfading; the rest holds
        const float CounterAlpha = 0.28f;
        const float CounterBreathSeconds = 3.3f;
        const float GentleFadeIn = 0.3f;  // ReduceFlashing appear

        // ---------------------------------------------------------------- frames
        const int FTiny = 0, FShort = 1, FMid = 2, FOver = 3, FRest = 4; // FRest + 0..2 are the breathing phases
        const int FrameCount = 7;

        readonly Sprite[] frames = new Sprite[FrameCount];
        readonly int[] sizes = new int[FrameCount];
        Sprite counterSprite;
        int counterSize;

        Image counter, back, front;
        int backFrame = -1, frontFrame = -1;
        float closeAt = -1f;

        // the star's centre pixel sits half an art pixel off Center so odd-sized textures stay on the 4-unit grid
        static float X => EvoContext.Center.x + UIKit.Px * 0.5f;
        static float Y => EvoContext.Center.y + UIKit.Px * 0.5f;

        public override void Build(EvoContext c)
        {
            float diag = CardLen * DiagRatio;

            // snap / close frames: shorter ones burn hotter
            Bake(c, FTiny, "EvoRaysTiny", CardLen * 0.12f, diag * 0.12f, 1f, -1f, 0f);
            Bake(c, FShort, "EvoRaysShort", CardLen * 0.35f, diag * 0.35f, 1f, -1f, 0f);
            Bake(c, FMid, "EvoRaysMid", CardLen * 0.7f, diag * 0.7f, 0.6f, -1f, 0f);
            Bake(c, FOver, "EvoRaysOver", CardLen * 1.14f, diag * 1.14f, 0.3f, -1f, 0f);

            // breathing phases: pulse travels out, cardinals and diagonals breathe in counter-phase, dither creeps
            for (int p = 0; p < 3; p++)
            {
                float s = Mathf.Sin(p * Mathf.PI * 2f / 3f);
                Bake(c, FRest + p, "EvoRaysRest" + p, CardLen * (1f + 0.025f * s), diag * (1f - 0.035f * s),
                    0f, 0.22f + 0.22f * p, -0.04f + 0.04f * p);
            }

            var ctex = BakeTexture(c, "EvoRaysCounter", CounterLen, CounterLen, CounterWidth, CounterWidth,
                Mathf.PI / 8f, 0f, -1f, 0f, true, out counterSize);
            counterSprite = c.Own(EvoContext.NewSprite(ctex));

            counter = EvoContext.NewImage(c.Back, "RaysCounter", counterSprite, new Color(1f, 1f, 1f, CounterAlpha));
            UIKit.Place(counter.rectTransform, X, Y, counterSize * UIKit.Px, counterSize * UIKit.Px);
            back = EvoContext.NewImage(c.Back, "RaysBack", frames[FRest], Color.white);
            front = EvoContext.NewImage(c.Back, "RaysFront", frames[FRest + 1], new Color(1f, 1f, 1f, 0f));
            counter.enabled = back.enabled = front.enabled = false;
        }

        public override void Tick(EvoContext c)
        {
            if (back == null || front == null || counter == null) return;

            if (c.Closing) { TickClose(c); return; }

            if (c.T < EvoBeat.Impact && !c.Skipped) { HideAll(); return; }

            float since = c.T - EvoBeat.Impact;
            bool snapping = !c.Skipped && !c.ReduceFlashing && since < SnapOver;
            if (snapping)
            {
                Show(back, ref backFrame, since < SnapShort ? FShort : since < SnapMid ? FMid : FOver);
                SetAlpha(back, 1f);
                SetEnabled(front, false);
                if (since >= SnapShort) { SetEnabled(counter, true); SetAlpha(counter, CounterAlpha + 0.17f); }
                else SetEnabled(counter, false);
                return;
            }

            ShowRest(c);
        }

        public override void SkipToSettle(EvoContext c)
        {
            if (back == null || front == null || counter == null) return;
            ShowRest(c);
        }

        public override void Close(EvoContext c)
        {
            closeAt = c.T;
        }

        // ---------------------------------------------------------------- beats

        void ShowRest(EvoContext c)
        {
            float tq = Mathf.Floor(c.T * 12f) / 12f; // stepped clock for every fade
            float since = tq - EvoBeat.Impact;

            Show(back, ref backFrame, FRest);
            SetEnabled(counter, true);

            if (c.ReduceFlashing)
            {
                float a = c.Skipped ? 1f : Mathf.Clamp01(since / GentleFadeIn);
                SetAlpha(back, a);
                SetAlpha(counter, CounterAlpha * a);
                SetEnabled(front, false);
                return;
            }

            SetAlpha(back, 1f);
            // the counter-star lands brighter with the overshoot and settles down, then breathes slowly
            float land = c.Skipped ? 0f : 1f - Mathf.Clamp01((since - SnapMid) / 0.4f);
            float breath = tq >= EvoBeat.Settle ? Mathf.Sin((tq - EvoBeat.Settle) * Mathf.PI * 2f / CounterBreathSeconds) : 0f;
            SetAlpha(counter, CounterAlpha * (1f + 0.18f * breath) + 0.17f * land);

            if (c.T < EvoBeat.Settle) { SetEnabled(front, false); return; }

            // breathing: back holds phase i, front fades phase i+1 in, then they swap (one step per PhaseSeconds)
            float pt = Mathf.Max(0f, tq - EvoBeat.Settle);
            int step = Mathf.FloorToInt(pt / PhaseSeconds);
            float k = Mathf.Clamp01((pt - step * PhaseSeconds) / (PhaseSeconds * FadePart));
            Show(back, ref backFrame, FRest + step % 3);
            Show(front, ref frontFrame, FRest + (step + 1) % 3);
            SetAlpha(front, EvoContext.EaseInOut(k));
        }

        void TickClose(EvoContext c)
        {
            if (closeAt < 0f) closeAt = c.T;
            if (!back.enabled) return; // never shown: nothing to pull in
            if (c.ReduceFlashing) return; // static; the conductor's fade carries it out

            float k = (Mathf.Floor(c.T * 12f) / 12f - closeAt) / EvoBeat.CloseSeconds;
            SetEnabled(front, false);
            SetEnabled(counter, k < 0.2f);
            SetAlpha(back, 1f);
            if (k < 0.3f) Show(back, ref backFrame, FMid);
            else if (k < 0.6f) Show(back, ref backFrame, FShort);
            else if (k < 0.85f) Show(back, ref backFrame, FTiny);
            else SetEnabled(back, false);
        }

        void HideAll()
        {
            SetEnabled(back, false);
            SetEnabled(front, false);
            SetEnabled(counter, false);
        }

        // ---------------------------------------------------------------- image helpers (no allocation)

        void Show(Image img, ref int current, int frame)
        {
            if (current != frame)
            {
                current = frame;
                img.sprite = frames[frame];
                float s = sizes[frame] * UIKit.Px;
                UIKit.Place(img.rectTransform, X, Y, s, s);
            }
            SetEnabled(img, true);
        }

        static void SetEnabled(Image img, bool on)
        {
            if (img.enabled != on) img.enabled = on;
        }

        static void SetAlpha(Image img, float a)
        {
            var col = img.color;
            if (Mathf.Abs(col.a - a) < 0.002f) return;
            col.a = a;
            img.color = col;
        }

        // ---------------------------------------------------------------- baking (Build only)

        void Bake(EvoContext c, int index, string name, float card, float diag, float heat, float pulse, float ditherShift)
        {
            var tex = BakeTexture(c, name, card, diag, CardWidth, DiagWidth, 0f, heat, pulse, ditherShift, false, out sizes[index]);
            frames[index] = c.Own(EvoContext.NewSprite(tex));
        }

        /// <summary>
        /// Bakes one star frame. Per art pixel, against each of the 8 rays: along = distance along the ray,
        /// perp = distance from its spine; lit inside the linear taper. Band by perp/halfWidth:
        /// edge gold dark, gold, gold light, 1 px flame-white spine; last 2-3 px accent. Outer 40 % Bayer-dithered.
        /// heat (0..1) pushes bands up toward white (snap frames); pulse (0..1 along the ray, &lt;0 none) lifts one band.
        /// </summary>
        static Texture2D BakeTexture(EvoContext c, string name, float card, float diag, float wCard, float wDiag,
            float angle0, float heat, float pulse, float ditherShift, bool counterStyle, out int size)
        {
            int half = Mathf.CeilToInt(Mathf.Max(card, diag)) + 3;
            size = half * 2 + 1;
            var tex = c.Own(EvoContext.NewTexture(size, size, name));
            var px = new Color32[size * size];

            Color32[] ramp = { UIKit.GoldDark, UIKit.HearthGold, UIKit.GoldLight, UIKit.FlameWhite };
            Color32 accLight = Opaque(c.AccentLight), acc = Opaque(c.Accent);
            int boost = heat >= 0.66f ? 2 : heat >= 0.3f ? 1 : 0;

            var dirX = new float[8];
            var dirY = new float[8];
            for (int k = 0; k < 8; k++)
            {
                float a = angle0 + k * Mathf.PI / 4f;
                dirX[k] = Mathf.Cos(a);
                dirY[k] = Mathf.Sin(a);
            }

            // screen art-pixel origin of this texture (y down), so the dither never swims between frame sizes
            int left = Mathf.RoundToInt(EvoContext.Center.x / UIKit.Px) - half;
            int top = Mathf.RoundToInt(EvoContext.Center.y / UIKit.Px) - half;

            for (int y = 0; y < size; y++)
            {
                float dy = y - half;
                int gy = top + (size - 1 - y);
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    int gx = left + x;
                    float bayer = UIKit.Bayer(gx, gy);

                    int bestScore = -1;
                    Color32 best = default;
                    for (int k = 0; k < 8; k++)
                    {
                        bool major = (k & 1) == 0;
                        float len = major ? card : diag;
                        float along = dx * dirX[k] + dy * dirY[k];
                        if (along < 1.5f || along > len) continue;
                        float perp = Mathf.Abs(dx * dirY[k] - dy * dirX[k]);
                        float t = along / len;
                        float hw = (major ? wCard : wDiag) * (1f - t);
                        bool spine = perp < 0.5f;
                        if (!spine && perp > hw) continue;

                        int score;
                        Color32 col;
                        if (counterStyle)
                        {
                            // faint, wide, no spine or accent: two gold bands, dithered from 40 %
                            if (t > 0.4f && bayer <= Mathf.Clamp01((t - 0.4f) / 0.6f * 0.95f)) continue;
                            int b = perp / Mathf.Max(hw, 0.5f) < 0.45f ? 1 : 0;
                            col = ramp[b];
                            score = b * 2;
                        }
                        else
                        {
                            float tipLen = major ? 3f : 2f;
                            if (along > len - tipLen)
                            {
                                col = along > len - tipLen * 0.5f ? acc : accLight;
                                score = 5;
                            }
                            else if (spine)
                            {
                                int b = t < 0.75f ? 3 : 2;
                                col = ramp[b];
                                score = b * 2 + 1;
                            }
                            else
                            {
                                if (t > 0.6f && bayer <= Mathf.Clamp01((t - 0.6f) / 0.4f * 0.92f + ditherShift)) continue;
                                float u = perp / Mathf.Max(hw, 0.5f);
                                int b = u < 0.34f ? 2 : u < 0.7f ? 1 : 0;
                                b += boost;
                                if (pulse >= 0f && Mathf.Abs(t - pulse) < 0.07f) b++;
                                if (b > 3) b = 3;
                                col = ramp[b];
                                score = b * 2;
                            }
                        }
                        if (major) score++;
                        if (score > bestScore) { bestScore = score; best = col; }
                    }
                    if (bestScore >= 0) px[y * size + x] = best;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true); // upload once, drop the CPU copy
            return tex;
        }

        static Color32 Opaque(Color c)
        {
            Color32 k = c;
            k.a = 255;
            return k;
        }
    }
}
