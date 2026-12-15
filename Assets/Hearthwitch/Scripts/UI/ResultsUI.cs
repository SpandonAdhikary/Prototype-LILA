using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Results over an opaque ink backdrop: a "Victory" plaque lit by a breathing gold glow (or a quieter "Defeat" in
    /// the Blight's violet, never red), the infected villagers rescued as the hero number, stat rows with dotted
    /// leaders revealed one by one, "Brought home" chips counting up, then Village and Retry. Tapping the backdrop
    /// before the counts land finishes them at once. Everything moves on unscaled time (the game is stopped).
    /// </summary>
    public class ResultsUI : MonoBehaviour, IPointerClickHandler
    {
        const float RowsAt = 0.30f, RowStagger = 0.08f;   // stat rows
        const float CountsAt = 0.85f;                      // counts start once the rows are in
        const float ChipStagger = 0.12f, ChipSeconds = 0.7f, HeroSeconds = 0.95f;
        const float ButtonsAt = 1.0f;

        readonly List<Text> countTexts = new List<Text>(4);
        readonly List<int> countTargets = new List<int>(4);
        readonly List<Reveal> reveals = new List<Reveal>(16);
        float countsEndAt;
        bool skipped;

        public static ResultsUI Show(RectTransform column, RunResult r, Action village, Action retry)
        {
            // nearly opaque ink plus the vignette: nothing of the HUD reads through
            var dim = UIKit.Veil(column, "Results", 0.97f);
            dim.transform.SetAsLastSibling();
            dim.gameObject.AddComponent<Appear>().Seconds = 0.35f;
            UIKit.Vignette(dim.transform, 1f);
            var ui = dim.gameObject.AddComponent<ResultsUI>();
            Transform root = dim.transform;

            // ---- title: a plaque lit from behind (gold, breathing) or a dim violet for a loss
            bool won = r.victory;
            var titleGlow = UIKit.Glow(root, won ? UIKit.WithAlpha(UIKit.HearthGold, 0.35f) : UIKit.WithAlpha(UIKit.BlightViolet, 0.3f), 540, 250, won ? 520f : 440f);
            var titleBreath = titleGlow.gameObject.AddComponent<Breathe>();
            titleBreath.Min = won ? 0.55f : 0.75f;
            titleBreath.Period = won ? 2.4f : 4.8f;
            var title = UIKit.Header(root, won ? "Victory" : "Defeat", 540, won ? 250 : 252, won ? 100 : 80);
            if (!won) title.color = UIKit.Warning;
            ui.Track(UIKit.RevealIn(title.transform.parent, 0.05f));

            // two short lines, broken by hand so neither ends on one lonely word
            var sub = UIKit.Text(root, won ? "The Blightbloom Stag falls.\nBriar Meadow is safe." : "The Blight overwhelmed you.", 45, UIKit.Muted);
            UIKit.Place(sub.rectTransform, 540, 372, 960, 120);
            ui.Track(UIKit.RevealIn(sub, 0.12f));

            // ---- hero number: infected villagers rescued, under a glow
            var heroGlow = UIKit.Glow(root, UIKit.WithAlpha(UIKit.HearthGold, won ? 0.3f : 0.18f), 540, 548, 400);
            var heroBreath = heroGlow.gameObject.AddComponent<Breathe>();
            heroBreath.Min = 0.6f;
            heroBreath.Period = won ? 2.4f : 4.8f;
            var hero = UIKit.NewRect("Hero", root);
            UIKit.Stretch(hero);
            var heroText = UIKit.Text(hero, r.infectedRescued.ToString(), 120, UIKit.HearthGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            heroText.horizontalOverflow = HorizontalWrapMode.Overflow;
            float numW = Snap(heroText.preferredWidth + UIKit.Px * 2);
            const float iconW = 7f * 12f, iconGap = 28f;              // the villager icon is 7 px at 12 units per pixel
            float left = Snap(540f - (iconW + iconGap + numW) / 2f);
            UIKit.IconImage(hero, UIKit.Icon.Villager, left + iconW / 2f, 540, 12f);
            UIKit.Place(heroText.rectTransform, left + iconW + iconGap + (numW + 40f) / 2f, 540, numW + 40f, 140);
            var heroLabel = UIKit.Text(hero, "Infected villagers rescued", 45, UIKit.Muted);
            UIKit.Place(heroLabel.rectTransform, 540, 652, 960, 60);
            ui.Track(UIKit.RevealIn(hero, 0.2f));
            ui.Count(heroText, r.infectedRescued, CountsAt, HeroSeconds);

            // ---- stat rows on a forged sheet, leaders between label and value, one by one
            var sheet = UIKit.OrnateSheet(root, "Stats", 540, 920, 920, 360); // y 740..1100
            ui.Track(UIKit.RevealIn(sheet, 0.24f));
            ui.StatRow(root, 0, "Time survived", UIKit.Clock(r.seconds));
            ui.StatRow(root, 1, "Infected cured", r.kills.ToString());
            ui.StatRow(root, 2, "Level reached", r.level.ToString());
            ui.StatRow(root, 3, "Level at boss", r.levelAtBoss > 0 ? $"{r.levelAtBoss} ({r.xpAtBoss} XP)" : "-");

            // ---- brought home: ingredient chips counting up in turn
            var rule = UIKit.Divider(root, 540, 1148, 760);
            ui.Track(UIKit.RevealIn(rule, RowsAt + 4 * RowStagger));
            var gained = UIKit.Text(root, "Brought home", 50, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(gained.rectTransform, 540, 1200, 900, 64);
            ui.Track(UIKit.RevealIn(gained, RowsAt + 4 * RowStagger));
            ui.Chip(root, 0, UIKit.Icon.Herb, r.herbs);
            ui.Chip(root, 1, UIKit.Icon.Mushroom, r.mushrooms);
            ui.Chip(root, 2, UIKit.Icon.Crystal, r.crystals);

            // ---- the way out, revealed last
            var villageBtn = UIKit.Button(root, "Village", UIKit.Primary, () => village(), 60);
            UIKit.Place((RectTransform)villageBtn.transform, 540, 1496, 620, 152);
            ui.Track(UIKit.RevealIn(villageBtn, ButtonsAt));
            var retryBtn = UIKit.Button(root, "Retry", UIKit.Secondary, () => retry(), 50);
            UIKit.Place((RectTransform)retryBtn.transform, 540, 1672, 460, 120);
            ui.Track(UIKit.RevealIn(retryBtn, ButtonsAt + RowStagger));

            ui.countsEndAt = Time.unscaledTime + Mathf.Max(CountsAt + HeroSeconds, CountsAt + 2 * ChipStagger + ChipSeconds);
            return ui;
        }

        static float Snap(float v) => Mathf.Round(v / UIKit.Px) * UIKit.Px;

        void Track(Reveal rv) { if (rv != null) reveals.Add(rv); }

        void Count(Text t, int target, float delay, float seconds)
        {
            UIKit.CountTo(t, target, delay, seconds);
            countTexts.Add(t);
            countTargets.Add(target);
        }

        /// <summary>A stat row inside the sheet: muted label left, value right, a dotted gold leader between.</summary>
        void StatRow(Transform parent, int index, string label, string value)
        {
            const float rowW = 800f, rowH = 72f;
            var row = UIKit.NewRect("Row", parent);
            UIKit.Place(row, 540, 812 + index * rowH, rowW, rowH);
            Track(UIKit.RevealIn(row, RowsAt + index * RowStagger));

            var l = UIKit.Text(row, label, 45, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(l.rectTransform, rowW / 4f, rowH / 2f, rowW / 2f, rowH);
            var v = UIKit.Text(row, value, 50, UIKit.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            v.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Place(v.rectTransform, rowW * 3f / 4f, rowH / 2f, rowW / 2f, rowH);

            // the leader: one tiled image of 1-pixel dots every 4 pixels, ending on a dot at both sides
            float start = Snap(Mathf.Min(l.preferredWidth, rowW / 2f) + 20f);
            float end = rowW - v.preferredWidth - 20f;
            int dots = Mathf.FloorToInt((end - start + 12f) / 16f);
            if (dots < 2) return;
            float w = dots * 16f - 12f;
            var lead = UIKit.Image(row, "Leader", UIKit.WithAlpha(UIKit.GoldDark, 0.8f), LeaderSprite());
            lead.type = Image.Type.Tiled;
            UIKit.Place(lead.rectTransform, start + w / 2f, rowH / 2f + 12f, w, UIKit.Px);
        }

        /// <summary>A "Brought home" chip: an ingredient icon and its count on a dark slot plate, counting up in turn.</summary>
        void Chip(Transform parent, int index, UIKit.Icon icon, int count)
        {
            const float w = 256f, h = 112f, gap = 24f;
            var chip = UIKit.FramedImage(parent, "Chip_" + icon, UIKit.Frame.Slot);
            UIKit.Place(chip.rectTransform, 540f + (index - 1) * (w + gap), 1296, w, h);
            Track(UIKit.RevealIn(chip, RowsAt + 4 * RowStagger + 0.06f + index * 0.06f));

            bool none = count <= 0;
            var img = UIKit.IconImage(chip.transform, icon, 64, h / 2f, 6f);
            if (none) img.color = new Color(1f, 1f, 1f, 0.5f);
            var t = UIKit.Text(chip.transform, "0", 60, none ? UIKit.Muted : UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Place(t.rectTransform, 172, h / 2f, 136, 72);
            Count(t, Mathf.Max(0, count), CountsAt + index * ChipStagger, ChipSeconds);
        }

        static Sprite leader;

        /// <summary>A 4 x 1 pixel tile: one lit dot, three clear (tinted by the image colour).</summary>
        static Sprite LeaderSprite()
        {
            if (leader != null) return leader;
            var tex = new Texture2D(4, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Leader" };
            var clear = new Color32(0, 0, 0, 0);
            tex.SetPixels32(new[] { new Color32(255, 255, 255, 255), clear, clear, clear });
            tex.Apply(false, true);
            leader = Sprite.Create(tex, new Rect(0, 0, 4, 1), new Vector2(0.5f, 0.5f), 100f / UIKit.Px, 0, SpriteMeshType.FullRect);
            leader.name = "Leader";
            return leader;
        }

        /// <summary>A tap on the backdrop (not a button) before the counts land finishes every reveal and count at once.</summary>
        public void OnPointerClick(PointerEventData e)
        {
            if (skipped || Time.unscaledTime >= countsEndAt) return;
            skipped = true;
            for (int i = 0; i < reveals.Count; i++)
            {
                var rv = reveals[i];
                if (rv == null || rv.Done) continue;
                rv.Delay = 0f;
                rv.Seconds = 0.01f;
            }
            for (int i = 0; i < countTexts.Count; i++)
            {
                var t = countTexts[i];
                if (t == null) continue;
                string final = countTargets[i].ToString();
                if (t.text != final) UIKit.CountTo(t, countTargets[i], 0f, 0.12f);
            }
        }
    }
}
