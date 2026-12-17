using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The pull inward while she charges (design/art/surge/surge-direction.md): motes spiralling into her body,
    /// radial speed lines rushing in from the edge of the view, wind streaks rising beside her and dust kicked out
    /// along the ground at her feet. One 160x160 canvas centred on her body, redrawn at 15 fps into one reused
    /// buffer; frozen in the hit-stop; cleared within two redraws of the release (the push outward is other layers').
    /// Mini: nothing.
    /// </summary>
    public sealed class SurgeWind : SurgeLayer
    {
        const float Ppu = SurgeContext.Ppu;
        const int W = 160, H = 160;
        const float Cx = W * 0.5f, Cy = H * 0.5f;     // canvas centre = her body centre (continuous pixel coords)
        const float Step = 1f / 15f;                  // redraw cadence
        const float MaxSimDt = 0.1f;

        // Converging motes
        const int MaxMotes = 80;
        const float RingMin = 2.0f, RingMax = 2.3f;   // spawn ring (u), clipped to the canvas
        const float MoteV0 = 0.5f, MoteEnd = 0.3f;    // start speed (u/s), radius where she swallows it (u)
        const float MoteK = 1.2f;                     // angular speed = k / r
        const float ArriveMin = 0.5f, ArriveMax = 0.8f;
        const float RateGather = 4f, RateTier3 = 40f; // motes per second
        const int SkipMotes = 26;                     // about 40/s x 0.65 s alive

        // Inward speed lines
        const int MaxLines = 24;
        const float LineSpeed = 6f, LineMinLen = 0.6f, LineMaxLen = 1.6f, LineInner = 0.45f;
        const float LineSep = 0.13963f;               // 8 degrees
        const int BodyPadLines = 3;

        // Rising wind streaks beside her (Tier2+)
        const int MaxStreaks = 6;
        const float StreakSpeed = 4f;

        // Dust at her feet (Tier2+)
        const int MaxDust = 32;
        const float DustRateT2 = 10f, DustRateT3 = 22f;
        const int SkipDust = 14;

        // Body mask (art px, above her feet): ellipse half-width 11, half-height 31, centre 31 above the feet
        const float MaskHalfW = 11f, MaskHalfH = 31f, MaskLift = 31f, BodyTop = 62f;

        struct Mote
        {
            public byte State;          // 0 free, 1 flying, 2 arrival flash (one redraw)
            public bool Accent;
            public float R0, A, Ta, Age, Theta, Dir, R;
            public float X, Y, PX, PY;  // pixels from the canvas centre, now and one redraw ago
        }

        struct Line
        {
            public bool On, BoneCol;
            public float Angle, Outer, Len;
            public int Age, Life;       // redraws
        }

        struct Streak
        {
            public bool On;
            public float X, Y;          // X from the centre (px), Y canvas row of the top pixel
            public int Len;
        }

        struct Puff
        {
            public bool On;
            public float Theta, R, V, Age, Life;
            public int Size;
        }

        Texture2D tex;
        SpriteRenderer sr;
        Color32[] buf;
        Mote[] motes;
        Line[] lines;
        Streak[] streaks;
        Puff[] dust;
        Color32 accent;

        float feetY, maskY, streakTop;
        float chargeAtTier3;
        float since, moteAcc, dustAcc;
        bool built, done, blank = true;
        int releaseRedraws;

        public override void Build(SurgeContext ctx)
        {
            if (ctx.Mini) return;

            buf = new Color32[W * H];
            motes = new Mote[MaxMotes];
            lines = new Line[MaxLines];
            streaks = new Streak[MaxStreaks];
            dust = new Puff[MaxDust];

            tex = ctx.Canvas(W, H, "SurgeWind");
            tex.SetPixels32(buf);
            tex.Apply(false);
            var sprite = ctx.SpriteOf(tex, new Vector2(0.5f, 0.5f));
            sr = ctx.Renderer("SurgeWind", ctx.Follow, sprite, SurgeOrder.Sparks);
            int lift = Mathf.RoundToInt(ctx.BodyCentre.y * Ppu);
            sr.transform.localPosition = new Vector3(0f, lift / Ppu, 0f);

            feetY = Cy - lift;
            maskY = feetY + MaskLift;
            streakTop = feetY + BodyTop + 14f;

            Color32 a = ctx.AccentLight;
            accent = a.a < 128 ? SurgeContext.Teal : new Color32(a.r, a.g, a.b, 255);

            float span = ctx.B.HitStop - ctx.B.Gather;
            float c3 = span > 0f ? Mathf.Clamp01((ctx.B.Tier3 - ctx.B.Gather) / span) : 1f;
            chargeAtTier3 = Mathf.Max(0.05f, c3 * c3);
            built = true;
        }

        public override void Tick(SurgeContext ctx)
        {
            if (!built || done) return;
            if (ctx.InHitStop) return;                              // everything holds: no redraw
            if (!ctx.Released && ctx.T < ctx.B.Gather) return;     // the clench: nothing pulled in yet

            since += ctx.Dt;
            if (since + 1e-4f < Step) return;
            float dt = Mathf.Min(since, MaxSimDt);
            since = 0f;

            if (ctx.Released)
            {
                releaseRedraws++;
                if (releaseRedraws == 1)
                {
                    // no new spawns: the motes in flight land, everything else is gone
                    for (int i = 0; i < MaxLines; i++) lines[i].On = false;
                    for (int i = 0; i < MaxStreaks; i++) streaks[i].On = false;
                    for (int i = 0; i < MaxDust; i++) dust[i].On = false;
                    SimMotes(dt);
                    Redraw();
                }
                else
                {
                    for (int i = 0; i < MaxMotes; i++) motes[i].State = 0;
                    Redraw();
                    sr.enabled = false;
                    done = true;
                }
                return;
            }

            int tier = ctx.Tier;
            float rate = RateGather + (RateTier3 - RateGather) * Mathf.Clamp01(ctx.Charge / chargeAtTier3);
            moteAcc += rate * dt;
            while (moteAcc >= 1f)
            {
                moteAcc -= 1f;
                SpawnMote(0f);
            }
            SimMotes(dt);
            UpdateLines(tier >= 3 ? 24 : tier == 2 ? 12 : tier == 1 ? 6 : 0, dt, false);
            UpdateStreaks(tier >= 3 ? 6 : tier == 2 ? 3 : 0, dt, false);
            UpdateDust(tier, dt);
            Redraw();
        }

        /// <summary>The clock jumped to the hit-stop: fill to the Tier3 density at once and draw that frame (it holds).</summary>
        public override void Skip(SurgeContext ctx)
        {
            if (!built || done) return;

            int flying = 0;
            for (int i = 0; i < MaxMotes; i++) if (motes[i].State == 1) flying++;
            for (int k = flying; k < SkipMotes; k++) SpawnMote(Random.Range(0.05f, 0.95f));

            UpdateLines(MaxLines, 0f, true);
            UpdateStreaks(MaxStreaks, 0f, true);
            int puffs = 0;
            for (int i = 0; i < MaxDust; i++) if (dust[i].On) puffs++;
            for (int k = puffs; k < SkipDust; k++) SpawnPuff(Random.Range(0.05f, 0.85f));

            Redraw();
            since = 0f;
        }

        public override void End(SurgeContext ctx)
        {
            done = true;
        }

        // ---------------- Motes ----------------

        /// <summary>A mote on the ring; ageFrac > 0 places it part-way along its spiral (the skip prefill).</summary>
        void SpawnMote(float ageFrac)
        {
            int slot = -1;
            for (int i = 0; i < MaxMotes; i++) if (motes[i].State == 0) { slot = i; break; }
            if (slot < 0) return;

            float theta = Random.value * Mathf.PI * 2f;
            float r0 = Mathf.Min(Random.Range(RingMin, RingMax), EdgeU(theta) - 2f / Ppu);
            float ta = Random.Range(ArriveMin, ArriveMax);
            var m = new Mote
            {
                State = 1,
                Accent = Random.value < 0.25f,
                R0 = r0,
                Ta = ta,
                A = 2f * (r0 - MoteEnd - MoteV0 * ta) / (ta * ta),
                Theta = theta,
                Dir = 1f,                // one direction: a coherent vortex
                R = r0,
            };
            m.X = Mathf.Cos(theta) * r0 * Ppu;
            m.Y = Mathf.Sin(theta) * r0 * Ppu;
            m.PX = m.X;
            m.PY = m.Y;

            if (ageFrac > 0f)
            {
                // walk it along its path in small steps; the last step's start is its "one redraw ago"
                float target = ageFrac * ta;
                bool arrived = false, marked = false;
                while (m.Age < target && !arrived)
                {
                    float d = Mathf.Min(1f / 30f, target - m.Age);
                    if (!marked && target - m.Age <= Step) { m.PX = m.X; m.PY = m.Y; marked = true; }
                    arrived = Advance(ref m, d);
                }
                if (arrived) m.State = 2;
            }
            motes[slot] = m;
        }

        void SimMotes(float dt)
        {
            for (int i = 0; i < MaxMotes; i++)
            {
                if (motes[i].State == 2) { motes[i].State = 0; continue; }
                if (motes[i].State != 1) continue;
                motes[i].PX = motes[i].X;
                motes[i].PY = motes[i].Y;
                // sub-step the angle so the tight end of the spiral stays smooth
                float left = dt;
                bool arrived = false;
                while (left > 0f && !arrived)
                {
                    float d = Mathf.Min(left, 1f / 30f);
                    left -= d;
                    arrived = Advance(ref motes[i], d);
                }
                if (arrived) motes[i].State = 2;
            }
        }

        /// <summary>Ease-in radius (r0 - v0 t - a t^2 / 2), angle k / r. True when it reaches her body.</summary>
        bool Advance(ref Mote m, float dt)
        {
            m.Age += dt;
            float r = m.R0 - MoteV0 * m.Age - 0.5f * m.A * m.Age * m.Age;
            if (r < MoteEnd) r = MoteEnd;
            m.Theta += m.Dir * MoteK / r * dt;
            m.R = r;
            m.X = Mathf.Cos(m.Theta) * r * Ppu;
            m.Y = Mathf.Sin(m.Theta) * r * Ppu;
            return r <= MoteEnd || m.Age >= m.Ta || InBody(Cx + m.X, Cy + m.Y, 0f);
        }

        // ---------------- Speed lines ----------------

        void UpdateLines(int target, float dt, bool prefill)
        {
            int on = 0;
            for (int i = 0; i < MaxLines; i++)
            {
                if (!lines[i].On) continue;
                if (!prefill)
                {
                    lines[i].Age++;
                    lines[i].Outer -= LineSpeed * dt;
                    if (lines[i].Age >= lines[i].Life || lines[i].Outer <= LineInner + 0.2f) { lines[i].On = false; continue; }
                }
                on++;
            }
            for (int i = 0; i < MaxLines && on < target; i++)
            {
                if (lines[i].On) continue;
                if (!TrySpawnLine(i)) continue;
                if (prefill)
                {
                    lines[i].Age = Random.Range(0, lines[i].Life);
                    lines[i].Outer -= lines[i].Age * LineSpeed * Step;
                }
                on++;
            }
        }

        bool TrySpawnLine(int slot)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float a = Random.value * Mathf.PI * 2f;
                bool clear = true;
                for (int j = 0; j < MaxLines; j++)
                {
                    if (j == slot || !lines[j].On) continue;
                    float d = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, lines[j].Angle * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                    if (d < LineSep) { clear = false; break; }
                }
                if (!clear) continue;
                lines[slot] = new Line
                {
                    On = true,
                    BoneCol = Random.value < 0.3f,
                    Angle = a,
                    Len = Random.Range(LineMinLen, LineMaxLen),
                    Outer = EdgeU(a) + Random.Range(0f, 0.25f),
                    Age = 0,
                    Life = Random.Range(2, 5),
                };
                return true;
            }
            return false;
        }

        // ---------------- Wind streaks ----------------

        void UpdateStreaks(int target, float dt, bool prefill)
        {
            float rise = StreakSpeed * Ppu * dt;
            int on = 0;
            for (int i = 0; i < MaxStreaks; i++)
            {
                if (!streaks[i].On) continue;
                streaks[i].Y += rise;
                if (streaks[i].Y - streaks[i].Len > streakTop) { streaks[i].On = false; continue; }
                on++;
            }
            for (int i = 0; i < MaxStreaks && on < target; i++)
            {
                if (streaks[i].On) continue;
                float side = (i & 1) == 0 ? -1f : 1f;
                streaks[i] = new Streak
                {
                    On = true,
                    X = side * Random.Range(13f, 19f),
                    Y = feetY + (prefill ? Random.Range(4f, BodyTop + 10f) : Random.Range(2f, 40f)),
                    Len = Random.Range(3, 7),
                };
                on++;
            }
        }

        // ---------------- Dust ----------------

        void UpdateDust(int tier, float dt)
        {
            float drag = Mathf.Exp(-2.5f * dt);
            for (int i = 0; i < MaxDust; i++)
            {
                if (!dust[i].On) continue;
                dust[i].Age += dt;
                if (dust[i].Age >= dust[i].Life) { dust[i].On = false; continue; }
                dust[i].R += dust[i].V * dt;
                dust[i].V *= drag;
            }
            if (tier < 2) return;
            dustAcc += (tier >= 3 ? DustRateT3 : DustRateT2) * dt;
            while (dustAcc >= 1f)
            {
                dustAcc -= 1f;
                SpawnPuff(0f);
            }
        }

        void SpawnPuff(float ageFrac)
        {
            int slot = -1;
            for (int i = 0; i < MaxDust; i++) if (!dust[i].On) { slot = i; break; }
            if (slot < 0) return;
            var p = new Puff
            {
                On = true,
                Theta = Random.value * Mathf.PI * 2f,
                R = Random.Range(0.3f, 0.45f),
                V = Random.Range(1.2f, 2.2f),
                Life = Random.Range(0.45f, 0.8f),
                Size = Random.value < 0.5f ? 2 : 3,
            };
            if (ageFrac > 0f)
            {
                float target = ageFrac * p.Life;
                while (p.Age < target)
                {
                    float d = Mathf.Min(1f / 30f, target - p.Age);
                    p.Age += d;
                    p.R += p.V * d;
                    p.V *= Mathf.Exp(-2.5f * d);
                }
            }
            dust[slot] = p;
        }

        // ---------------- Drawing ----------------

        void Redraw()
        {
            bool any = false;
            for (int i = 0; i < MaxDust && !any; i++) any = dust[i].On;
            for (int i = 0; i < MaxStreaks && !any; i++) any = streaks[i].On;
            for (int i = 0; i < MaxLines && !any; i++) any = lines[i].On;
            for (int i = 0; i < MaxMotes && !any; i++) any = motes[i].State != 0;
            if (!any && blank) return;   // already empty: skip the upload

            System.Array.Clear(buf, 0, buf.Length);
            if (any)
            {
                DrawDust();
                DrawStreaks();
                DrawLines();
                DrawMotes();
            }
            blank = !any;
            tex.SetPixels32(buf);
            tex.Apply(false);
        }

        void DrawDust()
        {
            for (int i = 0; i < MaxDust; i++)
            {
                if (!dust[i].On) continue;
                var p = dust[i];
                float f = p.Age / p.Life;
                Color32 c = f < 0.3f ? SurgeContext.Bone : f < 0.65f ? SurgeContext.Stone : SurgeContext.IronChar;
                int size = f > 0.65f ? 1 : p.Size;
                int x = Mathf.FloorToInt(Cx + Mathf.Cos(p.Theta) * p.R * Ppu);
                int y = Mathf.FloorToInt(feetY + Mathf.Sin(p.Theta) * p.R * 0.5f * Ppu);   // the 2:1 ground ellipse
                PutOut(x, y, c, 0f);
                if (size >= 2)
                {
                    PutOut(x + 1, y, c, 0f);
                    PutOut(x, y + 1, c, 0f);
                }
                if (size >= 3)
                {
                    PutOut(x - 1, y, c, 0f);
                    PutOut(x + 1, y + 1, c, 0f);
                }
            }
        }

        void DrawStreaks()
        {
            for (int i = 0; i < MaxStreaks; i++)
            {
                if (!streaks[i].On) continue;
                var s = streaks[i];
                int x = Mathf.FloorToInt(Cx + s.X);
                int top = Mathf.FloorToInt(s.Y);
                for (int k = 0; k < s.Len; k++)
                {
                    int y = top - k;
                    if (k == s.Len - 1 && SurgeContext.Bayer(x, y) < 8) continue;   // dithered foot
                    PutOut(x, y, k == 0 ? SurgeContext.TealLight : SurgeContext.Teal, 1f);
                }
            }
        }

        void DrawLines()
        {
            for (int i = 0; i < MaxLines; i++)
            {
                if (!lines[i].On) continue;
                var l = lines[i];
                float cs = Mathf.Cos(l.Angle), sn = Mathf.Sin(l.Angle);
                float inner = Mathf.Max(l.Outer - l.Len, LineInner);
                int n = Mathf.CeilToInt((l.Outer - inner) * Ppu);
                if (n <= 0) continue;
                bool last = l.Age >= l.Life - 1;
                Color32 c = l.BoneCol ? SurgeContext.Bone : SurgeContext.TealLight;
                for (int s = 0; s <= n; s++)
                {
                    if (last && s % 3 == 2) continue;                    // the break-up on its last redraw
                    float rad = inner * Ppu + s;
                    int x = Mathf.FloorToInt(Cx + cs * rad);
                    int y = Mathf.FloorToInt(Cy + sn * rad);
                    float f = (float)s / n;                              // 0 at the head (inner end), 1 at the tail
                    if (f > 0.5f && SurgeContext.Bayer(x, y) < (f - 0.5f) * 32f) continue;   // sparse dithered tail
                    PutOut(x, y, c, BodyPadLines);
                }
            }
        }

        void DrawMotes()
        {
            for (int i = 0; i < MaxMotes; i++)
            {
                var m = motes[i];
                if (m.State == 0) continue;
                int hx = Mathf.FloorToInt(Cx + m.X);
                int hy = Mathf.FloorToInt(Cy + m.Y);
                if (m.State == 2) { Put(hx, hy, SurgeContext.FlameWhite); continue; }

                float dx = m.PX - m.X, dy = m.PY - m.Y;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                float speed = MoteV0 + m.A * m.Age;
                int trail = len < 0.5f ? 1 : speed < 2f ? 2 : 3;
                if (len >= 0.5f) { dx /= len; dy /= len; } else { dx = 0f; dy = 0f; }
                Color32 tail = m.Accent ? accent : SurgeContext.Teal;
                for (int k = trail; k >= 1; k--)
                {
                    if (dx == 0f && dy == 0f) break;
                    int tx = Mathf.FloorToInt(Cx + m.X + dx * k);
                    int ty = Mathf.FloorToInt(Cy + m.Y + dy * k);
                    PutOut(tx, ty, k == 1 ? SurgeContext.GoldLight : tail, 0f);
                }
                PutOut(hx, hy, SurgeContext.Gold, 0f);
            }
        }

        // ---------------- Helpers ----------------

        /// <summary>Distance (u) from the canvas centre to its edge along angle a.</summary>
        static float EdgeU(float a)
        {
            float c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
            return (W * 0.5f / Ppu) / Mathf.Max(Mathf.Max(c, s), 1e-3f);
        }

        /// <summary>Inside her body ellipse (continuous canvas coords), grown by pad pixels.</summary>
        bool InBody(float x, float y, float pad)
        {
            float dx = (x - Cx) / (MaskHalfW + pad);
            float dy = (y - maskY) / (MaskHalfH + pad);
            return dx * dx + dy * dy < 1f;
        }

        void Put(int x, int y, Color32 c)
        {
            if ((uint)x >= W || (uint)y >= H) return;
            buf[y * W + x] = c;
        }

        /// <summary>Puts a pixel unless it falls on her body (the canvas never paints over her).</summary>
        void PutOut(int x, int y, Color32 c, float pad)
        {
            if ((uint)x >= W || (uint)y >= H) return;
            if (InBody(x + 0.5f, y + 0.5f, pad)) return;
            buf[y * W + x] = c;
        }
    }
}
