using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Pause overlay: a tall forged sheet with the "Paused" plaque, a run stats strip (time, cured, level), the current
    /// build (weapons in gold slots, passives in teal, level pips), then Resume and Quit run. Quit asks first, in a
    /// violet-framed sheet that lists the loot the run would lose. The stats, build and loot are rebuilt each time
    /// they open, so they are always current. All motion is on unscaled time (the game is paused).
    /// </summary>
    public class PauseUI : MonoBehaviour
    {
        // layout, in reference units (origin top-left of the 1080 x 1920 column), on whole UIKit.Px
        const float SheetY = 940f, SheetW = 960f, SheetH = 1280f;   // the sheet spans y 300..1580
        const float SheetTop = SheetY - SheetH / 2f;
        const float RowW = 848f;                                    // inside the forged border
        const float StripY = 472f, StripH = 176f;
        const float BuildCapY = 608f;
        const float WeaponRowY = 760f, PassiveRowY = 992f, RowH = 220f;
        const float SlotMax = 128f, SlotGap = 16f;
        const float Stagger = 0.05f;

        GameObject root, confirm;
        RectTransform content, loot;

        struct Item
        {
            public string id, shortName;
            public Color color;
            public int level, maxLevel;
        }

        readonly List<Item> items = new List<Item>(8);

        public static PauseUI Create(RectTransform column, Action resume, Action quit)
        {
            var ui = column.gameObject.AddComponent<PauseUI>();
            var veil = UIKit.Veil(column, "Pause", 0.85f);
            ui.root = veil.gameObject;
            veil.gameObject.AddComponent<Appear>();
            UIKit.Vignette(veil.transform, 0.9f);
            UIKit.OrnateSheet(veil.transform, "Sheet", 540, SheetY, SheetW, SheetH);

            // stats and build: rebuilt in Show(), drawn between the sheet and the header
            ui.content = UIKit.NewRect("Content", veil.transform);
            UIKit.Stretch(ui.content);

            var title = UIKit.Header(veil.transform, "Paused", 540, SheetTop, 80);
            UIKit.RevealIn(title.transform.parent, 0f);

            var rule = UIKit.Divider(veil.transform, 540, 1152, 760);
            UIKit.RevealIn(rule, Stagger * 5);
            var resumeBtn = UIKit.Button(veil.transform, "Resume", UIKit.Primary, () => resume(), 60);
            UIKit.Place((RectTransform)resumeBtn.transform, 540, 1272, 600, 152);
            UIKit.RevealIn(resumeBtn, Stagger * 6);
            var quitBtn = UIKit.Button(veil.transform, "Quit run", UIKit.Secondary, () => ui.OpenConfirm(), 50);
            UIKit.Place((RectTransform)quitBtn.transform, 540, 1432, 480, 120);
            UIKit.RevealIn(quitBtn, Stagger * 7);

            // the confirmation: what quitting costs, as icon chips
            var box = UIKit.Veil(veil.transform, "Confirm", 0.9f);
            ui.confirm = box.gameObject;
            box.gameObject.AddComponent<Appear>();
            UIKit.Vignette(box.transform, 0.9f);
            UIKit.OrnateSheet(box.transform, "Sheet", 540, 920, 900, 800, UIKit.Frame.OrnateDanger); // y 520..1320
            ui.loot = UIKit.NewRect("Loot", box.transform);
            UIKit.Stretch(ui.loot);
            UIKit.Header(box.transform, "Quit this run?", 540, 520, 60);
            var lost = UIKit.Text(box.transform, "Quit now and everything this run carried is lost:", 45, UIKit.Muted);
            UIKit.Place(lost.rectTransform, 540, 652, 760, 120);
            UIKit.Divider(box.transform, 540, 888, 720, UIKit.PipKind.Violet);
            var no = UIKit.Button(box.transform, "Keep playing", UIKit.Primary, () => ui.confirm.SetActive(false), 50);
            UIKit.Place((RectTransform)no.transform, 540, 1000, 600, 152);
            var yes = UIKit.Button(box.transform, "Quit", UIKit.Danger, () => quit(), 50);
            UIKit.Place((RectTransform)yes.transform, 540, 1172, 480, 120);

            ui.confirm.SetActive(false);
            ui.root.SetActive(false);
            return ui;
        }

        public bool IsOpen => root.activeSelf;

        public void Show()
        {
            confirm.SetActive(false);
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            content = Replace(content, root.transform, "Content");
            BuildStats(content);
            BuildLoadout(content);
        }

        public void Hide() => root.SetActive(false);

        void OpenConfirm()
        {
            confirm.SetActive(true);
            loot = Replace(loot, confirm.transform, "Loot");
            BuildLoot(loot);
        }

        /// <summary>A fresh full-screen container in the old one's place in the draw order; the old one goes.</summary>
        static RectTransform Replace(RectTransform old, Transform parent, string name)
        {
            var fresh = UIKit.NewRect(name, parent);
            UIKit.Stretch(fresh);
            if (old != null)
            {
                fresh.SetSiblingIndex(old.GetSiblingIndex());
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            return fresh;
        }

        static float Snap(float v) => Mathf.Round(v / UIKit.Px) * UIKit.Px;

        // ---------------------------------------------------------------- stats strip

        void BuildStats(RectTransform c)
        {
            var run = RunContext.Run;
            var xp = RunContext.XP;
            var strip = UIKit.FramedImage(c, "Stats", UIKit.Frame.Slot);
            UIKit.Place(strip.rectTransform, 540, StripY, RowW, StripH);
            UIKit.RevealIn(strip, Stagger);

            // two thin gold rules split the strip into three columns
            for (int i = 1; i <= 2; i++)
            {
                var sep = UIKit.Image(strip.transform, "Rule", UIKit.WithAlpha(UIKit.GoldDark, 0.6f));
                UIKit.Place(sep.rectTransform, 424f + (i - 1.5f) * 280f, StripH / 2f, UIKit.Px, 112);
            }
            StatColumn(strip.transform, 0, "Time", run != null ? UIKit.Clock(run.Clock) : "-", UIKit.PipSprite(UIKit.PipKind.Gold));
            StatColumn(strip.transform, 1, "Cured", run != null ? run.Kills.ToString() : "-", UIKit.IconSprite(UIKit.Icon.Cure));
            StatColumn(strip.transform, 2, "Level", xp != null ? xp.Level.ToString() : "-", UIKit.IconSprite(UIKit.Icon.Gem));
        }

        static void StatColumn(Transform strip, int index, string label, string value, Sprite glyph)
        {
            float cx = 424f + (index - 1) * 280f;
            // the label row: a small glyph and the label, centred together
            var l = UIKit.Text(strip, label, 36, UIKit.Muted);
            l.horizontalOverflow = HorizontalWrapMode.Overflow;
            float lw = Snap(l.preferredWidth + UIKit.Px * 2);
            float gw = glyph != null ? glyph.rect.width * UIKit.Px : 0f;
            float gh = glyph != null ? glyph.rect.height * UIKit.Px : 0f;
            float total = gw + (gw > 0f ? 12f : 0f) + lw;
            float left = Snap(cx - total / 2f);
            if (glyph != null)
            {
                var g = UIKit.Image(strip, "Glyph", Color.white, glyph);
                UIKit.Place(g.rectTransform, left + gw / 2f, 50, gw, gh);
            }
            UIKit.Place(l.rectTransform, left + total - lw / 2f, 50, lw, 44);

            var v = UIKit.Text(strip, value, 60, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            v.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Place(v.rectTransform, cx, 120, 264, 76);
        }

        // ---------------------------------------------------------------- build

        void BuildLoadout(RectTransform c)
        {
            var cap = UIKit.Text(c, "Your build", 50, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(cap.rectTransform, 540, BuildCapY, RowW, 56);
            UIKit.RevealIn(cap, Stagger * 2);

            var inv = RunContext.Inventory;
            var cfg = RunContext.Cfg;

            // weapons: slot weapons and familiars as owned, then the free weapon slots as dim wells
            items.Clear();
            int slotWeapons = 0;
            if (inv != null)
            {
                foreach (var w in inv.Weapons)
                {
                    if (w == null || w.Def == null) continue;
                    var d = w.Def;
                    if (d.usesSlot) slotWeapons++;
                    items.Add(new Item { id = d.id, shortName = d.shortName, color = d.color, level = w.Level, maxLevel = d.levels != null ? d.levels.Length : 0 });
                }
            }
            int freeWeapons = cfg != null ? Mathf.Max(0, cfg.weaponSlots - slotWeapons) : 0;
            SlotRow(c, "Weapons", WeaponRowY, freeWeapons, UIKit.Frame.SlotGold, UIKit.PipKind.Gold, Stagger * 3);

            items.Clear();
            if (inv != null)
            {
                foreach (var p in inv.Passives)
                {
                    if (p == null || p.def == null) continue;
                    items.Add(new Item { id = p.def.id, shortName = p.def.shortName, color = p.def.color, level = p.level, maxLevel = p.def.maxLevel });
                }
            }
            int freePassives = cfg != null ? Mathf.Max(0, cfg.passiveSlots - items.Count) : 0;
            SlotRow(c, "Passives", PassiveRowY, freePassives, UIKit.Frame.SlotTeal, UIKit.PipKind.Teal, Stagger * 4);
        }

        /// <summary>A captioned row of item slots (from `items`) plus `empties` dim wells, each owned slot with level pips.</summary>
        void SlotRow(RectTransform c, string caption, float y, int empties, UIKit.Frame frame, UIKit.PipKind pipOn, float delay)
        {
            var row = UIKit.NewRect(caption, c);
            UIKit.Place(row, 540, y, RowW, RowH);
            UIKit.RevealIn(row, delay);

            int n = items.Count + empties;
            var cap = UIKit.Text(row, n > 0 ? caption : caption + ": none yet", 36, UIKit.Muted);
            UIKit.Place(cap.rectTransform, RowW / 2f, 22, RowW, 44);
            if (n == 0) return;

            // slots shrink (in whole pixels) only if more than six must share the row
            float size = Mathf.Floor(Mathf.Min(SlotMax, (RowW + SlotGap) / n - SlotGap) / UIKit.Px) * UIKit.Px;
            float step = size + SlotGap;
            float x0 = Snap(RowW / 2f - (n * step - SlotGap) / 2f + size / 2f);
            float slotY = 52f + size / 2f;
            float iconScale = Mathf.Max(2f, Mathf.Floor((size - 32f) / ItemIcons.BigSize / 2f) * 2f); // whole even units per icon pixel

            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * step;
                bool owned = i < items.Count;
                var slot = UIKit.FramedImage(row, owned ? "Slot" : "Empty", owned ? frame : UIKit.Frame.Slot);
                UIKit.Place(slot.rectTransform, x, slotY, size, size);
                if (!owned) { slot.color = new Color(1f, 1f, 1f, 0.55f); continue; }

                var it = items[i];
                UIKit.ItemIcon(slot.transform, it.id, it.shortName, it.color, iconScale);
                if (it.maxLevel <= 0) continue;
                // pips as large as fit under the slot: 3 units per pip pixel for five levels, smaller for more
                float pipScale = Mathf.Clamp(Mathf.Floor(size / (it.maxLevel * 8f)), 1f, 3f);
                int filled = Mathf.Clamp(it.level, 0, it.maxLevel);
                UIKit.Pips(row, x, Snap(52f + size + 8f + 3.5f * pipScale), filled, it.maxLevel, pipScale, pipOn);
            }
        }

        // ---------------------------------------------------------------- quit confirmation

        void BuildLoot(RectTransform c)
        {
            var run = RunContext.Run;
            var cfg = RunContext.Cfg;
            int herbs = run != null ? run.Herbs : 0;
            int mushrooms = run != null ? run.Mushrooms : 0;
            int crystals = run != null ? run.Crystals : 0;
            // villagers this run has rescued so far (the base rate, before any victory bonus)
            int rescued = run != null && cfg != null && cfg.killsPerRescue > 0 ? run.Kills / cfg.killsPerRescue : 0;

            LootChip(c, 0, UIKit.Icon.Herb, herbs);
            LootChip(c, 1, UIKit.Icon.Mushroom, mushrooms);
            LootChip(c, 2, UIKit.Icon.Crystal, crystals);
            LootChip(c, 3, UIKit.Icon.Villager, rescued);
        }

        static void LootChip(RectTransform c, int index, UIKit.Icon icon, int count)
        {
            const float w = 192f, h = 112f, gap = 16f;
            float x = 540f - (4 * (w + gap) - gap) / 2f + w / 2f + index * (w + gap);
            var chip = UIKit.FramedImage(c, "Chip_" + icon, UIKit.Frame.Slot);
            UIKit.Place(chip.rectTransform, x, 788, w, h);
            UIKit.RevealIn(chip, 0.08f + index * Stagger);

            bool none = count <= 0;
            var img = UIKit.IconImage(chip.transform, icon, 52, h / 2f, 6f);
            if (none) img.color = new Color(1f, 1f, 1f, 0.5f);
            var t = UIKit.Text(chip.transform, count.ToString(), 50, none ? UIKit.Muted : UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Place(t.rectTransform, 140, h / 2f, 88, 64);
        }
    }
}
