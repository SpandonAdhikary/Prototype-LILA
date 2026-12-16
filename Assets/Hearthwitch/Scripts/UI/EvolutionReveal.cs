using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// The moment a weapon evolves, played over the paused run after the Evolution card is taken:
    /// the weapon and its passive meet and shake, a white flash, the evolved weapon bursts in on a plate of
    /// gold rays and sparks, and its name and new power slide up. Tap (or any key) after a short guard to go on;
    /// it also moves on by itself. Unscaled time throughout: the run stays frozen until done is called.
    /// </summary>
    public class EvolutionReveal : MonoBehaviour
    {
        const float Cx = 540f, IconY = 820f;
        const float MeetAt = 0.45f, FlashAt = 0.85f, TapGuard = 1.2f, AutoClose = 4.5f;

        RectTransform column;
        GameObject root;
        Action done;
        float started;
        bool closing;

        public bool IsPlaying => root != null;

        public static EvolutionReveal Create(RectTransform column)
        {
            var r = column.gameObject.AddComponent<EvolutionReveal>();
            r.column = column;
            return r;
        }

        /// <summary>Plays the reveal for `from` (the base weapon that just evolved), then calls done.</summary>
        public void Play(WeaponDef from, Action onDone)
        {
            if (root != null) Destroy(root);
            done = onDone;
            closing = false;
            started = Time.unscaledTime;
            StartCoroutine(Run(from));
        }

        void Update()
        {
            if (root == null || closing || Time.unscaledTime - started < TapGuard) return;
            bool tap = false;
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer != null && pointer.press.wasPressedThisFrame) tap = true;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) tap = true;
            if (tap || Time.unscaledTime - started >= AutoClose) StartCoroutine(Close());
        }

        static float Snap(float v) => Mathf.Round(v / UIKit.Px) * UIKit.Px;
        static float EaseOut(float t) => 1f - (1f - t) * (1f - t);
        static float EaseIn(float t) => t * t;

        IEnumerator Run(WeaponDef from)
        {
            var evolved = from.evolvesInto;
            var passive = from.evolutionPassive;

            var veil = UIKit.Veil(column, "EvolutionReveal", 0.9f);
            root = veil.gameObject;
            root.transform.SetAsLastSibling();
            veil.gameObject.AddComponent<Appear>();
            UIKit.Vignette(veil.transform, 1f);

            // ---- the meeting: the weapon (gold) and its passive (teal) either side of a plus
            var glow = UIKit.Glow(veil.transform, UIKit.WithAlpha(UIKit.HearthGold, 0.55f), Cx, IconY, 192f);
            glow.rectTransform.localScale = Vector3.zero;
            var rays = Rays(veil.transform);
            var left = Plate(veil.transform, "From", from.id, from.shortName, UIKit.Frame.SlotGold, Cx - 240f);
            var right = Plate(veil.transform, "Passive", passive != null ? passive.id : null, passive != null ? passive.shortName : "", UIKit.Frame.SlotTeal, Cx + 240f);
            var plus = UIKit.Text(veil.transform, "+", 80, UIKit.HearthGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.InkOutline(plus, 1f);
            UIKit.Place(plus.rectTransform, Cx, IconY, 120f, 120f);
            var head = UIKit.Header(veil.transform, "Evolution", Cx, 360f, 60);
            UIKit.RevealIn(head.transform.parent, 0f, 0.28f, -40f);

            var lg = left.GetComponent<CanvasGroup>();
            var rg = right.GetComponent<CanvasGroup>();
            for (float t = 0f; t < FlashAt; t = Time.unscaledTime - started)
            {
                // a growing tremor, then both slide together into the light
                float shake = t < MeetAt ? Mathf.Lerp(0f, 8f, t / MeetAt) : 8f;
                float meet = t < MeetAt ? 0f : EaseIn(Mathf.Clamp01((t - MeetAt) / (FlashAt - MeetAt)));
                float lx = Mathf.Lerp(Cx - 240f, Cx, meet), rx = Mathf.Lerp(Cx + 240f, Cx, meet);
                left.anchoredPosition = new Vector2(Snap(lx + UnityEngine.Random.Range(-shake, shake)), -Snap(IconY + UnityEngine.Random.Range(-shake, shake)));
                right.anchoredPosition = new Vector2(Snap(rx + UnityEngine.Random.Range(-shake, shake)), -Snap(IconY + UnityEngine.Random.Range(-shake, shake)));
                float s = Mathf.Lerp(1f, 0.55f, meet);
                left.localScale = right.localScale = new Vector3(s, s, 1f);
                lg.alpha = rg.alpha = 1f - meet * meet;
                plus.color = UIKit.WithAlpha(UIKit.HearthGold, 1f - Mathf.Clamp01(meet * 2f));
                float gs = Mathf.Lerp(0.2f, 3.2f, EaseIn(Mathf.Clamp01(t / FlashAt)));
                glow.rectTransform.localScale = new Vector3(gs, gs, 1f);
                yield return null;
            }
            Destroy(left.gameObject);
            Destroy(right.gameObject);
            Destroy(plus.gameObject);

            // ---- the burst: white flash, the evolved weapon on its plate, rays and sparks
            var flash = UIKit.Panel(veil.transform, "Flash", UIKit.WithAlpha(UIKit.FlameWhite, 0.95f));
            flash.raycastTarget = false;
            rays.gameObject.SetActive(true);
            var plate = UIKit.FramedImage(veil.transform, "Evolved", UIKit.Frame.SlotGold);
            UIKit.Place(plate.rectTransform, Cx, IconY, 336f, 336f);
            UIKit.Raise(plate, 3);
            UIKit.Glow(plate.transform, UIKit.WithAlpha(UIKit.GoldLight, 0.45f), 168f, 168f, 288f);
            UIKit.ItemIcon(plate.transform, evolved != null ? evolved.id : null, evolved != null ? evolved.shortName : "", UIKit.Gold, 16f);
            UIKit.Punch(plate, 0.35f, 0.3f);
            flash.transform.SetAsLastSibling();
            Sparks(veil.transform, 24);
            RunContext.CameraRig?.Shake(0.25f, 0.15f);

            // the name, the recipe and what it does now
            var name = UIKit.Text(veil.transform, evolved != null ? evolved.displayName : "", 80, UIKit.HearthGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.InkOutline(name, 1f);
            UIKit.Raise(name, 2);
            UIKit.Place(name.rectTransform, Cx, 1100f, 1000f, 104f);
            UIKit.RevealIn(name, 0.12f, 0.3f, 40f);
            var recipe = UIKit.Text(veil.transform, passive != null ? $"{from.displayName} + {passive.displayName}" : from.displayName, 40, UIKit.Muted);
            UIKit.Place(recipe.rectTransform, Cx, 1184f, 1000f, 56f);
            UIKit.RevealIn(recipe, 0.2f, 0.3f, 40f);
            UIKit.Divider(veil.transform, Cx, 1248f, 720f);
            string what = evolved != null && evolved.levels != null && evolved.levels.Length > 0 ? evolved.levels[0].cardText : "";
            if (what.StartsWith("Evolved: ")) what = what.Substring(9);
            if (what.Length > 0) what = char.ToUpper(what[0]) + what.Substring(1);
            var desc = UIKit.Text(veil.transform, what, 44, UIKit.FlameWhite);
            desc.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIKit.Place(desc.rectTransform, Cx, 1360f, 880f, 160f);
            UIKit.RevealIn(desc, 0.28f, 0.3f, 40f);
            var hint = UIKit.Text(veil.transform, "Tap to continue", 36, UIKit.Muted);
            UIKit.Place(hint.rectTransform, Cx, 1740f, 800f, 56f);
            hint.gameObject.SetActive(false);

            // the flash fades fast; the rays flicker between two pixel frames (no rotation: they stay crisp)
            float t0 = Time.unscaledTime;
            int frame = 0;
            float nextFlip = 0f;
            while (root != null && !closing)
            {
                float t = Time.unscaledTime - t0;
                if (flash != null)
                {
                    float a = 0.95f * (1f - Mathf.Clamp01(t / 0.35f));
                    flash.color = UIKit.WithAlpha(UIKit.FlameWhite, a);
                    if (a <= 0f) { Destroy(flash.gameObject); flash = null; }
                }
                float rs = Mathf.Lerp(0.6f, 1f, EaseOut(Mathf.Clamp01(t / 0.3f)));
                rays.rectTransform.localScale = new Vector3(rs, rs, 1f);
                if (t >= nextFlip) { frame ^= 1; rays.sprite = RaySprite(frame); nextFlip = t + 0.14f; }
                if (!hint.gameObject.activeSelf && Time.unscaledTime - started >= TapGuard)
                {
                    hint.gameObject.SetActive(true);
                    hint.gameObject.AddComponent<Breathe>();
                }
                yield return null;
            }
        }

        IEnumerator Close()
        {
            closing = true;
            var group = root.GetComponent<CanvasGroup>();
            if (group == null) group = root.AddComponent<CanvasGroup>();
            var appear = root.GetComponent<Appear>();
            if (appear != null) Destroy(appear);
            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                group.alpha = 1f - t / 0.2f;
                yield return null;
            }
            Destroy(root);
            root = null;
            var d = done;
            done = null;
            d?.Invoke();
        }

        /// <summary>A 176 plate with an item's card icon, centred at (x, IconY); it carries a CanvasGroup for fading.</summary>
        static RectTransform Plate(Transform parent, string name, string id, string shortName, UIKit.Frame frame, float x)
        {
            var plate = UIKit.FramedImage(parent, name, frame);
            UIKit.Place(plate.rectTransform, x, IconY, 176f, 176f);
            UIKit.Raise(plate, 2);
            plate.gameObject.AddComponent<CanvasGroup>();
            if (id != null) UIKit.ItemIcon(plate.transform, id, shortName, UIKit.Gold, 8f);
            return plate.rectTransform;
        }

        // ---------------------------------------------------------------- rays and sparks

        static readonly Sprite[] raySprites = new Sprite[2];

        static Image Rays(Transform parent)
        {
            var img = UIKit.Image(parent, "Rays", Color.white, RaySprite(0));
            img.raycastTarget = false;
            UIKit.Place(img.rectTransform, Cx, IconY, 128 * 8f, 128 * 8f);
            img.gameObject.SetActive(false);
            return img;
        }

        /// <summary>Twelve dithered gold rays, fading out from the centre; frame 1 sits half a ray round.</summary>
        static Sprite RaySprite(int frame)
        {
            if (raySprites[frame] != null) return raySprites[frame];
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "EvolutionRays" + frame };
            var px = new Color32[N * N];
            Color32 gold = UIKit.HearthGold, light = UIKit.GoldLight;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = x + 0.5f - N / 2f, dy = y + 0.5f - N / 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / (N / 2f);
                    float a = Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) * 12f + frame * 0.5f;
                    float f = a - Mathf.Floor(a);
                    bool inRay = f < 0.28f && r > 0.18f && r < 1f;
                    float k = inRay ? (1f - r) * 1.4f : 0f;
                    if (k > UIKit.Bayer(x, y))
                    {
                        var c = r < 0.45f ? light : gold;
                        c.a = (byte)(255 * Mathf.Clamp01(0.35f + (1f - r) * 0.5f));
                        px[y * N + x] = c;
                    }
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            raySprites[frame] = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            return raySprites[frame];
        }

        static void Sparks(Transform parent, int n)
        {
            for (int i = 0; i < n; i++)
            {
                var s = UIKit.Image(parent, "Spark", i % 3 == 0 ? UIKit.FlameWhite : i % 3 == 1 ? UIKit.GoldLight : UIKit.HearthGold);
                s.raycastTarget = false;
                float size = i % 4 == 0 ? 12f : 8f;
                UIKit.Place(s.rectTransform, Cx, IconY, size, size);
                var sp = s.gameObject.AddComponent<Spark>();
                float ang = (i + UnityEngine.Random.value * 0.6f) / n * Mathf.PI * 2f;
                sp.Velocity = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * UnityEngine.Random.Range(700f, 1300f);
            }
        }

        /// <summary>One spark: flies out, slows, fades; snapped to the UI pixel grid.</summary>
        class Spark : MonoBehaviour
        {
            public Vector2 Velocity;
            Vector2 pos;
            float age;
            Image img;
            RectTransform rt;

            void Start() { rt = (RectTransform)transform; img = GetComponent<Image>(); pos = rt.anchoredPosition; }

            void Update()
            {
                float dt = Time.unscaledDeltaTime;
                age += dt;
                pos += Velocity * dt;
                Velocity *= Mathf.Exp(-4f * dt);
                rt.anchoredPosition = new Vector2(Snap(pos.x), Snap(pos.y));
                var c = img.color;
                c.a = Mathf.Clamp01(1f - age / 0.7f);
                img.color = c;
                if (age >= 0.7f) Destroy(gameObject);
            }
        }
    }
}
