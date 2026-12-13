using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// A sprite sheet baked from the approved art (Resources/Characters/&lt;name&gt;.png + .json, written by
    /// the art engine's export_unity.mjs). Frames are trimmed with a foot pivot and a baked floor shadow,
    /// at the true game scale (7.8 u = 270 px). Clips are stored direction-major.
    /// Directions for the witch and the Stag: 0 down, 1 down-right, 2 right, 3 up-right, 4 up, 5 up-left,
    /// 6 left, 7 down-left. Horde clips have two: 0 right, 1 left.
    /// </summary>
    public sealed class CharacterSheet
    {
        [Serializable] class FrameData { public int x, y, w, h; public float px, py, lx, ly; }
        [Serializable] class Data { public string name; public float ppu; public int width, height; public FrameData[] frames; public Clip[] clips; }

        [Serializable]
        public class Clip
        {
            public string name;
            public int dirs, count, start;
            /// <summary>Frames per second when standing or at its own cadence.</summary>
            public float fps;
            /// <summary>Distance in u covered per loop of the clip (0 = not a walk). Walks are stride-locked to speed.</summary>
            public float stride;
            /// <summary>Cap for stride-locked playback, so fast movers don't blur.</summary>
            public float maxFps;
            public bool loop;
            public float Duration => count / Mathf.Max(0.01f, fps);
        }

        static readonly Dictionary<string, CharacterSheet> cache = new Dictionary<string, CharacterSheet>();

        public string Name { get; private set; }
        public Sprite[] Frames { get; private set; }
        public Clip[] Clips { get; private set; }
        public float PixelsPerUnit { get; private set; }
        Vector2[] lantern;
        readonly Dictionary<string, int> index = new Dictionary<string, int>();
        readonly Dictionary<Sprite, int> frameOf = new Dictionary<Sprite, int>();

        /// <summary>Loads (once) a baked sheet. Returns null if it is missing, so callers fall back to the placeholders.</summary>
        public static CharacterSheet Load(string name)
        {
            if (cache.TryGetValue(name, out var s)) return s;
            var json = Resources.Load<TextAsset>("Characters/" + name);
            var tex = Resources.Load<Texture2D>("Characters/" + name);
            if (json == null || tex == null)
            {
                Debug.LogWarning($"Hearthwitch: character sheet '{name}' not found in Resources/Characters.");
                cache[name] = null;
                return null;
            }
            var d = JsonUtility.FromJson<Data>(json.text);
            s = new CharacterSheet { Name = d.name, Clips = d.clips, PixelsPerUnit = d.ppu };
            s.Frames = new Sprite[d.frames.Length];
            s.lantern = new Vector2[d.frames.Length];
            for (int i = 0; i < d.frames.Length; i++)
            {
                var f = d.frames[i];
                s.Frames[i] = Sprite.Create(tex, new Rect(f.x, f.y, f.w, f.h), new Vector2(f.px, f.py), d.ppu, 0, SpriteMeshType.FullRect);
                s.Frames[i].name = $"{name}_{i}";
                s.lantern[i] = new Vector2(f.lx, f.ly) / d.ppu;
                s.frameOf[s.Frames[i]] = i;
            }
            for (int i = 0; i < s.Clips.Length; i++) s.index[s.Clips[i].name] = i;
            cache[name] = s;
            return s;
        }

        public int ClipIndex(string clip) => index.TryGetValue(clip, out var i) ? i : -1;

        int FrameIndex(int clip, int dir, int frame)
        {
            var c = Clips[clip];
            dir = Mathf.Clamp(dir, 0, c.dirs - 1);
            frame = c.loop ? ((frame % c.count) + c.count) % c.count : Mathf.Clamp(frame, 0, c.count - 1);
            return c.start + dir * c.count + frame;
        }

        public Sprite Get(int clip, int dir, int frame) => Frames[FrameIndex(clip, dir, frame)];

        /// <summary>The frame at a loop phase in [0, 1).</summary>
        public Sprite AtPhase(int clip, int dir, float phase) => Get(clip, dir, Mathf.FloorToInt(phase * Clips[clip].count));

        /// <summary>The lantern's offset from the feet, in u (witch frames only).</summary>
        public Vector2 Lantern(int clip, int dir, int frame) => lantern[FrameIndex(clip, dir, frame)];

        /// <summary>The lantern offset of a frame of this sheet (zero for other sprites).</summary>
        public Vector2 LanternOf(Sprite s) => s != null && frameOf.TryGetValue(s, out var i) ? lantern[i] : Vector2.zero;

        /// <summary>
        /// Loops per second for a walk at `speed` u/s: the feet plant as they did in the approved style
        /// frames (stride-locked), never slower than the clip's own cadence, capped at maxFps.
        /// </summary>
        public static float LoopsPerSecond(Clip c, float speed)
        {
            float fps = c.fps;
            if (c.stride > 0f && speed > 0f) fps = Mathf.Max(fps, speed / c.stride * c.count);
            if (c.maxFps > 0f) fps = Mathf.Min(fps, Mathf.Max(c.fps, c.maxFps));
            return fps / c.count;
        }

        /// <summary>8-way facing from a world velocity (y up), in the sheet's direction order.</summary>
        public static int Dir8(Vector2 v)
        {
            float a = Mathf.Atan2(v.x, -v.y);
            return ((Mathf.RoundToInt(a / (Mathf.PI / 4f)) % 8) + 8) % 8;
        }
    }

    /// <summary>The SpriteFlash material and the colours that drive it (see SpriteFlash.shader).</summary>
    public static class SpriteFx
    {
        /// <summary>Plain sprite.</summary>
        public static readonly Color None = Color.white;
        /// <summary>Full flash in the material's Flash B colour (white for her, Parchment for the horde).</summary>
        public static readonly Color FlashB = new Color(0f, 1f, 1f, 1f);
        /// <summary>Full flash in Flash A (Flame White): the first half of a hit.</summary>
        public static readonly Color FlashA = new Color(0f, 1f, 0f, 1f);
        /// <summary>Frost-tinted (frozen enemies).</summary>
        public static readonly Color Frozen = new Color(1f, 0f, 1f, 1f);

        static Material witch, horde, fx, add;

        static Material Make(string name, Color flashB)
        {
            var shader = Resources.Load<Shader>("Shaders/SpriteFlash");
            if (shader == null) { Debug.LogWarning("Hearthwitch: SpriteFlash shader missing."); return null; }
            var m = new Material(shader) { name = name };
            m.SetColor("_FlashA", new Color32(0xFF, 0xF2, 0xD6, 0xFF)); // Flame White
            m.SetColor("_FlashB", flashB);
            m.SetColor("_Frozen", new Color32(0xB8, 0xE8, 0xFF, 0xFF)); // the frost tint EnemyManager already used
            return m;
        }

        /// <summary>Her material: hit flicker is pure white, as the art bible's "her damage" row says.</summary>
        public static Material Witch => witch != null ? witch : (witch = Make("WitchSprite", Color.white));

        /// <summary>Her powers' bodies (no flash; colour.a fades them).</summary>
        public static Material Fx
        {
            get
            {
                if (fx != null) return fx;
                fx = Make("FxSprite", Color.white);
                // translucent effect pixels: closer to how they looked composited in sRGB by the art engine
                if (fx != null && QualitySettings.activeColorSpace == ColorSpace.Linear) fx.SetFloat("_AlphaCurve", 1.4f);
                return fx;
            }
        }

        /// <summary>The light layer: added onto what is below (the engine's light buffer).</summary>
        public static Material Add
        {
            get
            {
                if (add != null) return add;
                var shader = Resources.Load<Shader>("Shaders/SpriteAdd");
                if (shader == null) { Debug.LogWarning("Hearthwitch: SpriteAdd shader missing."); return null; }
                return add = new Material(shader) { name = "FxLight" };
            }
        }

        static Material after;

        /// <summary>The Stag's charge afterimages: its body as solid Blight violet (Flash A at colour (0,1,0,a)); colour.a fades them.</summary>
        public static Material Afterimage
        {
            get
            {
                if (after != null) return after;
                after = Make("StagAfterimage", Color.white);
                if (after != null) after.SetColor("_FlashA", new Color32(0x82, 0x00, 0x9C, 0xFF));
                return after;
            }
        }

        /// <summary>The horde's material: hits flash Flame White, then Parchment.</summary>
        public static Material Horde => horde != null ? horde : (horde = Make("HordeSprite", new Color32(0xD9, 0xC9, 0xA3, 0xFF)));
    }
}
