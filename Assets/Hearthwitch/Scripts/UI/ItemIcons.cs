using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The pixel icons of every weapon and passive. Each power has two drawings:
    /// a 16 x 16 "Big" one for the level-up cards and the pause build, and an 11 x 11 "Mini" one
    /// for the HUD slots, which is the same idea cut down to its silhouette.
    /// The drawings live in the ItemIcons.*.cs files, one evolution family per file; this file holds
    /// the shared palette and builds the sprites. Rows are top to bottom, joined with '|'; '.' is clear.
    /// </summary>
    public static partial class ItemIcons
    {
        public const int BigSize = 16, MiniSize = 11;

        public readonly struct Def
        {
            public readonly string Id, Big, Mini;
            public Def(string id, string big, string mini) { Id = id; Big = big; Mini = mini; }
        }

        /// <summary>The one palette all icons share. No red anywhere: heat is gold and ember orange, harm is Blight violet.</summary>
        public static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
        {
            // outline and darks
            ['k'] = new Color32(0x1A, 0x14, 0x16, 0xFF), // ink: the outline round every silhouette
            ['K'] = new Color32(0x34, 0x34, 0x3B, 0xFF), // iron
            ['n'] = new Color32(0x1E, 0x2A, 0x44, 0xFF), // night blue
            // light
            ['w'] = new Color32(0xFF, 0xF2, 0xD6, 0xFF), // flame white: the one hottest highlight
            // gold (her hearth)
            ['j'] = new Color32(0xFF, 0xE0, 0x8A, 0xFF), // gold light
            ['g'] = new Color32(0xFF, 0xC8, 0x57, 0xFF), // hearth gold
            ['G'] = new Color32(0xB9, 0x86, 0x2E, 0xFF), // gold dark
            ['o'] = new Color32(0x5C, 0x40, 0x1A, 0xFF), // bronze
            // ember (fire, the cat)
            ['C'] = new Color32(0xF2, 0xA6, 0x4E, 0xFF), // ember light
            ['c'] = new Color32(0xC8, 0x6A, 0x2A, 0xFF), // ember
            ['e'] = new Color32(0x7A, 0x3A, 0x18, 0xFF), // ember dark
            // teal (the witch, healing, her magic)
            ['u'] = new Color32(0x5F, 0xE0, 0xC0, 0xFF), // teal light
            ['t'] = new Color32(0x22, 0xB8, 0xA8, 0xFF), // witch teal
            ['T'] = new Color32(0x12, 0x70, 0x66, 0xFF), // teal dark
            // ice and moon
            ['i'] = new Color32(0xDD, 0xF4, 0xFF, 0xFF), // ice light
            ['I'] = new Color32(0x8C, 0xCB, 0xF0, 0xFF), // ice
            ['d'] = new Color32(0x4A, 0x7C, 0xB0, 0xFF), // ice deep
            // green (herbs, thorns, spores)
            ['l'] = new Color32(0xC8, 0xE6, 0x8A, 0xFF), // leaf light
            ['h'] = new Color32(0x8F, 0xB8, 0x5C, 0xFF), // herb
            ['H'] = new Color32(0x4E, 0x6E, 0x32, 0xFF), // herb dark
            ['q'] = new Color32(0x2A, 0x40, 0x1E, 0xFF), // moss deep
            // wood and bark
            ['B'] = new Color32(0xC8, 0xB4, 0x8A, 0xFF), // bark light
            ['r'] = new Color32(0xA8, 0x8A, 0x62, 0xFF), // bark
            ['b'] = new Color32(0x8A, 0x5E, 0x36, 0xFF), // wood
            ['R'] = new Color32(0x6E, 0x4A, 0x2A, 0xFF), // wood dark
            // stone and glass
            ['m'] = new Color32(0xC8, 0xC2, 0xB0, 0xFF), // stone light / glass rim
            ['S'] = new Color32(0x8C, 0x87, 0x78, 0xFF), // stone
            ['s'] = new Color32(0x5E, 0x5A, 0x50, 0xFF), // stone dark
            // blight (the enemy's colour; use sparingly, never for her powers' own light)
            ['V'] = new Color32(0xC0, 0x40, 0xF0, 0xFF), // blight light
            ['v'] = new Color32(0x82, 0x00, 0x9C, 0xFF), // blight
        };

        static Dictionary<string, Def> defs;
        static readonly Dictionary<string, Sprite> big = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Sprite> mini = new Dictionary<string, Sprite>();

        static Dictionary<string, Def> Defs
        {
            get
            {
                if (defs != null) return defs;
                defs = new Dictionary<string, Def>();
                foreach (var group in new[] { Thorn, Spore, Frost, Moon, Dawn, Bramble, Hearth })
                    foreach (var d in group) defs[d.Id] = d;
                return defs;
            }
        }

        /// <summary>Every icon's id, for tools and tests.</summary>
        public static IEnumerable<string> Ids => Defs.Keys;

        /// <summary>The 16 x 16 icon of a weapon or passive, or null if it has none.</summary>
        public static Sprite Big(string id) => Get(id, big, true);

        /// <summary>The 11 x 11 HUD icon of a weapon or passive, or null if it has none.</summary>
        public static Sprite Mini(string id) => Get(id, mini, false);

        static Sprite Get(string id, Dictionary<string, Sprite> cache, bool isBig)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (cache.TryGetValue(id, out var s)) return s;
            s = Defs.TryGetValue(id, out var d) ? Make((isBig ? "ItemBig_" : "ItemMini_") + id, isBig ? d.Big : d.Mini, isBig ? BigSize : MiniSize) : null;
            cache[id] = s;
            return s;
        }

        /// <summary>Checks a drawing's size and palette; returns null when it is good, or what is wrong.</summary>
        public static string Problem(string art, int size)
        {
            if (string.IsNullOrEmpty(art)) return "empty";
            var rows = art.Split('|');
            if (rows.Length != size) return $"{rows.Length} rows, want {size}";
            for (int y = 0; y < rows.Length; y++)
            {
                if (rows[y].Length != size) return $"row {y} is {rows[y].Length} wide, want {size}";
                foreach (char ch in rows[y]) if (ch != '.' && !Palette.ContainsKey(ch)) return $"row {y} uses '{ch}', not in the palette";
            }
            return null;
        }

        static Sprite Make(string name, string art, int size)
        {
            var problem = Problem(art, size);
            if (problem != null) { Debug.LogError($"ItemIcons: {name}: {problem}"); return null; }
            var rows = art.Split('|');
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[(size - 1 - y) * size + x] = Palette.TryGetValue(rows[y][x], out var c) ? c : new Color32(0, 0, 0, 0);
            tex.SetPixels32(px);
            tex.Apply(false, false); // kept readable (tiny): the evolution reveal samples icon pixels
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f / UIKit.Px, 0, SpriteMeshType.FullRect);
            s.name = name;
            return s;
        }
    }
}
