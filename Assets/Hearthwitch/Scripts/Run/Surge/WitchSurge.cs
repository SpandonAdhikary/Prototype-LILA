using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The witch's power-up (design/art/surge/surge-direction.md): she bows, the world goes dark, the ground cracks,
    /// stones lift, wind and motes are pulled in, an aura ignites in three stepped tiers with crackling arcs, a
    /// hit-stop with her as a white-hot silhouette, then the release: shockwave, a beam of light, debris blasted out,
    /// the horde thrown back, and time resumes with the aura still burning round her.
    /// Conductor only: it drives the twelve SurgeLayer modules on an unscaled, clamped clock, holds her "power" pose,
    /// applies zoom and trauma shake to the camera, and hands control back at Release.
    /// </summary>
    public sealed class WitchSurge : MonoBehaviour
    {
        /// <summary>Full/Repeat surges played this run (RunController resets it). The first is Full.</summary>
        public static int PlayedThisRun;
        /// <summary>The surge holding the run frozen, if any.</summary>
        public static WitchSurge Holding { get; private set; }
        public static bool IsHolding => Holding != null;

        /// <summary>A tap only skips after this (s), and never in the bottom 40% of the screen (the thumb on the joystick).</summary>
        const float SkipGuard = 0.6f, SkipZone = 0.4f;
        /// <summary>Shake = ShakeMax x trauma^2; trauma decays faster once control is back.</summary>
        const float ShakeMax = 0.35f, ShakeDecay = 1.5f, ShakeDecayReleased = 2.5f;
        const float PoseAfterRelease = 0.45f;

        SurgeContext ctx;
        SurgeLayer[] layers;
        bool[] dead;
        System.Action onRelease;
        bool releasedFired;
        PlayerController player;
        WitchAnimator anim;
        CameraRig rig;
        Vector3 visualHome;
        bool poseHeld, poseDone;
        float shakeSeed;

        /// <summary>Every surge alive (Full/Repeat tails run on after Release). The newest owns the camera.</summary>
        static readonly System.Collections.Generic.List<WitchSurge> live = new System.Collections.Generic.List<WitchSurge>(4);
        static WitchSurge cameraOwner;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Art capture: when >= 0 the clock stops advancing once it reaches this time.</summary>
        public float DebugHoldAt = -1f;
        public SurgeContext DebugContext => ctx;
#endif

        /// <summary>
        /// Plays a power-up at the witch. Full/Repeat expect the run frozen (timeScale 0) and call onRelease at the
        /// release, where the caller resumes time. Mini plays over running time and calls onRelease at once.
        /// Returns null (and calls onRelease) if there is no witch.
        /// </summary>
        public static WitchSurge Play(SurgeKind kind, Color accentLight, Color accent, Color accentDark, System.Action onRelease)
        {
            var player = RunContext.Player;
            if (player == null) { if (onRelease != null) onRelease(); return null; }
            // a new evolution ends every surge still burning (their camera and pose would fight the new one)
            if (kind != SurgeKind.Mini)
                for (int i = live.Count - 1; i >= 0; i--) if (live[i] != null) live[i].Finish();

            var go = new GameObject("WitchSurge");
            var s = go.AddComponent<WitchSurge>();
            s.Init(player, kind, accentLight, accent, accentDark, onRelease);
            return s;
        }

        void Init(PlayerController p, SurgeKind kind, Color light, Color mid, Color dark, System.Action release)
        {
            player = p;
            onRelease = release;
            anim = p.GetComponent<WitchAnimator>();
            rig = RunContext.CameraRig;
            shakeSeed = Random.value * 100f;

            ctx = new SurgeContext
            {
                Kind = kind,
                B = kind == SurgeKind.Full ? SurgeBeats.Full : kind == SurgeKind.Repeat ? SurgeBeats.Repeat : SurgeBeats.Mini,
                AccentLight = light, Accent = mid, AccentDark = dark,
                Origin = SurgeContext.Snap(p.Position),
                WitchPos = p.Position,
                T = -0.0001f,
            };
            if (kind != SurgeKind.Mini) { Holding = this; PlayedThisRun++; }
            live.Add(this);
            // the newest surge owns the camera, unless a Mini would take it from a Full one still burning
            if (cameraOwner == null || kind != SurgeKind.Mini) cameraOwner = this;

            var anchor = new GameObject("Anchor").transform;
            anchor.SetParent(transform, false);
            anchor.position = ctx.Origin;
            var follow = new GameObject("Follow").transform;
            follow.SetParent(transform, false);
            follow.position = ctx.Origin;
            ctx.Anchor = anchor;
            ctx.Follow = follow;

            var screen = new GameObject("SurgeScreen").transform;
            if (rig != null)
            {
                screen.SetParent(rig.transform, false);
                screen.localPosition = new Vector3(0f, 0f, 10f); // the camera sits at z = -10: this is the z = 0 plane
            }
            else screen.SetParent(transform, false);
            ctx.Screen = screen;

            var visual = p.transform.Find("Visual");
            ctx.Visual = visual;
            if (visual != null) visualHome = visual.localPosition;
            var body = visual != null ? visual.Find("Body") : null;
            ctx.Body = body != null ? body.GetComponent<SpriteRenderer>() : null;
            UpdateView();

            layers = new SurgeLayer[]
            {
                new SurgeCamera(), new SurgeDim(), new SurgeGround(), new SurgeDebris(), new SurgeWind(),
                new SurgeAuraBack(), new SurgeRim(), new SurgeAuraFront(), new SurgeLightning(),
                new SurgeShockwave(), new SurgeBeam(), new SurgeAfterglow(),
            };
            dead = new bool[layers.Length];
            for (int i = 0; i < layers.Length; i++) Run(i, 0);

            if (kind == SurgeKind.Mini) FireRelease();
            // the first tick moves the clock from just below 0 to 0, so Crossed(0) fires once (all Mini beats are 0)
            Tick(0.0001f);
        }

        /// <summary>Calls one layer step (0 Build, 1 Tick, 2 Skip, 3 End) and switches the layer off if it throws.</summary>
        void Run(int i, int step)
        {
            if (dead[i]) return;
            try
            {
                switch (step)
                {
                    case 0: layers[i].Build(ctx); break;
                    case 1: layers[i].Tick(ctx); break;
                    case 2: layers[i].Skip(ctx); break;
                    default: layers[i].End(ctx); break;
                }
            }
            catch (System.Exception e)
            {
                dead[i] = true;
                Debug.LogException(e);
            }
        }

        void Update()
        {
            // frozen run: real time. Once play is back the surge runs on game time, so pause, a lost focus or the
            // next level-up's cards freeze it with the run (no shake, hits or zoom behind a menu).
            float dt = Mathf.Min(releasedFired ? Time.deltaTime : Time.unscaledDeltaTime, 0.05f);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (DebugHoldAt >= 0f && ctx.T >= DebugHoldAt) dt = 0f;
#endif
            if (!ctx.Mini && !ctx.Skipped && ctx.T >= SkipGuard && ctx.T < ctx.B.HitStop && Pressed(SkipZone)) SkipToClimax();
            Tick(dt);
        }

        void Tick(float dt)
        {
            ctx.Prev = ctx.T;
            ctx.T += dt;
            ctx.Dt = dt;
            if (player != null)
            {
                ctx.WitchPos = player.Position;
                ctx.Follow.position = SurgeContext.Snap(player.Position);
            }
            UpdateView();

            if (!releasedFired && ctx.T >= ctx.B.Release) FireRelease();
            Pose();
            for (int i = 0; i < layers.Length; i++) Run(i, 1);
            ApplyCamera(dt);

            if (ctx.T >= ctx.B.End) Finish();
        }

        void SkipToClimax()
        {
            ctx.Skipped = true;
            ctx.Prev = ctx.T;
            ctx.T = ctx.B.HitStop;
            for (int i = 0; i < layers.Length; i++) Run(i, 2);
        }

        void FireRelease()
        {
            releasedFired = true;
            if (Holding == this) Holding = null;
            var cb = onRelease;
            onRelease = null;
            if (cb != null)
            {
                try { cb(); } catch (System.Exception e) { Debug.LogException(e); }
            }
        }

        /// <summary>Her "power" clip (one facing, 36 frames): 0-4 she bows, 5-11 her arms and lantern rise, 12-29 the
        /// hold, 30-35 she lowers them. Bowed and trembling through the charge, flung open at the release.</summary>
        void Pose()
        {
            if (ctx.Mini || anim == null || poseDone) return;
            var B = ctx.B;
            float t = ctx.T;
            if (t < B.Release + PoseAfterRelease)
            {
                // released early the moment she moves after the burst
                if (t >= B.Release && player != null && player.Velocity.sqrMagnitude > 0.01f) { EndPose(); return; }
                int frame;
                if (t < B.Gather) frame = Mathf.Min(4, Mathf.FloorToInt(ctx.Phase(0f, B.Gather) * 5f));
                else if (t < B.Release) frame = ctx.Tier >= 3 ? 3 + (Mathf.FloorToInt(t * 15f) & 1) : 4; // the strain: 3/4 at 15 fps
                else frame = 6 + Mathf.Min(5, Mathf.FloorToInt((t - B.Release) / PoseAfterRelease * 6f));
                poseHeld = anim.Hold("power", frame) || poseHeld;

                // the tremor: whole art pixels, growing with the tiers; still in the hit-stop
                if (ctx.Visual != null)
                {
                    Vector3 j = Vector3.zero;
                    if (t >= B.Clench && t < B.HitStop)
                    {
                        int amp = ctx.Tier >= 3 ? 2 : ctx.Tier >= 1 ? 1 : (Mathf.FloorToInt(t * 30f) % 3 == 0 ? 1 : 0);
                        int k = Mathf.FloorToInt(t * 30f);
                        int jx = ((k * 7) % 3) - 1;
                        j = new Vector3(jx * amp * SurgeContext.Px, 0f, 0f);
                    }
                    ctx.Visual.localPosition = visualHome + j;
                }
            }
            else if (poseHeld) EndPose();
        }

        void EndPose()
        {
            if (anim != null && poseHeld) anim.ReleaseHold();
            poseHeld = false;
            poseDone = true;
            if (ctx.Visual != null) ctx.Visual.localPosition = visualHome;
        }

        void UpdateView()
        {
            if (rig != null && rig.Cam != null)
            {
                ctx.ViewHalfHeight = rig.Cam.orthographicSize;
                ctx.ViewHalfWidth = rig.Cam.orthographicSize * AspectCamera.Aspect;
            }
            else { ctx.ViewHalfHeight = 6f; ctx.ViewHalfWidth = 6f * AspectCamera.Aspect; }
        }

        void ApplyCamera(float dt)
        {
            ctx.Trauma = Mathf.Max(ctx.TraumaFloor, ctx.Trauma - (releasedFired && !ctx.Mini ? ShakeDecayReleased : ShakeDecay) * dt);
            if (rig == null || cameraOwner != this) return;
            Vector2 shake = Vector2.zero;
            if (!ctx.InHitStop && ctx.Trauma > 0f)
            {
                float a = ShakeMax * ctx.Trauma * ctx.Trauma;
                float f = 12f + 18f * ctx.Trauma;
                float s = ctx.T * f;
                shake = new Vector2(Mathf.PerlinNoise(shakeSeed, s) * 2f - 1f, Mathf.PerlinNoise(shakeSeed + 37f, s) * 2f - 1f) * a;
            }
            Vector2 off = SurgeContext.Snap(shake + ctx.CamLift);
            rig.ZoomMul = ctx.ZoomMul;
            rig.ExtraOffset = new Vector3(off.x, off.y, 0f);
        }

        /// <summary>A tap, click or confirm key this frame; pointer presses in the bottom `ignoreBottom` of the screen don't count.</summary>
        static bool Pressed(float ignoreBottom)
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame && pointer.position.ReadValue().y > Screen.height * ignoreBottom) return true;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) return true;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame);
        }

        /// <summary>Ends now: fires the release if it hasn't, restores her pose and the camera, destroys everything.</summary>
        public void Finish()
        {
            if (ctx == null) { Destroy(gameObject); return; }
            if (!releasedFired) FireRelease();
            if (layers != null) for (int i = 0; i < layers.Length; i++) Run(i, 3);
            Cleanup();
            Destroy(gameObject);
        }

        bool cleaned;

        void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            if (Holding == this) Holding = null;
            live.Remove(this);
            EndPose();
            if (cameraOwner == this)
            {
                cameraOwner = null;
                if (rig != null) { rig.ZoomMul = 1f; rig.ExtraOffset = Vector3.zero; }
            }
            if (ctx.Screen != null) Destroy(ctx.Screen.gameObject);
            ctx.ReleaseOwned();
        }

        void OnDestroy()
        {
            if (ctx != null) Cleanup();
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Art capture: the same as a tap during the charge.</summary>
        public void DebugSkip() { if (!ctx.Mini && ctx.T < ctx.B.HitStop) SkipToClimax(); }
#endif
    }
}
