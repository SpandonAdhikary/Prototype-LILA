using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Helpers that build uGUI from code on a 1080 x 1920 reference column, in the art bible's UI look (section 7):
    /// Iron Char panels with a light border, scorched parchment cards, Hearth Gold main buttons, Flame White text,
    /// pixel fonts (hw_body, and hw_display for bold text) at whole multiples of their pixel size, no red anywhere.
    /// </summary>
    public static partial class UIKit
    {
        // the UI palette (art bible section 4)
        public static readonly Color IronChar = new Color32(0x1A, 0x1A, 0x1E, 0xFF);
        public static readonly Color ParchmentColor = new Color32(0xD9, 0xC9, 0xA3, 0xFF);
        public static readonly Color Ink = new Color32(0x1A, 0x14, 0x16, 0xFF);
        public static readonly Color FlameWhite = new Color32(0xFF, 0xF2, 0xD6, 0xFF);
        public static readonly Color HearthGold = new Color32(0xFF, 0xC8, 0x57, 0xFF);
        public static readonly Color GoldLight = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        public static readonly Color GoldDark = new Color32(0xB9, 0x86, 0x2E, 0xFF);
        public static readonly Color WitchTeal = new Color32(0x22, 0xB8, 0xA8, 0xFF);
        public static readonly Color TealLight = new Color32(0x5F, 0xE0, 0xC0, 0xFF);
        public static readonly Color BlightViolet = new Color32(0x82, 0x00, 0x9C, 0xFF);
        public static readonly Color BlightLight = new Color32(0xC0, 0x40, 0xF0, 0xFF);

        // roles (kept from the placeholder UI so every screen picks the look up)
        public static readonly Color PanelColor = new Color32(0x0E, 0x0E, 0x11, 0xEB);
        public static readonly Color CardColor = new Color32(0x26, 0x26, 0x2B, 0xFF);
        public static readonly Color Primary = HearthGold;
        public static readonly Color Secondary = new Color32(0x2A, 0x2A, 0x30, 0xFF);
        public static readonly Color Danger = BlightViolet;
        public static readonly Color Disabled = new Color32(0x3A, 0x38, 0x3E, 0xFF);
        public static readonly Color Gold = HearthGold;
        public static readonly Color TextColor = FlameWhite;
        public static readonly Color Muted = new Color32(0xB4, 0xA8, 0x8C, 0xFF);
        /// <summary>Warnings and shortfalls: the Blight's violet, lightened to read on iron (never red).</summary>
        public static readonly Color Warning = new Color32(0xD8, 0x9C, 0xF0, 0xFF);
        public static readonly Color HerbColor = new Color32(0x8F, 0xB8, 0x5C, 0xFF);
        public static readonly Color MushroomColor = new Color32(0xC8, 0xB4, 0x8A, 0xFF);
        public static readonly Color CrystalColor = TealLight;

        /// <summary>Reference units per UI art pixel (frames and icons).</summary>
        public const float Px = 4f;

        // ---------------------------------------------------------------- fonts

        static Font legacy, body, display;
        static bool fontsLoaded;
        public static Font Font => Legacy;
        static Font Legacy => legacy != null ? legacy : (legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        static void LoadFonts()
        {
            if (fontsLoaded) return;
            fontsLoaded = true;
            body = Resources.Load<Font>("Fonts/hw_body");
            display = Resources.Load<Font>("Fonts/hw_display");
            if (body == null || display == null) Debug.LogWarning("Hearthwitch: pixel fonts missing (Resources/Fonts); using the legacy font.");
        }

        /// <summary>The pixel face for body text (lowercase), or the legacy font if it is missing.</summary>
        public static Font BodyFont { get { LoadFonts(); return body != null ? body : Legacy; } }
        /// <summary>The forged caps face for headings, buttons and numbers.</summary>
        public static Font DisplayFont { get { LoadFonts(); return display != null ? display : Legacy; } }

        /// <summary>A size snapped to a whole multiple of the font's pixel size, so every glyph pixel is the same size.</summary>
        public static int Snap(int size, Font f)
        {
            if (f == null || f.dynamic || f.fontSize <= 0) return size;
            int em = f.fontSize;
            // at least 4x the em: 36 for body text, 40 for display text (smaller is unreadable on a phone)
            return Mathf.Max(em * 4, Mathf.RoundToInt(size / (float)em) * em);
        }

        /// <summary>One glyph pixel of this text, in reference units (for outlines that stay pixel-sized).</summary>
        public static float GlyphPx(Text t) => t.font != null && !t.font.dynamic && t.font.fontSize > 0 ? t.fontSize / (float)t.font.fontSize : 2f;

        /// <summary>A one-glyph-pixel dark outline, so text reads over the world.</summary>
        public static Outline InkOutline(Text t, float alpha = 0.9f)
        {
            var o = t.gameObject.GetComponent<Outline>();
            if (o == null) o = t.gameObject.AddComponent<Outline>();
            float p = GlyphPx(t);
            o.effectColor = new Color(Ink.r, Ink.g, Ink.b, alpha);
            o.effectDistance = new Vector2(p, -p);
            return o;
        }

        // ---------------------------------------------------------------- layout

        /// <summary>Overlay canvas whose "column" child is always the centred 9:16 area, 1080 x 1920 units.</summary>
        public static RectTransform CreateColumn(string name, int sortingOrder, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;
            go.AddComponent<GraphicRaycaster>();

            var column = NewRect("Column", go.transform);
            Stretch(column);
            var fit = column.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = AspectCamera.Aspect;
            return column;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Places a fixed-size rect with its centre at (x, y) in parent units, origin top-left.</summary>
        public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        // ---------------------------------------------------------------- pieces

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var img = Image(parent, name, color);
            Stretch(img.rectTransform);
            img.raycastTarget = true; // blocks clicks behind it
            return img;
        }

        /// <summary>Text: bold text is set in the display face (caps), the rest in the body face; sizes snap to whole pixels.</summary>
        public static Text Text(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            var f = style == FontStyle.Bold ? DisplayFont : BodyFont;
            t.font = f;
            bool pixel = !f.dynamic;
            t.text = text;
            t.fontSize = Snap(size, f);
            t.color = color;
            t.alignment = align;
            t.fontStyle = pixel ? FontStyle.Normal : style;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>A button: Primary is a Hearth Gold bar with ink text; Danger an iron bar rimmed in Blight violet;
        /// anything else an iron bar with a gold rim. It presses with a short ember warmth.</summary>
        public static Button Button(Transform parent, string label, Color color, UnityAction onClick, int fontSize = 56)
        {
            var img = Image(parent, "Button_" + label, Color.white);
            img.raycastTarget = true;
            var style = color == Primary ? Frame.Gold : color == Danger ? Frame.Danger : Frame.IronGold;
            Framed(img, style);
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.95f, 0.86f, 1f);
            colors.pressedColor = new Color(1f, 0.8f, 0.52f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.42f, 0.42f, 0.45f, 1f);
            colors.fadeDuration = 0.06f;
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(onClick);
            var t = Text(img.transform, label, fontSize, style == Frame.Gold ? Ink : style == Frame.Danger ? Warning : FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform, 16, 16, 0, 0);
            Raise(img, 2);
            img.gameObject.AddComponent<FocusRim>();
            img.gameObject.AddComponent<DimLabelWhenDisabled>();
            img.gameObject.AddComponent<ButtonFeel>();
            return b;
        }

        public static Text ButtonLabel(Button b) => b.GetComponentInChildren<Text>();

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        public static void SafeInvoke(Action a)
        {
            try { a?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        // ---------------------------------------------------------------- frames

        /// <summary>The refuge-craft frames, drawn at 4 reference units per pixel with chamfered corners.</summary>
        public enum Frame
        {
            /// <summary>HUD backing: Iron Char with a 1 px light border.</summary>
            Bar,
            /// <summary>Menu panels and rows: Iron Char, ink edge, gold rim.</summary>
            IronGold,
            /// <summary>The main button: Hearth Gold with a lit top edge.</summary>
            Gold,
            /// <summary>A warning button: iron rimmed in Blight violet.</summary>
            Danger,
            /// <summary>Cards: scorched parchment in an iron frame with a gold edge.</summary>
            Parchment,
            /// <summary>A slot or well: dark iron, ink edge, light inner rim.</summary>
            Slot,
            /// <summary>Evolution cards: parchment in a white-hot frame.</summary>
            Evo,
            /// <summary>Menu sheets: forged double gold border, corner rivets, inner shadow (UIKitDeco).</summary>
            Ornate,
            /// <summary>Warning sheets: the forged frame in Blight violet.</summary>
            OrnateDanger,
            /// <summary>The forged frame in witch teal (new things, the witch's own).</summary>
            OrnateTeal,
            /// <summary>Header plaques: bronze with gold rims.</summary>
            Plaque,
            /// <summary>A filled slot: dark well with a gold rim.</summary>
            SlotGold,
            /// <summary>A filled slot with a teal rim (passives, new).</summary>
            SlotTeal,
            /// <summary>Cards for new items: parchment in an iron frame with a teal edge.</summary>
            ParchmentNew,
        }

        static readonly Dictionary<Frame, Sprite> frames = new Dictionary<Frame, Sprite>();

        /// <summary>Gives an image a frame (it is drawn untinted: colour white).</summary>
        public static Image Framed(Image img, Frame f)
        {
            img.sprite = FrameSprite(f);
            img.type = f == Frame.Parchment || f == Frame.Evo || f == Frame.ParchmentNew ? UnityEngine.UI.Image.Type.Tiled : UnityEngine.UI.Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = Color.white;
            return img;
        }

        public static Image FramedImage(Transform parent, string name, Frame f)
        {
            var img = Image(parent, name, Color.white);
            return Framed(img, f);
        }

        public static Sprite FrameSprite(Frame f)
        {
            if (frames.TryGetValue(f, out var s) && s != null) return s;
            if (IsDeco(f)) { s = DecoFrameSprite(f); frames[f] = s; return s; }
            bool parch = f == Frame.Parchment || f == Frame.Evo;
            int n = parch ? 32 : 16, b = parch ? 8 : 5, cut = f == Frame.Bar || f == Frame.Slot ? 1 : 2;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Frame_" + f };
            var px = new Color32[n * n];
            Color32 iron = IronChar, ink = Ink, gold = Gold, goldD = GoldDark, goldL = GoldLight, light = new Color32(0xC8, 0xBC, 0xA0, 0xFF);
            Color32 ironHi = new Color32(0x34, 0x34, 0x3B, 0xFF), ironLo = new Color32(0x12, 0x12, 0x15, 0xFF), violet = new Color32(0x9B, 0x4F, 0xD0, 0xFF);
            Color32[] parchRamp = { new Color32(0x3A, 0x26, 0x14, 0xFF), new Color32(0x6E, 0x4A, 0x2A, 0xFF), new Color32(0xA8, 0x8A, 0x62, 0xFF), new Color32(0xC8, 0xB4, 0x8A, 0xFF), ParchmentColor };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int ex = Mathf.Min(x, n - 1 - x), ey = Mathf.Min(y, n - 1 - y);
                    if (ex + ey < cut) { px[y * n + x] = new Color32(0, 0, 0, 0); continue; }
                    int r = Mathf.Min(Mathf.Min(ex, ey), ex + ey - cut);
                    bool top = n - 1 - y <= y && n - 1 - y <= ex, bottom = y < n - 1 - y && y <= ex;
                    Color32 c;
                    switch (f)
                    {
                        case Frame.Bar: c = r == 0 ? light : iron; break;
                        case Frame.Slot: c = r == 0 ? ink : r == 1 ? (top ? ironLo : light) : ironLo; break;
                        case Frame.IronGold: c = r == 0 ? ink : r == 1 ? goldD : r == 2 && top ? ironHi : iron; break;
                        case Frame.Danger: c = r == 0 ? ink : r == 1 ? violet : r == 2 && top ? ironHi : iron; break;
                        case Frame.Gold: c = r == 0 ? ink : r == 1 && top ? goldL : (r == 1 || r == 2) && bottom ? goldD : gold; break;
                        default:
                        {
                            bool evo = f == Frame.Evo;
                            if (r == 0) c = evo ? goldD : ink;
                            else if (r == 1) c = evo ? (Color32)FlameWhite : goldD;
                            else if (r <= 3) c = evo ? (r == 2 ? goldL : gold) : r == 2 && top ? ironHi : iron;
                            else
                            {
                                // parchment, scorched toward the frame with ragged burns, a few old stains
                                float h1 = EnvLooks.Hash(x, y, 11), h2 = EnvLooks.Hash(x >> 1, y >> 1, 12);
                                float burn = (r - 4) / 3f + (h1 - 0.5f) * 0.5f;
                                c = burn < 0.1f ? parchRamp[0] : burn < 0.4f ? parchRamp[1] : burn < 0.75f ? parchRamp[2] : h2 < 0.08f || h1 < 0.04f ? parchRamp[3] : parchRamp[4];
                            }
                            break;
                        }
                    }
                    px[y * n + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f / Px, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            s.name = tex.name;
            frames[f] = s;
            return s;
        }

        // ---------------------------------------------------------------- icons

        public enum Icon { Herb, Mushroom, Crystal, Gem, Heart, Cure, Villager, Infected }

        static readonly Dictionary<Icon, Sprite> icons = new Dictionary<Icon, Sprite>();
        static readonly Dictionary<char, Color32> IconPal = new Dictionary<char, Color32>
        {
            ['k'] = new Color32(0x1A, 0x14, 0x16, 0xFF), ['g'] = new Color32(0x4E, 0x6E, 0x32, 0xFF), ['G'] = new Color32(0x8F, 0xB8, 0x5C, 0xFF),
            ['p'] = new Color32(0xA8, 0x8A, 0x62, 0xFF), ['P'] = new Color32(0xD9, 0xC9, 0xA3, 0xFF), ['b'] = new Color32(0x7A, 0x73, 0x5F, 0xFF),
            ['t'] = new Color32(0x12, 0x70, 0x66, 0xFF), ['T'] = new Color32(0x22, 0xB8, 0xA8, 0xFF), ['u'] = new Color32(0x5F, 0xE0, 0xC0, 0xFF),
            ['w'] = new Color32(0xFF, 0xF2, 0xD6, 0xFF), ['o'] = new Color32(0xB9, 0x86, 0x2E, 0xFF), ['y'] = new Color32(0xFF, 0xC8, 0x57, 0xFF),
            ['Y'] = new Color32(0xFF, 0xE0, 0x8A, 0xFF), ['s'] = new Color32(0x5E, 0x5A, 0x50, 0xFF), ['S'] = new Color32(0x8C, 0x87, 0x78, 0xFF),
            ['v'] = new Color32(0x82, 0x00, 0x9C, 0xFF), ['V'] = new Color32(0xC0, 0x40, 0xF0, 0xFF), ['f'] = new Color32(0xC8, 0x8A, 0x5A, 0xFF),
        };
        static readonly Dictionary<Icon, string> IconArt = new Dictionary<Icon, string>
        {
            [Icon.Herb] = "....k....|...kGk...|..kGgGk..|.kGgkgGk.|kGgk.kgGk|.kk.k.kk.|..kGgGk..|...kgk...|....k....",
            [Icon.Mushroom] = "..kkkkk..|.kPPpPPk.|kPpPPPpPk|kPPPPPPPk|.kkkkkkk.|...kSk...|...kSk...|..kSSSk..|..kkkkk..",
            [Icon.Crystal] = "....k....|...kwk...|..kuwTk..|.kuuTTtk.|.kuTTTtk.|.kuTTTtk.|..kuTtk..|...ktk...|....k....",
            [Icon.Gem] = "...kkk...|..kYwYk..|.kYYwyyk.|kyyYyyyok|.kyyyyok.|..kyyok..|...kok...|....k....|.........",
            [Icon.Heart] = ".kk.kk.|kuTkTTk|kTTTTtk|.kTTtk.|..kTk..|...k...",
            [Icon.Cure] = "....k....|...kYk...|...kyk...|.kkkykkk.|kYyywyyYk|.kkkykkk.|...kyk...|...kYk...|....k....",
            [Icon.Villager] = "..kkk..|.kffffk|.kffffk|..kkk..|.kPPPk.|kPPPPPk|kPPPPPk",
            [Icon.Infected] = "..kkk..|.kSSSk.|.kSvSk.|..kkk..|.ksssk.|ksVsssk|ksssssk",
        };

        /// <summary>A pixel icon (outlined in Ink), drawn at 4 reference units per pixel.</summary>
        public static Sprite IconSprite(Icon i)
        {
            if (icons.TryGetValue(i, out var s) && s != null) return s;
            s = MakeIcon("Icon_" + i, IconArt[i], IconPal);
            icons[i] = s;
            return s;
        }

        // weapon and passive icons, 11 x 11, in the art engine's HUD icon palette (the first three are the engine's own)
        static readonly Dictionary<char, Color32> ItemPal = new Dictionary<char, Color32>
        {
            ['t'] = new Color32(0x22, 0xB8, 0xA8, 0xFF), ['u'] = new Color32(0x5F, 0xE0, 0xC0, 0xFF), ['T'] = new Color32(0x12, 0x70, 0x66, 0xFF),
            ['w'] = new Color32(0xFF, 0xF2, 0xD6, 0xFF), ['g'] = new Color32(0xFF, 0xC8, 0x57, 0xFF), ['G'] = new Color32(0xB9, 0x86, 0x2E, 0xFF),
            ['j'] = new Color32(0xFF, 0xE0, 0x8A, 0xFF), ['b'] = new Color32(0x8A, 0x5E, 0x36, 0xFF), ['r'] = new Color32(0xA8, 0x8A, 0x62, 0xFF),
            ['R'] = new Color32(0x6E, 0x4A, 0x2A, 0xFF), ['B'] = new Color32(0xC8, 0xB4, 0x8A, 0xFF), ['i'] = new Color32(0xDD, 0xF4, 0xFF, 0xFF),
            ['I'] = new Color32(0x8C, 0xCB, 0xF0, 0xFF), ['c'] = new Color32(0xC8, 0x6A, 0x2A, 0xFF), ['C'] = new Color32(0xF2, 0xA6, 0x4E, 0xFF),
            ['h'] = new Color32(0x8F, 0xB8, 0x5C, 0xFF), ['H'] = new Color32(0x4E, 0x6E, 0x32, 0xFF), ['s'] = new Color32(0x5E, 0x5A, 0x50, 0xFF),
            ['S'] = new Color32(0x8C, 0x87, 0x78, 0xFF), ['m'] = new Color32(0xC8, 0xC2, 0xB0, 0xFF),
        };
        static readonly Dictionary<string, string> ItemArt = new Dictionary<string, string>
        {
            ["thorn_bolt"] = "..........w|.........u.|........ut.|.......tT..|..b...tT...|...b.tT....|....tT.....|...tTb.....|..tT..b....|.tT........|TT.........",
            ["moonlight_wisps"] = "....uu.....|...uwwu....|..uwwwwu...|..uwwwwu...|...uwwu....|....uu.....|.......t...|........u..|.....tuwu..|......uwu..|.......u...",
            ["dawn_nova"] = ".....j.....|...g.j.g...|....gjg....|.jjjgwgjjj.|....gjg....|...g.j.g...|.....j.....|..G.....G..|.G.......G.|G.........G|...........",
            ["spore_flask"] = "...........|......HHH..|.....HhhhH.|....HhhwhhH|....HhhhhhH|....HhhhhhH|.h...HhhhH.|..h...HHH..|.h.h.......|h..........|...........",
            ["blightbane_bloom"] = "....hhh....|...hhwhh...|.hh.hhh.hh.|hwhh.j.hhwh|hhh.jgj.hhh|.hh.hjh.hh.|...hhhhh...|....hhh....|.....H.....|...H.H.....|....HH.....",
            ["frostdew_vial"] = "....SSS....|....mmm....|.....m.....|....m.m....|...m...m...|..mIIiIIm..|..mIIIIIm..|..mIIIIIm..|...mIIIm...|....mmm....|...........",
            ["rimefrost_vial"] = "w...SSS....|....mmm..w.|.....m.....|....m.m....|...m...m...|..miiwiim..|..miIiIim..|..miiIiim..|...miiim...|....mmm..w.|.w.........",
            ["sunrise_ward"] = "...........|.....j.....|..j..j..j..|...jgggj...|..jgggggj..|.jggwwgggj.|jjggwgggggj|GGGGGGGGGGG|...........|.GGGGGGGGG.|...........",
            ["full_moon_halo"] = "...iiiii...|..i.....i..|.i..mmm..i.|i..mwwwm..i|i.mwwwmwm.i|i.mwwmwwm.i|i.mwwwwwm.i|i..mwwwm..i|.i..mmm..i.|..i.....i..|...iiiii...",
            ["bramble_ball"] = ".....r.....|..r.RRR.r..|...RBRRR...|.rRRRBRRRr.|..RBRRRBR..|rRRRRBRRRRr|..RRBRRRR..|.rRRRRRBRr.|...RRBRR...|..r.RRR.r..|.....r.....",
            ["thornwake_boulder"] = "...........|....sSSs...|..sSSmSSs..|.sSSmmSSSs.|.sSSSSSSSs.|sSSSSSSsSSs|sSsSSSSSSSs|.sSSSSsSSs.|..sssssss..|.r.r...r.r.|...........",
            ["briar_tempest"] = "...........|...ggggg...|..g.....g..|.g..ggg..g.|.g.g...g.g.|.g.g.w.g.g.|.g..g..g.g.|..g...g..g.|...ggg..g..|.......g...|...........",
            ["ember_cat"] = "...........|.c.......c.|.cc.....cc.|.cCc...cCc.|.cCCcccCCc.|.cCjCCCjCc.|.cCCCCCCCc.|..cCCwCCc..|...cCCCc...|....ccc....|...........",
            ["alacrity"] = ".GGGGGGGGG.|..m.....m..|..mjjjjjm..|...mjjjm...|....mjm....|.....m.....|....m.m....|...m.j.m...|..mjjjjjm..|..m.....m..|.GGGGGGGGG.",
            ["foraging"] = ".........h.|.......hhh.|.....hhhhh.|...hhhhhHh.|..hhhhhHhh.|.hhhhhHhhh.|.hhhhHhhhh.|.hhhHhhhh..|..hHhhhh...|.H.hhh.....|H..........",
            ["magnetism"] = "...........|...ttttt...|..tTTTTTt..|.tTt...tTt.|.tT.....Tt.|.tT.....Tt.|.tT.....Tt.|.ww.....ww.|.ww.....ww.|...u...u...|...........",
            ["mending"] = "...........|.ttt...ttt.|tuuut.tuuut|tuuuutuuuut|tuuuuwuuuut|tuuuwwwuuut|.tuuuwuuut.|..tuuuuut..|...tuuut...|....tut....|.....t.....",
            ["vitality"] = "...........|.ttt...ttt.|tuwut.tuuut|tuwuutuuuut|tuuuuuuuuut|tuuuuuuuuut|.tuuuuuuut.|..tuuuuut..|...tuuut...|....tut....|.....t.....",
            ["might"] = ".....w.....|....wmw....|....wmw....|....wmw....|....wmw....|....wmw....|..GGGGGGG..|...GgggG...|.....G.....|.....G.....|....GGG....",
            ["reach"] = ".....j.....|....jjj....|...j.j.j...|.....j.....|.j...g...j.|jjjjgwgjjjj|.j...g...j.|.....j.....|...j.j.j...|....jjj....|.....j.....",
            ["swiftness"] = "...........|.........ww|......wwwu.|....wwuuu..|..wwuuuu...|.wuuuutt...|wuuuttt....|.uutt......|..t........|...........|...........",
        };
        static readonly Dictionary<string, Sprite> items = new Dictionary<string, Sprite>();

        /// <summary>The pixel icon of a weapon or passive (by its id), or null if it has none.</summary>
        public static Sprite ItemSprite(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (items.TryGetValue(id, out var s)) return s;
            s = ItemArt.TryGetValue(id, out var art) ? MakeIcon("Item_" + id, art, ItemPal) : null;
            items[id] = s;
            return s;
        }

        static Sprite MakeIcon(string name, string art, Dictionary<char, Color32> pal)
        {
            var rows = art.Split('|');
            int h = rows.Length, w = rows[0].Length;
            foreach (var r in rows) if (r.Length != w) { Debug.LogError($"UIKit: icon {name} rows differ in width"); return null; }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[(h - 1 - y) * w + x] = pal.TryGetValue(rows[y][x], out var c) ? c : new Color32(0, 0, 0, 0);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f / Px, 0, SpriteMeshType.FullRect);
            s.name = name;
            return s;
        }

        /// <summary>An item icon (or, without one, its short name in display caps) filling `parent`, `scale` units per pixel.</summary>
        public static Graphic ItemIcon(Transform parent, string id, string shortName, Color fallback, float scale)
        {
            var sp = ItemSprite(id);
            if (sp != null)
            {
                var img = Image(parent, "Item", Color.white, sp);
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                img.rectTransform.sizeDelta = new Vector2(sp.rect.width * scale, sp.rect.height * scale);
                return img;
            }
            var t = Text(parent, shortName, Mathf.RoundToInt(scale * 8f), fallback, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform);
            return t;
        }

        /// <summary>A full-screen ink veil that blocks clicks behind a menu.</summary>
        public static Image Veil(Transform parent, string name, float alpha = 0.86f) => Panel(parent, name, WithAlpha(Ink, alpha));

        /// <summary>A framed panel with its centre at (x, y).</summary>
        public static Image Sheet(Transform parent, string name, float x, float y, float w, float h, Frame f = Frame.IronGold)
        {
            var img = FramedImage(parent, name, f);
            Place(img.rectTransform, x, y, w, h);
            return img;
        }

        /// <summary>A pixel icon placed with its centre at (x, y), `scale` reference units per icon pixel.</summary>
        public static Image IconImage(Transform parent, Icon i, float x, float y, float scale = Px)
        {
            var sp = IconSprite(i);
            var img = Image(parent, "Icon_" + i, Color.white, sp);
            Place(img.rectTransform, x, y, sp.rect.width * scale, sp.rect.height * scale);
            return img;
        }
    }

    /// <summary>A gold rim round the selected button while the keyboard is driving the menus.</summary>
    public class FocusRim : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        static float keyboardAt = -99f;
        Outline rim;
        bool selected;

        void Awake()
        {
            rim = gameObject.AddComponent<Outline>();
            rim.effectColor = UIKit.HearthGold;
            rim.effectDistance = new Vector2(UIKit.Px * 2f, -UIKit.Px * 2f);
            rim.useGraphicAlpha = false;
            rim.enabled = false;
        }

        public void OnSelect(BaseEventData e) => selected = true;
        public void OnDeselect(BaseEventData e) => selected = false;

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame
                               || kb.rightArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
            {
                keyboardAt = Time.unscaledTime;
                // nothing selected yet: start on this screen's first live button
                var es = EventSystem.current;
                if (es != null && (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.activeInHierarchy))
                {
                    var b = GetComponent<Selectable>();
                    if (b != null && b.IsInteractable() && b.gameObject.activeInHierarchy) es.SetSelectedGameObject(gameObject);
                }
            }
            var ptr = UnityEngine.InputSystem.Pointer.current;
            if (ptr != null && ptr.press.wasPressedThisFrame) keyboardAt = -99f;
            if (rim != null) rim.enabled = selected && keyboardAt > 0f;
        }
    }

    /// <summary>Menus come in over 0.18 s (unscaled): a fade and a 3% rise in scale, no overshoot.</summary>
    public class Appear : MonoBehaviour
    {
        public float Seconds = 0.18f;
        CanvasGroup group;
        float t;

        void OnEnable()
        {
            if (group == null) group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            t = 0f;
            Apply(0f);
        }

        void Update()
        {
            if (t >= Seconds) return;
            t += Time.unscaledDeltaTime;
            Apply(Mathf.Clamp01(t / Seconds));
        }

        void Apply(float k)
        {
            float e = 1f - (1f - k) * (1f - k);
            group.alpha = e;
            transform.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, e);
        }
    }

    /// <summary>A white-hot edge that flickers between teal and gold (evolution cards).</summary>
    public class HotFlicker : MonoBehaviour
    {
        Outline o;

        void Awake()
        {
            o = gameObject.AddComponent<Outline>();
            o.effectDistance = new Vector2(UIKit.Px * 1.5f, -UIKit.Px * 1.5f);
            o.useGraphicAlpha = false;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(Time.unscaledTime * 7f, 0.3f);
            o.effectColor = Color.Lerp(UIKit.TealLight, UIKit.HearthGold, Mathf.Round(n * 3f) / 3f);
        }
    }

    /// <summary>A disabled button's label dims with it.</summary>
    public class DimLabelWhenDisabled : MonoBehaviour
    {
        Selectable s;
        Text label;
        Color baseColor;
        bool was = true, init;

        void Update()
        {
            if (!init)
            {
                init = true;
                s = GetComponent<Selectable>();
                label = GetComponentInChildren<Text>();
                if (label != null) baseColor = label.color;
            }
            if (s == null || label == null) return;
            bool on = s.IsInteractable();
            if (on == was) { if (on) baseColor = label.color; return; }
            was = on;
            if (on) label.color = baseColor;
            else { baseColor = label.color; var c = baseColor; c.a *= 0.45f; label.color = c; }
        }
    }
}
