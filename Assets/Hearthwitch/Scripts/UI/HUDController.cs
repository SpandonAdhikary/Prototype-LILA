using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// In-run HUD on the 9:16 column, top to bottom: the Hearth Gold XP bar with level, timer and cures,
    /// weapon and passive slots (pixel icons in iron wells), ingredient counters, and the boss bar: Blight violet,
    /// burned away by gold from the left. Flat iron with a light border throughout. Text only rebuilds on change.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        RectTransform xpFill;
        Text levelText, timerText, killText, herbText, mushText, crystalText;
        const int Slots = 6;
        readonly Image[] weaponSlots = new Image[Slots], passiveSlots = new Image[Slots];
        readonly Image[] weaponIcons = new Image[Slots], passiveIcons = new Image[Slots];
        readonly Text[] weaponLabels = new Text[Slots], passiveLabels = new Text[Slots];
        readonly Text[] weaponLevels = new Text[Slots], passiveLevels = new Text[Slots];
        readonly System.Collections.Generic.List<Weapon> slotWeapons = new System.Collections.Generic.List<Weapon>(6);
        Image familiarBadge, familiarIcon;
        Text familiarLabel, familiarLevel;
        RectTransform bossBar, bossFill, bossEdge;
        Image bossEdgeImage;
        Text bossName;

        int lastSecond = -1, lastKills = -1, lastLevel = -1, lastHerb = -1, lastMush = -1, lastCrystal = -1;
        float lastXp = -1f, lastBoss = -1f;

        public static HUDController Create(RectTransform column)
        {
            var hud = column.gameObject.AddComponent<HUDController>();
            hud.Build(column);
            return hud;
        }

        void Build(RectTransform c)
        {
            // Row 1: XP bar across the full width, "Lv N" at its left end; a gold fill with a lit top row.
            var xpBack = UIKit.FramedImage(c, "XPBack", UIKit.Frame.Bar);
            UIKit.Place(xpBack.rectTransform, 540, 24, 1080, 48);
            var track = UIKit.Image(xpBack.transform, "XPTrack", new Color32(0x0E, 0x0E, 0x11, 0xFF));
            UIKit.Stretch(track.rectTransform, 150, 12, 12, 12);
            var fill = UIKit.Image(track.transform, "XPFill", UIKit.HearthGold);
            xpFill = fill.rectTransform;
            xpFill.anchorMin = new Vector2(0, 0); xpFill.anchorMax = new Vector2(0, 1);
            xpFill.pivot = new Vector2(0, 0.5f);
            xpFill.offsetMin = Vector2.zero; xpFill.offsetMax = Vector2.zero;
            var lit = UIKit.Image(fill.transform, "Lit", UIKit.GoldLight);
            lit.rectTransform.anchorMin = new Vector2(0, 1); lit.rectTransform.anchorMax = new Vector2(1, 1);
            lit.rectTransform.pivot = new Vector2(0.5f, 1); lit.rectTransform.sizeDelta = new Vector2(0, UIKit.Px);
            lit.rectTransform.anchoredPosition = Vector2.zero;
            levelText = UIKit.Text(xpBack.transform, "Lv 1", 30, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(levelText.rectTransform, 84, 24, 130, 44);

            // Row 2: timer centred, kill count on the right.
            timerText = UIKit.Text(c, "0:00", 70, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(timerText.rectTransform, 540, 110, 300, 100);
            UIKit.InkOutline(timerText);
            killText = UIKit.Text(c, "0", 40, UIKit.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(killText.rectTransform, 820, 110, 300, 90);
            UIKit.InkOutline(killText);
            UIKit.IconImage(c, UIKit.Icon.Cure, 1010, 110, 5f);

            // Row 3: 6 weapon slots on the left half, 6 passive slots on the right half.
            for (int i = 0; i < Slots; i++)
            {
                MakeSlot(c, 52 + i * 87, 210, out weaponSlots[i], out weaponLabels[i], out weaponLevels[i]);
                MakeSlot(c, 593 + i * 87, 210, out passiveSlots[i], out passiveLabels[i], out passiveLevels[i]);
                weaponIcons[i] = SlotIcon(weaponSlots[i]);
                passiveIcons[i] = SlotIcon(passiveSlots[i]);
            }

            // Familiar badge (Ember the Cat), row 4 on the left: always active, outside the weapon slots.
            MakeSlot(c, 52, 290, out familiarBadge, out familiarLabel, out familiarLevel);
            familiarIcon = SlotIcon(familiarBadge);
            var famTag = UIKit.Text(c, "Familiar", 27, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(famTag.rectTransform, 170, 290, 140, 40);
            famTag.transform.SetParent(familiarBadge.transform, true);
            familiarBadge.gameObject.SetActive(false);

            // Row 4: ingredient counters, small and centred.
            herbText = Counter(c, 400, UIKit.Icon.Herb);
            mushText = Counter(c, 540, UIKit.Icon.Mushroom);
            crystalText = Counter(c, 680, UIKit.Icon.Crystal);

            // Boss bar under row 4 (shown while the boss lives): violet health on the right, charred iron on the
            // left where gold has burned it away, a flickering gold edge between.
            var bb = UIKit.FramedImage(c, "BossBar", UIKit.Frame.Bar);
            bossBar = bb.rectTransform;
            UIKit.Place(bossBar, 540, 384, 900, 44);
            var btrack = UIKit.Image(bb.transform, "BossTrack", new Color32(0x0E, 0x0E, 0x11, 0xFF));
            UIKit.Stretch(btrack.rectTransform, 8, 8, 8, 8);
            var bf = UIKit.Image(btrack.transform, "BossFill", UIKit.BlightViolet);
            bossFill = bf.rectTransform;
            bossFill.anchorMin = new Vector2(0, 0); bossFill.anchorMax = new Vector2(1, 1);
            bossFill.pivot = new Vector2(1, 0.5f);
            bossFill.offsetMin = Vector2.zero; bossFill.offsetMax = Vector2.zero;
            var blit = UIKit.Image(bf.transform, "Lit", UIKit.BlightLight);
            blit.rectTransform.anchorMin = new Vector2(0, 1); blit.rectTransform.anchorMax = new Vector2(1, 1);
            blit.rectTransform.pivot = new Vector2(0.5f, 1); blit.rectTransform.sizeDelta = new Vector2(0, UIKit.Px);
            blit.rectTransform.anchoredPosition = Vector2.zero;
            bossEdgeImage = UIKit.Image(btrack.transform, "BurnEdge", UIKit.HearthGold);
            bossEdge = bossEdgeImage.rectTransform;
            bossEdge.anchorMin = new Vector2(0, 0); bossEdge.anchorMax = new Vector2(0, 1);
            bossEdge.pivot = new Vector2(1, 0.5f);
            bossEdge.sizeDelta = new Vector2(UIKit.Px * 2f, 0);
            bossName = UIKit.Text(c, "", 30, UIKit.Warning, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(bossName.rectTransform, 540, 338, 900, 44);
            UIKit.InkOutline(bossName);
            bossBar.gameObject.SetActive(false);
            bossName.gameObject.SetActive(false);
        }

        static void MakeSlot(RectTransform c, float x, float y, out Image slot, out Text label, out Text level)
        {
            slot = UIKit.FramedImage(c, "Slot", UIKit.Frame.Slot);
            UIKit.Place(slot.rectTransform, x, y, 80, 80);
            label = UIKit.Text(slot.transform, "", 30, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(label.rectTransform);
            level = UIKit.Text(slot.transform, "", 20, UIKit.TextColor, TextAnchor.LowerRight, FontStyle.Bold);
            UIKit.Stretch(level.rectTransform, 0, 4, 0, 0);
            UIKit.InkOutline(level, 1f);
        }

        static Image SlotIcon(Image slot)
        {
            var icon = UIKit.Image(slot.transform, "Icon", Color.white);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            icon.rectTransform.sizeDelta = new Vector2(66, 66);
            icon.transform.SetSiblingIndex(0);
            icon.enabled = false;
            return icon;
        }

        static void SetSlot(Image icon, Text label, Text level, string id, string shortName, int lvl)
        {
            var sp = UIKit.ItemSprite(id);
            icon.sprite = sp;
            icon.enabled = sp != null;
            label.text = sp == null && id != null ? shortName : "";
            level.text = id != null ? lvl.ToString() : "";
        }

        static Text Counter(RectTransform c, float x, UIKit.Icon icon)
        {
            UIKit.IconImage(c, icon, x - 38, 290, 4f);
            var t = UIKit.Text(c, "0", 36, UIKit.TextColor, TextAnchor.MiddleLeft);
            UIKit.Place(t.rectTransform, x + 32, 290, 100, 44);
            UIKit.InkOutline(t);
            return t;
        }

        /// <summary>Redraw the weapon and passive slots (call after any inventory change).</summary>
        public void RefreshSlots(WeaponInventory inv)
        {
            // Slot weapons fill the slot row; familiars (Ember the Cat) get their own badge.
            slotWeapons.Clear();
            Weapon familiar = null;
            foreach (var w in inv.Weapons)
            {
                if (w.Def.usesSlot) slotWeapons.Add(w);
                else if (familiar == null) familiar = w;
            }
            familiarBadge.gameObject.SetActive(familiar != null);
            if (familiar != null)
            {
                SetSlot(familiarIcon, familiarLabel, familiarLevel, familiar.Def.id, familiar.Def.shortName, familiar.Level);
            }

            for (int i = 0; i < Slots; i++)
            {
                bool hasW = i < slotWeapons.Count;
                SetSlot(weaponIcons[i], weaponLabels[i], weaponLevels[i], hasW ? slotWeapons[i].Def.id : null, hasW ? slotWeapons[i].Def.shortName : "", hasW ? slotWeapons[i].Level : 0);
                weaponSlots[i].color = hasW ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                bool hasP = i < inv.Passives.Count;
                SetSlot(passiveIcons[i], passiveLabels[i], passiveLevels[i], hasP ? inv.Passives[i].def.id : null, hasP ? inv.Passives[i].def.shortName : "", hasP ? inv.Passives[i].level : 0);
                passiveSlots[i].color = hasP ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            }
        }

        void Update()
        {
            var run = RunContext.Run;
            var xp = RunContext.XP;
            if (run == null || xp == null) return;

            int sec = Mathf.FloorToInt(run.Clock);
            if (sec != lastSecond) { lastSecond = sec; timerText.text = UIKit.Clock(sec); }
            if (run.Kills != lastKills) { lastKills = run.Kills; killText.text = lastKills.ToString(); }
            if (xp.Level != lastLevel) { lastLevel = xp.Level; levelText.text = "Lv " + lastLevel; }
            float p = xp.Progress;
            if (!Mathf.Approximately(p, lastXp))
            {
                lastXp = p;
                // whole UI pixels, so the fill edge stays crisp
                float w = ((RectTransform)xpFill.parent).rect.width;
                xpFill.sizeDelta = new Vector2(Mathf.Round(w * p / UIKit.Px) * UIKit.Px, xpFill.sizeDelta.y);
            }
            if (run.Herbs != lastHerb) { lastHerb = run.Herbs; herbText.text = lastHerb.ToString(); }
            if (run.Mushrooms != lastMush) { lastMush = run.Mushrooms; mushText.text = lastMush.ToString(); }
            if (run.Crystals != lastCrystal) { lastCrystal = run.Crystals; crystalText.text = lastCrystal.ToString(); }

            var boss = RunContext.Enemies != null ? RunContext.Enemies.Boss : null;
            bool showBoss = boss != null && boss.Alive;
            if (bossBar.gameObject.activeSelf != showBoss)
            {
                bossBar.gameObject.SetActive(showBoss);
                bossName.gameObject.SetActive(showBoss);
                if (showBoss) bossName.text = boss.Def.displayName;
            }
            if (showBoss)
            {
                float f = Mathf.Clamp01(boss.Hp / boss.MaxHp);
                if (!Mathf.Approximately(f, lastBoss))
                {
                    lastBoss = f;
                    bossFill.anchorMin = new Vector2(1f - f, 0);
                    bossEdge.anchorMin = new Vector2(1f - f, 0); bossEdge.anchorMax = new Vector2(1f - f, 1);
                    bossEdge.anchoredPosition = new Vector2(UIKit.Px, 0);
                }
                bossEdge.gameObject.SetActive(f < 0.999f);
                float n = Mathf.PerlinNoise(Time.unscaledTime * 9f, 0.7f);
                bossEdgeImage.color = n > 0.55f ? UIKit.GoldLight : n > 0.35f ? UIKit.HearthGold : UIKit.GoldDark;
            }
        }
    }
}
