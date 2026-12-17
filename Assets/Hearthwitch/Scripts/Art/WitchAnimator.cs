using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Plays the witch's baked animations on top of PlayerController's movement, which it never changes.
    /// - Facing: 8 ways from her velocity, held 0.07 s before turning so a diagonal tap doesn't flicker.
    /// - Walk: stride-locked to her real speed (MoveSpeed, 3.2 u/s base), capped at 24 fps.
    /// - Stop: a 0.5 s settle (hair and body bounce) when she stops, then the idle loop.
    /// - Hurt: one of four reactions, never the same twice in a row. Standing still it plays out
    ///   (about 0.5 s); while she moves only its first 0.2 s shows, so control and the walk come straight back.
    ///   PlayerHealth's white flicker over the 0.6 s invulnerability is unchanged.
    /// - Fidgets: after 6 to 9 s standing still facing the camera, one of four idle fidgets.
    /// </summary>
    public class WitchAnimator : MonoBehaviour
    {
        const float TurnHold = 0.07f, SettleSeconds = 0.5f, HurtWhileMoving = 0.2f, MoveEpsilon = 0.05f;
        static readonly string[] Hurts = { "hurtRecoil", "hurtStagger", "hurtDouble", "hurtFlinch" };
        static readonly string[] Fidgets = { "fidgetHair", "fidgetNails", "fidgetYawn", "fidgetStretch" };

        /// <summary>The lantern's offset from her feet in u for the frame on screen (PowerArt casts from it).</summary>
        public static Vector2 LanternOffset = new Vector2(0.15f, 0.7f);

        CharacterSheet sheet;
        SpriteRenderer sr;
        PlayerController pc;
        System.Func<Vector2> velocity;  // where there is no PlayerController (the refuge)
        Vector2 Vel => pc != null ? pc.Velocity : velocity != null ? velocity() : Vector2.zero;
        int walk, idle, settle;
        int[] hurt, fidget;

        int dir, pending;
        float pendT, walkPhase, idlePhase, settleT, stillT, fidgetAt;
        bool wasMoving;
        int act = -1, lastHurt = -1, lastFidget = -1;
        float actT, actEnd;
        int holdClip = -1, holdFrame;

        /// <summary>Shows one frame of a clip until ReleaseHold (the power-up drives her "power" pose frame by frame,
        /// also while the run is frozen). False if the clip is missing.</summary>
        public bool Hold(string clip, int frame)
        {
            if (sheet == null) return false;
            int c = sheet.ClipIndex(clip);
            if (c < 0) return false;
            holdClip = c; holdFrame = frame;
            act = -1; settleT = 0f;
            Apply();
            return true;
        }

        /// <summary>Back to her normal animations.</summary>
        public void ReleaseHold()
        {
            if (holdClip < 0) return;
            holdClip = -1;
            stillT = 0f;
            Apply();
        }

        public static WitchAnimator Attach(GameObject host, CharacterSheet sheet, SpriteRenderer sr, PlayerController pc)
        {
            var a = host.AddComponent<WitchAnimator>();
            a.sheet = sheet; a.sr = sr; a.pc = pc;
            a.walk = sheet.ClipIndex("walk"); a.idle = sheet.ClipIndex("idle"); a.settle = sheet.ClipIndex("settle");
            a.hurt = new int[Hurts.Length];
            for (int i = 0; i < Hurts.Length; i++) a.hurt[i] = sheet.ClipIndex(Hurts[i]);
            a.fidget = new int[Fidgets.Length];
            for (int i = 0; i < Fidgets.Length; i++) a.fidget[i] = sheet.ClipIndex(Fidgets[i]);
            a.fidgetAt = Random.Range(6f, 9f);
            a.Apply();
            return a;
        }

        /// <summary>The same animations driven by any velocity (u/s): the refuge moves her itself.</summary>
        public static WitchAnimator Attach(GameObject host, CharacterSheet sheet, SpriteRenderer sr, System.Func<Vector2> velocity)
        {
            var a = Attach(host, sheet, sr, (PlayerController)null);
            a.velocity = velocity;
            return a;
        }

        void OnEnable() => GameEvents.OnPlayerDamaged += OnDamaged;
        void OnDisable() => GameEvents.OnPlayerDamaged -= OnDamaged;

        void OnDamaged(float amount)
        {
            int k;
            do { k = Random.Range(0, hurt.Length); } while (hurt.Length > 1 && k == lastHurt);
            lastHurt = k;
            if (hurt[k] < 0) return;
            act = hurt[k]; actT = 0f;
            actEnd = Vel.sqrMagnitude > MoveEpsilon * MoveEpsilon ? HurtWhileMoving : sheet.Clips[act].Duration;
            settleT = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || sheet == null) return;
            Vector2 v = Vel;
            float speed = v.magnitude;
            bool moving = speed > MoveEpsilon;

            if (moving)
            {
                int d = CharacterSheet.Dir8(v);
                if (d != dir)
                {
                    if (d == pending) { pendT += dt; if (pendT > TurnHold) { dir = d; pendT = 0f; } }
                    else { pending = d; pendT = 0f; }
                }
                walkPhase = Mathf.Repeat(walkPhase + dt * CharacterSheet.LoopsPerSecond(sheet.Clips[walk], speed), 1f);
                settleT = 0f;
                stillT = 0f;
                wasMoving = true;
                if (act >= 0 && IsFidget(act)) act = -1;              // fidgets end the moment she moves
                if (act >= 0 && actEnd > HurtWhileMoving && actT < actEnd) actEnd = Mathf.Max(actT, HurtWhileMoving);
            }
            else
            {
                if (wasMoving) { wasMoving = false; settleT = SettleSeconds; walkPhase = 0f; }
                idlePhase = Mathf.Repeat(idlePhase + dt * sheet.Clips[idle].fps / sheet.Clips[idle].count, 1f);
                stillT += dt;
                if (act < 0 && settleT <= 0f && stillT >= fidgetAt && FacesCamera(dir)) StartFidget();
            }
            if (settleT > 0f) settleT -= dt;
            if (act >= 0) { actT += dt; if (actT >= actEnd) { act = -1; stillT = 0f; } }
            Apply();
        }

        static bool FacesCamera(int d) => d == 0 || d == 1 || d == 7;

        bool IsFidget(int clip) { foreach (var f in fidget) if (f == clip) return true; return false; }

        void StartFidget()
        {
            int k;
            do { k = Random.Range(0, fidget.Length); } while (fidget.Length > 1 && k == lastFidget);
            lastFidget = k;
            fidgetAt = Random.Range(6f, 9f);
            if (fidget[k] < 0) return;
            act = fidget[k]; actT = 0f; actEnd = sheet.Clips[act].Duration;
        }

        void Apply()
        {
            Sprite s;
            if (holdClip >= 0)
                s = sheet.Get(holdClip, 0, holdFrame);
            else if (act >= 0)
            {
                var c = sheet.Clips[act];
                // fidgets were drawn facing the camera: down, down-right, down-left
                int d = c.dirs == 8 ? dir : (dir == 1 ? 1 : dir == 7 ? 2 : 0);
                s = sheet.Get(act, d, Mathf.FloorToInt(actT * c.fps));
            }
            else if (settleT > 0f)
                s = sheet.Get(settle, dir, Mathf.FloorToInt((1f - settleT / SettleSeconds) * sheet.Clips[settle].count));
            else if (wasMoving)
                s = sheet.AtPhase(walk, dir, walkPhase);
            else
                s = sheet.AtPhase(idle, dir, idlePhase);
            if (sr.sprite != s) sr.sprite = s;
            LanternOffset = sheet.LanternOf(s);
        }
    }
}
