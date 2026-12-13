using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Hearthwitch.PowerArt;

namespace Hearthwitch
{
    /// <summary>
    /// The world in the approved art (art bible section 6), baked from the art engine into Resources/Characters/env_*:
    /// Briar Meadow's dark ground tile and its sparse flat decals (MeadowDecor), and the refuge (VillageLooks).
    /// </summary>
    public static class EnvLooks
    {
        public static bool On(BalanceConfig cfg) => cfg != null && cfg.useEnvArt;
        public static readonly Color MeadowBack = new Color32(0x15, 0x18, 0x1A, 0xFF);
        public static readonly Color VillageBack = new Color32(0x12, 0x14, 0x12, 0xFF);

        static readonly Dictionary<string, Sprite> whole = new Dictionary<string, Sprite>();
        static Sprite white;

        /// <summary>A whole baked texture as one sprite (pivot 0-1), or null when it is missing.</summary>
        public static Sprite Whole(string name, Vector2 pivot, float ppu)
        {
            string key = name + "|" + pivot.x + "," + pivot.y + "|" + ppu;
            if (whole.TryGetValue(key, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Characters/" + name);
            s = tex == null ? null : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
            if (s != null) s.name = name;
            whole[key] = s;
            return s;
        }

        /// <summary>The Meadow's ground: one seamless 256 px tile, or null.</summary>
        public static Sprite MeadowTile => Whole("meadow_ground", new Vector2(0.5f, 0.5f), 35f);

        /// <summary>A 1 px white square (pivot centre, 35 px per unit) for shadows.</summary>
        public static Sprite White
        {
            get
            {
                if (white != null) return white;
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white); tex.Apply(false, true);
                return white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 35f, 0, SpriteMeshType.FullRect);
            }
        }

        public static SpriteRenderer Renderer(string name, Transform parent, int order, bool additive = false)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(parent, false);
            r.sortingOrder = order;
            r.spriteSortPoint = SpriteSortPoint.Pivot;
            if (additive) r.sharedMaterial = SpriteFx.Add;
            return r;
        }

        /// <summary>A standing thing's root: everything under it sorts as one, by its feet (the root's position).</summary>
        public static Transform Group(string name, Transform parent, Vector2 feet, int order)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = feet;
            var g = t.gameObject.AddComponent<SortingGroup>();
            g.sortingOrder = order;
            return t;
        }

        public static float Hash(int x, int y, int k)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + k * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }

    /// <summary>
    /// The Meadow's flat decals round the camera (art bible: sparse, about one small cluster per 3 x 3 u, nothing above her ankle):
    /// dead briar, flat-topped charred stumps, Blight pools, bone that grows thicker as the run nears the Stag, and now and then
    /// what a fleeing villager dropped. Inside the boss arena only Blight bone, thickening toward the centre.
    /// </summary>
    public class MeadowDecor : MonoBehaviour
    {
        const float Cell = 3f;
        static MeadowDecor inst;
        CameraRig rig;
        CharacterSheet sheet;
        bool arena;
        readonly Dictionary<Vector2Int, List<SpriteRenderer>> cells = new Dictionary<Vector2Int, List<SpriteRenderer>>();
        readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
        readonly List<Vector2Int> drop = new List<Vector2Int>();
        static readonly string[] Story = { "lantern", "basket", "cart" };

        public static void Ensure(CameraRig rig)
        {
            if (inst != null || rig == null) return;
            var sheet = CharacterSheet.Load("env_meadow");
            if (sheet == null) return;
            inst = new GameObject("MeadowDecor").AddComponent<MeadowDecor>();
            inst.rig = rig; inst.sheet = sheet;
        }

        void OnDestroy() { if (inst == this) inst = null; }

        void LateUpdate()
        {
            if (rig == null) return;
            if (arena != RunContext.ArenaActive) { arena = RunContext.ArenaActive; foreach (var k in new List<Vector2Int>(cells.Keys)) Release(k); }
            rig.ViewBounds(out var c, out var h);
            int x0 = Mathf.FloorToInt((c.x - h.x - 1f) / Cell), x1 = Mathf.FloorToInt((c.x + h.x + 1f) / Cell);
            int y0 = Mathf.FloorToInt((c.y - h.y - 1f) / Cell), y1 = Mathf.FloorToInt((c.y + h.y + 1f) / Cell);
            drop.Clear();
            foreach (var k in cells.Keys) if (k.x < x0 - 1 || k.x > x1 + 1 || k.y < y0 - 1 || k.y > y1 + 1) drop.Add(k);
            foreach (var k in drop) Release(k);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                {
                    var k = new Vector2Int(x, y);
                    if (!cells.ContainsKey(k)) Fill(k);
                }
        }

        static float Progress()
        {
            var run = RunContext.Run;
            float boss = RunContext.Db != null && RunContext.Db.spawnTable != null ? RunContext.Db.spawnTable.bossTime : 300f;
            return run == null ? 0f : Mathf.Clamp01(run.Clock / Mathf.Max(1f, boss));
        }

        void Fill(Vector2Int k)
        {
            var list = new List<SpriteRenderer>();
            cells[k] = list;
            float H(int n) => EnvLooks.Hash(k.x, k.y, n);
            var c0 = new Vector2((k.x + 0.5f) * Cell, (k.y + 0.5f) * Cell);
            if (arena)
            {
                Vector2 d = c0 - RunContext.ArenaCenter, hs = RunContext.ArenaHalfSize;
                if (Mathf.Abs(d.x) > hs.x - 0.5f || Mathf.Abs(d.y) > hs.y - 0.5f) return;
                float e = Mathf.Max(Mathf.Abs(d.x) / hs.x, Mathf.Abs(d.y) / hs.y); // 0 at the centre, 1 at the ribs
                int n = Mathf.FloorToInt((1f - e) * 3.2f + H(1) * 1.1f);
                for (int i = 0; i < n; i++)
                    Put(list, (H(10 + i) < 0.25f + (1f - e) * 0.5f ? "boneBig" : "bones") + (int)(H(20 + i) * 3f), c0 + new Vector2(H(30 + i) - 0.5f, H(40 + i) - 0.5f) * Cell * 0.8f, H(50 + i) < 0.5f);
                return;
            }
            if (H(1) > 0.55f) return;
            float bone = 0.08f + 0.34f * Progress();
            var at = c0 + new Vector2(H(2) - 0.5f, H(3) - 0.5f) * Cell * 0.6f;
            int count = 1 + Mathf.FloorToInt(H(4) * 2.4f);
            for (int i = 0; i < count; i++)
            {
                float r = H(20 + i);
                int v = (int)(H(60 + i) * 3f);
                string nm = i == 0 && H(5) < 0.05f ? Story[(int)(H(6) * Story.Length)]
                    : r < bone ? "bones" + v
                    : r < bone + 0.34f ? "briar" + v
                    : r < bone + 0.56f ? "stump" + v
                    : r < bone + 0.7f ? "pool" + v
                    : "briar" + v;
                Put(list, nm, at + (i == 0 ? Vector2.zero : new Vector2(H(30 + i) - 0.5f, (H(40 + i) - 0.5f) * 0.7f) * 1.6f), H(50 + i) < 0.5f);
            }
        }

        void Put(List<SpriteRenderer> list, string name, Vector2 pos, bool flip)
        {
            int clip = sheet.ClipIndex(name);
            if (clip < 0) return;
            var r = free.Count > 0 ? free.Pop() : EnvLooks.Renderer("decal", transform, Sorting.Background + 10);
            r.gameObject.SetActive(true);
            r.sprite = sheet.Get(clip, 0, 0);
            r.flipX = flip;
            r.transform.position = new Vector3(Mathf.Round(pos.x * 35f) / 35f, Mathf.Round(pos.y * 35f) / 35f, 0f);
            list.Add(r);
        }

        void Release(Vector2Int k)
        {
            if (!cells.TryGetValue(k, out var list)) return;
            foreach (var r in list) { r.gameObject.SetActive(false); free.Push(r); }
            cells.Remove(k);
        }
    }

    [Serializable] public class VSprite { public string n; public int w, h, bw, top; public int[] lights, fires, lamps, embers, smoke; }
    [Serializable] public class VBuilding { public string k; public int x, y, ashX, ashY; }
    [Serializable] public class VItem { public string s; public int x, y, ruin; }
    [Serializable] public class VGround { public int w, h, ax, ay; }
    [Serializable]
    public class VLayout
    {
        public float vu; public int hw, hh; public VGround ground;
        public VSprite[] sprites; public VBuilding[] buildings; public VItem[] items;
        public int[] posts, braziers, open, garden, cauldron, gateLamp;
        public string[] pal; // the brew's colours (VillageFx.cs, BrewPal order)
    }

    /// <summary>
    /// The refuge in the approved art, laid out as the art engine drew it on Unity's own spots: the baked floor (paths, square,
    /// garden, the forest and palisade past the walls), the Meadow Gate and south stakes in front of everything, the five buildings
    /// from locked silhouette to ruin to level 3 (lit when staffed, dark when idle), burned houses, props, braziers that light up as
    /// the refuge is rebuilt, lamp posts, the Cauldron, and the villagers: cured ones walking, infected ones waiting by the pot.
    /// Engine coordinates are px with y down; the layout's vu (34.6 px) is one Unity unit.
    /// </summary>
    public partial class VillageLooks : MonoBehaviour
    {
        VLayout L;
        CharacterSheet S;
        float vu;
        readonly Dictionary<string, VSprite> meta = new Dictionary<string, VSprite>();
        Transform root;

        sealed class Live { public SpriteRenderer B, G; public FxClip C; public float Ph, Fps, K; public Vector2 P; public int Kind; }
        sealed class House
        {
            public VBuilding B; public Transform Root; public SpriteRenderer Body, Ash, Shadow;
            public readonly List<Live> Lives = new List<Live>(); public readonly List<SpriteRenderer> Pools = new List<SpriteRenderer>();
            public VSprite M; public string Shown; public bool Ruin;
        }
        sealed class Folk { public SpriteRenderer R; public bool Inf, Right, Brew; public int Kind, Slot; public Vector2 Pos, Target; public float Speed, Wait, Ph; }

        House[] houses;
        readonly List<Live> lives = new List<Live>();       // everything that flickers or burns, houses' own included
        readonly List<Live> braziers = new List<Live>();
        readonly List<Live> postLamps = new List<Live>();
        readonly List<SpriteRenderer> brazierPools = new List<SpriteRenderer>(), postPools = new List<SpriteRenderer>();
        readonly List<Vector2> smokes = new List<Vector2>();  // ruins' smoulder smoke (always on)
        readonly List<Folk> folk = new List<Folk>();
        SpriteRenderer gardenBare, witchPool, witchGlow;
        Transform witch;
        Vector2 cauldron;
        float t;
        static readonly string[] Kinds = { "farmer", "cook", "smith", "child" };
        static readonly Color Stone1 = Hex("26262b"), Stone2 = Hex("36363c"), Parch = Hex("D9C9A3"), Gold = Hex("FFC857"), GoldL = Hex("FFE08A");
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        public const int Standing = Sorting.Enemies;

        /// <summary>Builds the refuge under `parent`, or returns null when the baked art is missing (the placeholders stay).</summary>
        public static VillageLooks Create(Transform parent)
        {
            var json = Resources.Load<TextAsset>("Characters/env_village_layout");
            var sheet = CharacterSheet.Load("env_village");
            if (json == null || sheet == null) return null;
            var v = new GameObject("VillageArt").AddComponent<VillageLooks>();
            v.transform.SetParent(parent, false);
            v.root = v.transform;
            v.L = JsonUtility.FromJson<VLayout>(json.text);
            v.S = sheet;
            v.vu = v.L.vu;
            foreach (var s in v.L.sprites) v.meta[s.n] = s;
            v.Build();
            return v;
        }

        public Vector2 P(float x, float y) => new Vector2(x / vu, -y / vu);
        /// <summary>Layout px per Unity unit.</summary>
        public float Vu => vu;
        static Vector2 Px2(float x, float y) => new Vector2(x * PxU, -y * PxU);
        Sprite Spr(string n) { int c = S.ClipIndex(n); return c < 0 ? null : S.Get(c, 0, 0); }
        FxClip C(string n) => Clip("env_village", n);

        void Build()
        {
            var g = L.ground;
            var ground = EnvLooks.Renderer("Ground", root, Sorting.Background);
            ground.sprite = EnvLooks.Whole("village_ground", new Vector2(g.ax / (float)g.w, 1f - g.ay / (float)g.h), vu);
            var front = EnvLooks.Renderer("GateAndStakes", root, Sorting.Player + 10);
            front.sprite = EnvLooks.Whole("village_front", new Vector2(g.ax / (float)g.w, 1f - g.ay / (float)g.h), vu);

            // the gate's lantern, hung in front of everything
            AddLive(root, "lamp", P(L.gateLamp[0], L.gateLamp[1]), Sorting.Player + 11, 0f, 1.35f);

            // the five buildings
            houses = new House[L.buildings.Length];
            for (int i = 0; i < houses.Length; i++)
            {
                var b = L.buildings[i];
                var h = houses[i] = new House { B = b };
                h.Ash = EnvLooks.Renderer("Ash_" + b.k, root, Sorting.Background + 1);
                h.Ash.sprite = Spr("ash_" + b.k);
                h.Ash.transform.localPosition = P(b.ashX, b.ashY);
                h.Shadow = EnvLooks.Renderer("Shadow_" + b.k, root, Sorting.Background + 2);
                h.Shadow.sprite = EnvLooks.White;
                h.Shadow.color = new Color(0f, 0f, 0f, 0.42f);
                h.Root = EnvLooks.Group("House_" + b.k, root, P(b.x, b.y), Standing);
                h.Body = EnvLooks.Renderer("Body", h.Root, 0);
            }
            gardenBare = EnvLooks.Renderer("GardenBare", root, Sorting.Background + 1);
            gardenBare.sprite = Spr("gardenBare");
            gardenBare.transform.localPosition = P(L.garden[0], L.garden[1]);

            // burned houses, props, the garden fence
            foreach (var it in L.items)
            {
                var r = EnvLooks.Group(it.s, root, P(it.x, it.y), Standing);
                var body = EnvLooks.Renderer("Body", r, 0);
                body.sprite = Spr(it.s);
                if (it.ruin == 1 && meta.TryGetValue(it.s, out var m)) DressRuin(r, P(it.x, it.y), m, null);
            }

            // the Cauldron: the refuge's hearth, its brightest fixed light
            cauldron = P(L.cauldron[0], L.cauldron[1]);
            var cr = caulRoot = EnvLooks.Group("Cauldron", root, cauldron, Standing);
            EnvLooks.Renderer("Pot", cr, 0).sprite = Spr("cauldron");
            AddLive(cr, "cauldronLive", Vector2.zero, 1, 0f, 1f);
            caulPool = Pool(root, cauldron, 124, 78, 0.5f);

            // braziers on the stakes, lamp posts
            for (int i = 0; i + 1 < L.braziers.Length; i += 2)
            {
                var p = P(L.braziers[i], L.braziers[i + 1]);
                var br = EnvLooks.Group("Brazier", root, p, Standing);
                var lv = AddLive(br, "brazierOn", Vector2.zero, 0, i * 0.37f, 1f);
                braziers.Add(lv);
                brazierPools.Add(Pool(root, p + Px2(0, 4), 44, 26, 0.32f));
            }
            for (int i = 0; i + 1 < L.posts.Length; i += 2)
            {
                var p = P(L.posts[i], L.posts[i + 1]);
                var pr = EnvLooks.Group("Post", root, p, Standing);
                EnvLooks.Renderer("Body", pr, 0).sprite = Spr("post");
                postLamps.Add(AddLive(pr, "lamp", Px2(5, -19), 1, i * 0.5f, 1.1f));
                postPools.Add(Pool(root, p + Px2(5, 2), 34, 18, 0.3f));
            }
        }

        Live AddLive(Transform parent, string clip, Vector2 local, int order, float phase, float scale)
        {
            var c = C(clip);
            var lv = new Live { C = c, Ph = phase, Fps = c.Fps, K = 1f, P = local, Kind = c.Count <= 1 ? 1 : 0 };
            lv.B = EnvLooks.Renderer(clip, parent, order);
            lv.B.transform.localPosition = local;
            lv.B.transform.localScale = new Vector3(scale, scale, 1f);
            lv.G = EnvLooks.Renderer(clip + "~g", lv.B.transform, order + 1, true);
            Show(lv.B, lv.G, c, 0, 0);
            lives.Add(lv);
            return lv;
        }

        SpriteRenderer Pool(Transform parent, Vector2 at, float rx, float ry, float k)
        {
            var c = C("pool");
            var r = EnvLooks.Renderer("LightPool", parent, Sorting.Background + 3, true);
            r.sprite = c.Ok && c.Glow >= 0 ? c.S.Get(c.Glow, 0, 0) : null;
            r.transform.localPosition = at;
            r.transform.localScale = new Vector3(rx / 64f, ry / 32f, 1f);
            r.color = new Color(1f, 1f, 1f, k);
            return r;
        }

        // a ruin's smoulder: coals where the engine put them, a little light on the floor, smoke
        void DressRuin(Transform r, Vector2 at, VSprite m, House h)
        {
            for (int j = 0; j + 1 < m.embers.Length; j += 2)
            {
                var lv = AddLive(r, "coals", Px2(m.embers[j], m.embers[j + 1]), 1, j * 0.29f, 1f);
                h?.Lives.Add(lv);
                var pool = Pool(root, at + Px2(m.embers[j], m.embers[j + 1] + 2), 18, 9, 0.32f);
                h?.Pools.Add(pool);
            }
            if (h == null && m.smoke.Length >= 2) smokes.Add(at + Px2(m.smoke[0], m.smoke[1]));
        }

        /// <summary>One building's look. level: -1 locked (a dark silhouette), 0 ruin (smouldering), 1-3 built; lit: staffed.
        /// Returns its sprite's metadata (width and height in px) for the caller's footprint and label.</summary>
        public VSprite SetHouse(int i, int level, bool lit)
        {
            if (houses == null || i < 0 || i >= houses.Length) return null;
            var h = houses[i];
            string name = h.B.k + "_" + Mathf.Max(0, level) + (level > 0 && !lit ? "i" : "");
            string key = name + (level < 0 ? "#" : "");
            if (h.Shown == key) return h.M;
            h.Shown = key;
            meta.TryGetValue(name, out h.M);
            foreach (var lv in h.Lives) { lives.Remove(lv); Destroy(lv.B.gameObject); }
            foreach (var p in h.Pools) Destroy(p.gameObject);
            h.Lives.Clear(); h.Pools.Clear();
            h.Body.sprite = Spr(name);
            h.Body.color = level < 0 ? new Color(0.13f, 0.12f, 0.15f, 1f) : Color.white;
            h.Ruin = level == 0;
            h.Ash.enabled = level <= 0;
            if (i == 1) gardenBare.enabled = level <= 0;
            var m = h.M;
            if (m == null) return null;
            int bw = m.bw > 0 ? m.bw : m.w - 20;
            h.Shadow.transform.localPosition = P(h.B.x, h.B.y) + Px2(4, 3);
            h.Shadow.transform.localScale = new Vector3(bw + 4, 5f, 1f);
            Vector2 at = P(h.B.x, h.B.y);
            if (level == 0) DressRuin(h.Root, at, m, h);
            if (level > 0)
            {
                for (int j = 0; j + 1 < m.lights.Length; j += 2) h.Lives.Add(AddLive(h.Root, "winGlow", Px2(m.lights[j], m.lights[j + 1]), 1, j * 0.7f, 1f));
                for (int j = 0; j + 1 < m.lamps.Length; j += 2)
                {
                    h.Lives.Add(AddLive(h.Root, "lamp", Px2(m.lamps[j], m.lamps[j + 1]), 1, j * 0.4f, 1f));
                    h.Pools.Add(Pool(root, at + Px2(m.lamps[j], 6), 40, 20, 0.3f));
                }
                for (int j = 0; j + 1 < m.fires.Length; j += 2) { var lv = AddLive(h.Root, "chimFire", Px2(m.fires[j], m.fires[j + 1]), 1, j * 0.3f, 1f); lv.Kind = 2; h.Lives.Add(lv); }
                if (m.lights.Length > 0) h.Pools.Add(Pool(root, at + Px2(0, 8), bw * 0.6f, 18, 0.18f));
            }
            return m;
        }

        /// <summary>Braziers and lamp posts: day 0 (before the first run) two braziers burn and the posts are dark;
        /// after it, four more braziers burn, and two more for every building that stands.</summary>
        public void SetLit(int built, bool day0)
        {
            int on = day0 ? 2 : 4 + built * 2;
            for (int i = 0; i < braziers.Count; i++)
            {
                bool lit = i < on;
                braziers[i].C = C(lit ? "brazierOn" : "brazier");
                braziers[i].G.enabled = lit;
                brazierPools[i].enabled = lit;
                if (!lit) Show(braziers[i].B, braziers[i].G, braziers[i].C, 0, 0);
            }
            for (int i = 0; i < postLamps.Count; i++) { postLamps[i].B.enabled = !day0; postLamps[i].G.enabled = !day0; postPools[i].enabled = !day0; }
        }

        /// <summary>Her in the refuge: a lantern glow and a small pool of light follow her.</summary>
        public void Follow(Transform witchRoot)
        {
            witch = witchRoot;
            witchPool = Pool(root, Vector2.zero, 40, 20, 0.3f);
            witchGlow = EnvLooks.Renderer("Lantern", root, Sorting.Player + 9, true);
            witchGlow.sprite = FxParticles.GlowSprite;
            witchGlow.color = new Color(Gold.r, Gold.g, Gold.b, 0.32f);
            witchGlow.transform.localScale = Vector3.one * (18f / 16f);
        }

        // ---------------------------------------------------------------- villagers

        /// <summary>Keeps `free` cured villagers walking the open ground and `infected` waiting round the Cauldron.</summary>
        public void SyncFolk(int free, int infected)
        {
            int haveF = 0, haveI = 0;
            foreach (var f in folk) if (f.Inf) haveI++; else haveF++;
            for (int i = haveF; i < free; i++) folk.Add(MakeFolk(false, i));
            for (int i = haveI; i < infected; i++) folk.Add(MakeFolk(true, i));
            for (int i = folk.Count - 1; i >= 0; i--)
            {
                var f = folk[i];
                if (f.Inf ? haveI > infected : haveF > free)
                {
                    if (f.Inf) haveI--; else haveF--;
                    Destroy(f.R.gameObject); folk.RemoveAt(i);
                }
            }
        }

        Folk MakeFolk(bool inf, int slot)
        {
            var f = new Folk { Inf = inf, Slot = slot, Kind = (slot + (inf ? 1 : 0)) % Kinds.Length, Speed = R(0.5f, 1.1f), Wait = R(0f, 2f), Ph = R(0f, 1f) };
            f.R = EnvLooks.Renderer(inf ? "Infected" : "Villager", root, Standing);
            if (inf)
            {
                // a ring round the pot, more rings as more wait
                float a = 0.25f + slot * 0.62f, rr = 50f + (slot / 10) * 16f + R(0f, 12f);
                f.Pos = cauldron + P(Mathf.Cos(a) * rr, 16f + Mathf.Sin(a) * rr * 0.5f);
                f.Right = Mathf.Cos(a) <= 0f;
            }
            else { f.Pos = Open(); f.Target = Open(); }
            f.R.transform.localPosition = f.Pos;
            return f;
        }

        Vector2 Open()
        {
            int n = L.open.Length / 2, i = UnityEngine.Random.Range(0, n);
            return P(L.open[i * 2] + R(-20f, 20f), L.open[i * 2 + 1] + R(-14f, 14f));
        }

        void StepFolk(float dt)
        {
            foreach (var f in folk)
            {
                if (f.Brew) continue; // the brew moves them
                string clip;
                int frame = 0;
                if (f.Inf)
                {
                    f.Ph += dt * 0.6f;
                    clip = "folk_" + Kinds[f.Kind] + "_inf";
                    f.R.transform.localPosition = f.Pos + new Vector2(Mathf.Round(Mathf.Sin(f.Ph * Mathf.PI * 2f)) * PxU, 0f);
                }
                else if (f.Wait > 0f) { f.Wait -= dt; clip = "folk_" + Kinds[f.Kind] + "_stand"; }
                else
                {
                    Vector2 d = f.Target - f.Pos;
                    if (d.magnitude < 0.09f) { f.Target = Open(); f.Wait = R(0.5f, 3f); clip = "folk_" + Kinds[f.Kind] + "_stand"; }
                    else
                    {
                        f.Pos = Vector2.MoveTowards(f.Pos, f.Target, f.Speed * dt);
                        if (Mathf.Abs(d.x) > 0.02f) f.Right = d.x > 0f;
                        f.Ph += dt * f.Speed * vu / 30f;
                        clip = "folk_" + Kinds[f.Kind] + "_walk";
                        frame = Mathf.FloorToInt(f.Ph * 8f) % 8;
                    }
                    f.R.transform.localPosition = new Vector2(Mathf.Round(f.Pos.x * 35f) / 35f, Mathf.Round(f.Pos.y * 35f) / 35f);
                }
                int ci = S.ClipIndex(clip);
                if (ci >= 0) f.R.sprite = S.Get(ci, f.Right ? 0 : 1, frame);
            }
        }

        // ---------------------------------------------------------------- live: flames, flicker, smoke, embers

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || S == null) return;
            t += dt;
            foreach (var lv in lives)
            {
                if (!lv.B.gameObject.activeInHierarchy) continue;
                if (lv.C.Count > 1)
                {
                    lv.Ph += dt;
                    Show(lv.B, lv.G, lv.C, 0, Mathf.FloorToInt(lv.Ph * lv.Fps) % lv.C.Count);
                }
                else if (lv.Kind == 1 && lv.G != null)
                    lv.G.color = new Color(1f, 1f, 1f, 0.85f + 0.15f * Mathf.Sin(t * 5f + lv.Ph * 7f));
            }
            StepBrew(dt);
            StepRaise(dt);
            StepFolk(dt);
            if (witch != null && witchPool != null)
            {
                Vector2 w = witch.localPosition;
                float fl = 0.92f + 0.08f * Mathf.Sin(t * 9f) * Mathf.Sin(t * 3.7f);
                witchPool.transform.localPosition = w + Px2(0, 2);
                witchPool.color = new Color(1f, 1f, 1f, 0.28f * fl);
                witchGlow.transform.localPosition = w + WitchAnimator.LanternOffset;
                witchGlow.color = new Color(Gold.r, Gold.g, Gold.b, 0.32f * fl);
            }
            Particles(dt);
        }

        void Particles(float dt)
        {
            var ps = Ps;
            if (ps.Load > 0.7f) return;
            // the Cauldron: gold embers and steam off the brew
            if (Chance(dt * 10f)) { ps.Spawn(Px.Ember, cauldron + Px2(R(-12f, 12f), -40f), R(-10f, 10f), R(-40f, -20f), R(0.6f, 1.2f), GoldL); Over(); }
            if (Chance(dt * 6f)) { ps.Spawn(Px.Vapour, cauldron + Px2(R(-14f, 14f), -42f), R(-4f, 4f), R(-22f, -12f), R(1f, 1.8f), Parch, 3.2f); Over(); }
            foreach (var h in houses)
            {
                if (h.M == null) continue;
                Vector2 at = P(h.B.x, h.B.y);
                foreach (var lv in h.Lives)
                    if (lv.Kind == 2 && Chance(dt * 5f)) { ps.Spawn(Px.Smoke, at + lv.P + Px2(0, -4), R(-4f, 4f), R(-18f, -10f), R(1.4f, 2.4f), Stone2, 3f); Over(); }
                if (h.Ruin && h.M.smoke.Length >= 2 && Chance(dt * 2f)) { ps.Spawn(Px.Smoke, at + Px2(h.M.smoke[0], h.M.smoke[1]), R(-5f, 5f), R(-16f, -8f), R(1.2f, 2.2f), Stone1, 3f); Over(); }
                else if (!h.Ruin && h.M.smoke.Length >= 2 && h.Shown != null && !h.Shown.EndsWith("i") && Chance(dt * 1.2f)) { ps.Spawn(Px.Smoke, at + Px2(h.M.smoke[0], h.M.smoke[1]), R(-3f, 3f), R(-12f, -7f), R(1f, 1.8f), Stone1, 2f); Over(); }
            }
            foreach (var s in smokes) if (Chance(dt * 2f)) { ps.Spawn(Px.Smoke, s, R(-5f, 5f), R(-16f, -8f), R(1.2f, 2.2f), Stone1, 3f); Over(); }
            for (int i = 0; i < braziers.Count; i++)
                if (braziers[i].G.enabled && Chance(dt * 1.5f)) { ps.Spawn(Px.Ember, (Vector2)braziers[i].B.transform.parent.localPosition + Px2(0, -16), R(-6f, 6f), R(-30f, -15f), R(0.5f, 1f), Gold); Over(); }
        }

        // smoke and embers over the roofs they rise from
        static void Over() => Ps.LastOrder(Sorting.Player + 5);
    }
}
