using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Her powers drawn with the approved art (the Powers board; evolved forms are the white-hot ones). Visual only:
    /// the weapons and CombatManager still own every position, timer, hit and number, and call in here to draw.
    /// Sheets (Resources/Characters/fx_*.png + .json, baked by the art engine's export_fx.mjs) hold two layers per
    /// clip: the body ("name") and its light ("name~g"), which is added onto the ground like the engine's light buffer.
    /// Angles: direction i of n = i * 360 / n degrees counter-clockwise from +x. Sizes are exact at 35 px per u.
    /// </summary>
    public static class PowerArt
    {
        /// <summary>Flying things (bolts, missiles, wisps) are drawn this high over their hit point, at body height.</summary>
        public const float Lift = 0.4f;
        public const float PxU = 1f / 35f;

        public static bool On => RunContext.Cfg != null && RunContext.Cfg.usePowerArt;

        // ---- palette (the engine's)
        public static readonly Color[] Hearth = Hexes("3a1a10", "7A3A22", "B9862E", "FFC857", "FFE08A", "FFF2D6", "ffffff");
        public static readonly Color[] Teal = Hexes("06201d", "0B3F3A", "127066", "22B8A8", "5FE0C0", "c8fff0", "ffffff");
        public static readonly Color[] Lime = Hexes("1F3308", "3F6A10", "76B51C", "A8E83A", "DBFF8A");
        public static readonly Color[] Wood = Hexes("0e0906", "1f130b", "352112", "523419", "734b24");
        public static readonly Color[] FireRamp = Hexes("ffffff", "FFF2D6", "FFE08A", "FFC857", "f0a030", "c86a1e", "7A3A22", "4a2016", "2a120e");
        public static readonly Color Moon = Hex("E6F4F2"), Ice = Hex("8FD8E8"), IceL = Hex("C8F4FF"), Thorn = Hex("FFE08A");
        /// <summary>Teal and gold, alternating: the evolved edge.</summary>
        public static Color TG(int k) => (k & 1) != 0 ? Teal[4] : Hearth[3];

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static Color[] Hexes(params string[] h) { var r = new Color[h.Length]; for (int i = 0; i < h.Length; i++) r[i] = Hex(h[i]); return r; }

        // ---- clips
        public sealed class FxClip
        {
            public readonly CharacterSheet S;
            public readonly int Body, Glow;
            public FxClip(CharacterSheet s, string name) { S = s; Body = s != null ? s.ClipIndex(name) : -1; Glow = s != null ? s.ClipIndex(name + "~g") : -1; }
            public bool Ok => Body >= 0;
            public int Count => Ok ? S.Clips[Body].count : 0;
            public int Dirs => Ok ? S.Clips[Body].dirs : 1;
            public float Fps => Ok ? S.Clips[Body].fps : 1f;
        }

        static readonly Dictionary<string, FxClip> clips = new Dictionary<string, FxClip>();
        public static FxClip Clip(string sheet, string name)
        {
            string key = sheet + "/" + name;
            if (!clips.TryGetValue(key, out var c)) clips[key] = c = new FxClip(CharacterSheet.Load(sheet), name);
            return c;
        }

        /// <summary>Turns a placeholder renderer into an art renderer and adds its light child. Returns the light.</summary>
        public static SpriteRenderer Dress(SpriteRenderer body)
        {
            if (placeholder == null) placeholder = body.sharedMaterial;
            body.sharedMaterial = SpriteFx.Fx;
            body.color = Color.white;
            body.transform.localScale = Vector3.one;
            body.transform.localRotation = Quaternion.identity;
            var g = new GameObject("Light").AddComponent<SpriteRenderer>();
            g.transform.SetParent(body.transform, false);
            g.sharedMaterial = SpriteFx.Add;
            g.sortingOrder = body.sortingOrder + 1;
            return g;
        }

        static Material placeholder;

        /// <summary>A pooled renderer dressed before: back to art (it may have been a placeholder since).</summary>
        public static void Redress(SpriteRenderer body, SpriteRenderer glow)
        {
            body.sharedMaterial = SpriteFx.Fx;
            body.transform.localScale = Vector3.one;
            body.transform.localRotation = Quaternion.identity;
            glow.gameObject.SetActive(true);
        }

        /// <summary>A pooled renderer going back to its placeholder shape: default material, light hidden.</summary>
        public static void Undress(SpriteRenderer body, SpriteRenderer glow)
        {
            body.sharedMaterial = placeholder;
            if (glow != null) glow.gameObject.SetActive(false);
        }

        public static void Show(SpriteRenderer body, SpriteRenderer glow, FxClip c, int dir, int frame, float alpha = 1f)
        {
            if (c == null || !c.Ok) return;
            body.sprite = c.S.Get(c.Body, dir, frame);
            body.color = new Color(1f, 1f, 1f, alpha);
            if (glow == null) return;
            glow.enabled = c.Glow >= 0;
            if (c.Glow >= 0) { glow.sprite = c.S.Get(c.Glow, dir, frame); glow.color = new Color(1f, 1f, 1f, alpha); }
        }

        /// <summary>The nearest of n directions to a world direction.</summary>
        public static int Dir(Vector2 v, int n)
        {
            float a = Mathf.Atan2(v.y, v.x);
            return ((Mathf.RoundToInt(a / (Mathf.PI * 2f) * n) % n) + n) % n;
        }

        /// <summary>Her lantern in the world: where casts flare and missiles leave from.</summary>
        public static Vector2 Lantern()
        {
            if (RunContext.Player == null) return Vector2.zero;
            Vector2 w = RunContext.Player.Position;
            return w + new Vector2(WitchAnimator.LanternOffset.x * 0.5f, 24f * PxU);
        }

        // ---- the particles (motes, embers, sparks, grit, vapour, flakes, snow, fire) and light flashes
        public static FxParticles Ps => FxParticles.Get();
        public static float R(float a, float b) => Random.Range(a, b);
        public static bool Chance(float p) => Random.value < p;
    }

    public enum Px { Spark, Mote, Flake, Vapour, Ember, Fire, Grit, Snow, Light }

    /// <summary>
    /// The engine's particles, in world units (u, y up). Each particle has a core renderer (tinted pixels) and, for the
    /// glowing kinds, a light renderer added onto the ground. Motion rules are the engine's own, converted from px.
    /// </summary>
    public class FxParticles : MonoBehaviour
    {
        const int Max = 700;
        const float G = 950f / 35f; // gravity, u/s^2
        static FxParticles inst;
        static float LinearAlpha => QualitySettings.activeColorSpace == ColorSpace.Linear ? 1.4f : 1f; // see SpriteFx.Fx

        class P
        {
            public Px K; public Vector2 Pos, Vel; public float Life, Max, Size, Seed, Floor, K2; public Color Col; public bool Big;
            public SpriteRenderer Core, Glow;
        }

        readonly List<P> live = new List<P>(256);
        readonly Stack<P> free = new Stack<P>(256);
        Transform root;
        float t;
        static Sprite dot, line, plus, flake2, disc, glow;

        public static FxParticles Get()
        {
            if (inst != null) return inst;
            inst = new GameObject("FxParticles").AddComponent<FxParticles>();
            inst.root = inst.transform;
            return inst;
        }

        void OnDestroy() { if (inst == this) inst = null; }

        static Sprite Make(int w, int h, System.Func<int, int, float> a, Vector2 pivot)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a(x, y)) * 255));
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, 35f, 0, SpriteMeshType.FullRect);
        }

        static void Sprites()
        {
            if (dot != null) return;
            dot = Make(1, 1, (x, y) => 1f, new Vector2(0.5f, 0.5f));
            line = Make(1, 1, (x, y) => 1f, new Vector2(1f, 0.5f));
            plus = Make(3, 3, (x, y) => x == 1 || y == 1 ? 1f : 0.45f, new Vector2(0.5f, 0.5f));
            flake2 = Make(5, 5, (x, y) => { int dx = Mathf.Abs(x - 2), dy = Mathf.Abs(y - 2); return dx == 0 || dy == 0 ? (dx + dy <= 2 ? 1f : 0f) : dx == 2 && dy == 2 ? 0.7f : 0f; }, new Vector2(0.5f, 0.5f));
            disc = Make(32, 32, (x, y) => { float dx = (x + 0.5f - 16f) / 16f, dy = (y + 0.5f - 16f) / 16f; return dx * dx + dy * dy <= 1f ? 1f : 0f; }, new Vector2(0.5f, 0.5f));
            glow = Make(32, 32, (x, y) => { float dx = (x + 0.5f - 16f) / 16f, dy = (y + 0.5f - 16f) / 16f, d = Mathf.Sqrt(dx * dx + dy * dy); float f = Mathf.Max(0f, 1f - d); return f * f; }, new Vector2(0.5f, 0.5f));
            glow.texture.filterMode = FilterMode.Bilinear;
        }

        P Take()
        {
            if (free.Count > 0) return free.Pop();
            Sprites();
            var p = new P();
            p.Core = new GameObject("p").AddComponent<SpriteRenderer>();
            p.Core.transform.SetParent(root, false);
            p.Glow = new GameObject("l").AddComponent<SpriteRenderer>();
            p.Glow.transform.SetParent(root, false);
            p.Glow.sharedMaterial = SpriteFx.Add;
            p.Glow.sprite = glow;
            return p;
        }

        /// <summary>Spawns a particle. Engine units: velocity in px/s with y down, size and life as the engine's.</summary>
        public void Spawn(Px k, Vector2 pos, float vxPx, float vyPx, float life, Color col, float size = 1f, float floorDownPx = float.NaN)
        {
            if (live.Count >= Max || life <= 0f) return;
            var p = Take();
            p.K = k; p.Pos = pos; p.Vel = new Vector2(vxPx, -vyPx) / 35f; p.Life = p.Max = life; p.Col = col; p.Size = size;
            p.Seed = Random.value * 100f; p.Floor = float.IsNaN(floorDownPx) ? float.NegativeInfinity : pos.y - floorDownPx / 35f;
            p.Big = Random.value < 0.4f;
            bool soft = k == Px.Vapour;
            p.Core.sortingOrder = soft ? Sorting.Ground + 3 : Sorting.Projectiles + 2;
            p.Glow.sortingOrder = p.Core.sortingOrder + 1;
            p.Core.gameObject.SetActive(k != Px.Light);
            p.Glow.gameObject.SetActive(k == Px.Spark || k == Px.Mote || k == Px.Ember || k == Px.Light || k == Px.Fire);
            live.Add(p);
        }

        /// <summary>A light flash on the ground: radius in px, strength k, fading out over `life` (the engine's lights.add).</summary>
        public void Light(Vector2 pos, float rPx, Color col, float k, float life)
        {
            Spawn(Px.Light, pos, 0f, 0f, life, col, rPx);
            live[live.Count - 1].K2 = k;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            t += dt;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.Life -= dt;
                if (p.Life <= 0f) { p.Core.gameObject.SetActive(false); p.Glow.gameObject.SetActive(false); free.Push(p); live[i] = live[live.Count - 1]; live.RemoveAt(live.Count - 1); continue; }
                Step(p, dt);
                Draw(p);
            }
        }

        void Step(P p, float dt)
        {
            var v = p.Vel;
            switch (p.K)
            {
                case Px.Fire: v.y += 95f / 35f * dt; v.x += Mathf.Sin(t * 17f + p.Seed) * 30f / 35f * dt; v.x -= v.x * 5f * dt; v.y -= v.y * 3.2f * dt; break;
                case Px.Grit:
                case Px.Spark:
                {
                    bool grit = p.K == Px.Grit;
                    v.y -= G * (grit ? 1f : 0.45f) * dt;
                    if (grit) v.x -= v.x * 0.8f * dt; else { v.x -= v.x * 2.2f * dt; v.y -= v.y * 2.2f * dt; }
                    float ny = p.Pos.y + v.y * dt;
                    p.Pos.x += v.x * dt;
                    if (v.y < 0f && p.Pos.y >= p.Floor && ny <= p.Floor)
                    {
                        p.Pos.y = p.Floor + 0.25f / 35f;
                        if (!grit) { v.y = -v.y * 0.45f; v.x *= 0.7f; }
                        else if (-v.y > 130f / 35f && Random.value < 0.4f) { v.y = -v.y * 0.25f; v.x = v.x * 0.5f + Random.Range(-10f, 10f) / 35f; }
                        else { v = Vector2.zero; p.Life = Mathf.Min(p.Life, 0.5f); }
                    }
                    else p.Pos.y = ny;
                    p.Vel = v;
                    return;
                }
                case Px.Flake: v.x -= v.x * 2.2f * dt; v.y -= v.y * 2.2f * dt; v.y -= 1f * dt; p.Pos.x += Mathf.Sin(t * 2.5f + p.Seed) * 7f / 35f * dt; break;
                case Px.Ember: v.y += (30f - Mathf.Sin(t * 3f + p.Seed) * 20f) / 35f * dt; v.x += Mathf.Cos(t * 2.3f + p.Seed) * 45f / 35f * dt; v.x -= v.x * 1.6f * dt; v.y -= v.y * 1.6f * dt; break;
                case Px.Mote: v -= v * (0.6f * dt); break;
                case Px.Snow: v.x *= 1f - 2.5f * dt; v.y += (-12f / 35f - v.y) * 2f * dt; p.Pos.x += Mathf.Sin((p.Max - p.Life) * 5f + p.Seed) * 8f / 35f * dt; break;
                case Px.Light: return;
                default: v -= v * (4f * dt); v.y += 5f / 35f * dt; break; // vapour
            }
            p.Vel = v;
            p.Pos += v * dt;
        }

        static void Px1(SpriteRenderer r, Sprite s, Vector2 pos, Color c, float a, float sx = 1f, float sy = 1f, float rot = 0f)
        {
            r.sprite = s; c.a = a; r.color = c;
            var tr = r.transform; tr.position = pos; tr.localScale = new Vector3(sx, sy, 1f); tr.rotation = Quaternion.Euler(0f, 0f, rot);
        }
        static void Glow(SpriteRenderer r, Vector2 pos, float rPx, Color c, float k)
        {
            c.a = Mathf.Clamp01(k); r.color = c;
            var tr = r.transform; tr.position = pos; float s = rPx * 2f / 32f; tr.localScale = new Vector3(s, s, 1f);
        }

        void Draw(P p)
        {
            float k = p.Life / p.Max, sp = p.Vel.magnitude * 35f, rot = Mathf.Atan2(p.Vel.y, p.Vel.x) * Mathf.Rad2Deg;
            switch (p.K)
            {
                case Px.Spark:
                {
                    var head = k > 0.6f ? Color.white : k > 0.3f ? p.Col : p.Col * 0.7f;
                    Px1(p.Core, line, p.Pos, head, 1f, Mathf.Min(8f, 1f + sp * 0.022f), 1f, rot);
                    Glow(p.Glow, p.Pos, 3f, head, 0.4f * k);
                    break;
                }
                case Px.Mote:
                {
                    float len = Mathf.Min(14f, 0.5f + sp * 0.026f) * p.Size, a = k < 0.35f ? k / 0.35f : 1f;
                    Px1(p.Core, line, p.Pos, p.Col, a, Mathf.Max(1f, len * 0.6f), 1f, rot);
                    Glow(p.Glow, p.Pos, 2.5f + p.Size, p.Col, 0.35f * k);
                    break;
                }
                case Px.Flake: Px1(p.Core, p.Size > 1.3f ? plus : dot, p.Pos, p.Col, Mathf.Min(1f, k * 3f)); break;
                case Px.Snow:
                {
                    float u = 1f - k;
                    Px1(p.Core, u > 0.8f ? dot : p.Big && u < 0.55f ? flake2 : plus, p.Pos, p.Col, 0.95f);
                    break;
                }
                case Px.Vapour:
                {
                    float r = p.Size * (0.6f + (1f - k) * 0.9f), s = Mathf.Max(1f, r * 2f) / 32f;
                    Px1(p.Core, disc, p.Pos, p.Col, Mathf.Pow(Mathf.Pow(k, 1.3f) * 0.45f, LinearAlpha), s, s);
                    break;
                }
                case Px.Grit:
                    Px1(p.Core, dot, p.Pos, p.Col, k > 0.25f || k * 4f > 0.5f ? 1f : 0f, p.Size >= 2f ? 2f : 1f, p.Size >= 2f ? 2f : 1f);
                    break;
                case Px.Ember:
                {
                    var c = p.Col.a > 0f && p.Col != Color.white ? p.Col : k > 0.6f ? Color.white : k > 0.3f ? PowerArt.Hearth[5] : PowerArt.Hearth[4];
                    bool blink = k < 0.25f && Mathf.Sin(t * 40f + p.Seed) < 0f;
                    Px1(p.Core, dot, p.Pos, c, blink ? 0f : 1f);
                    Glow(p.Glow, p.Pos, 3f + p.Size, c, blink ? 0f : 0.3f * k);
                    break;
                }
                case Px.Fire:
                {
                    float age = 1f - k, heat = Mathf.Min(0.999f, Mathf.Pow(age, 0.62f) + (p.Seed % 1f) * 0.1f);
                    var F = PowerArt.FireRamp; int idx = Mathf.Min(F.Length - 2, Mathf.FloorToInt(heat * (F.Length - 1)));
                    float r = p.Size * (0.55f + 0.45f * Mathf.Min(1f, age * 7f)) * (1f - age * 0.55f), s = Mathf.Max(1f, r * 2f) / 32f;
                    Px1(p.Core, disc, p.Pos, F[idx], idx >= F.Length - 2 ? Mathf.Min(1f, k * 3f) * 0.85f : 1f, s, s);
                    Glow(p.Glow, p.Pos, r * 2.4f + 2f, F[idx], idx < 6 ? 0.16f * k : 0f);
                    break;
                }
                case Px.Light: Glow(p.Glow, p.Pos, p.Size, p.Col, p.K2 * k); break;
            }
        }
    }
}
