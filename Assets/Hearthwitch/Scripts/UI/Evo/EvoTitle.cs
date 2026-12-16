using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Evolution reveal, Text layer: the "Evolution" plaque dropping in, the evolved weapon's name stamped in letter by letter
    /// (one Text per letter, each laid out by an invisible rich-text prefix so the advances are the font's own), the recipe,
    /// a divider and the description, the shimmer sweep across the name, and the breathing "Tap to continue".
    /// Only transforms, CanvasGroup alphas and one-shot activations change after Build, so the outlined text never re-meshes.
    /// </summary>
    public sealed class EvoTitle : EvoLayer
    {
        const float LetterStep = 0.01f, LetterDrop = 12f, LetterFall = 0.08f;
        const float NameY = 1196f, NameH = 112f;
        const int Rows = 4;
        const float RowH = 28f, RowSkew = 16f;
        const float SweepEvery = 3f, SweepLen = 0.7f, SweepDelay = 0.3f;
        const float FadeLen = 0.15f, FadeRise = 8f;

        static readonly Color NameColor = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        static readonly Color RecipeColor = new Color32(0xE8, 0xD8, 0xB0, 0xFF);

        sealed class Fade
        {
            public RectTransform Rt;
            public CanvasGroup Group;
            public float X, Y, Start;

            public void Apply(float t)
            {
                float p = Mathf.Clamp01((t - Start) / FadeLen);
                Group.alpha = p;
                Rt.anchoredPosition = new Vector2(X, -(Y + EvoContext.Snap(FadeRise * (1f - p))));
            }
        }

        RectTransform headPlate;
        RectTransform nameWrap;
        float nameW, bandW, lastLand, letterStep;
        int n;
        GameObject[] letterGos;
        RectTransform[] letterRts;
        bool[] lit;
        RectTransform[] maskRts, maskTexts;
        bool sweeping, punched, hintOn;
        float skipT = -1f;
        Fade recipe, divider, desc;
        GameObject hint;

        public override void Build(EvoContext c)
        {
            // ---- header plaque with star ornaments
            var head = UIKit.Header(c.Text, "Evolution", 540f, 360f, 60);
            headPlate = (RectTransform)head.transform.parent;
            var starTex = EvoContext.NewTexture(11, 11, "EvoStar");
            var px = new Color32[11 * 11];
            Color32 gl = UIKit.GoldLight, fw = UIKit.FlameWhite;
            for (int y = 0; y < 11; y++)
                for (int x = 0; x < 11; x++)
                {
                    int dx = Mathf.Abs(x - 5), dy = Mathf.Abs(y - 5);
                    bool arm = dx == 0 || dy == 0;
                    if (!arm && dx + dy > 2) continue;
                    px[y * 11 + x] = dx + dy <= 1 ? fw : gl;
                }
            starTex.SetPixels32(px);
            starTex.Apply(false, false);
            var starSprite = c.Own(EvoContext.NewSprite(starTex));
            c.Own(starTex);
            float hw = headPlate.sizeDelta.x;
            for (int side = -1; side <= 1; side += 2)
            {
                var star = EvoContext.NewImage(headPlate, "Star", starSprite, Color.white);
                var srt = star.rectTransform;
                srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(44f, 44f);
                srt.anchoredPosition = new Vector2(side * (hw / 2f + 44f), 0f);
            }

            // ---- the name: one Text per letter on a wrapper (the wrapper takes the single punch)
            string nm = c.Evolved != null && c.Evolved.displayName != null ? c.Evolved.displayName : "";
            n = nm.Length;
            var meas = UIKit.Text(c.Text, nm, 80, NameColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            meas.horizontalOverflow = HorizontalWrapMode.Overflow;
            float pw = Mathf.Max(40f, meas.preferredWidth);
            Object.Destroy(meas.gameObject);
            nameW = Mathf.Ceil(pw / UIKit.Px) * UIKit.Px + 8f;
            nameWrap = UIKit.NewRect("Name", c.Text);
            EvoContext.At(nameWrap, new Vector2(540f - pw / 2f + nameW / 2f, NameY), nameW, NameH);

            letterGos = new GameObject[n];
            letterRts = new RectTransform[n];
            lit = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (nm[i] == ' ') continue;
                string s = i > 0 ? "<color=#00000000>" + nm.Substring(0, i) + "</color>" + nm[i] : nm[i].ToString();
                var t = UIKit.Text(nameWrap, s, 80, NameColor, TextAnchor.MiddleLeft, FontStyle.Bold);
                t.supportRichText = true;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                UIKit.InkOutline(t, 1f);
                UIKit.Place(t.rectTransform, nameW / 2f, NameH / 2f, nameW, NameH);
                letterRts[i] = t.rectTransform;
                letterGos[i] = t.gameObject;
                t.gameObject.SetActive(false);
            }
            letterStep = LetterStep;
            lastLand = EvoBeat.Name + Mathf.Max(0, n - 1) * letterStep + LetterFall;

            // ---- the shimmer: a diagonal (stair-stepped) band of rows, each a RectMask2D window over a flame-white copy of the name
            bandW = Mathf.Max(120f, Mathf.Ceil(3f * pw / Mathf.Max(1, n) / UIKit.Px) * UIKit.Px);
            maskRts = new RectTransform[Rows];
            maskTexts = new RectTransform[Rows];
            for (int r = 0; r < Rows; r++)
            {
                var m = UIKit.NewRect("ShimmerRow", nameWrap);
                UIKit.Place(m, 0f, r * RowH + RowH / 2f, bandW, RowH);
                m.gameObject.AddComponent<RectMask2D>();
                var t = UIKit.Text(m, nm, 80, UIKit.FlameWhite, TextAnchor.MiddleLeft, FontStyle.Bold);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                UIKit.Place(t.rectTransform, nameW / 2f, NameH / 2f - r * RowH, nameW, NameH);
                maskRts[r] = m;
                maskTexts[r] = t.rectTransform;
                m.gameObject.SetActive(false);
            }

            // ---- recipe, divider, description (each fades and rises in)
            // the weapon in gold, the passive in teal: the same colours as their plates and sigil medallions
            string rec = c.From != null ? "<color=#FFC857>" + c.From.displayName + "</color>" : "";
            if (c.Passive != null) rec += " + <color=#5FE0C0>" + c.Passive.displayName + "</color>";
            var rt = UIKit.Text(c.Text, rec, 44, RecipeColor);
            rt.supportRichText = true;
            UIKit.InkOutline(rt);
            UIKit.Place(rt.rectTransform, 540f, 1284f, 1000f, 60f);
            recipe = MakeFade(rt.rectTransform, 540f, 1284f, lastLand + 0.1f);

            var div = UIKit.Divider(c.Text, 540f, 1360f, 480f);
            divider = MakeFade(div, 540f, 1360f, lastLand + 0.2f);

            string what = "";
            if (c.Evolved != null && c.Evolved.levels != null && c.Evolved.levels.Length > 0 && c.Evolved.levels[0].cardText != null)
                what = c.Evolved.levels[0].cardText;
            if (what.StartsWith("Evolved: ")) what = what.Substring(9);
            if (what.Length > 0) what = char.ToUpper(what[0]) + what.Substring(1);
            var dt = UIKit.Text(c.Text, what, 44, UIKit.FlameWhite);
            dt.horizontalOverflow = HorizontalWrapMode.Wrap;
            dt.verticalOverflow = VerticalWrapMode.Truncate;
            UIKit.InkOutline(dt);
            UIKit.Place(dt.rectTransform, 540f, 1456f, 880f, 120f);
            desc = MakeFade(dt.rectTransform, 540f, 1456f, lastLand + 0.3f);

            // ---- hint (shown at Settle, breathing)
            var h = UIKit.Text(c.Text, "Tap to continue", 40, UIKit.WithAlpha(UIKit.FlameWhite, 0.9f));
            UIKit.InkOutline(h);
            UIKit.Place(h.rectTransform, 540f, 1760f, 800f, 56f);
            h.gameObject.SetActive(false);
            h.gameObject.AddComponent<Breathe>();
            hint = h.gameObject;

            Tick(c);
        }

        static Fade MakeFade(RectTransform rt, float x, float y, float start)
        {
            var g = rt.gameObject.GetComponent<CanvasGroup>();
            if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            g.interactable = false;
            var f = new Fade { Rt = rt, Group = g, X = x, Y = y, Start = start };
            f.Apply(-10f);
            return f;
        }

        public override void Tick(EvoContext c)
        {
            if (headPlate == null) return;
            float t = c.Skipped ? 100f : c.T;

            // header: snaps down from above, ease-out-back, 0.25 s
            float hp = Mathf.Clamp01(t / 0.25f);
            headPlate.anchoredPosition = new Vector2(540f, -EvoContext.Snap(360f - 300f * (1f - EvoContext.EaseOutBack(hp))));

            // name: letters stamp in 0.03 s apart, each dropping 12 units onto its baseline
            for (int i = 0; i < n; i++)
            {
                if (letterGos[i] == null) continue;
                float age = t - (EvoBeat.Name + i * letterStep);
                if (age < 0f) continue;
                if (!lit[i]) { lit[i] = true; letterGos[i].SetActive(true); }
                float off = EvoContext.Snap(LetterDrop * (1f - Mathf.Clamp01(age / LetterFall)));
                letterRts[i].anchoredPosition = new Vector2(nameW / 2f, -(NameH / 2f + off));
            }
            if (!punched && t >= lastLand)
            {
                punched = true;
                if (!c.Skipped) UIKit.Punch(nameWrap, 0.1f, 0.3f);
            }

            recipe.Apply(t);
            divider.Apply(t);
            desc.Apply(t);

            if (!hintOn && t >= EvoBeat.Settle + EvoBeat.CloseGuard) { hintOn = true; hint.SetActive(true); } // only once a tap closes

            // shimmer: a diagonal band crosses the name every 3 s once settled
            float start = c.Skipped && skipT >= 0f ? skipT : EvoBeat.Settle;
            float k = c.T - start - SweepDelay;
            bool on = false;
            float e = 0f;
            if (k >= 0f)
            {
                k %= SweepEvery;
                on = k < SweepLen;
                if (on) e = EvoContext.EaseInOut(k / SweepLen);
            }
            if (on != sweeping)
            {
                sweeping = on;
                for (int r = 0; r < Rows; r++) maskRts[r].gameObject.SetActive(on);
            }
            if (on)
            {
                float x0 = -bandW / 2f - (Rows - 1) * RowSkew, x1 = nameW + bandW / 2f;
                float bx = EvoContext.Snap(Mathf.Lerp(x0, x1, e));
                for (int r = 0; r < Rows; r++)
                {
                    float cx = bx + (Rows - 1 - r) * RowSkew;
                    maskRts[r].anchoredPosition = new Vector2(cx, -(r * RowH + RowH / 2f));
                    maskTexts[r].anchoredPosition = new Vector2(nameW / 2f - (cx - bandW / 2f), -(NameH / 2f - r * RowH));
                }
            }
        }

        public override void SkipToSettle(EvoContext c)
        {
            if (skipT < 0f) skipT = c.T;
            punched = true;
            nameWrap.localScale = Vector3.one;
            Tick(c);
        }
    }
}
