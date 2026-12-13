using System.Collections.Generic;
using UnityEngine;
using static Hearthwitch.PowerArt;

namespace Hearthwitch
{
    /// <summary>
    /// The Stag fight, drawn as the art engine draws it (fx.js fxStag): the violet charge lane, the launch shockwave,
    /// afterimages and speed streaks, snorts and dust; spore volleys; thorn buds; spore mines; phase breaks; the rib
    /// arena rising round her and her gold wave; its death: the burn, the gold wave from where it fell, the bone pile.
    /// Visual only: BossController's timings, damage and positions are unchanged (summons appear where their buds
    /// swelled). Toggle: BalanceConfig.useCoreFx (the core-loop switch: the fight is part of the run).
    /// </summary>
    public static class StagLooks
    {
        public static bool On => CoreLooks.On;

        const string Sheet = "fx_stag";
        public static readonly Color[] Bm = { Hex("3A0A48"), Hex("82009C"), Hex("C040F0"), Hex("F0B8FF") };
        static readonly Color[] Rot = { Hex("170e15"), Hex("2c1a27"), Hex("46293d"), Hex("634259") };
        static readonly Color[] Bone = { Hex("4F4A3D"), Hex("7A735F"), Hex("A89F86"), Hex("d2caae") };
        static readonly Color Ichor = Hex("110D12"), AshC = Hex("262B2E"), Gold = Hex("FFC857"), GoldL = Hex("FFE08A");
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        static FxClip C(string name) => Clip(Sheet, name);
        static Vector2 P2(float x, float yUp) => new Vector2(x, yUp) * PxU;
        static StagRunner Run { get { StagRunner.Ensure(); return StagRunner.Inst; } }

        /// <summary>A point on the Stag's body: u across (-1..1, its facing side positive), v up its sprite (0 feet, 1 top).</summary>
        static Vector2 Body(Enemy e, float u, float v, float face)
        {
            var s = e.Sr != null ? e.Sr.sprite : null;
            float w = s != null ? s.rect.width : 90f, h = s != null ? s.rect.height - s.pivot.y : 90f;
            return e.Pos + P2(u * w * 0.5f * face, v * h);
        }

        // ------------------------------------------------------------------ the charge
        /// <summary>The wind-up starts: the lane appears and fills over the telegraph.</summary>
        public static void Telegraph(Enemy e, Vector2 dir, float length, float seconds) => Run.Lane(e.Pos, dir, length, seconds);

        /// <summary>It launches: a violet shockwave where it stood, dust thrown back.</summary>
        public static void Launch(Enemy e, Vector2 dir, float seconds)
        {
            Run.Launch(e, dir, seconds);
            Ring(e.Pos, 8f, 54f, 0.55f, 0.4f, 2f, Bm[3], Bm[2]);
            for (int i = 0; i < 30; i++)
                Ps.Spawn(Px.Vapour, e.Pos + P2(R(-16f, 16f), R(-3f, 3f)), -dir.x * R(30f, 80f) + R(-30f, 30f), dir.y * R(30f, 80f) - R(8f, 26f), R(0.5f, 1.1f), AshC, Chance(0.4f) ? 3f : 2f);
        }

        /// <summary>Every frame of the fight: embers off its antlers and back, its core's light; snorts on the wind-up; dust on the charge.</summary>
        public static void Tick(Enemy e, int move, Vector2 dir, float stateLeft, int phase, float dt)
        {
            float face = dir.x >= 0f ? 1f : -1f;
            if (Chance(dt * 12f)) Ps.Spawn(Px.Ember, Body(e, R(-0.7f, 0.7f), R(0.82f, 1f), 1f), R(-6f, 6f), -R(12f, 26f), R(0.5f, 1f), Bm[2]);
            if (Chance(dt * 8f)) Ps.Spawn(Px.Ember, Body(e, R(-0.5f, 0.3f), R(0.5f, 0.68f), face), R(-5f, 5f), -R(14f, 30f), R(0.5f, 0.9f), Bm[3]);
            if (Chance(dt * 6f)) Ps.Light(Body(e, 0f, 0.45f, 1f), 56f, Bm[2], 0.7f, 0.3f);
            if (phase >= 3 && Chance(dt * 14f)) Ps.Spawn(Px.Vapour, Body(e, R(-0.35f, 0.35f), R(0.45f, 0.65f), 1f), R(-5f, 5f), -R(12f, 26f), R(0.5f, 0.9f), Bm[1], 2.4f);
            if (move == 1) // the wind-up: violet breath snorted from its skull, the hooves paw
            {
                if (Run.Snort(dt)) for (int i = 0; i < 5; i++) Ps.Spawn(Px.Ember, Body(e, 0.85f, 0.55f, face), face * R(18f, 40f) + R(-6f, 6f), R(-4f, 8f), R(0.3f, 0.6f), Bm[Chance(0.5f) ? 1 : 2]);
                if (Chance(dt * 10f)) Ps.Spawn(Px.Vapour, e.Pos + P2(R(-6f, 10f) * face, R(-1f, 2f)), R(-8f, 8f), -R(4f, 10f), R(0.3f, 0.6f), AshC, 1f);
            }
            else if (move == 2) // the charge: dust under it; the skid as it stops throws dirt forward
            {
                if (Chance(dt * 40f)) Ps.Spawn(Px.Vapour, e.Pos + P2(R(-12f, 12f), R(-3f, 2f)), -dir.x * R(20f, 45f), dir.y * R(20f, 45f) - R(4f, 14f), R(0.4f, 0.8f), AshC, 2f);
                if (stateLeft < 0.22f && Chance(dt * 60f)) Ps.Spawn(Px.Vapour, e.Pos + dir * R(4f, 14f) * PxU, dir.x * R(30f, 70f) + R(-20f, 20f), -dir.y * R(30f, 70f) - R(10f, 26f), R(0.4f, 0.8f), AshC, 2f);
            }
            Run.Follow(e, move, dir, stateLeft);
        }

        // ------------------------------------------------------------------ spores, buds, mines, phases
        /// <summary>A volley leaves its mouth: violet vapour and a flash of Blight light.</summary>
        public static void Volley(Enemy e, Vector2 toward)
        {
            Vector2 m = Body(e, 0f, 0.4f, 1f);
            for (int i = 0; i < 16; i++) { float a = R(0f, 6.283f), v = R(20f, 60f); Ps.Spawn(Px.Vapour, m + P2(Mathf.Cos(a) * 8f, Mathf.Sin(a) * 6f), Mathf.Cos(a) * v, -Mathf.Sin(a) * v * 0.7f, R(0.3f, 0.7f), Bm[1], 2.6f); }
            Ps.Light(m, 90f, Bm[2], 1f, 0.35f);
        }

        /// <summary>A thorn bud swells for `seconds` at a summon point, then splits.</summary>
        public static void Bud(Vector2 at, float seconds) => Run.Bud(at, seconds);

        /// <summary>A bud splits and its Sporeling climbs out: shards, vapour, a violet flash.</summary>
        public static void BudOpen(Vector2 at)
        {
            for (int i = 0; i < 9; i++) { float a = R(0f, Mathf.PI), v = R(30f, 80f); Ps.Bit(Px.Shard, at + P2(0f, 2f), Mathf.Cos(a) * v, -Mathf.Sin(a) * v, R(0.4f, 0.8f), i % 2 == 1 ? Bm[1] : Ichor, Bm[2], 2f, R(-2f, 4f), R(0f, 6.28f), R(-14f, 14f)); }
            for (int i = 0; i < 10; i++) { float a = R(0f, 6.283f), v = R(10f, 40f); Ps.Spawn(Px.Vapour, at + P2(0f, 4f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f - 10f, R(0.4f, 0.8f), Bm[1], 2.6f); }
            Ps.Light(at + P2(0f, 4f), 40f, Bm[2], 1f, 0.3f);
        }

        /// <summary>A spore mine bursts where it stood and leaves a toxic pool (the hazard's own radius and life).</summary>
        public static void Mine(Vector2 at, float radius, float life)
        {
            FxShots.Get().Play(C("mineBlast"), 0, at, 1f, Sorting.Projectiles + 1);
            Ring(at, 8f, radius * 35f + 16f, 0.8f, 0.3f, 1.5f, Bm[3], Bm[2]);
            for (int i = 0; i < 14; i++) { float a = R(0f, 6.283f), v = R(50f, 130f); Ps.Bit(Px.Shard, at + P2(0f, 3f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f - R(20f, 60f), R(0.3f, 0.6f), i % 3 != 0 ? Ichor : Bm[2], Bm[3], 2f, 3f + R(-6f, 8f), R(0f, 6.28f), R(-16f, 16f)); }
            for (int i = 0; i < 18; i++) { float a = R(0f, 6.283f), v = R(30f, 90f); Ps.Spawn(Px.Vapour, at + P2(0f, 3f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.55f - 12f, R(0.35f, 0.8f), Bm[1], 3f); }
            for (int i = 0; i < 8; i++) { float a = R(0f, Mathf.PI), v = R(60f, 120f); Ps.Spawn(Px.Spark, at + P2(0f, 3f), Mathf.Cos(a) * v, -Mathf.Sin(a) * v, R(0.15f, 0.3f), Bm[3], 1f, 7f); }
            Ps.Light(at + P2(0f, 3f), 70f, Bm[2], 1f, 0.3f);
            RunContext.CameraRig?.Shake(0.12f, 0.05f);
            Run.Pool(at, radius, life);
        }

        /// <summary>It breaks into a new phase: the ground cracks under it, rot and bone fly, a violet shockwave.</summary>
        public static void PhaseBreak(Enemy e, int phase)
        {
            bool big = phase >= 3;
            Run.Crack(e.Pos, big);
            Ps.Light(Body(e, 0f, 0.35f, 1f), big ? 150f : 120f, Bm[2], 1f, 0.45f);
            for (int i = 0; i < (big ? 30 : 22); i++)
            {
                float a = R(0f, 6.283f), v = R(60f, 160f); var ramp = i % 3 != 0 ? Rot : Bone;
                Ps.Bit(Px.Chunk, Body(e, R(-0.2f, 0.2f), R(0.2f, 0.45f), 1f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f - R(40f, 100f), R(0.6f, 1.1f), ramp[Random.Range(0, 3)], ramp[3], R(1.2f, 2.4f), R(16f, 40f), R(0f, 6.28f), R(-16f, 16f));
            }
            for (int i = 0; i < 30; i++) { float a = R(0f, 6.283f), v = R(30f, 110f); Ps.Spawn(Px.Vapour, Body(e, 0f, 0.3f, 1f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f, R(0.5f, 1f), Bm[1], 3.2f); }
            for (int i = 0; i < 14; i++) { float a = R(0f, Mathf.PI), v = R(80f, 160f); Ps.Spawn(Px.Spark, Body(e, 0f, 0.32f, 1f), Mathf.Cos(a) * v, -Mathf.Sin(a) * v, R(0.2f, 0.4f), Bm[3], 1f, 30f); }
        }

        // ------------------------------------------------------------------ the arena, and its death
        /// <summary>
        /// It arrives: it erupts out of the ground, ribs burst up round the arena in a wave from where it rose, and her gold
        /// light answers in a ring from her that cures the horde (Unity cures them all at once).
        /// </summary>
        public static void Arrive(Vector2 center, Vector2 half, Vector2 bossAt, Vector2 her)
        {
            Run.Crack(bossAt, true);
            for (int i = 0; i < 30; i++)
            {
                float a = R(0f, 6.283f), v = R(60f, 170f);
                var c = new[] { Ichor, Rot[1], Bone[0], Bone[1] }[Random.Range(0, 4)];
                Ps.Bit(Px.Chunk, bossAt + P2(R(-12f, 12f), R(0f, 10f)), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f - R(50f, 120f), R(0.6f, 1.1f), c, Bone[1], R(1.2f, 2.6f), R(-6f, 20f), R(0f, 6.28f), R(-16f, 16f));
            }
            for (int i = 0; i < 34; i++) { float a = R(0f, 6.283f), v = R(30f, 120f); Ps.Spawn(Px.Vapour, bossAt + P2(0f, 20f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f - 10f, R(0.5f, 1.1f), Bm[1], 3.4f); }
            Ps.Light(bossAt + P2(0f, 24f), 170f, Bm[2], 1f, 0.5f);
            Ps.Light(her + P2(0f, 20f), 150f, Gold, 1f, 0.4f);
            Ring(her, 8f, 480f, 0.75f, 0.6f, 3f, GoldL, Gold);
            Run.Ribs(center, half, bossAt);
        }

        /// <summary>
        /// It dies: the Blight burns out of it in gold from the top down, its bones and rot fly, violet fire rises and goes
        /// out, a wave of her gold light runs out from where it fell and the ribs crumble as it passes; its skull is left.
        /// </summary>
        public static void Death(Enemy e)
        {
            Vector2 p = e.Pos;
            CoreLooks.BurnSprite(e.Sr, p + P2(0f, 30f), p, 1.1f, true);
            Run.Crack(p, true);
            for (int i = 0; i < 46; i++)
            {
                float a = R(0f, 6.283f), v = R(40f, 150f); var ramp = i % 3 != 0 ? Bone : new[] { Ichor, Rot[1], Rot[2], Rot[3] };
                Ps.Bit(Px.Chunk, p + P2(R(-16f, 16f), R(10f, 50f)), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.5f - R(30f, 110f), R(0.8f, 1.4f), ramp[Random.Range(0, 3)], ramp[3], R(1.2f, 2.8f), R(10f, 60f), R(0f, 6.28f), R(-14f, 14f));
            }
            for (int i = 0; i < 44; i++) Ps.Spawn(Px.Vapour, p + P2(R(-18f, 18f), R(5f, 60f)), R(-25f, 25f), -R(30f, 80f), R(0.8f, 1.6f), i % 3 != 0 ? Bm[1] : Bm[2], 3.6f);
            for (int i = 0; i < 40; i++) { float a = R(0f, 6.283f), v = R(20f, 120f); Ps.Spawn(Px.Ember, p + P2(0f, 30f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f - 30f, R(0.8f, 1.8f), i % 2 == 1 ? GoldL : Gold, 2f); }
            Ps.Light(p + P2(0f, 30f), 240f, GoldL, 1f, 0.6f);
            Ring(p, 10f, 540f, 0.75f, 0.9f, 3f, GoldL, Gold);
            Run.Fall(p);
        }

        /// <summary>A ring on the ground (an ellipse, squashed by sy), growing from r0 to r1 px over `dur` and fading in its second half.</summary>
        public static void Ring(Vector2 at, float r0, float r1, float sy, float dur, float widthPx, Color hot, Color cool, bool unscaled = false)
            => Run.Ring(at, r0, r1, sy, dur, widthPx, hot, cool, unscaled);
    }

    /// <summary>Per fight: the lane, afterimages, streaks, buds, pools, cracks, rings, ribs and the pile, pooled and ticked.</summary>
    public class StagRunner : MonoBehaviour
    {
        public static StagRunner Inst { get; private set; }
        public static void Ensure() { if (Inst == null) Inst = new GameObject("StagFx").AddComponent<StagRunner>(); }
        void OnDestroy() { if (Inst == this) Inst = null; }

        static Sprite dot;
        static Sprite Dot
        {
            get
            {
                if (dot != null) return dot;
                var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                t.SetPixel(0, 0, Color.white); t.Apply();
                return dot = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 35f);
            }
        }
        static Material ringMat;
        static Material RingMat
        {
            get
            {
                if (ringMat != null) return ringMat;
                var sh = Resources.Load<Shader>("Shaders/SpriteAdd");
                if (sh == null) return null;
                ringMat = new Material(sh) { name = "FxRing" };
                ringMat.SetTexture("_MainTex", Texture2D.whiteTexture);
                return ringMat;
            }
        }

        SpriteRenderer Quad(string name, int order)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            r.sprite = Dot; r.sortingOrder = order;
            return r;
        }

        // a pixel line from a to b, width in px
        static void Line(SpriteRenderer r, Vector2 a, Vector2 b, float widthPx, Color c)
        {
            Vector2 d = b - a; float L = d.magnitude;
            r.gameObject.SetActive(L > 0.0001f && c.a > 0.003f);
            r.color = c;
            r.transform.position = a;
            r.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            r.transform.localScale = new Vector3(L * 35f, widthPx, 1f);
        }

        // ---------------------------------------------------------------- the lane: filled over the wind-up, chevrons running toward her, fading as the charge runs it
        SpriteRenderer laneFill, laneA, laneB;
        readonly SpriteRenderer[] chev = new SpriteRenderer[12];
        Vector2 laneFrom, laneDir; float laneLen, laneT, laneDur, chargeT, chargeDur; bool laneOn;

        public void Lane(Vector2 from, Vector2 dir, float length, float seconds)
        {
            if (laneFill == null)
            {
                laneFill = Quad("LaneFill", Sorting.Ground + 1); laneA = Quad("LaneEdge", Sorting.Ground + 2); laneB = Quad("LaneEdge", Sorting.Ground + 2);
                for (int i = 0; i < chev.Length; i++) chev[i] = Quad("Chevron", Sorting.Ground + 3);
            }
            laneFrom = from; laneDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.down; laneLen = length + 24f * PxU;
            laneT = 0f; laneDur = Mathf.Max(0.05f, seconds); chargeT = -1f; laneOn = true;
        }

        // ---------------------------------------------------------------- the charge: afterimages and speed streaks
        readonly SpriteRenderer[] after = new SpriteRenderer[3];
        readonly SpriteRenderer[] streaks = new SpriteRenderer[5];
        readonly List<(Vector2 p, Sprite s, bool fx)> trail = new List<(Vector2, Sprite, bool)>(12);
        float snortT;

        public void Launch(Enemy e, Vector2 dir, float seconds) { chargeT = 0f; chargeDur = Mathf.Max(0.05f, seconds); trail.Clear(); }

        public bool Snort(float dt) { snortT -= dt; if (snortT > 0f) return false; snortT = 0.22f; return true; }

        public void Follow(Enemy e, int move, Vector2 dir, float stateLeft)
        {
            if (after[0] == null)
            {
                for (int i = 0; i < after.Length; i++)
                {
                    after[i] = new GameObject("Afterimage").AddComponent<SpriteRenderer>();
                    after[i].transform.SetParent(transform, false);
                    after[i].sharedMaterial = SpriteFx.Afterimage;
                    after[i].gameObject.SetActive(false);
                }
                for (int i = 0; i < streaks.Length; i++) streaks[i] = Quad("Streak", Sorting.Enemies + 4);
            }
            bool charging = move == 2;
            if (charging && e.Sr != null) { trail.Insert(0, (e.Pos, e.Sr.sprite, e.Sr.flipX)); if (trail.Count > 12) trail.RemoveAt(12); }
            else trail.Clear();
            float[] alpha = { 0.5f, 0.32f, 0.16f }; int[] back = { 4, 8, 12 };
            for (int i = 0; i < after.Length; i++)
            {
                bool show = charging && trail.Count >= back[i];
                after[i].gameObject.SetActive(show);
                if (!show) continue;
                var g = trail[back[i] - 1];
                after[i].sprite = g.s; after[i].flipX = g.fx;
                after[i].transform.position = g.p;
                after[i].sortingOrder = e.Sr.sortingOrder - 1;
                after[i].color = new Color(0f, 1f, 0f, alpha[i]);
            }
            Vector2 q = new Vector2(-dir.y, dir.x);
            for (int j = 0; j < streaks.Length; j++)
            {
                if (!charging) { streaks[j].gameObject.SetActive(false); continue; }
                float o = (j - 2) * 7f, len = 18f + ((j) % 3) * 8f;
                Vector2 a = e.Pos + new Vector2(0f, 10f * PxU) + q * o * PxU - dir * 14f * PxU;
                var c = StagLooks.Bm[2]; c.a = 0.45f;
                Line(streaks[j], a - dir * len * PxU, a, 1f, c);
            }
        }

        // ---------------------------------------------------------------- one-off pieces: buds, pools, cracks, the pile
        class Piece { public SpriteRenderer Body, Glow; public FxClip C; public Vector2 At; public float Age, Life, Scale = 1f; public int Kind; public bool Done; }
        readonly List<Piece> pieces = new List<Piece>(32);
        readonly Stack<Piece> freePieces = new Stack<Piece>();
        const int BudK = 0, PoolK = 1, CrackK = 2, PileK = 3;

        Piece Take(FxClip c, Vector2 at, float life, int kind, int order)
        {
            var p = freePieces.Count > 0 ? freePieces.Pop() : new Piece();
            if (p.Body == null)
            {
                p.Body = new GameObject("piece").AddComponent<SpriteRenderer>();
                p.Body.transform.SetParent(transform, false);
                p.Glow = Dress(p.Body);
            }
            p.Body.gameObject.SetActive(true);
            p.C = c; p.At = at; p.Age = 0f; p.Life = life; p.Kind = kind; p.Scale = 1f; p.Done = false;
            p.Body.sortingOrder = order; p.Glow.sortingOrder = order + 1;
            p.Body.transform.position = at; p.Body.transform.localScale = Vector3.one;
            pieces.Add(p);
            return p;
        }

        public void Bud(Vector2 at, float seconds) { var p = Take(Clip("fx_stag", "bud"), at, seconds + 1.6f, BudK, Sorting.Ground + 3); p.Scale = seconds; }
        public void Pool(Vector2 at, float radius, float life) { var p = Take(Clip("fx_stag", "minePool"), at, life, PoolK, Sorting.Ground + 2); p.Scale = radius / 1.2f; p.Body.transform.localScale = new Vector3(p.Scale, p.Scale, 1f); }
        public void Crack(Vector2 at, bool big) => Take(Clip("fx_stag", big ? "crackBig" : "crack"), at, 2.4f, CrackK, Sorting.Ground + 1);

        // ---------------------------------------------------------------- rings (LineRenderer ellipses on the ground, added as light)
        class RingFx { public LineRenderer L; public Vector2 At; public float R0, R1, Sy, Dur, Age; public Color Hot, Cool; public bool Unscaled; }
        readonly List<RingFx> rings = new List<RingFx>(8);
        readonly Stack<RingFx> freeRings = new Stack<RingFx>();
        const int RingSeg = 72;

        public void Ring(Vector2 at, float r0, float r1, float sy, float dur, float widthPx, Color hot, Color cool, bool unscaled)
        {
            var r = freeRings.Count > 0 ? freeRings.Pop() : null;
            if (r == null)
            {
                r = new RingFx();
                r.L = new GameObject("ring").AddComponent<LineRenderer>();
                r.L.transform.SetParent(transform, false);
                r.L.useWorldSpace = true; r.L.loop = true; r.L.positionCount = RingSeg;
                r.L.sharedMaterial = RingMat; r.L.sortingOrder = Sorting.Ground + 4;
                r.L.numCornerVertices = 0; r.L.textureMode = LineTextureMode.Stretch;
            }
            r.L.gameObject.SetActive(true);
            r.L.widthMultiplier = widthPx * PxU;
            r.At = at; r.R0 = r0; r.R1 = r1; r.Sy = sy; r.Dur = dur; r.Age = 0f; r.Hot = hot; r.Cool = cool; r.Unscaled = unscaled;
            DrawRing(r);
            rings.Add(r);
        }

        static void DrawRing(RingFx r)
        {
            float q = Mathf.Clamp01(r.Age / r.Dur), rr = (r.R0 + (r.R1 - r.R0) * (1f - (1f - q) * (1f - q))) * PxU;
            for (int i = 0; i < RingSeg; i++) { float a = i / (float)RingSeg * Mathf.PI * 2f; r.L.SetPosition(i, new Vector3(r.At.x + Mathf.Cos(a) * rr, r.At.y + Mathf.Sin(a) * rr * r.Sy, 0f)); }
            var c = q < 0.45f ? r.Hot : r.Cool; c.a = q < 0.55f ? 0.9f : 0.9f * (1f - q) / 0.45f;
            r.L.startColor = c; r.L.endColor = c;
        }

        // ---------------------------------------------------------------- the rib arena
        class Rib { public SpriteRenderer Sr, Glow, Flame, FlameGlow; public Vector2 At; public float Delay, FallAt = -1f, Fell = -1f; public bool Up; }
        readonly List<Rib> ribs = new List<Rib>(220);
        float arenaT = -1f, fallT = -1f;
        Vector2 pileAt; Piece pile;

        public void Ribs(Vector2 center, Vector2 half, Vector2 from)
        {
            foreach (var r in ribs) if (r.Sr != null) Destroy(r.Sr.gameObject);
            ribs.Clear();
            var rc = Clip("fx_stag", "rib"); var fc = Clip("fx_stag", "ribFlame");
            Vector2[] corners = { center + new Vector2(-half.x, half.y), center + new Vector2(half.x, half.y), center + new Vector2(half.x, -half.y), center + new Vector2(-half.x, -half.y) };
            int k = 0;
            for (int w = 0; w < 4; w++)
            {
                Vector2 a = corners[w], b = corners[(w + 1) % 4];
                int n = Mathf.RoundToInt((b - a).magnitude * 35f / 13f);
                bool side = w % 2 == 1;
                for (int i = 0; i < n; i++, k++)
                {
                    var r = new Rib { At = Vector2.Lerp(a, b, i / (float)n) };
                    r.Delay = (r.At - from).magnitude * 35f / 1300f;
                    r.Sr = new GameObject("rib").AddComponent<SpriteRenderer>();
                    r.Sr.transform.SetParent(transform, false);
                    r.Sr.transform.position = r.At;
                    r.Glow = Dress(r.Sr);
                    r.Sr.sortingOrder = Sorting.Enemies; r.Glow.sortingOrder = Sorting.Enemies + 1;
                    r.Sr.spriteSortPoint = SpriteSortPoint.Pivot;
                    int variant = (k % 6 == 4 ? 3 : (k * 7) % 3) + (side ? 4 : 0);
                    Show(r.Sr, r.Glow, rc, variant, 0);
                    r.Sr.flipX = w == 1; // the right wall's ribs curve in toward her
                    if (k % 3 == 0 && k % 6 != 4)
                    {
                        r.Flame = new GameObject("ribFlame").AddComponent<SpriteRenderer>();
                        r.Flame.transform.SetParent(r.Sr.transform, false);
                        r.FlameGlow = Dress(r.Flame);
                        r.Flame.sortingOrder = Sorting.Enemies + 2; r.FlameGlow.sortingOrder = Sorting.Enemies + 3;
                        float h = new[] { 26f, 33f, 40f }[(k * 7) % 3];
                        r.Flame.transform.localPosition = new Vector3((side ? 9f * (w == 1 ? -1f : 1f) : 0f) * PxU, (side ? h : 0.7f * h) * PxU, 0f); // the tip: side ribs curve 9 px in, top ribs lean back to 0.7 of their height
                        Show(r.Flame, r.FlameGlow, fc, 0, k % 4);
                    }
                    r.Sr.transform.localScale = new Vector3(1f, 0f, 1f);
                    r.Sr.gameObject.SetActive(false);
                    ribs.Add(r);
                }
            }
            arenaT = 0f; fallT = -1f;
        }

        /// <summary>It fell at p: the ribs crumble in a wave from there; the pile appears.</summary>
        public void Fall(Vector2 p)
        {
            fallT = 0f; pileAt = p;
            foreach (var r in ribs) r.FallAt = (r.At - p).magnitude * 35f / 600f;
            laneOn = false;
            Follow(null, 0, Vector2.right, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            if (dt <= 0f) { TickRings(Time.unscaledDeltaTime, true); return; }
            TickLane(dt, t);
            TickPieces(dt, t);
            TickRings(dt, false);
            TickRibs(dt, t);
        }

        void TickLane(float dt, float t)
        {
            if (laneFill == null) return;
            if (!laneOn) { laneFill.gameObject.SetActive(false); laneA.gameObject.SetActive(false); laneB.gameObject.SetActive(false); foreach (var c in chev) c.gameObject.SetActive(false); return; }
            float k;
            if (chargeT < 0f) { laneT += dt; k = Mathf.Clamp01(laneT / laneDur); }
            else { chargeT += dt; k = 1f - chargeT / chargeDur; if (k <= 0f) { laneOn = false; return; } }
            var B = StagLooks.Bm; Vector2 q = new Vector2(-laneDir.y, laneDir.x); const float hw = 15f;
            // the fill: a band 30 px wide; the edges brighten as it fills
            var fill = B[1]; fill.a = 0.1f + 0.16f * k;
            laneFill.gameObject.SetActive(true);
            laneFill.color = fill;
            laneFill.transform.position = laneFrom;
            laneFill.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(laneDir.y, laneDir.x) * Mathf.Rad2Deg);
            laneFill.transform.localScale = new Vector3(laneLen * 35f, hw * 2f - 2f, 1f);
            var edge = B[2]; edge.a = 0.35f + 0.45f * k;
            Line(laneA, laneFrom + q * hw * PxU, laneFrom + q * hw * PxU + laneDir * laneLen, 1f, edge);
            Line(laneB, laneFrom - q * hw * PxU, laneFrom - q * hw * PxU + laneDir * laneLen, 1f, edge);
            // chevrons running down it toward her
            float Lpx = laneLen * 35f;
            for (int i = 0; i < 6; i++)
            {
                float u = (i * (Lpx / 6f) + t * 70f) % Lpx;
                Vector2 c = laneFrom + laneDir * u * PxU;
                var col = B[3]; col.a = (0.25f + 0.5f * k) * Mathf.Min(1f, Mathf.Min(u / 20f, (Lpx - u) / 20f));
                Line(chev[i * 2], c - laneDir * 6f * PxU + q * 8f * PxU, c, 1f, col);
                Line(chev[i * 2 + 1], c - laneDir * 6f * PxU - q * 8f * PxU, c, 1f, col);
            }
        }

        void TickPieces(float dt, float t)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Body.gameObject.SetActive(false); pieces.RemoveAt(i); freePieces.Push(p);
                    continue;
                }
                switch (p.Kind)
                {
                    case BudK:
                    {
                        // swells over its time (8 frames), then the split husk fades over 1.6 s
                        float swell = p.Scale;
                        if (p.Age < swell) Show(p.Body, p.Glow, p.C, 0, Mathf.Min(7, Mathf.FloorToInt(p.Age / swell * 8f)));
                        else
                        {
                            if (!p.Done) { p.Done = true; StagLooks.BudOpen(p.At); }
                            Show(p.Body, p.Glow, p.C, 0, 8, Mathf.Clamp01(1f - (p.Age - swell) / 1.6f));
                        }
                        if (p.Age < swell && Chance(dt * 18f)) Ps.Bit(Px.Shard, p.At + new Vector2(R(-3f, 3f), 0f) * PxU, R(-14f, 14f), -R(15f, 40f), R(0.3f, 0.5f), StagLooks.Bm[0], StagLooks.Bm[1], 2f, 2f);
                        break;
                    }
                    case PoolK:
                    {
                        float k = Mathf.Min(1f, (p.Life - p.Age) / 0.5f), grow = Mathf.Min(1f, 0.4f + p.Age / 0.12f) * p.Scale;
                        Show(p.Body, p.Glow, p.C, 0, Mathf.Sin(t * 5f + p.At.x) > 0f ? 1 : 0, k);
                        p.Body.transform.localScale = new Vector3(grow, grow, 1f);
                        if (p.Age < p.Life - 0.6f && Chance(dt * 3f)) { float a = R(0f, 6.283f), rr = R(0f, 30f * p.Scale); Ps.Spawn(Px.Vapour, p.At + new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr * 0.75f) * PxU, R(-2f, 2f), -R(6f, 14f), R(0.6f, 1f), StagLooks.Bm[1], 2.2f); }
                        break;
                    }
                    case CrackK:
                    {
                        // run out in 0.15 s, hot until 1.2 s, then fade (the engine's k: full until 45%, then down)
                        float k = Mathf.Max(0f, 1f - p.Age / 2.4f), a = k > 0.45f ? 1f : k / 0.45f;
                        int f = p.Age < 0.05f ? 0 : p.Age < 0.1f ? 1 : p.Age < 0.15f ? 2 : p.Age < 1.2f ? 3 : 4;
                        Show(p.Body, p.Glow, p.C, 0, f, a);
                        break;
                    }
                    case PileK:
                    {
                        // fades in over 0.4 s; the violet in its eyes goes out over 2.2 s
                        float k = Mathf.Min(1f, p.Age / 0.4f), eye = Mathf.Max(0f, 1f - p.Age / 2.2f);
                        Show(p.Body, p.Glow, p.C, 0, eye > 0.15f ? 0 : 1, k);
                        break;
                    }
                }
            }
        }

        void TickRings(float dt, bool unscaledOnly)
        {
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                if (unscaledOnly && !r.Unscaled) continue;
                r.Age += r.Unscaled ? Time.unscaledDeltaTime : dt;
                if (r.Age >= r.Dur) { r.L.gameObject.SetActive(false); rings.RemoveAt(i); freeRings.Push(r); continue; }
                DrawRing(r);
            }
        }

        void TickRibs(float dt, float t)
        {
            if (arenaT < 0f) return;
            arenaT += dt;
            if (fallT >= 0f)
            {
                fallT += dt;
                if (pile == null && fallT >= 0.5f) { pile = Take(Clip("fx_stag", "pile"), pileAt, 9999f, PileK, Sorting.Ground + 3); }
            }
            var fc = Clip("fx_stag", "ribFlame");
            foreach (var r in ribs)
            {
                if (!r.Up && arenaT >= r.Delay)
                {
                    r.Up = true; r.Sr.gameObject.SetActive(true);
                    for (int i = 0; i < 4; i++) Ps.Bit(Px.Shard, r.At + new Vector2(R(-3f, 3f), 0f) * PxU, R(-30f, 30f), R(-70f, -30f), R(0.3f, 0.6f), i % 2 == 1 ? Hex4F() : CoreLooks.Ichor, CoreLooks.Ichor, 2f, R(0f, 4f), R(0f, 6.28f), R(-14f, 14f));
                    if (Chance(0.5f)) Ps.Spawn(Px.Vapour, r.At + new Vector2(0f, 2f) * PxU, R(-8f, 8f), R(-20f, -8f), R(0.4f, 0.7f), StagLooks.Bm[1], 2.6f);
                }
                if (!r.Up) continue;
                float u = arenaT - r.Delay, k = Mathf.Min(1f, u / 0.12f), pop = 1f + 0.18f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, u / 0.2f)), hy = k * pop;
                if (r.FallAt >= 0f && fallT >= r.FallAt)
                {
                    if (r.Fell < 0f)
                    {
                        r.Fell = 0f;
                        for (int i = 0; i < 5; i++) Ps.Bit(Px.Shard, r.At + new Vector2(R(-3f, 3f), R(0f, 30f)) * PxU, R(-25f, 25f), R(-40f, 0f), R(0.4f, 0.8f), i % 2 == 1 ? new Color32(0x7A, 0x73, 0x5F, 0xFF) : Hex4F(), CoreLooks.Ichor, 2f, R(0f, 5f), R(0f, 6.28f), R(-14f, 14f));
                        if (Chance(0.6f)) Ps.Spawn(Px.Vapour, r.At + new Vector2(0f, 6f) * PxU, R(-10f, 10f), R(-25f, -8f), R(0.5f, 0.9f), Hex4F(), 3f);
                    }
                    r.Fell += dt;
                    hy *= Mathf.Max(0f, 1f - r.Fell / 0.35f);
                    if (r.Flame != null) r.Flame.gameObject.SetActive(false);
                }
                r.Sr.transform.localScale = new Vector3(1f, hy, 1f);
                if (r.Flame != null && r.Fell < 0f)
                {
                    r.Flame.transform.localScale = new Vector3(1f, hy > 0.01f ? 1f / hy : 1f, 1f);
                    r.Flame.gameObject.SetActive(k >= 1f);
                    Show(r.Flame, r.FlameGlow, fc, 0, Mathf.FloorToInt(t * 10f + r.At.x * 3f) & 3);
                }
            }
        }

        static Color Hex4F() => new Color32(0x4F, 0x4A, 0x3D, 0xFF);
    }
}
