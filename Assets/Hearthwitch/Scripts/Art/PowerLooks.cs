using System.Collections.Generic;
using UnityEngine;
using static Hearthwitch.PowerArt;

namespace Hearthwitch
{
    /// <summary>
    /// What each of her powers looks like and throws off, called from the weapons and CombatManager.
    /// Particle rates, speeds, lives and colours are the art engine's (powers.js); px/s values are converted by FxParticles.
    /// </summary>
    public static class PowerLooks
    {
        const string Proj = "fx_projectiles", Burst = "fx_bursts", Orbit = "fx_orbit", Ground = "fx_ground", Bram = "fx_bramble", Shell = "fx_shells";
        static FxClip C(string sheet, string name) => Clip(sheet, name);
        static Vector2 Px2(float x, float y) => new Vector2(x, -y) * PxU; // engine px offset (y down) -> u

        // ------------------------------------------------------------------ looks
        public enum Bolt { None, Thorn, ThornHot, Frag, FragHot }
        public enum Area { None, Frost, Rime, Spore, Stakes }

        public static Bolt BoltLook(WeaponDef d)
        {
            if (!On || d == null) return Bolt.None;
            switch (d.id) { case "thorn_bolt": return Bolt.Thorn; case "briar_tempest": return Bolt.ThornHot; case "spore_flask": return Bolt.Frag; case "blightbane_bloom": return Bolt.FragHot; default: return Bolt.None; }
        }
        public static bool Evolved(WeaponDef d) => d != null && d.isEvolution;

        // ------------------------------------------------------------------ Thorn Bolt, Briar Tempest and the missile fragments
        static int castFrame = -1;
        public static void BoltStart(SpriteRenderer sr, SpriteRenderer glow, Bolt look, Vector2 dir)
        {
            bool thorn = look == Bolt.Thorn || look == Bolt.ThornHot;
            var c = thorn ? C(Proj, look == Bolt.ThornHot ? "boltHot" : "bolt") : C(Proj, look == Bolt.FragHot ? "fragHot" : "frag");
            Show(sr, glow, c, Dir(dir, c.Dirs), 0);
            if (!thorn || castFrame == Time.frameCount) return;
            // the cast: a flare at the lantern, motes thrown along the aim (evolved: a white-hot flare fanned teal and gold)
            castFrame = Time.frameCount;
            bool hot = look == Bolt.ThornHot;
            Vector2 at = Lantern();
            var cast = C(Proj, hot ? "castHot" : "cast");
            FxShots.Get().Play(cast, Dir(dir, 16), at, 1f, Sorting.Projectiles + 3);
            float a0 = Mathf.Atan2(-dir.y, dir.x);
            for (int i = 0; i < (hot ? 8 : 3); i++)
            {
                float a = a0 + (hot ? R(-0.35f, 0.35f) : R(-0.15f, 0.15f)), v = R(40f, 90f);
                Ps.Spawn(Px.Mote, at, Mathf.Cos(a) * v, Mathf.Sin(a) * v, R(0.12f, 0.25f), hot ? TG(i) : Hearth[4], 0.6f);
            }
            Ps.Light(at, hot ? 12f : 14f, hot ? Teal[4] : Hearth[4], hot ? 0.22f : 0.4f, 0.1f);
        }

        public static void BoltFly(Bolt look, Vector2 vis, Vector2 dir, float speed, float dt)
        {
            if (look == Bolt.Thorn || look == Bolt.ThornHot)
            {
                bool hot = look == Bolt.ThornHot;
                if (!Chance(dt * (hot ? 55f : 35f))) return;
                var c = hot ? TG(Random.Range(0, 2)) : Chance(0.3f) ? Thorn : Hearth[3];
                Ps.Spawn(Px.Mote, vis, -dir.x * speed * 35f * 0.06f + R(-8f, 8f), dir.y * speed * 35f * 0.06f + R(-8f, 8f), R(0.15f, 0.32f), c, 0.6f);
            }
        }

        /// <summary>A thorn hits: it breaks into splinters on its last hit; a white-hot one throws sparks on through.</summary>
        public static void BoltHit(Bolt look, Vector2 vis, Vector2 dir, float speed, bool last)
        {
            if (look != Bolt.Thorn && look != Bolt.ThornHot) return;
            bool hot = look == Bolt.ThornHot;
            float v = speed * 35f;
            if (last)
                for (int i = 0; i < 3; i++)
                    Ps.Spawn(Px.Grit, vis, -dir.x * v * 0.15f + R(-40f, 40f), -R(40f, 100f), R(0.4f, 0.7f), hot ? (i > 0 ? TG(i) : Color.white) : i > 0 ? Thorn : Hearth[3], 1f, Lift * 35f + R(-2f, 3f));
            else if (hot)
                for (int i = 0; i < 3; i++)
                    Ps.Spawn(Px.Spark, vis, dir.x * v * 0.4f + R(-30f, 30f), -dir.y * v * 0.4f + R(-30f, 30f), R(0.12f, 0.22f), TG(i), 1f, Lift * 35f);
        }

        // ------------------------------------------------------------------ Spore Missile and Blightbane Barrage
        public static void Missile(SpriteRenderer sr, SpriteRenderer glow, bool evo, Vector2 vis, Vector2 dir, float speed, float dt)
        {
            var c = C(Proj, evo ? "missileHot" : "missile");
            Show(sr, glow, c, Dir(dir, c.Dirs), 0);
            if (Chance(dt * 45f)) Ps.Spawn(Px.Vapour, vis, R(-6f, 6f), R(-6f, 6f), R(0.3f, 0.6f), Lime[2], R(2f, 3.2f));
            if (Chance(dt * (evo ? 50f : 30f)))
                Ps.Spawn(Px.Mote, vis, -dir.x * speed * 3.5f + R(-10f, 10f), dir.y * speed * 3.5f + R(-10f, 10f), R(0.2f, 0.35f), evo ? (Chance(0.3f) ? Color.white : Lime[4]) : Lime[3], 0.7f);
        }

        /// <summary>A gas burst at a floor point: the missile's (2 u, scaled to its radius) or a fragment's small one.</summary>
        public static void Gas(Vector2 at, float radius, bool evo, bool mini)
        {
            var c = C(Burst, mini ? "gasMini" : evo ? "gasHot" : "gas");
            FxShots.Get().Play(c, 0, at, radius / (mini ? 0.9f : 2f), Sorting.Enemies, sortByPivot: true);
            if (mini) { Ps.Light(at, 22f, Lime[3], 0.35f, 0.2f); return; }
            for (int i = 0; i < 14; i++)
            {
                float a = R(0f, Mathf.PI * 2f), v = R(10f, 40f);
                Ps.Spawn(Px.Vapour, at + Px2(Mathf.Cos(a) * 4f, Mathf.Sin(a) * 3f), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.6f, R(0.4f, 0.8f), Lime[Chance(0.5f) ? 2 : 1], R(3f, 6f));
            }
            Ps.Light(at, evo ? 48f : 40f, evo ? Lime[4] : Lime[3], 0.5f, 0.3f);
        }

        // ------------------------------------------------------------------ Frostdew and Rimefrost vials
        public static void Vial(SpriteRenderer sr, SpriteRenderer glow, bool evo, Vector2 at, float elapsed, float dt)
        {
            var c = C(Proj, evo ? "vialHot" : "vial");
            Show(sr, glow, c, 0, Mathf.FloorToInt(elapsed * 22f / (Mathf.PI * 2f) * 16f));
            if (Chance(dt * 30f)) Ps.Spawn(Px.Snow, at + Px2(R(-2f, 2f), R(-1f, 1f)), R(-4f, 4f), R(-4f, 4f), 0.3f, IceL);
        }

        /// <summary>The vial lands: shards burst off the ice, a flurry of snow, a cold flash.</summary>
        public static void VialLand(Vector2 at, bool evo)
        {
            float sp = evo ? 150f : 110f;
            for (int i = 0; i < (evo ? 9 : 6); i++)
            {
                float a = R(0f, Mathf.PI * 2f), v = R(sp * 0.4f, sp);
                var col = evo && i % 3 == 0 ? TG(i) : new[] { Teal[2], Ice, IceL, Color.white }[Random.Range(0, 4)];
                Ps.Spawn(Px.Grit, at + Px2(0f, -R(0f, 4f)), Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.5f - R(60f, 150f), R(0.7f, 1.2f), col, 2f, R(-2f, 8f));
            }
            Flurry(at + Px2(0f, -3f), evo ? 16 : 10, evo ? 70f : 50f, evo, 40f);
            Ps.Light(at, evo ? 60f : 30f, Ice, evo ? 0.55f : 0.4f, 0.3f);
        }

        public static void Flurry(Vector2 at, int n, float sp, bool evo, float up)
        {
            for (int i = 0; i < n; i++)
            {
                float a = R(0f, Mathf.PI * 2f), v = sp * R(0.3f, 1f);
                Ps.Spawn(Px.Snow, at, Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.5f - up, R(0.7f, 1.3f), evo && i % 3 == 0 ? TG(i) : IceL);
            }
        }

        // ------------------------------------------------------------------ ground clouds: ice sheets, spore clouds, the boulder's stakes
        public sealed class AreaArt
        {
            public SpriteRenderer Back, Front, BackGlow, FrontGlow;
            public int Dir, Variant;
        }

        /// <summary>Draws a cloud for its age. Ice: in (0.25 s), hold, out (last 0.5 s). Scaled from the baked radius.</summary>
        public static void AreaDraw(SpriteRenderer sr, SpriteRenderer glow, ref AreaArt extra, Area look, Vector2 pos, float radius, float age, float life, float dt)
        {
            var tr = sr.transform;
            tr.position = pos;
            switch (look)
            {
                case Area.Frost:
                case Area.Rime:
                {
                    bool evo = look == Area.Rime;
                    float baked = evo ? 2.6f : 2.1f, s = radius / baked;
                    tr.localScale = new Vector3(s, s, 1f);
                    string nm = evo ? "rime" : "ice";
                    string ph; int f;
                    // the baked sheet's own 4 s timeline, with Unity's life
                    float u = life > 0f ? age / life * 4f : 4f;
                    if (u < 0.25f) { ph = "In"; f = Mathf.FloorToInt(u / 0.05f); }
                    else if (u < 3.5f) { ph = ""; f = Mathf.FloorToInt((u - 0.25f) / 0.25f); }
                    else { ph = "Out"; f = Mathf.FloorToInt((u - 3.5f) / 0.125f); }
                    Show(sr, glow, C(Ground, nm + ph), 0, f);
                    if (evo)
                    {
                        if (extra == null) extra = NewExtra(sr, true);
                        float off = 0.6f * baked * s;
                        extra.Back.transform.position = pos + new Vector2(0f, off);
                        extra.Front.transform.position = pos - new Vector2(0f, off);
                        extra.Back.transform.localScale = extra.Front.transform.localScale = new Vector3(s, s, 1f);
                        Show(extra.Back, extra.BackGlow, C(Ground, "rimeSpikesBack" + ph), 0, f);
                        Show(extra.Front, extra.FrontGlow, C(Ground, "rimeSpikesFront" + ph), 0, f);
                    }
                    // light snow keeps falling on the sheet while it lasts
                    if (u < 3.6f)
                        for (int k = 0; k < 3; k++)
                            if (Chance(dt * (evo ? 7f : 5f)))
                            {
                                float a = R(0f, Mathf.PI * 2f), q = Mathf.Sqrt(Random.value) * radius * 0.95f;
                                Ps.Spawn(Px.Snow, pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * q + Px2(0f, -R(8f, 22f)), R(-6f, 6f), R(4f, 10f), R(1f, 1.6f), Chance(0.7f) ? IceL : Color.white);
                            }
                    break;
                }
                case Area.Spore:
                {
                    tr.localScale = Vector3.one * (radius / 0.9f);
                    var c = C(Burst, "sporeCloud");
                    Show(sr, glow, c, 0, Mathf.FloorToInt(age / Mathf.Max(0.01f, life) * c.Count));
                    if (Chance(dt * 11f)) Ps.Spawn(Px.Vapour, pos + Px2(R(-0.35f, 0.35f) * radius * 35f, -11f - age * 3f + R(-3f, 3f)), R(-7f, 7f), -R(4f, 12f), R(0.6f, 1.1f), Lime[Random.Range(1, 4)], R(2.5f, 5f));
                    if (Chance(dt * 5f)) Ps.Spawn(Px.Mote, pos + Px2(R(-0.4f, 0.4f) * radius * 35f, -12f + R(-5f, 3f)), R(-4f, 4f), -R(6f, 16f), R(0.4f, 0.8f), Lime[Random.Range(3, 5)], 0.7f);
                    break;
                }
                case Area.Stakes:
                {
                    tr.localScale = Vector3.one;
                    if (extra == null) extra = new AreaArt { Variant = Random.Range(2, 4) };
                    var c = C(Bram, extra.Variant == 3 ? "stakes3" : "stakes2");
                    Show(sr, glow, c, extra.Dir, Mathf.FloorToInt(age / Mathf.Max(0.01f, life) * c.Count));
                    break;
                }
            }
        }

        public static void AreaHeading(ref AreaArt extra, Vector2 heading)
        {
            if (extra == null) extra = new AreaArt { Variant = Random.Range(2, 4) };
            extra.Dir = Dir(heading, 8);
        }

        static AreaArt NewExtra(SpriteRenderer sr, bool spikes)
        {
            var e = new AreaArt();
            e.Back = new GameObject("SpikesBack").AddComponent<SpriteRenderer>();
            e.Front = new GameObject("SpikesFront").AddComponent<SpriteRenderer>();
            foreach (var r in new[] { e.Back, e.Front })
            {
                r.transform.SetParent(sr.transform.parent, false);
                r.sortingOrder = Sorting.Enemies;
                r.spriteSortPoint = SpriteSortPoint.Pivot;
            }
            e.BackGlow = Dress(e.Back); e.FrontGlow = Dress(e.Front);
            e.Back.sortingOrder = e.Front.sortingOrder = Sorting.Enemies;
            return e;
        }

        public static void AreaHide(AreaArt extra, bool on)
        {
            if (extra?.Back == null) return;
            extra.Back.gameObject.SetActive(on); extra.Front.gameObject.SetActive(on);
        }

        // ------------------------------------------------------------------ Moonlight Wisps and Full Moon Halo
        /// <summary>One wisp at its orbit angle (degrees): the comet's tail curves back along the orbit.</summary>
        public static void Wisp(SpriteRenderer sr, SpriteRenderer glow, bool evo, float angleDeg, Vector2 vis, float dt)
        {
            var c = C(Orbit, evo ? "wispHot" : "wisp");
            Show(sr, glow, c, 0, Mathf.RoundToInt(Mathf.Repeat(angleDeg, 360f) / 360f * c.Count));
            sr.transform.position = vis;
            sr.transform.localScale = Vector3.one;
            if (evo) { if (Chance(dt * 22f)) Ps.Spawn(Px.Ember, vis, R(-10f, 10f), R(-12f, 6f), R(0.4f, 0.9f), Color.white); }
            else if (Chance(dt * 8f)) Ps.Spawn(Px.Flake, vis, R(-6f, 6f), R(-6f, 6f), R(0.3f, 0.6f), Moon);
        }

        /// <summary>The halo ring joining the evolved wisps: far half behind her, near half in front.</summary>
        public static void Halo(SpriteRenderer back, SpriteRenderer front, Vector2 center, float radius)
        {
            int f = Mathf.FloorToInt(Time.time * 20f);
            float s = radius / 1.6f;
            back.transform.position = front.transform.position = center + new Vector2(0f, Lift);
            back.transform.localScale = front.transform.localScale = new Vector3(s, s, 1f);
            Show(back, null, C(Orbit, "haloBack"), 0, f);
            Show(front, null, C(Orbit, "haloFront"), 0, f);
        }

        // ------------------------------------------------------------------ Dawn Nova and Sunrise Ward
        public static void Nova(SpriteRenderer sr, SpriteRenderer glow, bool ward, Vector2 center, float radius, float dt)
        {
            var c = C(Ground, ward ? "ward" : "nova");
            Show(sr, glow, c, 0, Mathf.FloorToInt(Time.time * c.Fps));
            sr.transform.position = center;
            float s = radius / 2.1f;
            sr.transform.localScale = new Vector3(s, s, 1f);
            // embers lift off the warded ground
            if (ward && Chance(dt * 18f))
            {
                float a = R(0f, Mathf.PI * 2f), d = Mathf.Sqrt(Random.value) * radius;
                Ps.Spawn(Px.Ember, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, R(-6f, 6f), -R(14f, 34f), R(0.6f, 1.2f), TG(Random.Range(0, 2)));
            }
        }

        public static void NovaPulse(SpriteRenderer sr, SpriteRenderer glow, float age, float radius)
        {
            Show(sr, glow, C(Ground, "novaPulse"), 0, Mathf.FloorToInt(age * 20f));
            float s = radius / 2.1f;
            sr.transform.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>Embers rise off an enemy each time the aura ticks on it.</summary>
        public static void NovaTick(Vector2 enemyPos, bool ward)
        {
            for (int i = 0; i < 2; i++)
                Ps.Spawn(Px.Ember, enemyPos + Px2(R(-4f, 4f), -12f + R(-6f, 6f)), R(-10f, 10f), -R(10f, 30f), R(0.4f, 0.8f), ward ? TG(Random.Range(0, 2)) : Color.white);
        }

        // ------------------------------------------------------------------ Bramble Ball and Thornwake Boulder
        public static void Ball(SpriteRenderer sr, SpriteRenderer glow, bool evo, Vector2 pos, float radius, float rot, float dt)
        {
            var c = C(Bram, evo ? "boulder" : "bramble");
            Show(sr, glow, c, 0, Mathf.FloorToInt(Mathf.Repeat(rot, Mathf.PI * 2f) / (Mathf.PI * 2f) * c.Count));
            float s = radius / (evo ? 1.2f : 1.1f), core = radius * 0.6f;
            sr.transform.localScale = new Vector3(s, s, 1f);
            if (Chance(dt * (evo ? 16f : 10f)))
                Ps.Spawn(Px.Ember, pos + new Vector2(R(-core, core), R(-core, core) * 0.6f), R(-8f, 8f), -R(10f, 26f), R(0.4f, 0.8f), evo ? TG(Random.Range(0, 2)) : Color.white);
        }

        /// <summary>Splinters off an enemy the ball rolls through.</summary>
        public static void BallHit(Vector2 enemyPos)
        {
            Vector2 at = enemyPos + new Vector2(0f, 12f * PxU);
            for (int i = 0; i < 4; i++)
                Ps.Spawn(Px.Grit, at, R(-60f, 60f), -R(60f, 140f), R(0.4f, 0.8f), Wood[Random.Range(2, 5)], Chance(0.3f) ? 2f : 1f, 12f + R(-2f, 4f));
        }

        // ------------------------------------------------------------------ Ember the Cat
        public enum CatPose { Sit, Run, Leap }
        public static void Cat(SpriteRenderer sr, SpriteRenderer glow, CatPose pose, int face, float t, Vector2 feet, float hop, float dt)
        {
            var c = C(Bram, pose == CatPose.Sit ? "catSit" : pose == CatPose.Leap ? "catLeap" : "catRun");
            Show(sr, glow, c, face < 0 ? 1 : 0, Mathf.FloorToInt(t * 14f));
            sr.transform.position = feet + new Vector2(0f, hop);
            sr.transform.localScale = Vector3.one;
            // the glowing tail tip trails fire
            if (Chance(dt * 26f))
            {
                bool moving = pose != CatPose.Sit;
                Vector2 tail = feet + new Vector2(0f, hop) + Px2(moving ? -face * 8f : -6f, moving ? -7f : -6f);
                Ps.Spawn(Px.Fire, tail + Px2(R(-0.5f, 0.5f), -1f), R(-4f, 4f), -R(8f, 16f), R(0.2f, 0.35f), Color.white, R(1f, 1.6f));
            }
            if (pose == CatPose.Leap && Chance(dt * 40f)) Ps.Spawn(Px.Ember, feet + new Vector2(0f, hop) + Px2(-face * 6f, -5f), R(-10f, 10f), -R(5f, 20f), R(0.3f, 0.6f), Color.white);
        }

        public static void Slash(Vector2 enemyPos, Vector2 dir)
        {
            FxShots.Get().Play(C(Proj, "slash"), Dir(dir, 16), enemyPos + new Vector2(0f, 12f * PxU), 1f, Sorting.Projectiles + 3);
        }

        // ------------------------------------------------------------------ Rimefrost's crystal on frozen enemies
        public static FxClip ShellFor(string enemyId)
        {
            switch (enemyId)
            {
                case "shambler": return C(Shell, "shellShambler");
                case "sporeling": return C(Shell, "shellSporeling");
                case "spitter": return C(Shell, "shellSpitter");
                case "rotbrute": return C(Shell, "shellRotbrute");
                default: return null;
            }
        }

        /// <summary>The crystal breaks: shards and a little snow.</summary>
        public static void ShellBreak(Vector2 feet, float height)
        {
            Vector2 at = feet + new Vector2(0f, height * 0.5f);
            for (int i = 0; i < 5; i++)
            {
                float a = R(0f, Mathf.PI * 2f), v = R(44f, 110f);
                Ps.Spawn(Px.Grit, at, Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.5f - R(60f, 150f), R(0.7f, 1.2f), i % 3 == 0 ? TG(i) : new[] { Teal[2], Ice, IceL, Color.white }[Random.Range(0, 4)], 2f, height * 0.5f * 35f + R(-2f, 6f));
            }
            Flurry(at, 6, 45f, false, 25f);
        }
    }

    /// <summary>One-shot sprite animations (the cast flare, gas bursts, claw rakes): play once at the clip's fps, then vanish.</summary>
    public class FxShots : MonoBehaviour
    {
        class Shot { public SpriteRenderer Body, Glow; public PowerArt.FxClip C; public int Dir; public float Age; public bool Unscaled; public float Alpha = 1f; }
        static FxShots inst;
        readonly List<Shot> live = new List<Shot>(32);
        readonly Stack<Shot> free = new Stack<Shot>(32);

        public static FxShots Get()
        {
            if (inst == null) inst = new GameObject("FxShots").AddComponent<FxShots>();
            return inst;
        }
        void OnDestroy() { if (inst == this) inst = null; }

        public void Play(PowerArt.FxClip c, int dir, Vector2 at, float scale, int order, bool sortByPivot = false, bool unscaled = false, float alpha = 1f)
        {
            if (c == null || !c.Ok) return;
            Shot s;
            if (free.Count > 0) s = free.Pop();
            else
            {
                s = new Shot { Body = new GameObject("shot").AddComponent<SpriteRenderer>() };
                s.Body.transform.SetParent(transform, false);
                s.Glow = PowerArt.Dress(s.Body);
            }
            s.C = c; s.Dir = dir; s.Age = 0f; s.Unscaled = unscaled; s.Alpha = alpha;
            s.Body.gameObject.SetActive(true);
            s.Body.sortingOrder = order; s.Glow.sortingOrder = order + 1;
            s.Body.spriteSortPoint = sortByPivot ? SpriteSortPoint.Pivot : SpriteSortPoint.Center;
            s.Body.transform.position = at;
            s.Body.transform.localScale = new Vector3(scale, scale, 1f);
            PowerArt.Show(s.Body, s.Glow, c, dir, 0, alpha);
            live.Add(s);
        }

        void Update()
        {
            float dtS = Time.deltaTime, dtU = Time.unscaledDeltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var s = live[i];
                float dt = s.Unscaled ? dtU : dtS;
                if (dt <= 0f) continue;
                s.Age += dt;
                int f = Mathf.FloorToInt(s.Age * s.C.Fps);
                if (f >= s.C.Count) { s.Body.gameObject.SetActive(false); free.Push(s); live[i] = live[live.Count - 1]; live.RemoveAt(live.Count - 1); continue; }
                PowerArt.Show(s.Body, s.Glow, s.C, s.Dir, f, s.Alpha);
            }
        }
    }
}
