using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// The power-up's camera choreography: a small pull-back on the clench, a slow cubic push-in that lifts to frame
    /// her body through the charge, a hold in the hit-stop, then the release kick (a fast pull-out past normal and a
    /// damped spring home by Settle). Shake is fed as trauma: a stepped floor per tier, a kick at each tier, full
    /// trauma at the release. Everything is derived from the clock, so a skip lands in the hit-stop state.
    /// The conductor turns these values into the camera (ApplyCamera); this layer draws nothing.
    /// </summary>
    public sealed class SurgeCamera : SurgeLayer
    {
        // Zoom (multiplies the orthographic size 6; below 1 = closer).
        const float PullBack = 1.025f;      // the clench: the view breathes out before the push
        const float PushIn = 0.72f;         // the hit-stop framing
        const float Kick = 1.12f;           // the release throws the view past normal
        const float KickTime = 0.08f;       // ...in 80 ms (ease-out expo)
        const float MinZoom = 0.7f;         // never closer than this
        // Spring home from Kick to 1 between KickTime and Settle (deterministic, ends exactly at 1).
        const float SpringDecay = 3f;
        const float SpringCycles = 1.25f;   // half-swings over the spring window: one dip under 1, a faint return

        /// <summary>Camera lift at the hit-stop (u): raises the view so her body centres as the view tightens.</summary>
        const float Lift = 0.45f;

        // Trauma floors (shake = 0.35 u x trauma^2): about 1, 1, 4 and 8 art px of peak shake.
        const float FloorClench = 0.22f, FloorT1 = 0.33f, FloorT2 = 0.55f, FloorT3 = 0.8f;
        const float TierKick = 0.15f;
        const float MiniKick = 0.3f;
        /// <summary>Control returns on this frame: a hard jolt that settles fast (the conductor decays it at 2.5/s).</summary>
        const float ReleaseKick = 0.75f;

        public override void Build(SurgeContext ctx)
        {
            ctx.ZoomMul = 1f;
            ctx.CamLift = Vector2.zero;
            ctx.TraumaFloor = 0f;
        }

        public override void Tick(SurgeContext ctx)
        {
            var B = ctx.B;

            if (ctx.Mini)
            {
                // an ordinary level-up: no zoom, no lift, one jolt at the release
                ctx.ZoomMul = 1f;
                ctx.CamLift = Vector2.zero;
                ctx.TraumaFloor = 0f;
                if (ctx.Crossed(B.Release)) ctx.AddTrauma(MiniKick);
                return;
            }

            // ---------- one-shot kicks ----------
            if (ctx.T < B.HitStop)
            {
                if (ctx.Crossed(B.Tier1)) ctx.AddTrauma(TierKick);
                if (ctx.Crossed(B.Tier2)) ctx.AddTrauma(TierKick);
                if (ctx.Crossed(B.Tier3)) ctx.AddTrauma(TierKick);
            }
            if (ctx.Crossed(B.Release)) ctx.AddTrauma(ReleaseKick);

            // ---------- trauma floor, stepped by beat ----------
            ctx.TraumaFloor = FloorAt(ctx);

            // ---------- zoom and lift ----------
            float t = ctx.T;
            if (t < B.Clench)
            {
                ctx.ZoomMul = Mathf.Lerp(1f, PullBack, SurgeContext.EaseOut(ctx.Phase(0f, B.Clench)));
                ctx.CamLift = Vector2.zero;
            }
            else if (t < B.Gather)
            {
                ctx.ZoomMul = PullBack;
                ctx.CamLift = Vector2.zero;
            }
            else if (t < B.Release)
            {
                // push in (ease-in cubic) and hold through the hit-stop; the lift tracks the push
                float p = ctx.Phase(B.Gather, B.HitStop);
                float e = p * p * p;
                ctx.ZoomMul = Mathf.Max(MinZoom, Mathf.Lerp(PullBack, PushIn, e));
                ctx.CamLift = RunContext.ArenaActive ? Vector2.zero : new Vector2(0f, Lift * e);
            }
            else if (t < B.Settle)
            {
                float since = t - B.Release;
                if (since < KickTime)
                {
                    float p = since / KickTime;
                    float e = 1f - Mathf.Pow(2f, -10f * p); // ease-out expo
                    ctx.ZoomMul = Mathf.Lerp(PushIn, Kick, e);
                }
                else
                {
                    float window = B.Settle - B.Release - KickTime;
                    float u = window > 0f ? Mathf.Clamp01((since - KickTime) / window) : 1f;
                    float swing = Mathf.Exp(-SpringDecay * u) * Mathf.Cos(Mathf.PI * 2f * SpringCycles * u) * (1f - u);
                    ctx.ZoomMul = Mathf.Max(MinZoom, 1f + (Kick - 1f) * swing);
                }
                float q = ctx.Phase(B.Release, B.Settle);
                float back = 1f - (1f - q) * (1f - q) * (1f - q); // ease-out cubic
                ctx.CamLift = RunContext.ArenaActive ? Vector2.zero : new Vector2(0f, Lift * (1f - back));
            }
            else
            {
                ctx.ZoomMul = 1f;
                ctx.CamLift = Vector2.zero;
            }
        }

        static float FloorAt(SurgeContext ctx)
        {
            var B = ctx.B;
            float t = ctx.T;
            if (t >= B.HitStop || t < B.Clench) return 0f;
            if (t >= B.Tier3) return FloorT3;
            if (t >= B.Tier2) return FloorT2;
            if (t >= B.Tier1) return FloorT1;
            return FloorClench;
        }

        public override void Skip(SurgeContext ctx)
        {
            if (ctx.Mini) return;
            // straight to the hit-stop framing; the release kick follows on its beat
            ctx.ZoomMul = PushIn;
            ctx.CamLift = RunContext.ArenaActive ? Vector2.zero : new Vector2(0f, Lift);
            ctx.TraumaFloor = 0f;
        }

        public override void End(SurgeContext ctx)
        {
            ctx.ZoomMul = 1f;
            ctx.CamLift = Vector2.zero;
            ctx.TraumaFloor = 0f;
        }
    }
}
