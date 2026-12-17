using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>Which power-up plays. Full: her first evolution of the run. Repeat: later evolutions (shorter charge,
    /// same climax). Mini: after an ordinary level-up card, in real time, nothing frozen and no pose.</summary>
    public enum SurgeKind { Full, Repeat, Mini }

    /// <summary>
    /// The power-up's beats, seconds on the surge clock (unscaled time; design/art/surge/surge-direction.md).
    /// The run is frozen from 0 until Release (Full and Repeat); at Release time resumes, so the shockwave throws
    /// the horde back as play restarts. Layers keep animating until End (the afterglow runs into play).
    /// </summary>
    public sealed class SurgeBeats
    {
        /// <summary>Clench: the world has dimmed; she bows, the first tremor.</summary>
        public float Clench;
        /// <summary>Gather: wind and motes pulled in, pebbles lift, cracks start, tremor grows.</summary>
        public float Gather;
        /// <summary>The aura ignites in three stepped tiers (each shorter than the last).</summary>
        public float Tier1, Tier2, Tier3;
        /// <summary>Hit-stop: everything holds; the darkest frame; she is a white-hot silhouette.</summary>
        public float HitStop;
        /// <summary>Release: the burst. Shockwave, beam, debris blasted, enemies thrown, time resumes.</summary>
        public float Release;
        /// <summary>The burst has landed; the afterglow follows her into play.</summary>
        public float Settle;
        /// <summary>Everything is gone; the conductor cleans up.</summary>
        public float End;

        public static readonly SurgeBeats Full = new SurgeBeats
        { Clench = 0.15f, Gather = 0.35f, Tier1 = 0.85f, Tier2 = 1.25f, Tier3 = 1.55f, HitStop = 1.80f, Release = 1.95f, Settle = 2.45f, End = 4.5f };

        public static readonly SurgeBeats Repeat = new SurgeBeats
        { Clench = 0.05f, Gather = 0.12f, Tier1 = 0.40f, Tier2 = 0.62f, Tier3 = 0.80f, HitStop = 0.95f, Release = 1.07f, Settle = 1.50f, End = 3.8f };

        /// <summary>Mini: everything has "already" charged; it starts at the release (a flare, a small ring, a glint).</summary>
        public static readonly SurgeBeats Mini = new SurgeBeats
        { Clench = 0f, Gather = 0f, Tier1 = 0f, Tier2 = 0f, Tier3 = 0f, HitStop = 0f, Release = 0f, Settle = 0.35f, End = 1.6f };
    }

    /// <summary>Sorting orders of the power-up, back to front, around her body (Sorting.Player = 30).</summary>
    public static class SurgeOrder
    {
        /// <summary>The darkness over the ground, pickups and the horde, the Stag's body (Enemies + 5) included
        /// (not over her or her light).</summary>
        public const int Dim = Sorting.Enemies + 6;           // 26
        /// <summary>Cracks, crater, dust, ground glow, ground rings: lit by her, so above the darkness.</summary>
        public const int Ground = Sorting.Enemies + 7;        // 27
        /// <summary>Debris and shadows behind her (higher on screen than her feet).</summary>
        public const int DebrisBack = Sorting.Enemies + 7;    // 27
        /// <summary>The aura behind her body.</summary>
        public const int AuraBack = Sorting.Player - 2;       // 28
        /// <summary>Her rim light / outline copies, right behind her body.</summary>
        public const int Rim = Sorting.Player - 1;            // 29
        /// <summary>Her body (for reference; the conductor never changes it).</summary>
        public const int Witch = Sorting.Player;              // 30
        /// <summary>White-hot silhouette over her body (hit-stop) and front aura tongues.</summary>
        public const int AuraFront = Sorting.Player + 1;      // 31
        public const int Lightning = Sorting.Player + 2;      // 32
        /// <summary>Debris in front of her (lower on screen).</summary>
        public const int Debris = Sorting.Player + 3;         // 33
        public const int Beam = Sorting.Player + 4;           // 34
        public const int Sparks = Sorting.Player + 5;         // 35
        /// <summary>Screen-space pieces (bars, ink cut) over everything in the world, HP bar included.</summary>
        public const int Screen = Sorting.Overhead + 20;      // 70
    }

    /// <summary>
    /// What every layer of the power-up shares: where she is, the beats, the clock, the camera controls and a few
    /// services (baking pixel sprites, renderers, cleanup). World units; art pixels are 1/35 u (Ppu).
    /// </summary>
    public sealed class SurgeContext
    {
        // ---------- Constants ----------
        /// <summary>World art pixels per unit (the FX bake; her sheet is 34.6). Snap positions to 1/Ppu.</summary>
        public const float Ppu = 35f;
        /// <summary>One art pixel in world units.</summary>
        public const float Px = 1f / Ppu;

        // ---------- Palette (art bible: no red; violet is the Blight's, never hers) ----------
        public static readonly Color32 FlameWhite = new Color32(0xFF, 0xF2, 0xD6, 0xFF);
        public static readonly Color32 GoldLight = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        public static readonly Color32 Gold = new Color32(0xFF, 0xC8, 0x57, 0xFF);
        public static readonly Color32 GoldDark = new Color32(0xB9, 0x86, 0x2E, 0xFF);
        public static readonly Color32 TealLight = new Color32(0xA8, 0xF0, 0xDC, 0xFF);
        public static readonly Color32 Teal = new Color32(0x5F, 0xE0, 0xC0, 0xFF);
        public static readonly Color32 TealDark = new Color32(0x1E, 0x5A, 0x50, 0xFF);
        public static readonly Color32 Ink = new Color32(0x0B, 0x0A, 0x0E, 0xFF);
        public static readonly Color32 IronChar = new Color32(0x1A, 0x17, 0x14, 0xFF);
        public static readonly Color32 Stone = new Color32(0x5A, 0x55, 0x4C, 0xFF);
        public static readonly Color32 Bone = new Color32(0xC8, 0xBC, 0xA0, 0xFF);

        // ---------- Who and what ----------
        public SurgeKind Kind;
        public bool Mini => Kind == SurgeKind.Mini;
        public SurgeBeats B;
        /// <summary>The weapon family's accent ramp (light, mid, dark). Teal and gold stay hers; the accent tints sparks.</summary>
        public Color AccentLight, Accent, AccentDark;

        /// <summary>World-fixed, at her feet where it started (snapped). Cracks, crater, rings, debris, beam.</summary>
        public Transform Anchor;
        /// <summary>Moves with her feet every frame (snapped). Aura, rim, lightning, afterglow.</summary>
        public Transform Follow;
        /// <summary>Child of the camera at its centre (z = 0 plane): screen-space pieces (bars, ink cut). It shakes and
        /// zooms with the camera; size things by ViewHalfHeight / ViewHalfWidth (current, zoom included).</summary>
        public Transform Screen;
        public Vector2 Origin;
        public Vector2 WitchPos;

        /// <summary>Her body renderer (sprite changes every frame; copy .sprite each Tick). Null without character art.</summary>
        public SpriteRenderer Body;
        /// <summary>The "Visual" transform the conductor jitters for the tremor.</summary>
        public Transform Visual;
        /// <summary>Approximate centre of her body above her feet, and her height (u), for aura and rim sizing.</summary>
        public Vector2 BodyCentre = new Vector2(0f, 0.85f);
        public float BodyHeight = 1.8f;

        // ---------- Clock ----------
        /// <summary>Surge clock (s). Prev is last frame's value (see Crossed).</summary>
        public float T, Prev;
        /// <summary>Unscaled frame time, clamped to 0.05. Zero while a debug hold freezes the clock.</summary>
        public float Dt;
        /// <summary>Frame time for things that move: 0 during the hit-stop (everything holds), else Dt.</summary>
        public float FxDt => InHitStop ? 0f : Dt;
        public bool InHitStop => !Mini && T >= B.HitStop && T < B.Release;
        public bool Released => T >= B.Release;
        /// <summary>True once the player tapped to skip the charge (the clock jumped to HitStop).</summary>
        public bool Skipped;
        /// <summary>Set by the reduce-flashing setting (none yet): swap white flashes for a dim.</summary>
        public bool ReduceFlashing;
        /// <summary>0 before Tier1, 1/2/3 in the tiers (and after).</summary>
        public int Tier => Mini ? 3 : T >= B.Tier3 ? 3 : T >= B.Tier2 ? 2 : T >= B.Tier1 ? 1 : 0;
        /// <summary>Charge 0..1 from Gather to HitStop (eased in, so the end races). 1 after.</summary>
        public float Charge => Mini ? 1f : EaseIn(Phase(B.Gather, B.HitStop));

        // ---------- Camera (applied by the conductor every frame) ----------
        /// <summary>Camera zoom multiplier on its orthographic size (below 1 = closer). The camera layer owns it.</summary>
        public float ZoomMul = 1f;
        /// <summary>Extra camera offset (u), e.g. a lift to frame her body. The camera layer owns it.</summary>
        public Vector2 CamLift;
        /// <summary>Trauma 0..1: shake = 0.35 u x trauma^2 (Perlin). Decays 1.5/s down to TraumaFloor. 0 shake in hit-stop.</summary>
        public float Trauma, TraumaFloor;
        public void AddTrauma(float amount) => Trauma = Mathf.Min(1f, Trauma + amount);
        /// <summary>Current visible half-height / half-width of the view (u), zoom included.</summary>
        public float ViewHalfHeight, ViewHalfWidth;

        // ---------- Helpers ----------
        /// <summary>0..1 progress of the clock between a and b (clamped).</summary>
        public float Phase(float a, float b) => b <= a ? (T >= a ? 1f : 0f) : Mathf.Clamp01((T - a) / (b - a));
        /// <summary>True on the one frame the clock passes t (also when a skip jumps over it). On the first Tick
        /// Prev is just below 0, so Crossed(0) fires once (the Mini kind's beats are all 0).</summary>
        public bool Crossed(float t) => Prev < t && T >= t;

        public static float Snap(float v) => Mathf.Round(v * Ppu) / Ppu;
        public static Vector2 Snap(Vector2 v) => new Vector2(Snap(v.x), Snap(v.y));
        public static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
        public static float EaseIn(float t) => t * t;
        public static float EaseInOut(float t) => t < 0.5f ? 2f * t * t : 1f - 2f * (1f - t) * (1f - t);
        public static float EaseOutBack(float t) { float c = 1.70158f; t -= 1f; return 1f + (c + 1f) * t * t * t + c * t * t; }

        static readonly int[] Bayer4 = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        /// <summary>4x4 Bayer threshold 0..15 for ordered dithering.</summary>
        public static int Bayer(int x, int y) => Bayer4[(y & 3) * 4 + (x & 3)];

        readonly List<Object> owned = new List<Object>(32);
        /// <summary>Registers a texture/sprite/material made for this surge; destroyed when it ends.</summary>
        public T Own<T>(T o) where T : Object { if (o != null) owned.Add(o); return o; }
        internal void ReleaseOwned()
        {
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
        }

        /// <summary>Bakes pixels into a point-filtered sprite at Ppu (owned: destroyed at the end). Row 0 is the bottom.</summary>
        public Sprite Bake(int w, int h, Color32[] px, Vector2 pivot, string name = "Surge")
        {
            var tex = Own(new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name });
            tex.SetPixels32(px);
            tex.Apply(false, false);
            var s = Own(Sprite.Create(tex, new Rect(0, 0, w, h), pivot, Ppu, 0, SpriteMeshType.FullRect));
            s.name = name;
            return s;
        }

        /// <summary>A writable canvas texture for per-frame redraws (SetPixels32 + Apply(false)); owned.</summary>
        public Texture2D Canvas(int w, int h, string name = "SurgeCanvas")
            => Own(new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name });

        /// <summary>A sprite over a whole canvas texture (owned), pivot in 0..1.</summary>
        public Sprite SpriteOf(Texture2D tex, Vector2 pivot)
            => Own(Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, Ppu, 0, SpriteMeshType.FullRect));

        /// <summary>A SpriteRenderer child of parent (Anchor, Follow or Screen) at a sorting order. Material null = default sprite.</summary>
        public SpriteRenderer Renderer(string name, Transform parent, Sprite sprite, int order, Material mat = null)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(parent, false);
            r.sprite = sprite;
            r.sortingOrder = order;
            if (mat != null) r.sharedMaterial = mat;
            return r;
        }

        /// <summary>One white art pixel (pivot bottom-left), for tinted dots and solid blocks (scale it).</summary>
        public Sprite Pixel => pixel != null ? pixel : (pixel = Bake(1, 1, new[] { new Color32(255, 255, 255, 255) }, Vector2.zero, "SurgePixel"));
        Sprite pixel;

        static Material silhouette;
        /// <summary>Draws a sprite's solid body as SpriteRenderer.color (floor shadow dropped). Use with Body.sprite copies.</summary>
        public static Material Silhouette
        {
            get
            {
                if (silhouette != null) return silhouette;
                var sh = Resources.Load<Shader>("Shaders/SpriteSilhouette");
                if (sh == null) { Debug.LogWarning("Hearthwitch: SpriteSilhouette shader missing."); return null; }
                return silhouette = new Material(sh) { name = "SurgeSilhouette" };
            }
        }

        /// <summary>Additive light (SpriteFx.Add): use sparingly, for glows over the darkness.</summary>
        public static Material Add => SpriteFx.Add;
    }

    /// <summary>One self-contained part of the power-up. The conductor calls Build once, Tick every frame (also in
    /// the hit-stop: use ctx.FxDt for motion), Skip when a tap jumps the clock to HitStop, and End before it
    /// destroys everything under Anchor / Follow / Screen. A layer that throws is switched off and logged once.</summary>
    public abstract class SurgeLayer
    {
        public abstract void Build(SurgeContext ctx);
        public abstract void Tick(SurgeContext ctx);
        public virtual void Skip(SurgeContext ctx) { }
        public virtual void End(SurgeContext ctx) { }
    }
}
