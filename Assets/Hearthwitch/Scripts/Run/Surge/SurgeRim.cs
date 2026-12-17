using UnityEngine;

namespace Hearthwitch
{
    /// <summary>
    /// Her own body lights up (design/art/surge/surge-direction.md, SurgeRim): copies of her current sprite drawn as
    /// flat colour with the SpriteSilhouette material.
    /// - Rim outline (order 29): 1 px copies left/right/up/down. Teal from Gather, Gold at Tier2, FlameWhite inner +
    ///   Gold outer (+-2 px diagonals) at Tier3. Pulses 0.7..1 at 2 Hz in 2 steps.
    /// - Tier pulses: one ~0.05 s frame of a full FlameWhite silhouette over her (order 31) at each tier.
    /// - Hit-stop: she IS a white-hot silhouette (order 31) inside a 2 px Gold outline (order 29).
    /// - Release: 3 afterimages left where she stood, stepping out/up and fading Gold -> Teal -> TealDark (0.25 s);
    ///   the rim stays Gold 1 px and steps down to off by Settle + 1.
    /// - Mini: one 0.06 s FlameWhite frame, then a Gold 1 px rim for 0.3 s fading in 2 steps.
    /// ReduceFlashing swaps the FlameWhite full-body frames for GoldLight. Skip lands in the hit-stop state (derived
    /// from the clock). No-op without her body renderer or the silhouette material.
    /// </summary>
    public sealed class SurgeRim : SurgeLayer
    {
        const int RimCount = 8;           // 0-3 cardinals, 4-7 diagonals
        const int GhostCount = 3;
        const float PulseHz = 2f;         // 2 steps per cycle: 4 switches a second
        const float PulseLow = 0.7f;
        const float TierPulse = 0.05f;    // one frame at ~20 fps
        const float GhostLife = 0.25f;
        const float GhostFps = 15f;       // a step every 1/15 s
        const float GhostAlpha = 0.6f;
        const float MiniFlash = 0.06f;
        const float MiniRim = 0.3f;
        const float SettleTail = 1f;      // the Gold rim is off by Settle + 1

        static readonly Vector2[] Cardinal = { new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f) };
        static readonly Vector2[] Diagonal = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) };
        // afterimages: up-left, straight up, up-right (art px per step)
        static readonly Vector2[] GhostDir = { new Vector2(-2f, 1f), new Vector2(0f, 2f), new Vector2(2f, 1f) };

        bool ok;
        readonly SpriteRenderer[] rim = new SpriteRenderer[RimCount];
        SpriteRenderer front;
        readonly SpriteRenderer[] ghost = new SpriteRenderer[GhostCount];

        // the pose captured at the release for the afterimages
        bool ghostsCaptured;
        Vector3 ghostPos, ghostScale;
        Quaternion ghostRot;
        bool ghostFlipX, ghostFlipY;
        Sprite ghostSprite;

        public override void Build(SurgeContext ctx)
        {
            var mat = SurgeContext.Silhouette;
            if (ctx.Body == null || mat == null || ctx.Follow == null || ctx.Anchor == null) { ok = false; return; }
            ok = true;

            for (int i = 0; i < RimCount; i++)
            {
                var r = ctx.Renderer("SurgeRim" + i, ctx.Follow, null, SurgeOrder.Rim, mat);
                // Everything at order 29 is y-sorted (CameraRig: custom axis up). The cardinals sort by her pivot (her
                // feet, low = in front) and the diagonals by their centre (higher = behind), so the Tier3 Gold outer
                // ring stays behind the FlameWhite inner rim.
                r.spriteSortPoint = i < 4 ? SpriteSortPoint.Pivot : SpriteSortPoint.Center;
                r.enabled = false;
                rim[i] = r;
            }
            front = ctx.Renderer("SurgeRimFront", ctx.Follow, null, SurgeOrder.AuraFront, mat);
            front.enabled = false;
            for (int i = 0; i < GhostCount; i++)
            {
                var g = ctx.Renderer("SurgeRimGhost" + i, ctx.Anchor, null, SurgeOrder.Rim, mat);
                g.spriteSortPoint = SpriteSortPoint.Center;
                g.enabled = false;
                ghost[i] = g;
            }
        }

        public override void Skip(SurgeContext ctx)
        {
            // the clock now sits at HitStop: the state below is derived from it, so draw it at once
            Tick(ctx);
        }

        public override void Tick(SurgeContext ctx)
        {
            if (!ok) return;
            var body = ctx.Body;
            if (body == null || body.sprite == null)
            {
                HideAll();
                return;
            }

            var bt = body.transform;
            Vector3 pos = bt.position;           // includes the conductor's tremor
            Quaternion rot = bt.rotation;
            Vector3 scale = bt.lossyScale;
            Sprite sprite = body.sprite;
            bool fx = body.flipX, fy = body.flipY;

            Color whiteHot = ctx.ReduceFlashing ? (Color)SurgeContext.GoldLight : (Color)SurgeContext.FlameWhite;
            Color gold = SurgeContext.Gold;
            float t = ctx.T;
            var B = ctx.B;

            if (ctx.Mini)
            {
                HideGhosts();
                if (t < MiniFlash)
                {
                    HideRim();
                    Place(front, sprite, pos, rot, scale, fx, fy, Vector2.zero, whiteHot, 1f);
                }
                else if (t < MiniFlash + MiniRim)
                {
                    front.enabled = false;
                    float a = t < MiniFlash + MiniRim * 0.5f ? 1f : 0.5f;
                    RimRing(sprite, pos, rot, scale, fx, fy, gold, a, 1f, gold, 0f, 0f);
                }
                else HideAll();
                return;
            }

            // ---------- Full / Repeat ----------
            float pulse = (Mathf.FloorToInt(t * PulseHz * 2f) & 1) == 0 ? 1f : PulseLow;

            if (t < B.HitStop)
            {
                // the rim
                if (t < B.Gather) HideRim();
                else if (t < B.Tier2) RimRing(sprite, pos, rot, scale, fx, fy, SurgeContext.Teal, pulse, 1f, gold, 0f, 0f);
                else if (t < B.Tier3) RimRing(sprite, pos, rot, scale, fx, fy, gold, pulse, 1f, gold, 0f, 0f);
                else RimRing(sprite, pos, rot, scale, fx, fy, SurgeContext.FlameWhite, pulse, 1f, gold, pulse, 2f);

                // a white-hot frame at each tier crossing
                bool flash = InWindow(t, B.Tier1) || InWindow(t, B.Tier2) || InWindow(t, B.Tier3);
                if (flash) Place(front, sprite, pos, rot, scale, fx, fy, Vector2.zero, whiteHot, 1f);
                else front.enabled = false;
                HideGhosts();
                return;
            }

            if (t < B.Release)
            {
                // the hit-stop: a white-hot silhouette over her inside a 2 px Gold outline; everything holds
                Place(front, sprite, pos, rot, scale, fx, fy, Vector2.zero, whiteHot, 1f);
                RimRing(sprite, pos, rot, scale, fx, fy, gold, 1f, 2f, gold, 1f, 1f);
                HideGhosts();
                return;
            }

            // ---------- Released ----------
            front.enabled = false;

            if (!ghostsCaptured)
            {
                // captured on the release frame (also after a skip lands there) where she stood
                ghostsCaptured = true;
                ghostPos = pos; ghostRot = rot; ghostScale = scale; ghostFlipX = fx; ghostFlipY = fy; ghostSprite = sprite;
            }
            Ghosts(ctx, t - B.Release);

            // the Gold 1 px rim steps down to off by Settle + 1
            float end = B.Settle + SettleTail;
            if (t < end)
            {
                float p = ctx.Phase(B.Release, end);
                float a = p < 1f / 3f ? 1f : p < 2f / 3f ? 0.66f : 0.33f;
                RimRing(sprite, pos, rot, scale, fx, fy, gold, a, 1f, gold, 0f, 0f);
            }
            else HideRim();
        }

        public override void End(SurgeContext ctx)
        {
            if (!ok) return;
            HideAll();
            ghostSprite = null;
        }

        // ---------- Pieces ----------

        static bool InWindow(float t, float beat) => t >= beat && t < beat + TierPulse;

        /// <summary>The 8 rim copies: cardinals at cardPx art px in cardColour, diagonals at diagPx (0 = hidden).</summary>
        void RimRing(Sprite sprite, Vector3 pos, Quaternion rot, Vector3 scale, bool fx, bool fy,
                     Color cardColour, float cardAlpha, float cardPx, Color diagColour, float diagAlpha, float diagPx)
        {
            for (int i = 0; i < 4; i++)
            {
                if (cardAlpha <= 0f) rim[i].enabled = false;
                else Place(rim[i], sprite, pos, rot, scale, fx, fy, Cardinal[i] * cardPx, cardColour, cardAlpha);
            }
            for (int i = 0; i < 4; i++)
            {
                var r = rim[4 + i];
                if (diagAlpha <= 0f || diagPx <= 0f) r.enabled = false;
                else Place(r, sprite, pos, rot, scale, fx, fy, Diagonal[i] * diagPx, diagColour, diagAlpha);
            }
        }

        /// <summary>The 3 afterimages, age seconds after the release: stepping out/up on 15 fps steps, banded
        /// Gold -> Teal -> TealDark with a stepped alpha (at most 0.6).</summary>
        void Ghosts(SurgeContext ctx, float age)
        {
            if (ghostSprite == null || age >= GhostLife) { HideGhosts(); return; }
            int step = Mathf.FloorToInt(age * GhostFps) + 1;
            float p = age / GhostLife;
            Color c; float a;
            if (p < 1f / 3f) { c = SurgeContext.Gold; a = GhostAlpha; }
            else if (p < 2f / 3f) { c = SurgeContext.Teal; a = GhostAlpha * 0.75f; }
            else { c = SurgeContext.TealDark; a = GhostAlpha * 0.5f; }
            for (int i = 0; i < GhostCount; i++)
                Place(ghost[i], ghostSprite, ghostPos, ghostRot, ghostScale, ghostFlipX, ghostFlipY, GhostDir[i] * step, c, a);
        }

        /// <summary>One silhouette copy of the sprite at pos + off art px, in a colour and alpha.</summary>
        static void Place(SpriteRenderer r, Sprite sprite, Vector3 pos, Quaternion rot, Vector3 scale, bool fx, bool fy,
                          Vector2 offPx, Color colour, float alpha)
        {
            if (r.sprite != sprite) r.sprite = sprite;
            r.flipX = fx;
            r.flipY = fy;
            var tr = r.transform;
            tr.SetPositionAndRotation(new Vector3(pos.x + offPx.x * SurgeContext.Px, pos.y + offPx.y * SurgeContext.Px, pos.z), rot);
            tr.localScale = scale; // parents (Follow / Anchor) are unscaled
            r.color = new Color(colour.r, colour.g, colour.b, alpha);
            r.enabled = true;
        }

        void HideRim()
        {
            for (int i = 0; i < RimCount; i++) if (rim[i] != null) rim[i].enabled = false;
        }

        void HideGhosts()
        {
            for (int i = 0; i < GhostCount; i++) if (ghost[i] != null) ghost[i].enabled = false;
        }

        void HideAll()
        {
            HideRim();
            HideGhosts();
            if (front != null) front.enabled = false;
        }
    }
}
