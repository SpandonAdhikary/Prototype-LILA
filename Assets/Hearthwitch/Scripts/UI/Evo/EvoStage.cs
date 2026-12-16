using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// The beats of the evolution reveal, in unscaled seconds from the moment the Evolution card is taken.
    /// Every layer reads these; only the conductor (EvolutionReveal) changes them.
    /// </summary>
    public static class EvoBeat
    {
        /// <summary>Darkness falls over the frozen run.</summary>
        public const float Open = 0f;
        /// <summary>The weapon (gold plate) and its passive (teal plate) are shown apart.</summary>
        public const float Present = 0.2f;
        /// <summary>They begin to circle and draw together; energy gathers at the centre.</summary>
        public const float Charge = 0.6f;
        /// <summary>A short held breath (hit-stop) before the burst: everything freezes, brightest.</summary>
        public const float HitStop = 1.3f;
        /// <summary>The burst: flash, shockwave, the evolved weapon is forged.</summary>
        public const float Impact = 1.4f;
        /// <summary>The evolved weapon's name lands.</summary>
        public const float Name = 1.55f;
        /// <summary>Everything has landed; layers idle (shimmer, embers, breathing light) until the tap.</summary>
        public const float Settle = 2.15f;
        /// <summary>Input before this is ignored (the tap that picked the card must not skip the reveal).</summary>
        public const float TapGuard = 0.35f;
        /// <summary>With no tap, the reveal closes by itself this long after it settles.</summary>
        public const float AutoAfterSettle = 4.0f;
        /// <summary>A tap only closes once the reveal has been settled this long.</summary>
        public const float CloseGuard = 0.4f;
        /// <summary>The second and later evolutions of a run play their beats this much faster (to Settle).</summary>
        public const float RepeatSpeed = 2.0f;
        /// <summary>The close: everything but the evolved icon fades while the icon flies to its HUD slot.</summary>
        public const float CloseSeconds = 0.35f;
    }

    /// <summary>
    /// What every layer of the reveal shares: the draw-order layers, who is evolving, the family accent,
    /// the clock and a few services (shake, cleanup). Coordinates are reference units, origin top-left, y down
    /// (UIKit.Place), on the 1080 x 1920 HUD column.
    /// </summary>
    public sealed class EvoContext
    {
        /// <summary>The darkness over the run: full screen, NOT shaken (so the screen edges never show the run). Backdrop only.</summary>
        public RectTransform Under;
        /// <summary>Everything else, shaken by Shake().</summary>
        public RectTransform Root;
        /// <summary>Draw order, back to front, all full-screen stretched rects under Root:
        /// Back (rays, sigil) - Mid (fusion, charge) - Icon (the evolved weapon) - Front (particles, shockwaves)
        /// - Text (name, recipe, description; its own nested Canvas so the animated layers don't rebuild its outlined text)
        /// - Top (impact frame, flash).</summary>
        public RectTransform Back, Mid, Icon, Front, Text, Top;

        public WeaponDef From, Evolved;
        public PassiveDef Passive;

        /// <summary>The evolution family's accent ramp (light, mid, dark). Gold stays the hero colour; the accent tints.</summary>
        public Color AccentLight, Accent, AccentDark;

        /// <summary>Where the weapons meet and the evolved weapon is forged.</summary>
        public static readonly Vector2 Center = new Vector2(540f, 800f);

        /// <summary>Unscaled seconds since the reveal began (see EvoBeat), and since the last frame (clamped to 1/20 s).</summary>
        public float T, Dt;

        /// <summary>True once the player skipped ahead: layers must already show their settled state.</summary>
        public bool Skipped;

        /// <summary>The reveal is closing (fading out).</summary>
        public bool Closing;

        /// <summary>The HUD slot that now holds the evolved weapon, in reveal coordinates (reference units, y down),
        /// for the icon's flight home on Close; HasHudSlot is false when it is not on the HUD.</summary>
        public Vector2 HudSlot;
        public bool HasHudSlot;

        /// <summary>Which evolution of this run this is (1 = the first). Later ones play their beats faster.</summary>
        public int Count;

        /// <summary>Accessibility: no strong flashes, shakes or flying particles (follow it in every layer).</summary>
        public bool ReduceFlashing;

        /// <summary>0..1 across [from, to] of the clock.</summary>
        public float Phase(float from, float to) => Mathf.Clamp01((T - from) / Mathf.Max(0.0001f, to - from));

        /// <summary>True on the first frame at or after `beat` (each layer can use it to fire one-shot things).</summary>
        public bool Crossed(float beat) => T >= beat && T - Dt < beat;

        float shakeAmount, shakeUntil, shakeLength = 0.1f;
        readonly List<Object> owned = new List<Object>();

        /// <summary>Shakes the whole reveal by up to `amount` reference units (snapped to the pixel grid), decaying over `seconds`.
        /// A weaker shake never cuts a stronger one short.</summary>
        public void Shake(float amount, float seconds)
        {
            if (amount < CurrentShake()) return;
            shakeAmount = amount;
            shakeLength = Mathf.Max(0.01f, seconds);
            shakeUntil = T + shakeLength;
        }

        float CurrentShake()
        {
            float left = shakeUntil - T;
            return left <= 0f ? 0f : shakeAmount * left / shakeLength;
        }

        /// <summary>Called by the conductor each frame.</summary>
        public void UpdateShake()
        {
            if (Root == null) return;
            float a = CurrentShake();
            Root.anchoredPosition = a <= 0f ? Vector2.zero : new Vector2(Snap(Random.Range(-a, a)), Snap(Random.Range(-a, a)));
        }

        /// <summary>Registers a per-play Texture2D / Sprite / Material for destruction when the reveal closes.
        /// (Prefer static caches for things that never change between plays.)</summary>
        public T Own<T>(T o) where T : Object { if (o != null) owned.Add(o); return o; }

        /// <summary>Called by the conductor after the reveal is destroyed.</summary>
        public void ReleaseOwned()
        {
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
        }

        /// <summary>Snaps a reference-unit value to the 4-unit pixel grid.</summary>
        public static float Snap(float v) => Mathf.Round(v / UIKit.Px) * UIKit.Px;
        public static Vector2 Snap(Vector2 v) => new Vector2(Snap(v.x), Snap(v.y));

        /// <summary>Places a rect centred at reference point p (y down) with size w x h, snapped.</summary>
        public static void At(RectTransform rt, Vector2 p, float w, float h) => UIKit.Place(rt, Snap(p.x), Snap(p.y), w, h);

        /// <summary>A raycast-free Image on a layer.</summary>
        public static Image NewImage(RectTransform layer, string name, Sprite sprite, Color color)
        {
            var img = UIKit.Image(layer, name, color, sprite);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A point-filtered, clamped texture of w x h (register per-play ones with Own).</summary>
        public static Texture2D NewTexture(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };

        /// <summary>A full-rect sprite of a texture, pivot centred.</summary>
        public static Sprite NewSprite(Texture2D tex) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

        public static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
        public static float EaseIn(float t) { t = Mathf.Clamp01(t); return t * t; }
        public static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f; }
        public static float EaseOutBack(float t, float s = 1.70158f) { t = Mathf.Clamp01(t) - 1f; return t * t * ((s + 1f) * t + s) + 1f; }

        /// <summary>The accent ramp of an evolution family, keyed by the base weapon's id.</summary>
        public static void AccentFor(string baseId, out Color light, out Color mid, out Color dark)
        {
            switch (baseId)
            {
                case "thorn_bolt": light = Hex(0xC8, 0xB4, 0x8A); mid = Hex(0x9A, 0x6A, 0x3A); dark = Hex(0x6E, 0x4A, 0x2A); break;      // bark
                case "spore_flask": light = Hex(0xC8, 0xE6, 0x8A); mid = Hex(0xA8, 0xE8, 0x3A); dark = Hex(0x4E, 0x6E, 0x32); break;     // spore lime
                case "frostdew_vial": light = Hex(0xDD, 0xF4, 0xFF); mid = Hex(0x8F, 0xD8, 0xE8); dark = Hex(0x4A, 0x7C, 0xB0); break;   // ice cyan
                case "moonlight_wisps": light = Hex(0xE6, 0xF4, 0xF2); mid = Hex(0x5F, 0xE0, 0xC0); dark = Hex(0x12, 0x70, 0x66); break; // moon white, teal
                case "dawn_nova": light = Hex(0xF2, 0xA6, 0x4E); mid = Hex(0xF2, 0x8C, 0x28); dark = Hex(0x7A, 0x3A, 0x18); break;       // ember orange
                case "bramble_ball": light = Hex(0xC8, 0xC2, 0xB0); mid = Hex(0x8C, 0x87, 0x78); dark = Hex(0x5E, 0x5A, 0x50); break;    // stone
                default: light = UIKit.GoldLight; mid = UIKit.HearthGold; dark = UIKit.GoldDark; break;
            }
        }

        static Color Hex(byte r, byte g, byte b) => new Color32(r, g, b, 0xFF);
    }

    /// <summary>
    /// One layer of the evolution reveal (backdrop, rays, fusion, impact, ...). The conductor creates every layer,
    /// calls Build once, Tick every frame (ctx.T advancing on unscaled time while the run is frozen),
    /// SkipToSettle when the player taps before EvoBeat.Settle, and Close when the reveal fades out.
    /// A layer only creates objects under the layers of the context, never elsewhere, and allocates nothing per frame.
    /// </summary>
    public abstract class EvoLayer
    {
        public abstract void Build(EvoContext c);
        public abstract void Tick(EvoContext c);
        /// <summary>Jump straight to the settled (post-Settle) look: no flash, no burst replay.</summary>
        public virtual void SkipToSettle(EvoContext c) { }
        /// <summary>The reveal starts fading out (CloseSeconds); objects are destroyed with the root afterwards.</summary>
        public virtual void Close(EvoContext c) { }
    }
}
