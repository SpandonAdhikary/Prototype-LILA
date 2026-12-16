using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Evolution reveal, Icon layer: the evolved weapon on its gold plate, forged at Impact.
    /// - Impact: the plate pops in (UIKit.Punch on a child, 1.08), a stepped gold halo appears behind it, and the icon
    ///   MATERIALISES from the centre out (fixed per-cell threshold: Bayer + hash + radius) with a flame-white leading edge,
    ///   then COOLS in baked steps: white-hot silhouette, gold-light tints, true colours.
    /// - Evolution edges: a 1 art px teal-light rim on the left of the silhouette and gold light on the right.
    /// - Settle: the icon bobs 1 art px every 0.6 s, the halo breathes between two baked sizes in step, and a 5 px
    ///   shimmer comet runs around the silhouette at 12 fps.
    /// - Close: the icon flies to its HUD slot (ease-in), shrinking 16 -> 12 -> 8 -> 4 units per icon pixel.
    /// Every texture is baked in Build (registered with c.Own); Tick only swaps sprites and positions.
    /// The shared ItemIcons texture is never written: its pixels are cloned (GPU read-back when it is not readable).
    /// </summary>
    public sealed class EvoForge : EvoLayer
    {
        const float Px = UIKit.Px;
        const int IconPx = ItemIcons.BigSize;          // 16 icon pixels
        const int Sub = 4;                             // art px per icon px: 16 units per icon pixel
        const int Grid = IconPx * Sub + 2;             // 66: the icon at art resolution plus a 1 px rim border
        const int Half = Grid / 2;
        const float PlateSize = 336f;
        const int HaloPx = 112;                        // 448 units; both halo sizes fit
        const float Chamfer = 8f;
        const float Fps = 12f;
        const int MatSteps = 4;                        // materialise frames (12 fps, ~0.35 s)
        const float MatEnd = 1.46f;                    // progress at the last step: max threshold (~1.28) + band 2
        const float Band1 = 0.08f, Band2 = 0.16f;
        const float BobHalf = 0.6f;                    // 1.2 s bob cycle; the halo breathes in step
        const int ShimmerRun = 36, ShimmerPeriod = 48; // a 3 s lap, then 1 s rest (12 fps steps)
        const int FinalFrame = 7;

        // frame per 1/12 s step from Impact: M0..M3 materialise, 4 white-hot, 5 gold light, 6 faint gold, 7 true colours
        static readonly int[] StepFrame = { 0, 1, 2, 3, 4, 5, 6, 6 };
        static readonly int[] DX = { 1, -1, 0, 0 }, DY = { 0, 0, 1, -1 };
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);

        Image halo, plate, icon;
        RectTransform plateWrap, iconRt;
        readonly Image[] shimmer = new Image[5];
        Sprite[] frames;
        Sprite haloSmall, haloLarge, flight;
        Vector2[] edgeLoop;                            // rim pixel centres around the silhouette, relative to the icon centre (y up)
        float iconSize = IconPx * 16f;
        bool built, shown, closing;
        float closeAt;
        Vector2 flyFrom;
        int lastFrame = -1, lastBob = -1, lastShimmer = int.MinValue, lastFlight = -1;

        public override void Build(EvoContext c)
        {
            var layer = c.Icon;
            if (layer == null) return;

            // the halo behind the plate (two baked sizes, swapped)
            haloSmall = BakeHalo(c, 45f, 50f, "EvoForge_HaloS");
            haloLarge = BakeHalo(c, 47f, 54f, "EvoForge_HaloL");
            halo = EvoContext.NewImage(layer, "ForgeHalo", haloSmall, Color.white);
            EvoContext.At(halo.rectTransform, EvoContext.Center, HaloPx * Px, HaloPx * Px);

            // the plate: a still wrapper, the punch on its child
            plateWrap = UIKit.NewRect("ForgePlate", layer);
            EvoContext.At(plateWrap, EvoContext.Center, PlateSize, PlateSize);
            plate = UIKit.FramedImage(plateWrap, "Frame", UIKit.Frame.SlotGold);
            plate.raycastTarget = false;
            UIKit.Stretch(plate.rectTransform);
            UIKit.Raise(plate, 3f);

            // the icon frames (fallback: the plain shared icon, no materialise)
            Sprite shared = c.Evolved != null ? ItemIcons.Big(c.Evolved.id) : null;
            try { BakeIcon(c, shared); }
            catch (System.Exception e)
            {
                Debug.LogWarning("EvoForge: icon bake failed, showing the plain icon: " + e.Message);
                frames = null; edgeLoop = null; flight = null;
            }
            if (frames == null) flight = shared;
            iconSize = frames != null ? Grid * Px : IconPx * 16f;

            icon = EvoContext.NewImage(layer, "ForgeIcon", frames != null ? frames[0] : shared, Color.white);
            iconRt = icon.rectTransform;
            EvoContext.At(iconRt, EvoContext.Center, iconSize, iconSize);

            // the shimmer comet: head flame white, tail stepping down the gold ramp (children, so they bob with the icon)
            Color[] ramp = { UIKit.FlameWhite, UIKit.FlameWhite, UIKit.GoldLight, UIKit.GoldLight, UIKit.HearthGold };
            for (int i = 0; i < shimmer.Length; i++)
            {
                var s = EvoContext.NewImage(iconRt, "Shimmer" + i, null, ramp[i]);
                var rt = s.rectTransform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(Px, Px);
                s.enabled = false;
                shimmer[i] = s;
            }

            // nothing of this layer shows before Impact
            halo.gameObject.SetActive(false);
            plateWrap.gameObject.SetActive(false);
            icon.gameObject.SetActive(false);
            built = true;
        }

        public override void Tick(EvoContext c)
        {
            if (!built) return;
            float since = c.T - EvoBeat.Impact;
            if (since < 0f) return;
            if (!shown) Show(!c.Skipped && since < 0.2f);
            if (closing && c.HasHudSlot) { Fly(c); return; }

            if (frames != null) SetFrame(FrameAt(since));

            float idle = c.T - EvoBeat.Settle;
            int bob = idle < 0f ? 0 : Mathf.FloorToInt(idle / BobHalf) & 1;
            if (bob != lastBob)
            {
                lastBob = bob;
                EvoContext.At(iconRt, IconHome(), iconSize, iconSize);
                halo.sprite = bob == 1 ? haloLarge : haloSmall;
            }

            int sh = idle < 0f || closing ? -1 : Mathf.FloorToInt(idle * Fps);
            if (sh != lastShimmer) { lastShimmer = sh; PlaceShimmer(sh); }
        }

        public override void SkipToSettle(EvoContext c)
        {
            if (!built) return;
            if (!shown) Show(false);
            var p = plate.GetComponent<Punch>();
            if (p != null) p.enabled = false; // its OnDisable restores the scale
            SetFrame(FinalFrame);
            lastBob = -1;
            lastShimmer = int.MinValue;
        }

        public override void Close(EvoContext c)
        {
            if (!built || closing) return;
            if (!shown) Show(false);
            SetFrame(FinalFrame);
            closing = true;
            closeAt = c.T;
            // the plate and halo go in one step (a fading plate reads as a muddy square); the icon flies on alone
            plate.enabled = false;
            if (halo != null) halo.enabled = false;
            flyFrom = IconHome();
            PlaceShimmer(-1);
            lastShimmer = -1;
        }

        // ---------------------------------------------------------------- per frame (no allocation)

        void Show(bool punch)
        {
            shown = true;
            halo.gameObject.SetActive(true);
            plateWrap.gameObject.SetActive(true);
            icon.gameObject.SetActive(icon.sprite != null);
            if (punch) UIKit.Punch(plate, 0.08f, 0.3f);
        }

        static int FrameAt(float since)
        {
            int step = Mathf.FloorToInt(since * Fps);
            if (step < 0) return 0;
            return step < StepFrame.Length ? StepFrame[step] : FinalFrame;
        }

        void SetFrame(int i)
        {
            if (frames == null || i == lastFrame) return;
            lastFrame = i;
            icon.sprite = frames[i];
        }

        Vector2 IconHome() => EvoContext.Center + new Vector2(0f, lastBob == 1 ? -Px : 0f);

        void PlaceShimmer(int s)
        {
            int n = edgeLoop != null ? edgeLoop.Length : 0;
            int phase = s < 0 ? -1 : s % ShimmerPeriod;
            bool on = n > 0 && phase >= 0 && phase < ShimmerRun;
            int head = on ? phase * n / ShimmerRun : 0;
            for (int i = 0; i < shimmer.Length; i++)
            {
                var img = shimmer[i];
                if (img == null) continue;
                if (on) img.rectTransform.anchoredPosition = edgeLoop[((head - i) % n + n) % n];
                if (img.enabled != on) img.enabled = on;
            }
        }

        void Fly(EvoContext c)
        {
            float u = Mathf.Clamp01((c.T - closeAt) / EvoBeat.CloseSeconds);
            int k = u < 0.25f ? 16 : u < 0.5f ? 12 : u < 0.75f ? 8 : 4; // units per icon pixel
            if (k != lastFlight)
            {
                lastFlight = k;
                if (k < 16 && flight != null) icon.sprite = flight;
            }
            float size = k == 16 ? iconSize : IconPx * (float)k;
            EvoContext.At(iconRt, Vector2.Lerp(flyFrom, c.HudSlot, EvoContext.EaseIn(u)), size, size);
        }

        // ---------------------------------------------------------------- baking (Build only)

        void BakeIcon(EvoContext c, Sprite shared)
        {
            frames = null; edgeLoop = null; flight = null;
            var src = ReadIcon(shared);
            if (src == null) return;

            int n = Grid * Grid;
            var art = new Color32[n];
            var mask = new bool[n];
            var th = new float[n];
            for (int gy = 0; gy < Grid; gy++)
                for (int gx = 0; gx < Grid; gx++)
                {
                    int i = gy * Grid + gx, ax = gx - 1, ay = gy - 1;
                    if (ax < 0 || ay < 0 || ax >= IconPx * Sub || ay >= IconPx * Sub) continue;
                    var col = src[(ay / Sub) * IconPx + ax / Sub];
                    if (col.a < 128) continue;
                    col.a = 255;
                    art[i] = col;
                    mask[i] = true;
                    // the dissolve runs on 2x2 art px cells (32 x 32), revealing from the centre out
                    int cx = ax >> 1, cy = ay >> 1;
                    float dx = cx + 0.5f - IconPx, dy = cy + 0.5f - IconPx;
                    float dn = Mathf.Sqrt(dx * dx + dy * dy) / (IconPx * 1.41421356f);
                    th[i] = 0.6f * UIKit.Bayer(cx, cy) + 0.4f * Hash(cx, cy) + 0.3f * dn;
                }

            // the outside of the silhouette (flood fill from the border, so inner holes get no rim)
            var ext = new bool[n];
            var stack = new int[n];
            int sp = 0;
            ext[0] = true;
            stack[sp++] = 0;
            while (sp > 0)
            {
                int i = stack[--sp], x = i % Grid, y = i / Grid;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + DX[k], ny = y + DY[k];
                    if (nx < 0 || ny < 0 || nx >= Grid || ny >= Grid) continue;
                    int j = ny * Grid + nx;
                    if (mask[j] || ext[j]) continue;
                    ext[j] = true;
                    stack[sp++] = j;
                }
            }

            // the rim: 1 = left side (teal light), 2 = right side (gold light)
            var edge = new byte[n];
            int count = 0;
            for (int gy = 0; gy < Grid; gy++)
                for (int gx = 0; gx < Grid; gx++)
                {
                    int i = gy * Grid + gx;
                    if (!ext[i]) continue;
                    bool r = gx + 1 < Grid && mask[i + 1], l = gx > 0 && mask[i - 1];
                    bool u = gy + 1 < Grid && mask[i + Grid], d = gy > 0 && mask[i - Grid];
                    if (!(r || l || u || d)) continue;
                    edge[i] = (byte)(r ? 1 : l ? 2 : gx < Half ? 1 : 2);
                    count++;
                }
            edgeLoop = OrderRim(edge, count);

            // the frames
            Color32 hot = c.ReduceFlashing ? (Color32)UIKit.GoldLight : (Color32)UIKit.FlameWhite;
            Color32 band = c.ReduceFlashing ? (Color32)UIKit.HearthGold : (Color32)UIKit.GoldLight;
            float hotMix = c.ReduceFlashing ? 0.55f : 0.7f;
            Color32 goldL = UIKit.GoldLight, teal = UIKit.TealLight;
            var buf = new Color32[n];
            var baked = new Sprite[FinalFrame + 1];
            for (int f = 0; f <= FinalFrame; f++)
            {
                float p = MatEnd * (f + 1) / MatSteps;
                for (int i = 0; i < n; i++)
                {
                    Color32 o = Clear;
                    if (mask[i])
                    {
                        var a = art[i];
                        if (f < MatSteps)
                        {
                            float d = p - th[i];
                            o = d <= 0f ? Clear : d < Band1 ? hot : d < Band2 ? band : Mix(a, hot, hotMix);
                        }
                        else if (f == 4) o = Mix(a, hot, hotMix);
                        else if (f == 5) o = Mix(a, goldL, 0.5f);
                        else if (f == 6) o = Mix(a, goldL, 0.22f);
                        else o = a;
                    }
                    else if (edge[i] != 0 && f >= MatSteps)
                        o = f == 4 ? hot : f == 5 ? goldL : edge[i] == 1 ? teal : goldL;
                    buf[i] = o;
                }
                var tex = c.Own(EvoContext.NewTexture(Grid, Grid, "EvoForge_" + f));
                tex.SetPixels32(buf);
                tex.Apply(false, true);
                baked[f] = c.Own(EvoContext.NewSprite(tex));
            }

            // the flight sprite: the true icon at 16 x 16, so it can shrink in whole units per pixel
            var fp = new Color32[IconPx * IconPx];
            for (int i = 0; i < fp.Length; i++)
            {
                var s = src[i];
                fp[i] = s.a < 128 ? Clear : new Color32(s.r, s.g, s.b, 255);
            }
            var ft = c.Own(EvoContext.NewTexture(IconPx, IconPx, "EvoForge_Flight"));
            ft.SetPixels32(fp);
            ft.Apply(false, true);
            flight = c.Own(EvoContext.NewSprite(ft));
            frames = baked;
        }

        /// <summary>Orders the rim pixels into a walk around the silhouette (nearest unvisited neighbour, from the top-left).</summary>
        static Vector2[] OrderRim(byte[] edge, int count)
        {
            var pts = new int[count];
            int m = 0;
            for (int i = 0; i < edge.Length && m < count; i++) if (edge[i] != 0) pts[m++] = i;
            var loop = new Vector2[count];
            if (count == 0) return loop;

            int start = 0;
            for (int k = 1; k < count; k++)
            {
                int gx = pts[k] % Grid, gy = pts[k] / Grid, sx = pts[start] % Grid, sy = pts[start] / Grid;
                if (gy > sy || (gy == sy && gx < sx)) start = k;
            }

            var used = new bool[count];
            int cur = start;
            for (int k = 0; k < count; k++)
            {
                used[cur] = true;
                int x0 = pts[cur] % Grid, y0 = pts[cur] / Grid;
                loop[k] = new Vector2((x0 - Half) * Px + Px * 0.5f, (y0 - Half) * Px + Px * 0.5f);
                int best = -1, bestD = int.MaxValue;
                for (int j = 0; j < count; j++)
                {
                    if (used[j]) continue;
                    int ddx = pts[j] % Grid - x0, ddy = pts[j] / Grid - y0, dd = ddx * ddx + ddy * ddy;
                    if (dd < bestD) { bestD = dd; best = j; }
                }
                if (best < 0) break;
                cur = best;
            }
            return loop;
        }

        /// <summary>The halo: a chamfered square, gold inside `gold` art px from the centre, then a gold-dark band to
        /// `outer` with screen-anchored Bayer dither thinning it out.</summary>
        static Sprite BakeHalo(EvoContext c, float gold, float outer, string name)
        {
            var px = new Color32[HaloPx * HaloPx];
            Color32 g = UIKit.HearthGold, dk = UIKit.GoldDark;
            float h = HaloPx * 0.5f, w = outer - gold;
            int ox = Mathf.RoundToInt(EvoContext.Center.x / Px) - HaloPx / 2;
            int oy = Mathf.RoundToInt(EvoContext.Center.y / Px) - HaloPx / 2;
            for (int y = 0; y < HaloPx; y++)
                for (int x = 0; x < HaloPx; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - h), dy = Mathf.Abs(y + 0.5f - h);
                    float q = Mathf.Max(Mathf.Max(dx, dy) - gold, (dx + dy - (2f * gold - Chamfer)) * 0.5f);
                    Color32 o = Clear;
                    if (q < 0f) o = g;
                    else if (q < w && UIKit.Bayer(ox + x, oy + (HaloPx - 1 - y)) < 1f - q / w) o = dk;
                    px[y * HaloPx + x] = o;
                }
            var tex = c.Own(EvoContext.NewTexture(HaloPx, HaloPx, name));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return c.Own(EvoContext.NewSprite(tex));
        }

        /// <summary>The icon's 16 x 16 pixels (y up), cloned; null when they cannot be read.</summary>
        static Color32[] ReadIcon(Sprite s)
        {
            if (s == null) return null;
            var tex = s.texture;
            if (tex == null) return null;
            var r = s.rect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
            if (Mathf.RoundToInt(r.width) != IconPx || Mathf.RoundToInt(r.height) != IconPx) return null;
            int tw = tex.width, th = tex.height;
            if (x0 < 0 || y0 < 0 || x0 + IconPx > tw || y0 + IconPx > th) return null;
            var all = tex.isReadable ? tex.GetPixels32() : ReadBack(tex);
            if (all == null || all.Length < tw * th) return null;
            var px = new Color32[IconPx * IconPx];
            bool any = false;
            for (int y = 0; y < IconPx; y++)
                for (int x = 0; x < IconPx; x++)
                {
                    var col = all[(y0 + y) * tw + x0 + x];
                    px[y * IconPx + x] = col;
                    if (col.a >= 128) any = true;
                }
            return any ? px : null;
        }

        /// <summary>ItemIcons textures are made non-readable, so copy one on the GPU and read the copy back (once, in Build).
        /// The sRGB render target round-trips the colours in Linear colour space.</summary>
        static Color32[] ReadBack(Texture2D tex)
        {
            RenderTexture rt = null;
            Texture2D tmp = null;
            var prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.filterMode = FilterMode.Point;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                tmp = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                tmp.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                return tmp.GetPixels32();
            }
            catch (System.Exception)
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tmp != null) Object.Destroy(tmp);
            }
        }

        static Color32 Mix(Color32 a, Color32 b, float t)
        {
            var m = Color32.Lerp(a, b, t);
            m.a = 255;
            return m;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65536f;
            }
        }
    }
}
