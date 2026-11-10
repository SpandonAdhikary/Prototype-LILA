using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// In-run HUD on the 9:16 column, top to bottom: XP bar with level, timer and kills,
    /// weapon and passive slots, ingredient counters, and the boss bar. Text only rebuilds on change.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        RectTransform xpFill;
        Text levelText, timerText, killText, herbText, mushText, crystalText;
        const int Slots = 6;
        readonly Image[] weaponSlots = new Image[Slots], passiveSlots = new Image[Slots];
        readonly Text[] weaponLabels = new Text[Slots], passiveLabels = new Text[Slots];
        readonly Text[] weaponLevels = new Text[Slots], passiveLevels = new Text[Slots];
        readonly System.Collections.Generic.List<Weapon> slotWeapons = new System.Collections.Generic.List<Weapon>(6);
        Image familiarBadge;
        Text familiarLabel, familiarLevel;
        RectTransform bossBar, bossFill;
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
            // Row 1: XP bar across the full width, 24 px tall, "Lv N" at its left end.
            var xpBack = UIKit.Image(c, "XPBack", new Color(0.08f, 0.06f, 0.14f, 0.85f));
            UIKit.Place(xpBack.rectTransform, 540, 22, 1080, 44);
            var fill = UIKit.Image(xpBack.transform, "XPFill", new Color32(0x4F, 0xA3, 0xFF, 0xFF));
            xpFill = fill.rectTransform;
            xpFill.anchorMin = new Vector2(0, 0.22f); xpFill.anchorMax = new Vector2(0, 0.78f);
            xpFill.pivot = new Vector2(0, 0.5f);
            xpFill.offsetMin = new Vector2(150, 0); xpFill.offsetMax = new Vector2(150, 0);
            levelText = UIKit.Text(xpBack.transform, "Lv 1", 34, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(levelText.rectTransform, 80, 22, 140, 44);

            // Row 2: timer centred, kill count on the right.
            timerText = UIKit.Text(c, "0:00", 72, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(timerText.rectTransform, 540, 110, 300, 100);
            killText = UIKit.Text(c, "0", 52, UIKit.TextColor, TextAnchor.MiddleRight);
            UIKit.Place(killText.rectTransform, 820, 110, 300, 90);
            var killIcon = UIKit.Image(c, "KillIcon", new Color32(0x6F, 0xA0, 0x5A, 0xFF), ShapeLibrary.GetOutlined(ShapeType.Circle));
            UIKit.Place(killIcon.rectTransform, 1010, 110, 50, 50);

            // Row 3: 6 weapon slots on the left half, 6 passive slots on the right half.
            for (int i = 0; i < Slots; i++)
            {
                MakeSlot(c, 52 + i * 87, 210, out weaponSlots[i], out weaponLabels[i], out weaponLevels[i]);
                MakeSlot(c, 593 + i * 87, 210, out passiveSlots[i], out passiveLabels[i], out passiveLevels[i]);
            }

            // Familiar badge (Ember the Cat), row 4 on the left: always active, outside the weapon slots.
            MakeSlot(c, 52, 290, out familiarBadge, out familiarLabel, out familiarLevel);
            var famTag = UIKit.Text(c, "Familiar", 28, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(famTag.rectTransform, 170, 290, 140, 40);
            famTag.transform.SetParent(familiarBadge.transform, true);
            familiarBadge.gameObject.SetActive(false);

            // Row 4: ingredient counters, small and centred.
            herbText = Counter(c, 400, UIKit.HerbColor, ShapeType.Circle);
            mushText = Counter(c, 540, UIKit.MushroomColor, ShapeType.Circle);
            crystalText = Counter(c, 680, UIKit.CrystalColor, ShapeType.Diamond);

            // Boss bar under row 4 (shown while the boss lives).
            var bb = UIKit.Image(c, "BossBar", new Color(0.08f, 0.06f, 0.14f, 0.9f));
            bossBar = bb.rectTransform;
            UIKit.Place(bossBar, 540, 380, 900, 40);
            var bf = UIKit.Image(bb.transform, "BossFill", new Color32(0xC0, 0x3A, 0x3A, 0xFF));
            bossFill = bf.rectTransform;
            bossFill.anchorMin = new Vector2(0, 0); bossFill.anchorMax = new Vector2(1, 1);
            bossFill.pivot = new Vector2(0, 0.5f);
            bossFill.offsetMin = new Vector2(4, 4); bossFill.offsetMax = new Vector2(-4, -4);
            bossName = UIKit.Text(c, "", 34, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(bossName.rectTransform, 540, 335, 900, 44);
            bossBar.gameObject.SetActive(false);
            bossName.gameObject.SetActive(false);
        }

        static void MakeSlot(RectTransform c, float x, float y, out Image slot, out Text label, out Text level)
        {
            slot = UIKit.Image(c, "Slot", new Color(0.1f, 0.08f, 0.16f, 0.6f));
            UIKit.Place(slot.rectTransform, x, y, 80, 80);
            label = UIKit.Text(slot.transform, "", 30, new Color32(0x1E, 0x1A, 0x2E, 0xFF), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(label.rectTransform);
            level = UIKit.Text(slot.transform, "", 26, UIKit.TextColor, TextAnchor.LowerRight, FontStyle.Bold);
            UIKit.Stretch(level.rectTransform, 0, 6, 0, 2);
            var shadow = level.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0, 0, 0, 0.8f);
        }

        static Text Counter(RectTransform c, float x, Color color, ShapeType shape)
        {
            var icon = UIKit.Image(c, "Icon", color, ShapeLibrary.Get(shape));
            UIKit.Place(icon.rectTransform, x - 38, 290, 34, 34);
            var t = UIKit.Text(c, "0", 36, UIKit.TextColor, TextAnchor.MiddleLeft);
            UIKit.Place(t.rectTransform, x + 32, 290, 100, 44);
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
                familiarBadge.color = familiar.Def.color;
                familiarLabel.text = familiar.Def.shortName;
                familiarLevel.text = familiar.Level.ToString();
            }

            for (int i = 0; i < Slots; i++)
            {
                bool hasW = i < slotWeapons.Count;
                weaponSlots[i].color = hasW ? slotWeapons[i].Def.color : new Color(0.1f, 0.08f, 0.16f, 0.6f);
                weaponLabels[i].text = hasW ? slotWeapons[i].Def.shortName : "";
                weaponLevels[i].text = hasW ? slotWeapons[i].Level.ToString() : "";
                bool hasP = i < inv.Passives.Count;
                passiveSlots[i].color = hasP ? inv.Passives[i].def.color : new Color(0.1f, 0.08f, 0.16f, 0.6f);
                passiveLabels[i].text = hasP ? inv.Passives[i].def.shortName : "";
                passiveLevels[i].text = hasP ? inv.Passives[i].level.ToString() : "";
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
                float w = ((RectTransform)xpFill.parent).rect.width - 160f;
                xpFill.sizeDelta = new Vector2(w * p, xpFill.sizeDelta.y);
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
                if (!Mathf.Approximately(f, lastBoss)) { lastBoss = f; bossFill.anchorMax = new Vector2(f, 1); }
            }
        }
    }
}
