using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Hearthwitch.EditorTools
{
    /// <summary>
    /// The two pixel fonts of the art bible (section 7), as uGUI custom fonts in Resources/Fonts:
    /// hw_body, a plain proportional face with lowercase (caps 7 px, x-height 5, descenders 2) for body text, and
    /// hw_display, the art engine's forged 8 px caps for headings, buttons and numbers (lowercase is drawn as caps).
    /// Both cover printable ASCII. uGUI scales a custom font by Text.fontSize / the font's own size (9 and 10 here),
    /// so UIKit snaps sizes to whole multiples. Batch: -executeMethod Hearthwitch.EditorTools.PixelFontBuilder.Build
    /// </summary>
    public static class PixelFontBuilder
    {
        const string Dir = "Assets/Hearthwitch/Resources/Fonts";

        [MenuItem("Hearthwitch/Art/Build Pixel Fonts")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            Make("hw_body", Body(), rows: 9, ascent: 7, lineSpacing: 12, em: 9, space: 3);
            Make("hw_display", Display(), rows: 8, ascent: 8, lineSpacing: 11, em: 10, space: 4);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Hearthwitch: pixel fonts built.");
        }

        // ---------------------------------------------------------------- glyphs

        // the art engine's 5 x 7 caps and digits (core.js BIG)
        static readonly Dictionary<char, string> Big = new Dictionary<char, string>
        {
            ['A'] = ".###.|#...#|#...#|#####|#...#|#...#|#...#", ['B'] = "####.|#...#|#...#|####.|#...#|#...#|####.", ['C'] = ".###.|#...#|#....|#....|#....|#...#|.###.",
            ['D'] = "####.|#...#|#...#|#...#|#...#|#...#|####.", ['E'] = "#####|#....|#....|####.|#....|#....|#####", ['F'] = "#####|#....|#....|####.|#....|#....|#....",
            ['G'] = ".###.|#...#|#....|#.###|#...#|#...#|.####", ['H'] = "#...#|#...#|#...#|#####|#...#|#...#|#...#", ['I'] = "###|.#.|.#.|.#.|.#.|.#.|###",
            ['J'] = "..###|...#.|...#.|...#.|...#.|#..#.|.##..", ['K'] = "#...#|#..#.|#.#..|##...|#.#..|#..#.|#...#", ['L'] = "#....|#....|#....|#....|#....|#....|#####",
            ['M'] = "#...#|##.##|#.#.#|#.#.#|#...#|#...#|#...#", ['N'] = "#...#|#...#|##..#|#.#.#|#..##|#...#|#...#", ['O'] = ".###.|#...#|#...#|#...#|#...#|#...#|.###.",
            ['P'] = "####.|#...#|#...#|####.|#....|#....|#....", ['Q'] = ".###.|#...#|#...#|#...#|#.#.#|#..#.|.##.#", ['R'] = "####.|#...#|#...#|####.|#.#..|#..#.|#...#",
            ['S'] = ".####|#....|#....|.###.|....#|....#|####.", ['T'] = "#####|..#..|..#..|..#..|..#..|..#..|..#..", ['U'] = "#...#|#...#|#...#|#...#|#...#|#...#|.###.",
            ['V'] = "#...#|#...#|#...#|#...#|#...#|.#.#.|..#..", ['W'] = "#...#|#...#|#...#|#.#.#|#.#.#|#.#.#|.#.#.", ['X'] = "#...#|#...#|.#.#.|..#..|.#.#.|#...#|#...#",
            ['Y'] = "#...#|#...#|.#.#.|..#..|..#..|..#..|..#..", ['Z'] = "#####|....#|...#.|..#..|.#...|#....|#####",
            ['0'] = ".###.|#...#|#..##|#.#.#|##..#|#...#|.###.", ['1'] = ".#.|##.|.#.|.#.|.#.|.#.|###", ['2'] = ".###.|#...#|....#|...#.|..#..|.#...|#####",
            ['3'] = "#####|...#.|..#..|...#.|....#|#...#|.###.", ['4'] = "...#.|..##.|.#.#.|#..#.|#####|...#.|...#.", ['5'] = "#####|#....|####.|....#|....#|#...#|.###.",
            ['6'] = "..##.|.#...|#....|####.|#...#|#...#|.###.", ['7'] = "#####|....#|...#.|..#..|.#...|.#...|.#...", ['8'] = ".###.|#...#|#...#|.###.|#...#|#...#|.###.",
            ['9'] = ".###.|#...#|#...#|.####|....#|...#.|.##..",
        };

        // 7 rows above the baseline, then 2 below; caps and digits are Big's
        static readonly Dictionary<char, string> BodyOwn = new Dictionary<char, string>
        {
            ['a'] = "....|....|.##.|...#|.###|#..#|.###|....|....",
            ['b'] = "#...|#...|###.|#..#|#..#|#..#|###.|....|....",
            ['c'] = "....|....|.###|#...|#...|#...|.###|....|....",
            ['d'] = "...#|...#|.###|#..#|#..#|#..#|.###|....|....",
            ['e'] = "....|....|.##.|#..#|####|#...|.###|....|....",
            ['f'] = "..##|.#..|####|.#..|.#..|.#..|.#..|....|....",
            ['g'] = "....|....|.###|#..#|#..#|#..#|.###|...#|###.",
            ['h'] = "#...|#...|###.|#..#|#..#|#..#|#..#|....|....",
            ['i'] = "#|.|#|#|#|#|#|.|.",
            ['j'] = "..#|...|..#|..#|..#|..#|..#|..#|##.",
            ['k'] = "#...|#...|#..#|#.#.|##..|#.#.|#..#|....|....",
            ['l'] = "#.|#.|#.|#.|#.|#.|.#|..|..",
            ['m'] = ".....|.....|##.#.|#.#.#|#.#.#|#.#.#|#.#.#|.....|.....",
            ['n'] = "....|....|###.|#..#|#..#|#..#|#..#|....|....",
            ['o'] = "....|....|.##.|#..#|#..#|#..#|.##.|....|....",
            ['p'] = "....|....|###.|#..#|#..#|#..#|###.|#...|#...",
            ['q'] = "....|....|.###|#..#|#..#|#..#|.###|...#|...#",
            ['r'] = "....|....|#.##|##..|#...|#...|#...|....|....",
            ['s'] = "....|....|.###|#...|.##.|...#|###.|....|....",
            ['t'] = ".#..|.#..|####|.#..|.#..|.#..|..##|....|....",
            ['u'] = "....|....|#..#|#..#|#..#|#..#|.###|....|....",
            ['v'] = ".....|.....|#...#|#...#|.#.#.|.#.#.|..#..|.....|.....",
            ['w'] = ".....|.....|#...#|#...#|#.#.#|#.#.#|.#.#.|.....|.....",
            ['x'] = "....|....|#..#|#..#|.##.|#..#|#..#|....|....",
            ['y'] = "....|....|#..#|#..#|#..#|#..#|.###|...#|###.",
            ['z'] = "....|....|####|...#|.##.|#...|####|....|....",
            ['!'] = "#|#|#|#|#|.|#|.|.",
            ['"'] = "#.#|#.#|...|...|...|...|...|...|...",
            ['#'] = ".#.#.|.#.#.|#####|.#.#.|#####|.#.#.|.#.#.|.....|.....",
            ['$'] = "..#..|.####|#.#..|.###.|..#.#|####.|..#..|.....|.....",
            ['%'] = "##...|##..#|...#.|..#..|.#...|#..##|...##|.....|.....",
            ['&'] = ".##..|#..#.|#.#..|.#...|#.#.#|#..#.|.##.#|.....|.....",
            ['\''] = "#|#|.|.|.|.|.|.|.",
            ['('] = "..#|.#.|#..|#..|#..|#..|#..|.#.|..#",
            [')'] = "#..|.#.|..#|..#|..#|..#|..#|.#.|#..",
            ['*'] = ".....|..#..|#.#.#|.###.|#.#.#|..#..|.....|.....|.....",
            ['+'] = ".....|..#..|..#..|#####|..#..|..#..|.....|.....|.....",
            [','] = "..|..|..|..|..|..|.#|.#|#.",
            ['-'] = "....|....|....|####|....|....|....|....|....",
            ['.'] = ".|.|.|.|.|.|#|.|.",
            ['/'] = "....#|....#|...#.|..#..|.#...|#....|#....|.....|.....",
            [':'] = ".|.|#|.|.|.|#|.|.",
            [';'] = "..|..|.#|..|..|..|.#|.#|#.",
            ['<'] = "...#|..#.|.#..|#...|.#..|..#.|...#|....|....",
            ['='] = "....|....|####|....|####|....|....|....|....",
            ['>'] = "#...|.#..|..#.|...#|..#.|.#..|#...|....|....",
            ['?'] = ".###.|#...#|....#|...#.|..#..|.....|..#..|.....|.....",
            ['@'] = ".###.|#...#|#.###|#.#.#|#.###|#....|.###.|.....|.....",
            ['['] = "##|#.|#.|#.|#.|#.|#.|#.|##",
            ['\\'] = "#....|#....|.#...|..#..|...#.|....#|....#|.....|.....",
            [']'] = "##|.#|.#|.#|.#|.#|.#|.#|##",
            ['^'] = "..#..|.#.#.|#...#|.....|.....|.....|.....|.....|.....",
            ['_'] = "....|....|....|....|....|....|....|....|####",
            ['`'] = "#.|.#|..|..|..|..|..|..|..",
            ['{'] = "..#|.#.|.#.|#..|.#.|.#.|..#|...|...",
            ['|'] = "#|#|#|#|#|#|#|#|#",
            ['}'] = "#..|.#.|.#.|..#|.#.|.#.|#..|...|...",
            ['~'] = ".....|.....|.#...|#.#.#|...#.|.....|.....|.....|.....",
        };

        // display punctuation that reaches below the baseline in the body face, redrawn to sit inside 7 rows
        static readonly Dictionary<char, string> DisplayOwn = new Dictionary<char, string>
        {
            ['('] = ".#|#.|#.|#.|#.|#.|.#", [')'] = "#.|.#|.#|.#|.#|.#|#.",
            ['['] = "##|#.|#.|#.|#.|#.|##", [']'] = "##|.#|.#|.#|.#|.#|##",
            ['{'] = ".#|#.|#.|##|#.|#.|.#", ['}'] = "#.|.#|.#|##|.#|.#|#.",
            [','] = "..|..|..|..|..|.#|#.", [';'] = "..|..|.#|..|..|.#|#.",
            ['_'] = "....|....|....|....|....|....|####", ['|'] = "#|#|#|#|#|#|#",
        };

        static readonly HashSet<char> Low = new HashSet<char> { '3', '4', '5', '6', '9', 'J', '2' };

        static Dictionary<char, string[]> Body()
        {
            var g = new Dictionary<char, string[]>();
            foreach (var kv in Big) g[kv.Key] = (kv.Value + "|" + Dots(kv.Value) + "|" + Dots(kv.Value)).Split('|');
            foreach (var kv in BodyOwn) g[kv.Key] = kv.Value.Split('|');
            return g;
        }

        static Dictionary<char, string[]> Display()
        {
            var g = new Dictionary<char, string[]>();
            foreach (var kv in Big) g[kv.Key] = Grow(kv.Value.Split('|'), Low.Contains(kv.Key) ? 4 : 1);
            foreach (var kv in BodyOwn)
            {
                if (char.IsLetter(kv.Key)) continue;
                string[] rows = DisplayOwn.TryGetValue(kv.Key, out var own) ? own.Split('|') : kv.Value.Split('|');
                if (rows.Length == 9)
                {
                    if (rows[7].Contains("#") || rows[8].Contains("#")) throw new Exception($"display glyph '{kv.Key}' reaches below the baseline");
                    Array.Resize(ref rows, 7);
                }
                g[kv.Key] = Grow(rows, 1);
            }
            // lowercase is drawn as caps
            for (char c = 'a'; c <= 'z'; c++) g[c] = g[char.ToUpperInvariant(c)];
            return g;
        }

        static string Dots(string src) => new string('.', src.Split('|')[0].Length);

        // the engine's "tall": one stem row doubled, so caps are 8 px
        static string[] Grow(string[] rows, int i)
        {
            var list = new List<string>(rows);
            list.Insert(i + 1, rows[i]);
            return list.ToArray();
        }

        // ---------------------------------------------------------------- the font asset

        static void Make(string name, Dictionary<char, string[]> glyphs, int rows, int ascent, int lineSpacing, int em, int space)
        {
            // every printable ASCII character must be there, every row as wide as the first
            for (char c = '!'; c <= '~'; c++)
            {
                if (!glyphs.TryGetValue(c, out var g)) throw new Exception($"{name}: no glyph for '{c}'");
                if (g.Length != rows) throw new Exception($"{name}: '{c}' has {g.Length} rows, wants {rows}");
                foreach (var r in g) if (r.Length != g[0].Length) throw new Exception($"{name}: '{c}' rows differ in width");
            }

            // pack into a 256-wide atlas, 1 px apart
            const int W = 256;
            var pos = new Dictionary<char, Vector2Int>();
            int x = 1, y = 1;
            for (char c = '!'; c <= '~'; c++)
            {
                int w = glyphs[c][0].Length;
                if (x + w + 1 > W) { x = 1; y += rows + 1; }
                pos[c] = new Vector2Int(x, y);
                x += w + 1;
            }
            int H = Mathf.NextPowerOfTwo(y + rows + 1);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 0);
            foreach (var kv in pos)
            {
                var g = glyphs[kv.Key];
                for (int r = 0; r < rows; r++)
                    for (int cx = 0; cx < g[r].Length; cx++)
                        if (g[r][cx] == '#') px[(H - 1 - (kv.Value.y + r)) * W + kv.Value.x + cx] = new Color32(255, 255, 255, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
            string pngPath = $"{Dir}/{name}.png";
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(pngPath);
            imp.textureType = TextureImporterType.Default;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.isReadable = false;
            imp.SaveAndReimport();
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);

            string matPath = $"{Dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("UI/Default")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.mainTexture = atlas;
            EditorUtility.SetDirty(mat);

            string fontPath = $"{Dir}/{name}.fontsettings";
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) { font = new Font(name); AssetDatabase.CreateAsset(font, fontPath); }
            font.material = mat;

            var infos = new List<CharacterInfo> { new CharacterInfo { index = ' ', advance = space } };
            foreach (var kv in glyphs)
            {
                if (kv.Key < '!' || kv.Key > '~') continue;
                var g = kv.Value;
                // lowercase drawn as caps shares the caps' place in the atlas
                var p = pos.TryGetValue(kv.Key, out var pp) ? pp : pos[char.ToUpperInvariant(kv.Key)];
                int w = g[0].Length;
                float u0 = p.x / (float)W, u1 = (p.x + w) / (float)W;
                float v1 = (H - p.y) / (float)H, v0 = (H - p.y - rows) / (float)H;
                var ci = new CharacterInfo { index = kv.Key, advance = w + 1 };
                ci.uvBottomLeft = new Vector2(u0, v0); ci.uvBottomRight = new Vector2(u1, v0);
                ci.uvTopLeft = new Vector2(u0, v1); ci.uvTopRight = new Vector2(u1, v1);
                ci.minX = 0; ci.maxX = w;
                ci.minY = ascent - rows; ci.maxY = ascent;
                infos.Add(ci);
            }
            font.characterInfo = infos.ToArray();

            var so = new SerializedObject(font);
            Set(so, "m_FontSize", em);
            Set(so, "m_LineSpacing", lineSpacing);
            Set(so, "m_Ascent", ascent);
            Set(so, "m_Descent", ascent - rows, false);
            Set(so, "m_Tracking", 1f, false);
            Set(so, "m_CharacterSpacing", 0f, false);
            Set(so, "m_CharacterPadding", 0f, false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(font);
        }

        static void Set(SerializedObject so, string prop, float v, bool required = true)
        {
            var p = so.FindProperty(prop);
            if (p == null)
            {
                if (required) throw new Exception($"Font has no {prop}");
                Debug.LogWarning($"Hearthwitch: Font has no {prop}");
                return;
            }
            if (p.propertyType == SerializedPropertyType.Integer) p.intValue = Mathf.RoundToInt(v);
            else p.floatValue = v;
        }
    }
}
