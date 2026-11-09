using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Generates the placeholder shapes at runtime: white, 256 x 256 px, 256 pixels per unit,
    /// so a sprite at scale 1 is 1 u wide. Colour is set on the SpriteRenderer.
    /// </summary>
    public static class ShapeLibrary
    {
        const int Size = 256;
        static readonly Dictionary<ShapeType, Sprite> cache = new Dictionary<ShapeType, Sprite>();
        static Sprite meadow;

        static readonly Dictionary<ShapeType, Sprite> outlinedCache = new Dictionary<ShapeType, Sprite>();

        public static Sprite Get(ShapeType shape) => Build(shape, false);

        /// <summary>Same shape with a darker rim baked in, so overlapping enemies still read as individuals.</summary>
        public static Sprite GetOutlined(ShapeType shape) => Build(shape, true);

        static Sprite Build(ShapeType shape, bool outlined)
        {
            var cacheFor = outlined ? outlinedCache : cache;
            if (cacheFor.TryGetValue(shape, out var s) && s != null) return s;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Shape_" + shape, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // p in [-1, 1], signed distance in the same units (negative = inside)
                float px01 = (x + 0.5f) / Size * 2f - 1f, py01 = (y + 0.5f) / Size * 2f - 1f;
                float d = Distance(shape, new Vector2(px01, py01));
                float a = Mathf.Clamp01(0.5f - d * Size * 0.5f);
                byte v = 255;
                if (outlined)
                {
                    // Rim band about 9% of the radius wide, at 45% brightness (the tint multiplies it).
                    float rim = Mathf.Clamp01((d + 0.09f) * Size * 0.5f + 0.5f);
                    v = (byte)Mathf.Lerp(255f, 115f, rim);
                }
                px[y * Size + x] = new Color32(v, v, v, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size, 0, SpriteMeshType.FullRect);
            s.name = tex.name + (outlined ? "_Outlined" : "");
            cacheFor[shape] = s;
            return s;
        }

        static float Distance(ShapeType shape, Vector2 p)
        {
            switch (shape)
            {
                case ShapeType.Circle: return p.magnitude - 0.98f;
                case ShapeType.Ring: return Mathf.Abs(p.magnitude - 0.9f) - 0.08f;
                case ShapeType.Square: return Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) - 0.98f;
                case ShapeType.Diamond: return (Mathf.Abs(p.x) + Mathf.Abs(p.y) - 0.98f) * 0.7071f;
                case ShapeType.Hexagon:
                {
                    Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
                    return Mathf.Max(q.x * 0.866f + q.y * 0.5f, q.y) - 0.9f;
                }
                case ShapeType.Triangle:
                {
                    // Upward triangle inscribed in the square.
                    float d1 = -p.y - 0.85f;
                    float d2 = (p.x * 0.894f + p.y * 0.447f) - 0.45f;
                    float d3 = (-p.x * 0.894f + p.y * 0.447f) - 0.45f;
                    return Mathf.Max(d1, Mathf.Max(d2, d3));
                }
            }
            return 1f;
        }

        /// <summary>Green meadow tile, 4 x 4 u, with lighter and darker specks.</summary>
        public static Sprite Meadow()
        {
            if (meadow != null) return meadow;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Meadow", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat
            };
            var baseCol = new Color32(0x3E, 0x6B, 0x3A, 255);
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = baseCol;
            var rng = new System.Random(7);
            for (int k = 0; k < 70; k++)
            {
                int cx = rng.Next(n), cy = rng.Next(n);
                bool light = rng.NextDouble() < 0.5;
                var c = light ? new Color32(0x4D, 0x7E, 0x45, 255) : new Color32(0x33, 0x5A, 0x30, 255);
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                    px[((cy + dy) % n) * n + (cx + dx) % n] = c;
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            meadow = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 4f, 0, SpriteMeshType.FullRect);
            return meadow;
        }

        /// <summary>Creates a GameObject with a coloured placeholder sprite. Size is the diameter in u.</summary>
        public static SpriteRenderer MakeSprite(string name, ShapeType shape, Color color, float size, int order, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Get(shape);
            sr.color = color;
            sr.sortingOrder = order;
            go.transform.localScale = new Vector3(size, size, 1f);
            return sr;
        }
    }
}
