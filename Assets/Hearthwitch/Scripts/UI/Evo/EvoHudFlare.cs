using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// The HUD slot that now holds the evolved weapon flares once, so the player sees where it lives:
    /// a white-hot outline hugging the slot that steps to gold light, gold, gone; a baked 1-px ring expanding
    /// ~60 units and breaking into dashes (accent trailing row); a stepped overshoot punch of the slot's icon;
    /// and a few gold needle sparks that die by shortening. Unscaled time, ~0.7 s, then it removes itself.
    /// </summary>
    public static class EvoHudFlare
    {
        const float Px = UIKit.Px;
        const float Fps = 12f;
        const int FrameSteps = 6;        // white, white, gold light, gold light, gold, gold, gone (0.5 s)
        const int RingSteps = 7;         // 7 baked frames at 12 fps (0.58 s)
        const int DashFrom = 4;          // ring breaks into dashes from this step
        const int Dashes = 14;
        const float RingReach = 20f;     // units beyond the slot edge
        const float PunchSeconds = 0.35f;
        const float PunchAmount = 0.25f;
        const float Duration = 0.7f;

        /// <summary>Plays the flare on `slot` (a HUD weapon slot rect). Runs on unscaled time; safe if slot is null.</summary>
        public static void Play(RectTransform slot, Color accentLight, Color accent)
        {
            if (slot == null) return;

            // live beside the slot (not inside it) so the slot's own frame/punch/clipping never touches the flare
            Transform host = slot.parent != null ? slot.parent : slot;
            var root = UIKit.NewRect("EvoHudFlare", host);
            if (host != slot)
            {
                root.anchorMin = slot.anchorMin;
                root.anchorMax = slot.anchorMax;
                root.pivot = slot.pivot;
                root.sizeDelta = slot.sizeDelta;
                root.anchoredPosition = slot.anchoredPosition;
            }
            else UIKit.Stretch(root);
            root.localScale = Vector3.one;
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            root.SetAsLastSibling();

            var run = root.gameObject.AddComponent<Runner>();
            run.Build(slot, root, accentLight, accent);
        }

        static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
        static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f; }

        sealed class Spark
        {
            public Image Img;
            public Vector2 Pos, Vel;
            public float Age, Life;
            public bool Accent, Alive;
        }

        sealed class Runner : MonoBehaviour
        {
            RectTransform root, icon;
            float w, h, iconSize, t;
            bool punching, touchedIcon;
            Color accentLight, accent;

            readonly Image[] edges = new Image[4];
            Image ring;
            Texture2D[] ringTex;
            Sprite[] ringSprites;
            int ringStep = -1, frameStep = -1;
            Spark[] sparks;

            public void Build(RectTransform slot, RectTransform rootRect, Color aLight, Color a)
            {
                root = rootRect;
                accentLight = aLight;
                accent = a;

                Vector2 size = slot.rect.size;
                if (size.x <= 0f || size.y <= 0f) size = slot.sizeDelta;
                w = Mathf.Max(Px, Mathf.Round(size.x / Px) * Px);
                h = Mathf.Max(Px, Mathf.Round(size.y / Px) * Px);

                // outline frame hugging the slot (4 flat bars, sprite = null)
                for (int i = 0; i < 4; i++) edges[i] = Centered(UIKit.Image(root, "Edge", UIKit.FlameWhite));

                BakeRing();
                ring = Centered(UIKit.Image(root, "Ring", Color.white, ringSprites[0]));
                int texSize = ringTex[0].width;
                ring.rectTransform.sizeDelta = new Vector2(texSize * Px, texSize * Px);

                // the icon punch: on the slot's own Icon child, which HUD refresh never rescales
                var it = slot.Find("Icon") as RectTransform;
                if (it != null)
                {
                    icon = it;
                    iconSize = Mathf.Max(Px, Mathf.Max(it.rect.width, it.sizeDelta.x));
                    punching = true;
                }

                BuildSparks();
                Apply(0f);
            }

            static Image Centered(Image img)
            {
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                img.raycastTarget = false;
                return img;
            }

            // ------------------------------------------------------------ ring

            void BakeRing()
            {
                float r0 = Mathf.Max(w, h) * 0.5f / Px + 1f;   // art px, just outside the slot edge
                float r1 = r0 + RingReach / Px;
                int s = 2 * (Mathf.CeilToInt(r1) + 2);          // even, so the centre sits on a texel corner
                float c = s * 0.5f;

                ringTex = new Texture2D[RingSteps];
                ringSprites = new Sprite[RingSteps];
                var px = new Color32[s * s];
                Color32 clear = new Color32(0, 0, 0, 0);
                Color32 trail32 = accent;

                for (int step = 0; step < RingSteps; step++)
                {
                    float k = (step + 1f) / RingSteps;
                    float r = r0 + (r1 - r0) * EaseOut(k);
                    Color32 lead32 = LeadColour(step);
                    bool trail = step < DashFrom;
                    float arc = 2f * Mathf.PI * r / Dashes;
                    float dash = step < DashFrom ? arc + 1f
                               : step == DashFrom ? arc * 0.55f
                               : step == DashFrom + 1 ? Mathf.Max(1f, arc * 0.55f - 2f)
                               : 1f;   // last frame: lone dots

                    for (int i = 0; i < px.Length; i++) px[i] = clear;
                    for (int y = 0; y < s; y++)
                    {
                        float dy = y + 0.5f - c;
                        for (int x = 0; x < s; x++)
                        {
                            float dx = x + 0.5f - c;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            bool onLead = d >= r - 0.5f && d < r + 0.5f;
                            bool onTrail = trail && d >= r - 1.5f && d < r - 0.5f;
                            if (!onLead && !onTrail) continue;
                            if (step >= DashFrom)
                            {
                                float f = Mathf.Atan2(dy, dx) / (2f * Mathf.PI);
                                if (f < 0f) f += 1f;
                                float seg = f * Dashes;
                                float along = (seg - Mathf.Floor(seg)) * arc;
                                if (along >= dash) continue;
                            }
                            px[y * s + x] = onLead ? lead32 : trail32;
                        }
                    }

                    var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp,
                        name = "EvoHudFlareRing" + step
                    };
                    tex.SetPixels32(px);
                    tex.Apply(false, true);
                    ringTex[step] = tex;
                    ringSprites[step] = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                }
            }

            Color LeadColour(int step)
            {
                switch (step)
                {
                    case 0: return UIKit.FlameWhite;
                    case 1: return UIKit.GoldLight;
                    case 2:
                    case 3: return UIKit.HearthGold;
                    case 4: return accentLight;
                    default: return accent;
                }
            }

            // ------------------------------------------------------------ sparks

            void BuildSparks()
            {
                int n = Random.Range(6, 9);
                sparks = new Spark[n];
                for (int i = 0; i < n; i++)
                {
                    float a = (i + Random.Range(0f, 0.7f)) / n * Mathf.PI * 2f;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var img = UIKit.Image(root, "Spark", UIKit.FlameWhite);
                    img.raycastTarget = false;
                    var rt = img.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    sparks[i] = new Spark
                    {
                        Img = img,
                        Pos = new Vector2(dir.x * w * 0.5f, dir.y * h * 0.5f),
                        Vel = dir * Random.Range(80f, 140f) * Px,
                        Life = Random.Range(0.35f, 0.6f),
                        Accent = i % 3 == 2,   // 1 spark in 3 takes the family accent
                        Alive = true
                    };
                }
            }

            void TickSparks(float dt)
            {
                float drag = Mathf.Pow(0.88f, dt * 60f);
                for (int i = 0; i < sparks.Length; i++)
                {
                    var s = sparks[i];
                    if (!s.Alive) continue;
                    s.Age += dt;
                    float lf = s.Age / s.Life;
                    if (lf >= 1f) { s.Alive = false; s.Img.enabled = false; continue; }

                    s.Vel *= drag;
                    s.Vel.y -= 150f * Px * dt;     // gravity (UI y is up)
                    s.Pos += s.Vel * dt;

                    int len = lf < 0.34f ? 3 : lf < 0.67f ? 2 : 1;   // dies by shortening
                    Color col = s.Accent
                        ? (lf < 0.5f ? accentLight : accent)
                        : (lf < 0.25f ? UIKit.FlameWhite : lf < 0.5f ? UIKit.GoldLight : lf < 0.75f ? UIKit.HearthGold : UIKit.GoldDark);

                    var head = new Vector2(Mathf.Round(s.Pos.x / Px) * Px, Mathf.Round(s.Pos.y / Px) * Px);
                    var rt = s.Img.rectTransform;
                    if (Mathf.Abs(s.Vel.x) >= Mathf.Abs(s.Vel.y))
                    {
                        rt.pivot = new Vector2(s.Vel.x >= 0f ? 1f : 0f, 0f);   // trail extends behind the head
                        rt.sizeDelta = new Vector2(len * Px, Px);
                    }
                    else
                    {
                        rt.pivot = new Vector2(0f, s.Vel.y >= 0f ? 1f : 0f);
                        rt.sizeDelta = new Vector2(Px, len * Px);
                    }
                    rt.anchoredPosition = head;
                    s.Img.color = col;
                }
            }

            // ------------------------------------------------------------ frame + punch

            void SetFrame(int step)
            {
                if (step == frameStep) return;
                frameStep = step;
                bool on = step < FrameSteps;
                for (int i = 0; i < 4; i++) edges[i].enabled = on;
                if (!on) return;

                float th = step < 2 ? 2f * Px : Px;
                Color col = step < 2 ? UIKit.FlameWhite : step < 4 ? UIKit.GoldLight : UIKit.HearthGold;
                float hw = w * 0.5f, hh = h * 0.5f;
                Bar(edges[0], 0f, hh + th * 0.5f, w + 2f * th, th, col);    // top
                Bar(edges[1], 0f, -hh - th * 0.5f, w + 2f * th, th, col);   // bottom
                Bar(edges[2], -hw - th * 0.5f, 0f, th, h, col);             // left
                Bar(edges[3], hw + th * 0.5f, 0f, th, h, col);              // right
            }

            static void Bar(Image img, float x, float y, float bw, float bh, Color col)
            {
                var rt = img.rectTransform;
                rt.sizeDelta = new Vector2(bw, bh);
                rt.anchoredPosition = new Vector2(x, y);
                img.color = col;
            }

            void TickPunch()
            {
                if (!punching) return;
                if (icon == null) { punching = false; return; }
                float u = t / PunchSeconds;
                if (u >= 1f) { icon.localScale = Vector3.one; punching = false; return; }
                float k = u < 0.3f ? EaseOut(u / 0.3f) : 1f - EaseInOut((u - 0.3f) / 0.7f);
                // step the size in whole art pixels so the icon's edges stay on the grid
                float target = Mathf.Max(iconSize, Mathf.Round(iconSize * (1f + PunchAmount * k) / Px) * Px);
                float sc = target / iconSize;
                icon.localScale = new Vector3(sc, sc, 1f);
                touchedIcon = true;
            }

            // ------------------------------------------------------------ loop

            void Apply(float dt)
            {
                int step = Mathf.FloorToInt(t * Fps);
                SetFrame(step);

                if (step < RingSteps)
                {
                    if (step != ringStep) { ring.sprite = ringSprites[step]; ringStep = step; }
                }
                else if (ring.enabled) ring.enabled = false;

                TickPunch();
                if (dt > 0f) TickSparks(dt);
            }

            void Update()
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                t += dt;
                Apply(dt);
                if (t >= Duration) Destroy(gameObject);
            }

            void OnDestroy()
            {
                if (touchedIcon && icon != null) icon.localScale = Vector3.one;
                if (ringSprites != null)
                    for (int i = 0; i < ringSprites.Length; i++) if (ringSprites[i] != null) Destroy(ringSprites[i]);
                if (ringTex != null)
                    for (int i = 0; i < ringTex.Length; i++) if (ringTex[i] != null) Destroy(ringTex[i]);
            }
        }
    }
}
