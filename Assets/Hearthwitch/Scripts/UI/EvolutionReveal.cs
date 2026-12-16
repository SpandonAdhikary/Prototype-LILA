using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// The conductor of the evolution reveal, played over the frozen run after the Evolution card is taken.
    /// It owns the clock, the draw-order layers and input; the look is made by the EvoLayer modules in UI/Evo
    /// (backdrop, rays, sigil, fusion, charge, forge, particles, impact, title), each in its own file.
    /// A tap before EvoBeat.Settle jumps to the settled reveal; a tap after it closes. Unscaled time throughout.
    /// </summary>
    public class EvolutionReveal : MonoBehaviour
    {
        RectTransform column;
        GameObject veil;
        CanvasGroup group;
        EvoContext ctx;
        readonly List<EvoLayer> layers = new List<EvoLayer>();
        readonly List<bool> broken = new List<bool>();
        readonly List<CanvasGroup> fades = new List<CanvasGroup>(); // every layer but the icon, which flies home on close
        Action done;
        float closingAt = -1f, settledAt = -1f;

        /// <summary>How many evolutions this run has revealed (later ones may play shorter).</summary>
        public int Count { get; private set; }

        public bool IsPlaying => veil != null;

        public static EvolutionReveal Create(RectTransform column)
        {
            var r = column.gameObject.AddComponent<EvolutionReveal>();
            r.column = column;
            return r;
        }

        /// <summary>Plays the reveal for `from` (the base weapon that just evolved), then calls done.</summary>
        public void Play(WeaponDef from, Action onDone)
        {
            if (veil != null) Finish();
            done = onDone;
            Count++;

            // a click-blocking, invisible full-screen root (the backdrop layer draws the darkness)
            var block = UIKit.Panel(column, "EvolutionReveal", new Color(0f, 0f, 0f, 0f));
            veil = block.gameObject;
            veil.transform.SetAsLastSibling();
            group = veil.AddComponent<CanvasGroup>();
            var canvas = veil.AddComponent<Canvas>(); // its own canvas: the busy animated layers don't rebuild the HUD's
            canvas.overrideSorting = true;
            canvas.sortingOrder = 50;
            veil.AddComponent<GraphicRaycaster>();

            ctx = new EvoContext { From = from, Evolved = from.evolvesInto, Passive = from.evolutionPassive, Count = Count };
            EvoContext.AccentFor(from.id, out ctx.AccentLight, out ctx.Accent, out ctx.AccentDark);
            var slot = RunContext.Run != null && RunContext.Run.Hud != null && ctx.Evolved != null ? RunContext.Run.Hud.WeaponSlot(ctx.Evolved.id) : null;
            if (slot != null)
            {
                // the slot's centre in the column's reference space (origin top-left, y down)
                Vector3 local = column.InverseTransformPoint(slot.TransformPoint(slot.rect.center));
                var r = column.rect;
                ctx.HudSlot = new Vector2(local.x - r.xMin, r.yMax - local.y);
                ctx.HasHudSlot = true;
            }
            ctx.Under = UIKit.Stretch(UIKit.NewRect("Under", veil.transform));
            ctx.Root = UIKit.Stretch(UIKit.NewRect("Stage", veil.transform));
            ctx.Back = UIKit.Stretch(UIKit.NewRect("Back", ctx.Root));
            ctx.Mid = UIKit.Stretch(UIKit.NewRect("Mid", ctx.Root));
            ctx.Icon = UIKit.Stretch(UIKit.NewRect("Icon", ctx.Root));
            ctx.Front = UIKit.Stretch(UIKit.NewRect("Front", ctx.Root));
            ctx.Text = UIKit.Stretch(UIKit.NewRect("Text", ctx.Root));
            ctx.Text.gameObject.AddComponent<Canvas>(); // nested: text batches apart from the busy layers
            ctx.Top = UIKit.Stretch(UIKit.NewRect("Top", ctx.Root));
            fades.Clear();
            foreach (var l in new[] { ctx.Under, ctx.Back, ctx.Mid, ctx.Front, ctx.Text, ctx.Top }) fades.Add(l.gameObject.AddComponent<CanvasGroup>());

            layers.Clear();
            broken.Clear();
            layers.Add(new EvoBackdrop());
            layers.Add(new EvoRays());
            layers.Add(new EvoSigil());
            layers.Add(new EvoFusion());
            layers.Add(new EvoCharge());
            layers.Add(new EvoForge());
            layers.Add(new EvoParticles());
            layers.Add(new EvoImpact());
            layers.Add(new EvoTitle());
            for (int i = 0; i < layers.Count; i++)
            {
                broken.Add(false);
                RunLayer(i, Step.Build);
            }
            closingAt = -1f;
            settledAt = -1f;
            Tick(0f);
        }

        enum Step { Build, Tick, Skip, Close }

        /// <summary>Runs one step of layer i. A layer that throws is switched off (logged once) so the reveal always finishes.
        /// (No delegates: this runs for every layer every frame.)</summary>
        void RunLayer(int i, Step step)
        {
            if (broken[i]) return;
            try
            {
                var l = layers[i];
                switch (step)
                {
                    case Step.Build: l.Build(ctx); break;
                    case Step.Tick: l.Tick(ctx); break;
                    case Step.Skip: l.SkipToSettle(ctx); break;
                    default: l.Close(ctx); break;
                }
            }
            catch (Exception e)
            {
                broken[i] = true;
                Debug.LogError($"EvolutionReveal: {layers[i].GetType().Name} failed and is switched off: {e}");
            }
        }

        void Update()
        {
            if (veil == null) return;
            // a hitch or app switch must not skip the beats; repeats run faster until they settle
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (ctx.Count > 1 && ctx.T < EvoBeat.Settle) dt = Mathf.Min(dt * EvoBeat.RepeatSpeed, EvoBeat.Settle - ctx.T); // land on Settle, not past it
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (DebugHoldAt >= 0f) dt = Mathf.Clamp(DebugHoldAt - ctx.T, 0f, dt);
#endif
            Tick(dt);
            if (settledAt < 0f && ctx.T >= EvoBeat.Settle) settledAt = ctx.T;

            if (closingAt >= 0f)
            {
                float k = (ctx.T - closingAt) / EvoBeat.CloseSeconds;
                float a = 1f - Mathf.Clamp01(k / 0.6f); // the stage is gone early; the icon finishes its flight
                for (int i = 0; i < fades.Count; i++) fades[i].alpha = a;
                if (k >= 1f) Finish();
                return;
            }
            bool settled = settledAt >= 0f;
            if (ctx.T >= EvoBeat.TapGuard && Pressed())
            {
                if (!settled) SkipToSettle();
                else if (ctx.T - settledAt >= EvoBeat.CloseGuard) Close();
            }
            else if (settled && ctx.T - settledAt >= EvoBeat.AutoAfterSettle) Close();
        }

        void Tick(float dt)
        {
            ctx.Dt = dt;
            ctx.T += dt;
            for (int i = 0; i < layers.Count; i++) RunLayer(i, Step.Tick);
            ctx.UpdateShake();
        }

        static bool Pressed()
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame) return true;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) return true;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            return pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame);
        }

        void SkipToSettle()
        {
            ctx.Skipped = true;
            ctx.T = EvoBeat.Settle;
            settledAt = ctx.T;
            for (int i = 0; i < layers.Count; i++) RunLayer(i, Step.Skip);
        }

        void Close()
        {
            if (closingAt >= 0f) return;
            ctx.Closing = true;
            closingAt = ctx.T;
            for (int i = 0; i < layers.Count; i++) RunLayer(i, Step.Close);
        }

        // coming back to the app mid-reveal: land on the settled reveal and give the player the full wait again
        void OnApplicationFocus(bool focus)
        {
            if (!focus || veil == null || closingAt >= 0f) return;
            if (settledAt < 0f) SkipToSettle();
            else settledAt = ctx.T;
        }

        void Finish()
        {
            if (veil != null) Destroy(veil);
            veil = null;
            ctx?.ReleaseOwned();
            layers.Clear();
            var d = done;
            done = null;
            d?.Invoke();
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Art capture: the reveal's own clock (seconds since it began), or -1 when not playing.</summary>
        public float DebugClock => veil != null ? ctx.T : -1f;

        /// <summary>Art capture: the clock runs up to exactly this time and holds there (-1 = run freely).</summary>
        public float DebugHoldAt = -1f;

        /// <summary>Art capture: close as if tapped.</summary>
        public void DebugClose() { if (veil != null) Close(); }
#endif
    }
}
