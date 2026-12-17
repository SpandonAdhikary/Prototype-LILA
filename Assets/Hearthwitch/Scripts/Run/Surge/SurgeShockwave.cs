using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The release on the ground (design/art/surge/surge-direction.md, "SurgeShockwave"): two 2:1 ellipse rings
    /// (top-down 3/4) racing out from her feet and breaking into dashes, a wave of dust puffs riding the first ring's
    /// front, and the gameplay hit: every enemy in reach is hurt (Full/Repeat) and thrown back, exactly once.
    /// Rings are baked one quadrant per step and mirrored four ways by negative scale; two dash variants per step
    /// (diagonal quadrants share one) so the breakup does not read as mirrored. Everything is world-fixed under Anchor.
    /// Mini: ring 1 only, at 60 % size, and a knockback without damage.
    /// </summary>
    public sealed class SurgeShockwave : SurgeLayer
    {
        // ---------- Rings (art px; seconds after Release) ----------
        const int Steps = 7;
        const float R1Time = 0.35f, R1Start = 8f, R1End = 175f;   // 175 px = 5 u (the hit radius)
        const float MiniScale = 0.48f;                             // Mini ring 1: to 84 px = 2.4 u
        const float R2Delay = 0.07f, R2Time = 0.5f, R2Start = 8f, R2End = 140f;
        /// <summary>Lead (front) and trailing row thickness per step, and the fraction of arc segments dropped.</summary>
        static readonly int[] LeadPx = { 3, 3, 3, 2, 2, 1, 1 };
        static readonly int[] TrailPx = { 1, 1, 1, 1, 1, 1, 0 };
        static readonly float[] Drop = { 0f, 0f, 0.2f, 0.25f, 0.3f, 0.35f, 0.4f };
        const float SegmentPx = 10f; // arc length of one dash segment

        // ---------- Dust wave ----------
        const int Puffs = 14, PuffKinds = 4;
        const float DustRide = 0.3f, DustErode = 1f / 15f;          // rides ring 1, then erodes 1 px per step (on twos)
        const int DustW = 18, DustH = 12, DustPivotX = 9, DustPivotY = 3;
        /// <summary>Dust frames: radius shrink (px) and tone shift (darker) per frame. 0 grows in, 1 full, 2-3 erode.</summary>
        static readonly int[] DustShrink = { 1, 0, 1, 2 };
        static readonly int[] DustTone = { 0, 0, 1, 1 };
        const int DustFrames = 4;

        // ---------- Gameplay (u) ----------
        const float HitRadius = 5f, PushNear = 5f, PushFar = 2f;
        /// <summary>The rings' Y semi-axis over X (top-down 3/4 ellipse). Hits use the same ellipse.</summary>
        const float Flat = 0.6f;
        const float Damage = 0.4f, BossDamage = 0.03f;
        const float MiniRadius = 2.4f, MiniPush = 2f;

        readonly SpriteRenderer[] ring1 = new SpriteRenderer[4];
        readonly SpriteRenderer[] ring2 = new SpriteRenderer[4];
        Sprite[] r1A, r1B, r2A, r2B;
        int r1Step = -2, r2Step = -2;

        SpriteRenderer[] dust;
        Sprite[][] dustFrames;           // [kind][frame]
        int[] dustKind;
        float[] dustAngle, dustReach;    // radians; fraction of the ring radius it rides at
        int[] dustState;                 // last applied (frame, radius, drift) key, to skip redundant writes

        Enemy[] hits;                    // collected at Release; nulled once hit
        float[] hitDist;                 // their distance from Origin at Release (u)
        int hitCount, pending;
        bool blasted;

        public override void Build(SurgeContext ctx)
        {
            var rng = new System.Random(UnityEngine.Random.Range(1, int.MaxValue));
            bool mini = ctx.Mini;
            float s = mini ? MiniScale : 1f;

            // ring 1: flame-white lead, teal trailing row, going teal-dark as it breaks up
            r1A = new Sprite[Steps];
            r1B = new Sprite[Steps];
            for (int k = 0; k < Steps; k++)
            {
                float r = StepRadius(k, R1Start * s, R1End * s);
                Color32 lead, trail;
                if (k <= 3) { lead = SurgeContext.FlameWhite; trail = SurgeContext.Teal; }
                else if (k == 4) { lead = SurgeContext.Teal; trail = SurgeContext.TealDark; }
                else { lead = SurgeContext.TealDark; trail = SurgeContext.TealDark; }
                r1A[k] = Quadrant(ctx, r, LeadPx[k], TrailPx[k], lead, trail, Drop[k], rng);
                r1B[k] = Drop[k] > 0f ? Quadrant(ctx, r, LeadPx[k], TrailPx[k], lead, trail, Drop[k], rng) : r1A[k];
            }
            MakeRing(ctx, ring1, "ShockRing1");

            int cap = Mathf.Max(256, RunContext.Enemies != null ? RunContext.Enemies.Active.Count * 2 : 0);
            hits = new Enemy[cap];
            hitDist = new float[cap];
            if (mini) return;

            // ring 2: gold, slower and smaller
            r2A = new Sprite[Steps];
            r2B = new Sprite[Steps];
            for (int k = 0; k < Steps; k++)
            {
                float r = StepRadius(k, R2Start, R2End);
                Color32 lead, trail;
                if (k <= 4) { lead = SurgeContext.Gold; trail = SurgeContext.GoldDark; }
                else { lead = SurgeContext.GoldDark; trail = SurgeContext.GoldDark; }
                r2A[k] = Quadrant(ctx, r, LeadPx[k], TrailPx[k], lead, trail, Drop[k], rng);
                r2B[k] = Drop[k] > 0f ? Quadrant(ctx, r, LeadPx[k], TrailPx[k], lead, trail, Drop[k], rng) : r2A[k];
            }
            MakeRing(ctx, ring2, "ShockRing2");

            // dust wave: a few cluster shapes, each baked through its grow / erode frames
            dustFrames = new Sprite[PuffKinds][];
            for (int v = 0; v < PuffKinds; v++) dustFrames[v] = DustCluster(ctx, rng);
            dust = new SpriteRenderer[Puffs];
            dustKind = new int[Puffs];
            dustAngle = new float[Puffs];
            dustReach = new float[Puffs];
            dustState = new int[Puffs];
            for (int i = 0; i < Puffs; i++)
            {
                dustKind[i] = (i + rng.Next(PuffKinds)) % PuffKinds;
                dustAngle[i] = (i + (float)rng.NextDouble() * 0.7f - 0.35f) / Puffs * Mathf.PI * 2f;
                dustReach[i] = 0.8f + (float)rng.NextDouble() * 0.15f;
                dustState[i] = -1;
                var r = ctx.Renderer("ShockDust", ctx.Anchor, dustFrames[dustKind[i]][0], SurgeOrder.Ground);
                r.enabled = false;
                dust[i] = r;
            }
        }

        public override void Tick(SurgeContext ctx)
        {
            if (!ctx.Released) return;
            if (!blasted) { blasted = true; Collect(ctx); }

            float t = ctx.T - ctx.B.Release;
            HitWave(ctx, Front(ctx, t));         // the hits ripple out with ring 1's front

            // ring 1
            int k1 = Mathf.FloorToInt(t / (R1Time / Steps));
            if (k1 != r1Step) { r1Step = k1; SetRing(ring1, r1A, r1B, k1); }

            if (ctx.Mini) return;

            // ring 2, two frames behind
            float t2 = t - R2Delay;
            int k2 = t2 < 0f ? -1 : Mathf.FloorToInt(t2 / (R2Time / Steps));
            if (k2 != r2Step) { r2Step = k2; SetRing(ring2, r2A, r2B, k2); }

            // dust: rides ring 1's (stepped) front, then erodes in place, rising and drifting 1 px a step
            int frame, drift;
            float radius;
            if (t < DustRide)
            {
                frame = t < R1Time / Steps ? 0 : 1;
                drift = 0;
                radius = StepRadius(Mathf.Min(Steps - 1, k1), R1Start, R1End);
            }
            else
            {
                drift = 1 + Mathf.FloorToInt((t - DustRide) / DustErode);
                frame = 1 + drift;
                radius = StepRadius(Mathf.Min(Steps - 1, Mathf.FloorToInt(DustRide / (R1Time / Steps))), R1Start, R1End);
            }
            int state = (frame * 1000 + Mathf.RoundToInt(radius)) * 16 + drift;
            for (int i = 0; i < Puffs; i++)
            {
                var r = dust[i];
                if (dustState[i] == state) continue;
                dustState[i] = state;
                if (frame >= DustFrames) { r.enabled = false; continue; }
                r.sprite = dustFrames[dustKind[i]][frame];
                float a = dustAngle[i];
                float rr = radius * dustReach[i] + drift;
                float x = Mathf.Round(Mathf.Cos(a) * rr);
                float y = Mathf.Round(Mathf.Sin(a) * rr * Flat) + drift;
                r.transform.localPosition = new Vector3(x * SurgeContext.Px, y * SurgeContext.Px, 0f);
                r.enabled = true;
            }
        }

        public override void End(SurgeContext ctx)
        {
            // cut short (the release callback has fired by now): collect if it never got there, hit whoever is left
            if (!blasted)
            {
                blasted = true;
                Collect(ctx);
            }
            HitWave(ctx, float.MaxValue);
            for (int i = 0; i < 4; i++)
            {
                if (ring1[i] != null) ring1[i].enabled = false;
                if (ring2[i] != null) ring2[i].enabled = false;
            }
            if (dust != null) for (int i = 0; i < dust.Length; i++) if (dust[i] != null) dust[i].enabled = false;
        }

        // ---------- Gameplay ----------

        /// <summary>At Release: collects every live enemy in reach with its distance (circular, u). They are hit later
        /// by HitWave as ring 1's front passes them. Collect first, hit later: a kill swaps the last enemy into the
        /// dead one's slot in Active (and a death can set off other kills), so never damage while iterating the list.
        /// Enemies arriving after Release are not hit.</summary>
        void Collect(SurgeContext ctx)
        {
            hitCount = 0;
            var em = RunContext.Enemies;
            if (em == null) return;
            var list = em.Active;
            int n = list.Count;
            if (hits == null || hits.Length < n)
            {   // only if the horde outgrew the Build estimate
                hits = new Enemy[n + 64];
                hitDist = new float[n + 64];
            }

            float radius = ctx.Mini ? MiniRadius : HitRadius;
            float r2 = radius * radius;
            Vector2 o = ctx.Origin;
            for (int i = 0; i < n; i++)
            {
                var e = list[i];
                if (e == null || !e.Alive) continue;
                float d2 = EllipseDist2(e.Pos - o);
                if (d2 > r2) continue;
                hits[hitCount] = e;
                hitDist[hitCount] = Mathf.Sqrt(d2);
                hitCount++;
            }
            pending = hitCount;
        }

        /// <summary>Ring 1's front (u, circular) at t seconds after Release: its eased radius, scaled like the drawn
        /// ellipse; once the ring is done, everything collected (out to the hit radius) has been reached.</summary>
        float Front(SurgeContext ctx, float t)
        {
            if (t >= R1Time) return float.MaxValue;
            float s = ctx.Mini ? MiniScale : 1f;
            float px = (R1Start + (R1End - R1Start) * SurgeContext.EaseOut(Mathf.Clamp01(t / R1Time))) * s;
            return px * SurgeContext.Px;
        }

        /// <summary>Hits (once each) the collected enemies the front has reached.</summary>
        void HitWave(SurgeContext ctx, float front)
        {
            if (pending <= 0) return;
            if (Time.timeScale <= 0f) return;              // paused (or cards up): the wave waits with the run
            bool mini = ctx.Mini;
            float radius = mini ? MiniRadius : HitRadius;
            Vector2 o = ctx.Origin;
            for (int i = 0; i < hitCount; i++)
            {
                var e = hits[i];
                if (e == null || hitDist[i] > front) continue;
                hits[i] = null;
                pending--;
                if (!e.Alive) continue;                    // killed meanwhile
                Vector2 d = e.Pos - o;
                float dist = Mathf.Sqrt(EllipseDist2(d));
                if (dist > radius + 1.5f) continue;        // recycled from the pool and respawned elsewhere
                Vector2 dir = d.sqrMagnitude > 0.0001f ? d.normalized : RandomDir();
                dist = Mathf.Min(dist, radius);
                bool boss = e.Def != null && e.Def.behavior == EnemyBehavior.Boss;

                if (mini)
                {
                    if (!boss && !e.CustomMovement) Knock(e, dir, MiniPush);
                    continue;
                }
                if (boss)
                {
                    e.TakeDamage(new DamageInfo { amount = e.MaxHp * BossDamage, knockbackDir = dir, knockback = 0f });
                    continue;
                }
                float push = Mathf.Lerp(PushNear, PushFar, dist / radius);
                // TakeDamage applies Knock += dir * (knockback / 0.05) * (1 - knockbackResist) itself
                e.TakeDamage(new DamageInfo { amount = e.MaxHp * Damage, knockbackDir = dir, knockback = e.CustomMovement ? 0f : push });
            }
        }

        /// <summary>Squared distance (u) in the rings' ellipse metric: Y counts 1/Flat times more.</summary>
        static float EllipseDist2(Vector2 d) { float y = d.y / Flat; return d.x * d.x + y * y; }

        static void Knock(Enemy e, Vector2 dir, float distance)
        {
            float resist = e.Def != null ? e.Def.knockbackResist : 0f;
            if (resist >= 1f) return;
            e.Knock += dir * (distance / 0.05f) * (1f - resist);
        }

        static Vector2 RandomDir()
        {
            float a = UnityEngine.Random.value * Mathf.PI * 2f;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        // ---------- Rings ----------

        /// <summary>Ring radius (art px, X semi-axis) at a step: ease-out from start to end.</summary>
        static float StepRadius(int k, float start, float end) => start + (end - start) * SurgeContext.EaseOut(k / (Steps - 1f));

        /// <summary>Four renderers, one per quadrant: a static mirror by negative scale (never tweened).</summary>
        static void MakeRing(SurgeContext ctx, SpriteRenderer[] ring, string name)
        {
            for (int i = 0; i < 4; i++)
            {
                var r = ctx.Renderer(name, ctx.Anchor, null, SurgeOrder.Ground);
                r.transform.localScale = new Vector3((i & 1) == 0 ? 1f : -1f, (i & 2) == 0 ? 1f : -1f, 1f);
                r.enabled = false;
                ring[i] = r;
            }
        }

        /// <summary>Shows step k (or hides the ring outside 0..Steps-1). Diagonal quadrants share a dash variant.</summary>
        static void SetRing(SpriteRenderer[] ring, Sprite[] a, Sprite[] b, int k)
        {
            bool on = k >= 0 && k < Steps;
            for (int i = 0; i < 4; i++)
            {
                if (on) ring[i].sprite = (i == 0 || i == 3) ? a[k] : b[k];
                ring[i].enabled = on;
            }
        }

        /// <summary>
        /// The upper-right quadrant of a 2:1 ellipse outline; the ellipse's centre is the texture's bottom-left corner.
        /// Rows are counted inward from the edge in 4-neighbour steps (so the outline keeps its pixel thickness on the
        /// flat top as well as the steep sides): `lead` rows of the lead colour, then `trail` rows of the trail colour.
        /// Then a fraction of the arc's segments is dropped at random (dashes).
        /// </summary>
        static Sprite Quadrant(SurgeContext ctx, float rx, int lead, int trail, Color32 cLead, Color32 cTrail, float drop, System.Random rng)
        {
            float ry = rx * Flat;
            int w = Mathf.CeilToInt(rx) + 1, h = Mathf.CeilToInt(ry) + 1;
            int depth = lead + trail;
            const int Unset = int.MaxValue;
            var lay = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = (x + 0.5f) / rx, fy = (y + 0.5f) / ry;
                    lay[y * w + x] = fx * fx + fy * fy <= 1f ? Unset : -1;
                }
            for (int l = 0; l < depth; l++)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (lay[i] != Unset) continue;
                        if (Lay(lay, w, h, x + 1, y) == l - 1 || Lay(lay, w, h, x - 1, y) == l - 1
                            || Lay(lay, w, h, x, y + 1) == l - 1 || Lay(lay, w, h, x, y - 1) == l - 1)
                            lay[i] = l;
                    }

            // dashes: split the quarter arc into segments by angle and drop a fixed share of them
            int segs = 1;
            bool[] dropped = null;
            if (drop > 0f)
            {
                float quarter = Mathf.PI * 0.5f * Mathf.Sqrt((rx * rx + ry * ry) * 0.5f);
                segs = Mathf.Max(3, Mathf.RoundToInt(quarter / SegmentPx));
                dropped = new bool[segs];
                int nDrop = Mathf.Clamp(Mathf.RoundToInt(segs * drop), 1, segs - 1);
                for (int d = 0; d < nDrop; d++)
                {
                    int pick = rng.Next(segs);
                    while (dropped[pick]) pick = (pick + 1) % segs;
                    dropped[pick] = true;
                }
            }

            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int l = lay[y * w + x];
                    if (l < 0 || l >= depth) continue;
                    if (dropped != null)
                    {
                        float a = Mathf.Atan2((y + 0.5f) / ry, (x + 0.5f) / rx) / (Mathf.PI * 0.5f);
                        int seg = Mathf.Clamp((int)(a * segs), 0, segs - 1);
                        if (dropped[seg]) continue;
                    }
                    px[y * w + x] = l < lead ? cLead : cTrail;
                }
            return ctx.Bake(w, h, px, Vector2.zero, "SurgeShockRing");
        }

        /// <summary>Layer of a pixel; across the axes the quadrant mirrors (x = -1 is x = 0), past the far edges is outside.</summary>
        static int Lay(int[] lay, int w, int h, int x, int y)
        {
            if (x < 0) x = -x - 1;
            if (y < 0) y = -y - 1;
            if (x >= w || y >= h) return -1;
            return lay[y * w + x];
        }

        // ---------- Dust ----------

        /// <summary>One puff cluster (3-4 circles of 2-5 px, bone on top, stone, iron char underneath), baked through
        /// its frames: grown in, full, then eroded 1 px per frame and stepped darker.</summary>
        static Sprite[] DustCluster(SurgeContext ctx, System.Random rng)
        {
            int n = 3 + rng.Next(2);
            var cx = new float[n];
            var cy = new float[n];
            var cr = new float[n];
            cx[0] = 0f; cy[0] = 1f; cr[0] = 2f + (rng.Next(2) * 0.5f);   // the big one in the middle
            for (int c = 1; c < n; c++)
            {
                cx[c] = rng.Next(-5, 6);
                cy[c] = rng.Next(0, 4);
                cr[c] = 1f + rng.Next(4) * 0.5f;                       // radius 1..2.5 px
            }
            // draw higher circles first so the lower (nearer) ones overlap them
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    if (cy[b] > cy[a])
                    {
                        float t = cx[a]; cx[a] = cx[b]; cx[b] = t;
                        t = cy[a]; cy[a] = cy[b]; cy[b] = t;
                        t = cr[a]; cr[a] = cr[b]; cr[b] = t;
                    }

            var ramp = new Color32[] { SurgeContext.Bone, SurgeContext.Stone, SurgeContext.IronChar };
            var frames = new Sprite[DustFrames];
            for (int f = 0; f < DustFrames; f++)
            {
                var px = new Color32[DustW * DustH];
                for (int c = 0; c < n; c++)
                {
                    float r = cr[c] - DustShrink[f];
                    if (r < 0.5f) continue;
                    float ccx = DustPivotX + cx[c] + 0.5f, ccy = DustPivotY + cy[c] + 0.5f;
                    for (int y = 0; y < DustH; y++)
                        for (int x = 0; x < DustW; x++)
                        {
                            float dx = x + 0.5f - ccx, dy = y + 0.5f - ccy;
                            if (dx * dx + dy * dy > r * r) continue;
                            float ny = dy / r;
                            int tone = ny > 0.35f ? 0 : ny < -0.45f ? 2 : 1;
                            tone = Mathf.Min(2, tone + DustTone[f]);
                            px[y * DustW + x] = ramp[tone];
                        }
                }
                frames[f] = ctx.Bake(DustW, DustH, px, new Vector2(DustPivotX / (float)DustW, DustPivotY / (float)DustH), "SurgeShockDust");
            }
            return frames;
        }
    }
}
