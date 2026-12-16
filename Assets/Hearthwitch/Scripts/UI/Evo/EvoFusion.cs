using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Evolution reveal, Mid layer: the WEAPON and PASSIVE plates slide in, wind up, spiral into the core with
    /// afterimages and a rising tremor, then crack into molten pixels that are sucked into the centre.
    /// State is a pure function of c.T (plus a frame counter for the tremor), so skipping is a jump.
    /// </summary>
    public sealed class EvoFusion : EvoLayer
    {
        const float Size = 200f, SlideSeconds = 0.35f, WindSeconds = 0.12f, Offset = 250f;
        const float GhostLag = 0.05f;
        const int GhostCount = 3, PixelsPerPlate = 20;

        sealed class Plate
        {
            public RectTransform Wrap;
            public CanvasGroup Group;
            public Image Frame;
            public Text Label;
            public Image[] Ghosts;
            public float Side;
            public bool Landed;
        }

        readonly List<Plate> plates = new List<Plate>(2);
        Text plus;
        Image[] pixels;
        Vector2[] pixelStart;
        Vector2[] pixelDir;
        Color[] pixelColor;
        int pixelCount;
        bool hidden, solo;
        int frame;

        static readonly float[] GhostAlpha = { 0.42f, 0.26f, 0.14f };

        public override void Build(EvoContext c)
        {
            solo = c.Passive == null;
            var tints = new[] { UIKit.GoldLight, UIKit.TealLight };

            // ghosts first, so they sit under the plates
            var ghostSets = new Image[2][];
            string[] ids = { c.From != null ? c.From.id : null, solo ? null : c.Passive.id };
            for (int p = 0; p < (solo ? 1 : 2); p++)
            {
                var sp = ItemIcons.Big(ids[p]);
                ghostSets[p] = new Image[GhostCount];
                if (sp == null) continue;
                for (int k = 0; k < GhostCount; k++)
                {
                    var g = EvoContext.NewImage(c.Mid, "Ghost", sp, UIKit.WithAlpha(tints[p], GhostAlpha[k]));
                    UIKit.Place(g.rectTransform, 0f, 0f, sp.rect.width * 8f, sp.rect.height * 8f);
                    g.gameObject.SetActive(false);
                    ghostSets[p][k] = g;
                }
            }

            for (int p = 0; p < (solo ? 1 : 2); p++)
            {
                var pl = new Plate { Side = p == 0 ? -1f : 1f, Ghosts = ghostSets[p] };
                var wrapImg = EvoContext.NewImage(c.Mid, p == 0 ? "WeaponPlate" : "PassivePlate", null, Color.clear);
                pl.Wrap = wrapImg.rectTransform;
                UIKit.Place(pl.Wrap, 0f, 0f, Size, Size);
                pl.Group = wrapImg.gameObject.AddComponent<CanvasGroup>();
                pl.Group.interactable = false;
                pl.Group.blocksRaycasts = false;

                pl.Frame = UIKit.FramedImage(pl.Wrap, "Frame", p == 0 ? UIKit.Frame.SlotGold : UIKit.Frame.SlotTeal);
                pl.Frame.raycastTarget = false;
                UIKit.Stretch(pl.Frame.rectTransform);
                var icon = UIKit.ItemIcon(pl.Frame.transform, ids[p], p == 0 && c.From != null ? c.From.shortName : (!solo ? c.Passive.shortName : ""), p == 0 ? UIKit.Gold : UIKit.TealLight, 8f);
                icon.raycastTarget = false;

                pl.Label = UIKit.Text(pl.Wrap, p == 0 ? "WEAPON" : "PASSIVE", 36, p == 0 ? UIKit.GoldLight : UIKit.TealLight);
                UIKit.InkOutline(pl.Label, 1f);
                pl.Label.raycastTarget = false;
                UIKit.Place(pl.Label.rectTransform, Size * 0.5f, Size + 44f, 320f, 56f);

                pl.Wrap.gameObject.SetActive(false);
                plates.Add(pl);
            }

            plus = UIKit.Text(c.Mid, "+", 64, UIKit.GoldLight, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.InkOutline(plus, 1f);
            plus.raycastTarget = false;
            UIKit.Place(plus.rectTransform, EvoContext.Center.x, EvoContext.Center.y, 120f, 120f);
            plus.gameObject.SetActive(false);

            BuildPixels(c, ids);
        }

        void BuildPixels(EvoContext c, string[] ids)
        {
            int perPlate = solo ? PixelsPerPlate * 2 : PixelsPerPlate;
            pixelCount = perPlate * plates.Count;
            pixels = new Image[pixelCount];
            pixelStart = new Vector2[pixelCount];
            pixelDir = new Vector2[pixelCount];
            pixelColor = new Color[pixelCount];

            int n = 0;
            for (int p = 0; p < plates.Count; p++)
            {
                var centre = PlatePos(plates[p].Side, EvoBeat.HitStop);
                var offs = new List<Vector2>(256);
                var cols = new List<Color>(256);
                SampleIcon(ItemIcons.Big(ids[p]), offs, cols);
                bool fallback = offs.Count == 0;
                for (int i = 0; i < perPlate; i++, n++)
                {
                    Vector2 off;
                    Color col;
                    if (!fallback)
                    {
                        int idx = (int)((i + 0.37f) * offs.Count / perPlate) % offs.Count;
                        off = offs[idx];
                        col = cols[idx];
                    }
                    else
                    {
                        // no readable icon: a ramp of the plate's own colours scattered over the plate
                        off = new Vector2(Random.Range(-64f, 64f), Random.Range(-64f, 64f));
                        col = Color.Lerp(p == 0 ? UIKit.HearthGold : UIKit.WitchTeal, p == 0 ? UIKit.GoldLight : UIKit.TealLight, (i % 4) / 3f);
                    }
                    var img = EvoContext.NewImage(c.Mid, "Pixel", null, col);
                    UIKit.Place(img.rectTransform, 0f, 0f, 8f, 8f);
                    img.gameObject.SetActive(false);
                    pixels[n] = img;
                    pixelStart[n] = centre + off;
                    var d = pixelStart[n] - EvoContext.Center;
                    pixelDir[n] = d.sqrMagnitude < 1f ? Vector2.up : d.normalized;
                    pixelColor[n] = col;
                }
            }
        }

        /// <summary>Opaque pixels of an icon as offsets from the icon centre (reference units, y down) and colours.
        /// Reads a copy; never writes the shared texture. An unreadable texture yields nothing (the caller falls back).</summary>
        static void SampleIcon(Sprite sp, List<Vector2> offs, List<Color> cols)
        {
            if (sp == null) return;
            var tex = sp.texture;
            if (tex == null || !tex.isReadable) return;
            try
            {
                var px = tex.GetPixels32();
                var r = sp.rect;
                int rx = (int)r.x, ry = (int)r.y, w = (int)r.width, h = (int)r.height;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var col = px[(ry + y) * tex.width + rx + x];
                        if (col.a < 128) continue;
                        offs.Add(new Vector2((x + 0.5f - w * 0.5f) * 8f, -(y + 0.5f - h * 0.5f) * 8f));
                        cols.Add(col);
                    }
            }
            catch (System.Exception)
            {
                offs.Clear();
                cols.Clear();
            }
        }

        /// <summary>Where a plate is at time t: sliding in, winding up, then spiralling into the centre.</summary>
        static Vector2 PlatePos(float side, float t)
        {
            t = Mathf.Max(t, EvoBeat.Present);
            float target = EvoContext.Center.x + side * Offset;
            if (t < EvoBeat.Charge)
            {
                float k = EvoContext.EaseOut((t - EvoBeat.Present) / SlideSeconds);
                float from = side < 0f ? -200f : 1280f;
                return new Vector2(Mathf.Lerp(from, target, k), EvoContext.Center.y);
            }
            float tc = t - EvoBeat.Charge;
            float wind = EvoContext.EaseOut(tc / WindSeconds);
            float u = Mathf.Clamp01((tc - WindSeconds) / (EvoBeat.HitStop - EvoBeat.Charge - WindSeconds));
            float r = Mathf.Lerp(Offset + 40f * wind, 30f, u);
            float a0 = side < 0f ? Mathf.PI : 0f;
            float ang = a0 + 1.25f * Mathf.PI * 2f * EvoContext.EaseIn(u);
            return new Vector2(EvoContext.Center.x + r * Mathf.Cos(ang), EvoContext.Center.y + r * Mathf.Sin(ang));
        }

        static void SetPos(RectTransform rt, Vector2 p)
        {
            rt.anchoredPosition = new Vector2(EvoContext.Snap(p.x), -EvoContext.Snap(p.y));
        }

        static void On(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        public override void Tick(EvoContext c)
        {
            if (c.Skipped || c.T >= EvoBeat.Impact)
            {
                HideAll();
                return;
            }
            float t = c.T;
            bool charging = t >= EvoBeat.Charge;
            bool broken = t >= EvoBeat.HitStop;

            // labels and the plus fade out early in Charge
            float labelA = 1f - Mathf.Clamp01((t - EvoBeat.Charge) / 0.15f);

            for (int i = 0; i < plates.Count; i++)
            {
                var pl = plates[i];
                bool show = t >= EvoBeat.Present;
                bool plateOn = show && (!broken || (c.ReduceFlashing && t < EvoBeat.Impact));
                On(pl.Wrap.gameObject, plateOn);
                if (plateOn)
                {
                    SetPos(pl.Wrap, PlatePos(pl.Side, t));
                    pl.Group.alpha = broken ? 1f - c.Phase(EvoBeat.HitStop, EvoBeat.Impact) : 1f;
                    float la = labelA * Mathf.Clamp01((t - EvoBeat.Present) / 0.15f);
                    pl.Label.color = UIKit.WithAlpha(pl.Label.color, la);
                    On(pl.Label.gameObject, la > 0.01f);
                    if (!pl.Landed && t >= EvoBeat.Present + SlideSeconds)
                    {
                        pl.Landed = true;
                        if (!c.Skipped && t < EvoBeat.Charge) UIKit.Punch(pl.Frame, 0.08f, 0.2f);
                    }
                }

                // afterimages: the same path, a little earlier in time
                if (pl.Ghosts != null)
                    for (int k = 0; k < GhostCount; k++)
                    {
                        var g = pl.Ghosts[k];
                        if (g == null) continue;
                        bool gOn = charging && !broken && t >= EvoBeat.Charge + GhostLag * (k + 1);
                        On(g.gameObject, gOn);
                        if (gOn) SetPos(g.rectTransform, PlatePos(pl.Side, t - GhostLag * (k + 1)));
                    }
            }

            if (plus != null)
            {
                float pa = Mathf.Clamp01((t - EvoBeat.Present - 0.2f) / 0.15f) * labelA;
                bool pOn = !solo && pa > 0.01f;
                On(plus.gameObject, pOn);
                if (pOn) plus.color = UIKit.WithAlpha(plus.color, pa);
            }

            // the tremor builds across Charge (every third frame, never under reduced flashing)
            frame++;
            if (charging && !broken && !c.ReduceFlashing && frame % 3 == 0)
            {
                float amount = 8f * c.Phase(EvoBeat.Charge, EvoBeat.HitStop);
                if (amount > 0.5f) c.Shake(amount, 0.1f);
            }

            // molten pixels sucked into the core
            bool pixelsOn = broken && !c.ReduceFlashing;
            float p = c.Phase(EvoBeat.HitStop, EvoBeat.Impact);
            float pe = EvoContext.EaseIn(p);
            float burst = Mathf.Sin(p * Mathf.PI) * 28f;
            float white = Mathf.Floor(Mathf.Clamp01(p * 1.2f) * 3f) / 3f;
            for (int i = 0; i < pixelCount; i++)
            {
                var img = pixels[i];
                bool on = pixelsOn && p < 1f;
                On(img.gameObject, on);
                if (!on) continue;
                SetPos(img.rectTransform, Vector2.Lerp(pixelStart[i], EvoContext.Center, pe) + pixelDir[i] * burst);
                img.color = Color.Lerp(pixelColor[i], UIKit.FlameWhite, white);
                float s = p > 0.85f ? 4f : 8f;
                if (img.rectTransform.sizeDelta.x != s) img.rectTransform.sizeDelta = new Vector2(s, s);
            }
            hidden = false;
        }

        void HideAll()
        {
            if (hidden) return;
            hidden = true;
            for (int i = 0; i < plates.Count; i++)
            {
                On(plates[i].Wrap.gameObject, false);
                if (plates[i].Ghosts != null)
                    for (int k = 0; k < plates[i].Ghosts.Length; k++)
                        if (plates[i].Ghosts[k] != null) On(plates[i].Ghosts[k].gameObject, false);
            }
            if (plus != null) On(plus.gameObject, false);
            for (int i = 0; i < pixelCount; i++) On(pixels[i].gameObject, false);
        }

        public override void SkipToSettle(EvoContext c) { HideAll(); }
    }
}
