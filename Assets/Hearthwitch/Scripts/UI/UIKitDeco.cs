using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// The UI kit's second layer: forged frames (double gold border with rivets), bronze header plaques, dividers,
    /// level pips, a dithered vignette and glow, raised drop shadows, and motion (staggered reveals, count-ups,
    /// punches, button press feel). Everything is procedural pixel art at <see cref="Px"/> units per pixel and
    /// animates on unscaled time, so it works while the game is paused.
    /// </summary>
    public static partial class UIKit
    {
        // extra tones for the forged pieces
        public static readonly Color Bronze = new Color32(0x5C, 0x40, 0x1A, 0xFF);
        public static readonly Color BronzeLight = new Color32(0x8A, 0x63, 0x28, 0xFF);
        public static readonly Color IronHi = new Color32(0x34, 0x34, 0x3B, 0xFF);
        public static readonly Color IronLo = new Color32(0x12, 0x12, 0x15, 0xFF);
        public static readonly Color TealDark = new Color32(0x12, 0x70, 0x66, 0xFF);
        public static readonly Color VioletMid = new Color32(0x9B, 0x4F, 0xD0, 0xFF);

        static bool IsDeco(Frame f) => f >= Frame.Ornate;

        static Sprite DecoFrameSprite(Frame f)
        {
            bool tiled = f == Frame.ParchmentNew;
            int n = f == Frame.Ornate || f == Frame.OrnateDanger || f == Frame.OrnateTeal ? 24 : tiled ? 32 : 16;
            int b = f == Frame.Ornate || f == Frame.OrnateDanger || f == Frame.OrnateTeal ? 9 : tiled ? 8 : 5;
            int cut = f == Frame.SlotGold || f == Frame.SlotTeal ? 1 : f == Frame.Plaque ? 2 : 3;
            if (tiled) cut = 2;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Frame_" + f };
            var px = new Color32[n * n];
            Color32 ink = Ink, iron = IronChar, ironHi = IronHi, ironLo = IronLo;
            Color32 a0, a1, a2; // the band ramp: dark, mid, light
            switch (f)
            {
                case Frame.OrnateDanger: a0 = BlightViolet; a1 = VioletMid; a2 = BlightLight; break;
                case Frame.OrnateTeal: case Frame.SlotTeal: case Frame.ParchmentNew: a0 = TealDark; a1 = WitchTeal; a2 = TealLight; break;
                default: a0 = GoldDark; a1 = HearthGold; a2 = GoldLight; break;
            }
            Color32 bronze = Bronze, bronzeL = BronzeLight;
            Color32[] parchRamp = { new Color32(0x3A, 0x26, 0x14, 0xFF), new Color32(0x6E, 0x4A, 0x2A, 0xFF), new Color32(0xA8, 0x8A, 0x62, 0xFF), new Color32(0xC8, 0xB4, 0x8A, 0xFF), ParchmentColor };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int ex = Mathf.Min(x, n - 1 - x), ey = Mathf.Min(y, n - 1 - y);
                    if (ex + ey < cut) { px[y * n + x] = new Color32(0, 0, 0, 0); continue; }
                    int r = Mathf.Min(Mathf.Min(ex, ey), ex + ey - cut);
                    bool top = n - 1 - y <= y && n - 1 - y <= ex;
                    bool bottom = y < n - 1 - y && y <= ex;
                    Color32 c;
                    switch (f)
                    {
                        case Frame.Ornate:
                        case Frame.OrnateDanger:
                        case Frame.OrnateTeal:
                            // ink | dark | lit band | dark | ink groove | inner shadow | iron
                            if (ex >= 5 && ex <= 6 && ey >= 5 && ey <= 6)
                            {
                                // a rivet in each corner, lit from the top left
                                bool lx = (x < n / 2) ? ex == 5 : ex == 6, ly = (y >= n / 2) ? ey == 5 : ey == 6;
                                c = lx && ly ? a2 : !lx && !ly ? a0 : a1;
                                break;
                            }
                            c = r == 0 ? ink : r == 1 ? a0 : r == 2 ? (top ? a2 : bottom ? a0 : a1) : r == 3 ? a0 : r == 4 ? ink
                              : r == 5 ? ironLo : r == 6 && top ? ironLo : r == 6 && bottom ? ironHi : iron;
                            break;
                        case Frame.Plaque:
                            c = r == 0 ? ink : r == 1 ? (top ? (Color32)GoldLight : bottom ? (Color32)GoldDark : (Color32)HearthGold) : r == 2 && top ? bronzeL : r == 2 && bottom ? new Color32(0x3E, 0x2A, 0x10, 0xFF) : bronze;
                            break;
                        case Frame.SlotGold:
                        case Frame.SlotTeal:
                            c = r == 0 ? ink : r == 1 ? (top ? a2 : bottom ? a0 : a1) : r == 2 ? ink : r == 3 && top ? ironLo : r == 3 && bottom ? ironHi : new Color32(0x1E, 0x1E, 0x23, 0xFF);
                            break;
                        default: // ParchmentNew: parchment in an iron frame with a teal edge
                            if (r == 0) c = ink;
                            else if (r == 1) c = a1;
                            else if (r <= 3) c = r == 2 && top ? a2 : r == 2 ? a0 : iron;
                            else
                            {
                                float h1 = EnvLooks.Hash(x, y, 11), h2 = EnvLooks.Hash(x >> 1, y >> 1, 12);
                                float burn = (r - 4) / 3f + (h1 - 0.5f) * 0.5f;
                                c = burn < 0.1f ? parchRamp[0] : burn < 0.4f ? parchRamp[1] : burn < 0.75f ? parchRamp[2] : h2 < 0.08f || h1 < 0.04f ? parchRamp[3] : parchRamp[4];
                            }
                            break;
                    }
                    px[y * n + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f / Px, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            s.name = tex.name;
            return s;
        }

        // ---------------------------------------------------------------- forged pieces

        /// <summary>A forged sheet (double gold border, corner rivets, inner shadow) raised on an ink drop shadow, centred at (x, y).</summary>
        public static Image OrnateSheet(Transform parent, string name, float x, float y, float w, float h, Frame f = Frame.Ornate)
        {
            var img = Sheet(parent, name, x, y, w, h, f);
            Raise(img, 3);
            return img;
        }

        /// <summary>An ink drop shadow `pixels` UI pixels below a graphic, so it sits above what is behind it.</summary>
        public static Shadow Raise(Graphic g, float pixels = 2f, float alpha = 0.75f)
        {
            Shadow s = null;
            foreach (var c in g.GetComponents<Shadow>()) if (c.GetType() == typeof(Shadow)) { s = c; break; }
            if (s == null) s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = WithAlpha(Ink, alpha);
            s.effectDistance = new Vector2(0, -Px * pixels);
            s.useGraphicAlpha = true;
            return s;
        }

        /// <summary>A bronze header plaque with gold rims, its text in Flame White display caps, and a pip on each wing.
        /// Centred at (x, y); its width fits the text unless `w` is given.</summary>
        public static Text Header(Transform parent, string text, float x, float y, int size = 50, float w = 0f)
        {
            var plate = FramedImage(parent, "Header", Frame.Plaque);
            var t = Text(plate.transform, text, size, FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            InkOutline(t, 1f);
            float h = t.fontSize + Px * 10;
            if (w <= 0f) w = Mathf.Max(h * 3f, t.preferredWidth + Px * 24);
            w = Mathf.Round(w / Px) * Px;
            Place(plate.rectTransform, x, y, w, h);
            Stretch(t.rectTransform, Px * 6, Px * 6, 0, 0);
            Raise(plate, 2);
            // wings: a short gold rule and a pip on each side
            for (int side = -1; side <= 1; side += 2)
            {
                var pip = Image(plate.transform, "Wing", Color.white, PipSprite(PipKind.Gold));
                var prt = pip.rectTransform;
                prt.anchorMin = prt.anchorMax = new Vector2(side < 0 ? 0f : 1f, 0.5f);
                prt.sizeDelta = new Vector2(7 * Px, 7 * Px);
                prt.anchoredPosition = new Vector2(side * Px * 7f, 0);
            }
            t.transform.SetAsLastSibling();
            return t;
        }

        /// <summary>A gold rule with a pip at its centre and at both ends, centred at (x, y).</summary>
        public static RectTransform Divider(Transform parent, float x, float y, float w, PipKind pip = PipKind.Gold)
        {
            var root = NewRect("Divider", parent);
            Place(root, x, y, w, 7 * Px);
            Color line = pip == PipKind.Teal ? (Color)TealDark : pip == PipKind.Violet ? (Color)BlightViolet : GoldDark;
            for (int side = -1; side <= 1; side += 2)
            {
                var l = Image(root, "Rule", line);
                var lr = l.rectTransform;
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 0.5f);
                float len = w / 2f - 6 * Px;
                lr.sizeDelta = new Vector2(len, Px);
                lr.anchoredPosition = new Vector2(side * (len / 2f + 5 * Px), 0);
                var sh = l.gameObject.AddComponent<Shadow>();
                sh.effectColor = WithAlpha(Ink, 0.9f);
                sh.effectDistance = new Vector2(0, -Px);
                var end = Image(root, "End", Color.white, PipSprite(pip));
                var er = end.rectTransform;
                er.anchorMin = er.anchorMax = new Vector2(0.5f, 0.5f);
                er.sizeDelta = new Vector2(5 * Px, 5 * Px);
                er.anchoredPosition = new Vector2(side * (w / 2f - 2.5f * Px), 0);
            }
            var mid = Image(root, "Mid", Color.white, PipSprite(pip));
            mid.rectTransform.anchorMin = mid.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            mid.rectTransform.sizeDelta = new Vector2(7 * Px, 7 * Px);
            return root;
        }

        public enum PipKind { Gold, Empty, Teal, Violet, White }

        static readonly Dictionary<PipKind, Sprite> pips = new Dictionary<PipKind, Sprite>();
        static readonly Dictionary<PipKind, string> PipArt = new Dictionary<PipKind, string>
        {
            [PipKind.Gold] = "...k...|..kYk..|.kYyyk.|kYyyyok|.kyyok.|..kok..|...k...",
            [PipKind.Empty] = "...k...|..kSk..|.kSssk.|kSsssbk|.kssbk.|..kbk..|...k...",
            [PipKind.Teal] = "...k...|..kuk..|.kuTTk.|kuTTTtk|.kTTtk.|..ktk..|...k...",
            [PipKind.Violet] = "...k...|..kVk..|.kVvvk.|kVvvvvk|.kvvvk.|..kvk..|...k...",
            [PipKind.White] = "...k...|..kwk..|.kwYYk.|kwYYYyk|.kYYyk.|..kyk..|...k...",
        };

        /// <summary>A 7 x 7 diamond pip (level pips, divider ends, header wings).</summary>
        public static Sprite PipSprite(PipKind k)
        {
            if (pips.TryGetValue(k, out var s) && s != null) return s;
            s = MakeIcon("Pip_" + k, PipArt[k], IconPal);
            pips[k] = s;
            return s;
        }

        /// <summary>A row of `total` diamond pips, the first `filled` lit, centred at (x, y); `scale` units per pip pixel.</summary>
        public static RectTransform Pips(Transform parent, float x, float y, int filled, int total, float scale = Px, PipKind on = PipKind.Gold, int highlight = -1)
        {
            var root = NewRect("Pips", parent);
            float step = 7 * scale + scale;
            Place(root, x, y, Mathf.Max(1, total) * step, 7 * scale);
            for (int i = 0; i < total; i++)
            {
                var k = i == highlight ? PipKind.White : i < filled ? on : PipKind.Empty;
                var p = Image(root, "Pip" + i, Color.white, PipSprite(k));
                var r = p.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0, 0.5f);
                r.sizeDelta = new Vector2(7 * scale, 7 * scale);
                r.anchoredPosition = new Vector2(step * i + step / 2f, 0);
            }
            return root;
        }

        // ---------------------------------------------------------------- light and dark

        static Sprite vignette, glow;

        /// <summary>A full-screen ink vignette, dithered in whole UI pixels: dark at the edges, clear in the middle.</summary>
        public static Image Vignette(Transform parent, float strength = 0.9f)
        {
            if (vignette == null)
            {
                const int w = 270, h = 480;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Vignette" };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx * 0.9f + dy * dy * 0.75f);
                        float v = Mathf.Clamp01((d - 0.55f) / 0.6f);
                        int level = Mathf.Clamp(Mathf.FloorToInt(v * 4f + Bayer(x, y)), 0, 4);
                        px[y * w + x] = new Color32(0x0A, 0x08, 0x0A, (byte)(level * 255 / 4));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                vignette = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f / Px, 0, SpriteMeshType.FullRect);
            }
            var img = Image(parent, "Vignette", new Color(1f, 1f, 1f, strength), vignette);
            Stretch(img.rectTransform);
            return img;
        }

        /// <summary>A soft round glow in 4 dithered steps (tint it with `color`), `size` units across, centred at (x, y).</summary>
        public static Image Glow(Transform parent, Color color, float x, float y, float size)
        {
            if (glow == null)
            {
                const int n = 48;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Glow" };
                var px = new Color32[n * n];
                for (int gy = 0; gy < n; gy++)
                    for (int gx = 0; gx < n; gx++)
                    {
                        float dx = (gx + 0.5f) / n * 2f - 1f, dy = (gy + 0.5f) / n * 2f - 1f;
                        float v = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        int level = Mathf.Clamp(Mathf.FloorToInt(v * 4f + Bayer(gx, gy) - 0.25f), 0, 4);
                        px[gy * n + gx] = new Color32(255, 255, 255, (byte)(level * 255 / 4));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                glow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f / Px, 0, SpriteMeshType.FullRect);
            }
            var img = Image(parent, "Glow", color, glow);
            Place(img.rectTransform, x, y, size, size);
            return img;
        }

        static readonly float[] bayer4 = { 0f, 8f, 2f, 10f, 12f, 4f, 14f, 6f, 3f, 11f, 1f, 9f, 15f, 7f, 13f, 5f };
        /// <summary>Ordered-dither threshold in [0, 1) for pixel (x, y).</summary>
        public static float Bayer(int x, int y) => (bayer4[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;

        // ---------------------------------------------------------------- motion

        /// <summary>Slides and fades `rt` in from `from` (units) after `delay` seconds; replays each time it is enabled.
        /// Add it after the element is placed.</summary>
        public static Reveal RevealIn(Component c, float delay, float seconds = 0.28f, float fromY = -40f, float fromX = 0f)
        {
            var r = c.gameObject.GetComponent<Reveal>();
            if (r == null) r = c.gameObject.AddComponent<Reveal>();
            r.Delay = delay; r.Seconds = seconds; r.From = new Vector2(fromX, fromY);
            r.Restart();
            return r;
        }

        /// <summary>Counts `t` up from 0 to `target` after `delay`, easing out, with a punch when it lands.</summary>
        public static CountUp CountTo(Text t, int target, float delay = 0f, float seconds = 0.9f, Func<int, string> format = null)
        {
            var cu = t.gameObject.GetComponent<CountUp>();
            if (cu == null) cu = t.gameObject.AddComponent<CountUp>();
            cu.Begin(target, delay, seconds, format);
            return cu;
        }

        /// <summary>A quick scale punch (e.g. when a number changes).</summary>
        public static void Punch(Component c, float amount = 0.25f, float seconds = 0.2f)
        {
            if (c == null) return;
            var p = c.gameObject.GetComponent<Punch>();
            if (p == null) p = c.gameObject.AddComponent<Punch>();
            p.Play(amount, seconds);
        }
    }

    /// <summary>Slides and fades in after a delay (unscaled), positions snapped to whole UI pixels.</summary>
    public class Reveal : MonoBehaviour
    {
        public float Delay, Seconds = 0.28f;
        public Vector2 From = new Vector2(0, -40);
        CanvasGroup group;
        RectTransform rt;
        Vector2 home;
        bool hasHome, done;
        float t0;

        public bool Done => done;

        public void Restart()
        {
            if (rt == null) rt = (RectTransform)transform;
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            if (!hasHome) { home = rt.anchoredPosition; hasHome = true; }
            t0 = Time.unscaledTime;
            done = false;
            Apply(0f);
        }

        void OnEnable() { if (hasHome) Restart(); }

        void OnDisable()
        {
            // leave it at rest, so nothing is stuck half-way if it is hidden mid-slide
            if (hasHome && rt != null) { rt.anchoredPosition = home; if (group != null) group.alpha = 1f; done = true; }
        }

        void Update()
        {
            if (done || !hasHome) return;
            float k = Mathf.Clamp01((Time.unscaledTime - t0 - Delay) / Mathf.Max(0.01f, Seconds));
            Apply(k);
            if (k >= 1f) done = true;
        }

        void Apply(float k)
        {
            float e = 1f - Mathf.Pow(1f - k, 3f);
            var p = home + From * (1f - e);
            p.x = Mathf.Round(p.x / UIKit.Px) * UIKit.Px;
            p.y = Mathf.Round(p.y / UIKit.Px) * UIKit.Px;
            rt.anchoredPosition = k >= 1f ? home : p;
            group.alpha = Mathf.Clamp01(k * 2.5f);
        }
    }

    /// <summary>Counts a number up after a delay (unscaled), easing out, and punches when it lands.</summary>
    public class CountUp : MonoBehaviour
    {
        Text text;
        int target;
        float delay, seconds, t0;
        Func<int, string> format;
        bool running;
        int shown = int.MinValue;

        public void Begin(int target, float delay, float seconds, Func<int, string> format)
        {
            text = GetComponent<Text>();
            this.target = target; this.delay = delay; this.seconds = Mathf.Max(0.01f, seconds); this.format = format;
            t0 = Time.unscaledTime;
            running = true;
            shown = int.MinValue;
            Set(0);
        }

        // only rebuilds the string when the shown number changes
        void Set(int v)
        {
            if (v == shown || text == null) return;
            shown = v;
            text.text = format != null ? format(v) : v.ToString();
        }

        void Update()
        {
            if (!running) return;
            float k = Mathf.Clamp01((Time.unscaledTime - t0 - delay) / seconds);
            if (Time.unscaledTime - t0 < delay) return;
            float e = 1f - Mathf.Pow(1f - k, 3f);
            Set(Mathf.RoundToInt(target * e));
            if (k >= 1f)
            {
                running = false;
                Set(target);
                if (target != 0) UIKit.Punch(this, 0.3f, 0.22f);
            }
        }
    }

    /// <summary>A scale punch that settles back (unscaled).</summary>
    public class Punch : MonoBehaviour
    {
        Vector3 baseScale = Vector3.one;
        bool hasBase;
        float t = 1f, seconds = 0.2f, amount;

        public void Play(float amount, float seconds)
        {
            if (!hasBase) { baseScale = transform.localScale; hasBase = true; }
            this.amount = amount; this.seconds = Mathf.Max(0.01f, seconds); t = 0f;
            enabled = true;
        }

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
            float k = (1f - t) * (1f - t);
            transform.localScale = baseScale * (1f + amount * k);
        }

        void OnDisable() { if (hasBase) { transform.localScale = baseScale; t = 1f; } }
    }

    /// <summary>Buttons feel physical: they lift 3% under the pointer and sink 6% (shadow tucked in) while pressed.</summary>
    public class ButtonFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        Selectable sel;
        Shadow shadow;
        Vector2 shadowBase;
        bool over, down;
        float scale = 1f;

        void Awake()
        {
            sel = GetComponent<Selectable>();
            foreach (var c in GetComponents<Shadow>()) if (c.GetType() == typeof(Shadow)) { shadow = c; shadowBase = c.effectDistance; break; }
        }

        public void OnPointerEnter(PointerEventData e) => over = true;
        public void OnPointerExit(PointerEventData e) { over = false; down = false; }
        public void OnPointerDown(PointerEventData e) => down = true;
        public void OnPointerUp(PointerEventData e) => down = false;

        void OnDisable()
        {
            over = down = false;
            scale = 1f;
            transform.localScale = Vector3.one;
            if (shadow != null) shadow.effectDistance = shadowBase;
        }

        void Update()
        {
            bool live = sel == null || sel.IsInteractable();
            float target = !live ? 1f : down ? 0.94f : over ? 1.03f : 1f;
            if (Mathf.Abs(scale - target) < 0.001f && Mathf.Approximately(transform.localScale.x, target)) return;
            scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime));
            if (Mathf.Abs(scale - target) < 0.002f) scale = target;
            transform.localScale = new Vector3(scale, scale, 1f);
            if (shadow != null) shadow.effectDistance = live && down ? shadowBase * 0.34f : shadowBase;
        }
    }

    /// <summary>An alpha breath in 4 hard steps (glows, prompts), unscaled.</summary>
    public class Breathe : MonoBehaviour
    {
        public float Min = 0.45f, Max = 1f, Period = 2.4f;
        Graphic g;
        float a0;

        void Awake() { g = GetComponent<Graphic>(); if (g != null) a0 = g.color.a; }

        void Update()
        {
            if (g == null) return;
            float s = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Period);
            s = Mathf.Round(s * 4f) / 4f;
            var c = g.color;
            c.a = a0 * Mathf.Lerp(Min, Max, s);
            g.color = c;
        }
    }
}
