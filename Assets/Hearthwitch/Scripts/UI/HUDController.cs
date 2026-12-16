using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// In-run HUD on the 9:16 column: one raised iron band across the top (the top 17%) holding everything read-only:
    /// the full-width XP well (gold fill, lit top row, white-hot leading edge, a flash on level-up), the LV plaque,
    /// the big timer, kills with the Cure icon, closed weapon (gold) and passive (teal) slots with level pips, the
    /// familiar badge and the ingredient chips. Under it, while the boss lives, its plaque name and a framed
    /// Blight-violet bar with a ghost (delayed) damage bar, quarter notches, a fill-in entrance and the gold burn edge.
    /// Everything stays in the top 23%, clear of the joystick zone. Text only rebuilds on change; motion is unscaled.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        // layout (reference units, origin top-left); the band is 0..324, the boss block 324..440
        const float BandH = 324f, RowA = 108f, RowB = 212f, RowC = 286f;
        const float XpTrackW = 1040f, BossTrackW = 944f;
        const int Slots = 6, MaxPips = 8;

        /// <summary>One item well: its frame, icon, fallback name, level pips (or a digit chip) and what it showed last.</summary>
        sealed class SlotView
        {
            public Image Well, Icon, DigitChip;
            public Text Label, Digit;
            public RectTransform PipRow;
            public readonly Image[] Pips = new Image[MaxPips];
            public float PipScale = 1f;
            public bool PipCentred = true;
            public UIKit.Frame Kind = UIKit.Frame.Slot;
            public string Id;
            public int Level = -1, Filled = -1, Total = -1;
            public UIKit.PipKind PipOn = UIKit.PipKind.Gold;
        }

        static readonly Color EmptyWell = new Color(1f, 1f, 1f, 0.35f);

        // XP
        RectTransform xpFill;
        Image xpFlash, xpEdge, levelChip;
        Text levelText;
        float xpShown, xpFlashUntil = -1f;
        int xpPx = -1;
        bool xpInit;

        // timer, kills, ingredients
        Text timerText, killText, herbText, mushText, crystalText;
        Image herbIcon, mushIcon, crystalIcon;
        float lastKillPunch = -1f;

        // slots
        readonly SlotView[] weaponViews = new SlotView[Slots], passiveViews = new SlotView[Slots];
        readonly System.Collections.Generic.List<Weapon> slotWeapons = new System.Collections.Generic.List<Weapon>(6);
        GameObject familiarRoot;
        SlotView familiarView;

        // boss
        RectTransform bossRoot, bossBar, bossFill, bossGhost, bossEdge;
        Image bossEdgeImage;
        Text bossName;
        string bossNameShown;
        float bossEnterAt, bossLastTarget, bossGhostValue, bossHoldUntil;
        int bossFillPx = -1, bossGhostPx = -1;

        int lastSecond = -1, lastKills = -1, lastLevel = -1, lastHerb = -1, lastMush = -1, lastCrystal = -1;

        /// <summary>The HUD slot showing weapon `id` (its well), or null if it is not on the HUD.</summary>
        public RectTransform WeaponSlot(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var v in weaponViews) if (v != null && v.Id == id) return v.Well.rectTransform;
            if (familiarView != null && familiarView.Id == id) return familiarView.Well.rectTransform;
            return null;
        }

        public static HUDController Create(RectTransform column)
        {
            var hud = column.gameObject.AddComponent<HUDController>();
            hud.Build(column);
            return hud;
        }

        void Build(RectTransform c)
        {
            // The band: one raised iron plate behind everything read-only (the pause button sits on it, top-left).
            var band = UIKit.FramedImage(c, "HUDBand", UIKit.Frame.Bar);
            UIKit.Place(band.rectTransform, 540, BandH / 2f, 1080, BandH);
            band.color = UIKit.WithAlpha(Color.white, 0.92f);
            UIKit.Raise(band, 3);

            BuildXp(c);

            // Row A: [pause, from RunController] [LV plaque] ... timer ... kills + Cure icon
            levelChip = UIKit.FramedImage(c, "LevelChip", UIKit.Frame.Plaque);
            UIKit.Place(levelChip.rectTransform, 228, RowA, 152, 72);
            UIKit.Raise(levelChip, 1);
            levelText = UIKit.Text(levelChip.transform, "LV 1", 40, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(levelText.rectTransform, 8, 8, 0, 0);
            levelText.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.InkOutline(levelText, 1f);

            timerText = UIKit.Text(c, "0:00", 80, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(timerText.rectTransform, 540, RowA, 360, 112);
            timerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.InkOutline(timerText, 1f);

            // kills: right-aligned, pivot on the right edge so the punch grows away from the icon
            killText = UIKit.Text(c, "0", 50, UIKit.FlameWhite, TextAnchor.MiddleRight, FontStyle.Bold);
            var krt = killText.rectTransform;
            UIKit.Place(krt, 892, RowA, 240, 72);
            krt.pivot = new Vector2(1f, 0.5f);
            krt.anchoredPosition = new Vector2(1012, -RowA);
            killText.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.InkOutline(killText, 1f);
            UIKit.IconImage(c, UIKit.Icon.Cure, 1040, RowA, UIKit.Px);

            // Row B: 6 weapon wells on the left half, 6 passive wells on the right half (80 units, 8 apart).
            for (int i = 0; i < Slots; i++)
            {
                weaponViews[i] = MakeSlot(c, 48 + i * 88, RowB, 80, UIKit.PipKind.Gold);
                passiveViews[i] = MakeSlot(c, 592 + i * 88, RowB, 80, UIKit.PipKind.Teal);
            }

            // Row C left: the familiar (Ember the Cat), outside the weapon wells: badge, tag, level pips.
            var fam = UIKit.NewRect("Familiar", c);
            UIKit.Stretch(fam);
            familiarRoot = fam.gameObject;
            familiarView = MakeSlot(fam, 48, RowC, 60, UIKit.PipKind.Gold, false);
            var famTag = UIKit.Text(fam, "Familiar", 36, UIKit.Muted, TextAnchor.MiddleLeft);
            famTag.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Place(famTag.rectTransform, 92 + 120, RowC, 240, 48);
            UIKit.InkOutline(famTag);
            float tagW = Mathf.Ceil(famTag.preferredWidth / UIKit.Px) * UIKit.Px;
            var famPips = UIKit.NewRect("FamiliarPips", fam);
            UIKit.Place(famPips, 92 + tagW + 16, RowC, 0, 0);
            MakePipRow(familiarView, famPips, 2f, false);
            familiarRoot.SetActive(false);

            // Row C right: ingredient chips (icon + count), clear of the boss plaque below the band.
            herbText = Chip(c, 692, UIKit.Icon.Herb, out herbIcon);
            mushText = Chip(c, 844, UIKit.Icon.Mushroom, out mushIcon);
            crystalText = Chip(c, 996, UIKit.Icon.Crystal, out crystalIcon);

            BuildBoss(c);
        }

        // ------------------------------------------------------------------ XP

        void BuildXp(RectTransform c)
        {
            // a dark well across the full width at the very top, the gold fill inside it
            var well = UIKit.FramedImage(c, "XPBack", UIKit.Frame.Slot);
            UIKit.Place(well.rectTransform, 540, 24, 1056, 40);
            var track = UIKit.Image(well.transform, "XPTrack", UIKit.IronLo);
            UIKit.Stretch(track.rectTransform, 8, 8, 8, 8);
            var fill = UIKit.Image(track.transform, "XPFill", UIKit.HearthGold);
            xpFill = fill.rectTransform;
            xpFill.anchorMin = new Vector2(0, 0); xpFill.anchorMax = new Vector2(0, 1);
            xpFill.pivot = new Vector2(0, 0.5f);
            xpFill.offsetMin = Vector2.zero; xpFill.offsetMax = Vector2.zero;
            Row(fill.transform, "Lit", UIKit.GoldLight, true);
            Row(fill.transform, "Dark", UIKit.GoldDark, false);
            xpEdge = UIKit.Image(fill.transform, "Edge", UIKit.FlameWhite);
            var ert = xpEdge.rectTransform;
            ert.anchorMin = new Vector2(1, 0); ert.anchorMax = new Vector2(1, 1);
            ert.pivot = new Vector2(1, 0.5f);
            ert.sizeDelta = new Vector2(UIKit.Px, 0);
            ert.anchoredPosition = Vector2.zero;
            xpFlash = UIKit.Image(fill.transform, "Flash", UIKit.FlameWhite);
            UIKit.Stretch(xpFlash.rectTransform);
            xpFlash.enabled = false;
            SetXpPx(0);
        }

        /// <summary>A one-pixel row along the top (lit) or bottom (dark) of a fill.</summary>
        static void Row(Transform parent, string name, Color color, bool top)
        {
            var r = UIKit.Image(parent, name, color).rectTransform;
            float ay = top ? 1f : 0f;
            r.anchorMin = new Vector2(0, ay); r.anchorMax = new Vector2(1, ay);
            r.pivot = new Vector2(0.5f, ay);
            r.sizeDelta = new Vector2(0, UIKit.Px);
            r.anchoredPosition = Vector2.zero;
        }

        void SetXpPx(int px)
        {
            if (px == xpPx) return;
            xpPx = px;
            xpFill.sizeDelta = new Vector2(px * UIKit.Px, xpFill.sizeDelta.y);
            bool show = px >= 2;
            if (xpEdge.enabled != show) xpEdge.enabled = show;
        }

        void UpdateXp(XPSystem xp, float now, float dt)
        {
            float target = Mathf.Clamp01(xp.Progress);
            if (xp.Level != lastLevel)
            {
                bool levelled = lastLevel >= 0 && xp.Level > lastLevel;
                lastLevel = xp.Level;
                levelText.text = "LV " + lastLevel;
                if (levelled)
                {
                    // fill to the brim and flash white-hot for 0.1 s, then refill from empty
                    xpFlashUntil = now + 0.1f;
                    xpShown = 1f;
                    xpFlash.enabled = true;
                    UIKit.Punch(levelChip, 0.25f, 0.2f);
                }
            }
            if (!xpInit) { xpInit = true; xpShown = target; }

            if (xpFlash.enabled)
            {
                if (now < xpFlashUntil) { SetXpPx(Mathf.RoundToInt(XpTrackW / UIKit.Px)); return; }
                xpFlash.enabled = false;
                xpShown = 0f;
            }
            xpShown = Mathf.Lerp(xpShown, target, 1f - Mathf.Exp(-12f * dt));
            if (Mathf.Abs(xpShown - target) < 0.001f) xpShown = target;
            SetXpPx(Mathf.RoundToInt(xpShown * XpTrackW / UIKit.Px));
        }

        // ------------------------------------------------------------------ slots

        static SlotView MakeSlot(Transform parent, float x, float y, float size, UIKit.PipKind on, bool pipsInside = true)
        {
            var v = new SlotView { PipOn = on };
            v.Well = UIKit.FramedImage(parent, "Slot", UIKit.Frame.Slot);
            UIKit.Place(v.Well.rectTransform, x, y, size, size);
            v.Well.color = EmptyWell;

            // the icon (the 11 px Mini at 4 units = 44), lifted a pixel to leave the bottom row for the pips
            v.Icon = UIKit.Image(v.Well.transform, "Icon", Color.white);
            var irt = v.Icon.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(44, 44);
            irt.anchoredPosition = new Vector2(0, pipsInside ? UIKit.Px : 0f);
            v.Icon.enabled = false;

            v.Label = UIKit.Text(v.Well.transform, "", 40, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(v.Label.rectTransform);
            v.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.InkOutline(v.Label, 1f);

            if (pipsInside)
            {
                var row = UIKit.NewRect("Pips", v.Well.transform);
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 0f);
                row.pivot = new Vector2(0.5f, 0.5f);
                row.sizeDelta = Vector2.zero;
                row.anchoredPosition = new Vector2(0, 16);
                MakePipRow(v, row, 1f, true);
            }

            // fallback when a def has more levels than pips: the digit in a small corner chip
            v.DigitChip = UIKit.FramedImage(v.Well.transform, "LevelChip", UIKit.Frame.Bar);
            var crt = v.DigitChip.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(1, 0);
            crt.pivot = new Vector2(1, 0);
            crt.sizeDelta = new Vector2(40, 40);
            crt.anchoredPosition = new Vector2(UIKit.Px, -UIKit.Px);
            v.Digit = UIKit.Text(v.DigitChip.transform, "", 36, UIKit.FlameWhite, TextAnchor.MiddleCenter);
            UIKit.Stretch(v.Digit.rectTransform);
            v.Digit.horizontalOverflow = HorizontalWrapMode.Overflow;
            v.DigitChip.gameObject.SetActive(false);
            return v;
        }

        /// <summary>MaxPips pooled diamond pips (UIKit's pip art) under `row`, a zero-size anchor point.</summary>
        static void MakePipRow(SlotView v, RectTransform row, float scale, bool centred)
        {
            v.PipRow = row;
            v.PipScale = scale;
            v.PipCentred = centred;
            float s = 7f * scale;
            for (int i = 0; i < MaxPips; i++)
            {
                var p = UIKit.Image(row, "Pip" + i, Color.white, UIKit.PipSprite(UIKit.PipKind.Empty));
                var r = p.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.pivot = Vector2.zero;
                r.sizeDelta = new Vector2(s, s);
                p.enabled = false;
                v.Pips[i] = p;
            }
        }

        static void SetPips(SlotView v, int filled, int total)
        {
            if (filled == v.Filled && total == v.Total) return;
            float s = 7f * v.PipScale, step = 8f * v.PipScale;
            float width = (total - 1) * step + s;
            float left = v.PipCentred ? -Mathf.Floor(width / 2f) : 0f, bottom = -Mathf.Floor(s / 2f);
            for (int i = 0; i < MaxPips; i++)
            {
                var p = v.Pips[i];
                bool on = i < total;
                if (p.enabled != on) p.enabled = on;
                if (!on) continue;
                p.sprite = UIKit.PipSprite(i < filled ? v.PipOn : UIKit.PipKind.Empty);
                p.rectTransform.anchoredPosition = new Vector2(left + i * step, bottom);
            }
            v.Filled = filled; v.Total = total;
        }

        static void HidePips(SlotView v)
        {
            if (v.Total == 0) return;
            for (int i = 0; i < MaxPips; i++) if (v.Pips[i].enabled) v.Pips[i].enabled = false;
            v.Filled = 0; v.Total = 0;
        }

        /// <summary>Shows an item (or an empty well when id is null); punches the well when the item is new or levelled.</summary>
        static void Show(SlotView v, string id, string shortName, int level, int maxLevel, UIKit.Frame filledFrame)
        {
            bool has = id != null;
            var kind = has ? filledFrame : UIKit.Frame.Slot;
            if (kind != v.Kind) { UIKit.Framed(v.Well, kind); v.Kind = kind; }
            v.Well.color = has ? Color.white : EmptyWell;

            var sp = has ? ItemIcons.Mini(id) : null;
            v.Icon.sprite = sp;
            v.Icon.enabled = sp != null;
            string label = has && sp == null ? shortName : "";
            if (v.Label.text != label) v.Label.text = label;

            bool pips = has && maxLevel >= 1 && maxLevel <= MaxPips;
            if (pips) SetPips(v, Mathf.Clamp(level, 0, maxLevel), maxLevel);
            else HidePips(v);
            bool digit = has && !pips;
            if (v.DigitChip.gameObject.activeSelf != digit) v.DigitChip.gameObject.SetActive(digit);
            if (digit && level != v.Level) v.Digit.text = level.ToString();

            if (has && (v.Id != id || level > v.Level)) UIKit.Punch(v.Well, 0.22f, 0.2f);
            v.Id = id;
            v.Level = has ? level : -1;
        }

        /// <summary>Redraw the weapon and passive slots (call after any inventory change).</summary>
        public void RefreshSlots(WeaponInventory inv)
        {
            if (inv == null) return;
            // Slot weapons fill the slot row; familiars (Ember the Cat) get their own badge.
            slotWeapons.Clear();
            Weapon familiar = null;
            foreach (var w in inv.Weapons)
            {
                if (w.Def.usesSlot) slotWeapons.Add(w);
                else if (familiar == null) familiar = w;
            }
            familiarRoot.SetActive(familiar != null);
            if (familiar != null)
                Show(familiarView, familiar.Def.id, familiar.Def.shortName, familiar.Level, familiar.Def.MaxLevel, UIKit.Frame.SlotGold);

            for (int i = 0; i < Slots; i++)
            {
                if (i < slotWeapons.Count)
                {
                    var sw = slotWeapons[i];
                    Show(weaponViews[i], sw.Def.id, sw.Def.shortName, sw.Level, sw.Def.MaxLevel, UIKit.Frame.SlotGold);
                }
                else Show(weaponViews[i], null, "", 0, 0, UIKit.Frame.SlotGold);

                if (i < inv.Passives.Count)
                {
                    var p = inv.Passives[i];
                    Show(passiveViews[i], p.def.id, p.def.shortName, p.level, p.def.maxLevel, UIKit.Frame.SlotTeal);
                }
                else Show(passiveViews[i], null, "", 0, 0, UIKit.Frame.SlotTeal);
            }
        }

        // ------------------------------------------------------------------ ingredient chips

        static Text Chip(RectTransform c, float cx, UIKit.Icon icon, out Image iconImage)
        {
            var chip = UIKit.FramedImage(c, "Chip_" + icon, UIKit.Frame.Slot);
            UIKit.Place(chip.rectTransform, cx, RowC, 144, 52);
            iconImage = UIKit.IconImage(c, icon, cx - 40, RowC, UIKit.Px);
            var t = UIKit.Text(c, "0", 36, UIKit.FlameWhite, TextAnchor.MiddleLeft);
            UIKit.Place(t.rectTransform, cx + 24, RowC, 72, 48);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.InkOutline(t);
            return t;
        }

        // ------------------------------------------------------------------ boss

        void BuildBoss(RectTransform c)
        {
            // a container made now, so the plaque (made when the boss arrives) still sorts under the menus
            bossRoot = UIKit.NewRect("Boss", c);
            UIKit.Stretch(bossRoot);

            // the framed bar: violet health on the right, charred iron on the left where gold burned it away
            var bb = UIKit.FramedImage(bossRoot, "BossBar", UIKit.Frame.Bar);
            bossBar = bb.rectTransform;
            UIKit.Place(bossBar, 540, 418, BossTrackW + 16, 44);
            UIKit.Raise(bb, 2);
            var btrack = UIKit.Image(bb.transform, "BossTrack", UIKit.IronLo);
            UIKit.Stretch(btrack.rectTransform, 8, 8, 8, 8);

            // the ghost: what the last hits took, held 0.4 s, then drained
            var ghost = UIKit.Image(btrack.transform, "BossGhost", UIKit.WithAlpha(UIKit.FlameWhite, 0.8f));
            bossGhost = RightFill(ghost.rectTransform);

            var bf = UIKit.Image(btrack.transform, "BossFill", UIKit.BlightViolet);
            bossFill = RightFill(bf.rectTransform);
            Row(bf.transform, "Lit", UIKit.BlightLight, true);

            // quarter notches: 2-pixel dark gaps over the fill
            for (int q = 1; q <= 3; q++)
            {
                var n = UIKit.Image(btrack.transform, "Notch", UIKit.Ink).rectTransform;
                n.anchorMin = new Vector2(q * 0.25f, 0); n.anchorMax = new Vector2(q * 0.25f, 1);
                n.pivot = new Vector2(0.5f, 0.5f);
                n.sizeDelta = new Vector2(UIKit.Px * 2f, 0);
                n.anchoredPosition = Vector2.zero;
            }

            bossEdgeImage = UIKit.Image(btrack.transform, "BurnEdge", UIKit.HearthGold);
            bossEdge = bossEdgeImage.rectTransform;
            bossEdge.anchorMin = new Vector2(0, 0); bossEdge.anchorMax = new Vector2(0, 1);
            bossEdge.pivot = new Vector2(1, 0.5f);
            bossEdge.sizeDelta = new Vector2(UIKit.Px * 2f, 0);
            bossEdge.anchoredPosition = new Vector2(UIKit.Px, 0);
            bossRoot.gameObject.SetActive(false);
        }

        static RectTransform RightFill(RectTransform r)
        {
            r.anchorMin = new Vector2(0, 0); r.anchorMax = new Vector2(1, 1);
            r.pivot = new Vector2(1, 0.5f);
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
            return r;
        }

        void ShowBoss(Enemy boss, float now)
        {
            string title = boss.Def != null ? boss.Def.displayName : "";
            if (bossName != null && bossNameShown != title)
            {
                Destroy(bossName.transform.parent.gameObject);
                bossName = null;
            }
            bossRoot.gameObject.SetActive(true);
            if (bossName == null)
            {
                // the name on a bronze plaque sitting on the bar's top edge, in the Blight's warning violet
                bossName = UIKit.Header(bossRoot, title, 540, 364, 40);
                bossName.color = UIKit.Warning;
                bossNameShown = title;
            }
            UIKit.RevealIn(bossName.transform.parent, 0f, 0.28f, 24f);
            bossEnterAt = now;
            bossGhostValue = 0f;
            bossLastTarget = 0f;
            bossFillPx = bossGhostPx = -1;
            SetBoss(0f, 0f);
        }

        void SetBoss(float shown, float ghost)
        {
            int total = Mathf.RoundToInt(BossTrackW / UIKit.Px);
            int fpx = Mathf.Clamp(Mathf.RoundToInt(shown * total), 0, total);
            int gpx = Mathf.Clamp(Mathf.Max(fpx, Mathf.RoundToInt(ghost * total)), 0, total);
            if (fpx != bossFillPx)
            {
                bossFillPx = fpx;
                float x = 1f - fpx / (float)total;
                bossFill.anchorMin = new Vector2(x, 0);
                bossEdge.anchorMin = new Vector2(x, 0); bossEdge.anchorMax = new Vector2(x, 1);
                bool edge = fpx < total;
                if (bossEdge.gameObject.activeSelf != edge) bossEdge.gameObject.SetActive(edge);
            }
            if (gpx != bossGhostPx)
            {
                bossGhostPx = gpx;
                bossGhost.anchorMin = new Vector2(1f - gpx / (float)total, 0);
            }
        }

        void UpdateBoss(Enemy boss, float now, float dt)
        {
            float target = boss.MaxHp > 0f ? Mathf.Clamp01(boss.Hp / boss.MaxHp) : 0f;
            float k = (now - bossEnterAt) / 0.8f;
            if (k < 1f)
            {
                // entrance: the bar fills from empty to the boss's health over 0.8 s
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                float shown = target * e;
                bossGhostValue = shown;
                bossLastTarget = target;
                SetBoss(shown, shown);
            }
            else
            {
                if (target < bossLastTarget - 0.0001f) bossHoldUntil = now + 0.4f; // each hit resets the hold
                bossLastTarget = target;
                if (bossGhostValue < target) bossGhostValue = target;
                else if (now >= bossHoldUntil) bossGhostValue = Mathf.Max(target, bossGhostValue - 1.5f * dt);
                SetBoss(target, bossGhostValue);
            }
            if (bossEdge.gameObject.activeSelf)
            {
                float n = Mathf.PerlinNoise(now * 9f, 0.7f);
                bossEdgeImage.color = n > 0.55f ? UIKit.GoldLight : n > 0.35f ? UIKit.HearthGold : UIKit.GoldDark;
            }
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            var run = RunContext.Run;
            var xp = RunContext.XP;
            if (run == null || xp == null) return;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;

            int sec = Mathf.FloorToInt(run.Clock);
            if (sec != lastSecond) { lastSecond = sec; timerText.text = UIKit.Clock(sec); }
            if (run.Kills != lastKills)
            {
                bool first = lastKills < 0;
                lastKills = run.Kills;
                killText.text = lastKills.ToString();
                if (!first && now - lastKillPunch >= 0.12f) { lastKillPunch = now; UIKit.Punch(killText, 0.15f, 0.12f); }
            }
            UpdateXp(xp, now, dt);
            if (run.Herbs != lastHerb) { if (lastHerb >= 0) UIKit.Punch(herbIcon, 0.3f, 0.18f); lastHerb = run.Herbs; herbText.text = lastHerb.ToString(); }
            if (run.Mushrooms != lastMush) { if (lastMush >= 0) UIKit.Punch(mushIcon, 0.3f, 0.18f); lastMush = run.Mushrooms; mushText.text = lastMush.ToString(); }
            if (run.Crystals != lastCrystal) { if (lastCrystal >= 0) UIKit.Punch(crystalIcon, 0.3f, 0.18f); lastCrystal = run.Crystals; crystalText.text = lastCrystal.ToString(); }

            var boss = RunContext.Enemies != null ? RunContext.Enemies.Boss : null;
            bool showBoss = boss != null && boss.Alive;
            if (bossRoot.gameObject.activeSelf != showBoss)
            {
                if (showBoss) ShowBoss(boss, now);
                else bossRoot.gameObject.SetActive(false);
            }
            if (showBoss) UpdateBoss(boss, now, dt);
        }
    }
}
