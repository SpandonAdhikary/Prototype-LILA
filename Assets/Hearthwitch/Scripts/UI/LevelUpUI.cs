using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Level-up: an ink veil and vignette, a bronze "Level up" plaque with the new level on a hanging iron tag, and
    /// up to 3 full-width cards (960 wide, height fitted to the tallest card's text) centred between the plaque and
    /// Reroll. Cards by kind: scorched parchment (upgrade, tea), teal-edged parchment with a NEW tab (new item),
    /// white-hot frame with a breathing gold light (evolution). Each card has an icon plate (gold weapons, teal
    /// passives), an iron type tag, level pips (current, white-hot next), its text and a 1/2/3 keycap.
    /// Keys 1, 2, 3 (or numpad) pick a card, R rerolls.
    /// </summary>
    public class LevelUpUI : MonoBehaviour
    {
        // layout in reference units (1080 x 1920, origin top-left), every value a whole UIKit.Px
        const float CardX = 540f, CardW = 960f, Inset = 44f, PlateSize = 176f, ColX = 248f, ColR = 916f, KeySize = 64f;
        const float ColW = ColR - ColX;                       // 668: the text column beside the plate
        const float TitleW = ColR - KeySize - 16f - ColX;     // 588: the title stops short of the keycap
        const float HintWRoomy = CardW - 2f * Inset;          // 872: under a divider, the full inner width
        const float HintWCompact = CardW - 2f * Inset - 40f;  // 832: beside a pip
        const float PillH = 56f, RowGap = 8f, DescGap = 12f, HintGap = 12f, DividerH = 28f;
        const float HeaderY = 172f, StackTop = 316f, StackBottom = 1640f, RerollY = 1740f, Gap = 40f, MinCardH = 288f;
        const float FirstCard = 0.08f, Stagger = 0.07f, Slide = 0.24f;

        static readonly Color InkBrown = new Color32(0x5A, 0x3E, 0x24, 0xFF);

        struct Plan
        {
            public float TitleH, DescH, TopH, HintH, ContentH;
            public string Hint;
            public bool HintLit;
        }

        GameObject root;
        RectTransform back, deck;
        Text levelLabel, measure;
        readonly List<GameObject> spawned = new List<GameObject>();
        readonly List<Button> cardButtons = new List<Button>();
        readonly List<Card> shown = new List<Card>();
        readonly List<Plan> plans = new List<Plan>();
        Action<Card> onPick;
        Action onReroll;
        Button rerollButton;
        Text rerollLabel;
        float openedAt;

        public static LevelUpUI Create(RectTransform column)
        {
            var ui = column.gameObject.AddComponent<LevelUpUI>();
            var veil = UIKit.Veil(column, "LevelUp", 0.84f);
            ui.root = veil.gameObject;
            veil.gameObject.AddComponent<Appear>();
            UIKit.Vignette(veil.transform, 0.9f);
            ui.back = UIKit.Stretch(UIKit.NewRect("Back", veil.transform)); // evolution glows, behind every card

            // header: a breathing gold light, the plaque, and the new level on an iron tag tucked under it
            var head = UIKit.Stretch(UIKit.NewRect("Head", veil.transform));
            var light = UIKit.Glow(head, UIKit.WithAlpha(UIKit.HearthGold, 0.3f), CardX, HeaderY, 384f);
            UIKit.Place(light.rectTransform, CardX, HeaderY, 768f, 384f);
            light.gameObject.AddComponent<Breathe>();
            var chip = UIKit.FramedImage(head, "Level", UIKit.Frame.IronGold);
            UIKit.Place(chip.rectTransform, CardX, HeaderY + 74f, 208f, 64f); // 8 units under the 100-tall plaque
            UIKit.Raise(chip, 2);
            ui.levelLabel = UIKit.Text(chip.transform, "Lv 1", 40, UIKit.HearthGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(ui.levelLabel.rectTransform, 8f, 8f, 0f, 0f);
            UIKit.Header(head, "Level up", CardX, HeaderY, 60);
            UIKit.RevealIn(head, 0f, Slide, -40f);

            ui.deck = UIKit.Stretch(UIKit.NewRect("Cards", veil.transform));

            ui.rerollButton = UIKit.Button(veil.transform, "Reroll", UIKit.Secondary, ui.Reroll, 50);
            UIKit.Place((RectTransform)ui.rerollButton.transform, CardX, RerollY, 520f, 120f);
            var colors = ui.rerollButton.colors;
            colors.disabledColor = new Color(0.62f, 0.62f, 0.66f, 1f); // "Reroll (0)" stays readable
            ui.rerollButton.colors = colors;
            ui.rerollLabel = UIKit.ButtonLabel(ui.rerollButton);
            UIKit.RevealIn(ui.rerollButton, FirstCard + 3 * Stagger + 0.04f, Slide, -40f);

            // a hidden text used only to measure wrapped heights and widths before the cards are built
            ui.measure = UIKit.Text(veil.transform, "", 36, UIKit.Ink);
            ui.measure.name = "Measure";
            ui.measure.enabled = false;

            ui.root.SetActive(false);
            return ui;
        }

        public bool IsOpen => root.activeSelf;

        public void Show(List<Card> cards, int level, Action<Card> pick, int rerollsLeft, Action reroll)
        {
            onPick = pick;
            onReroll = reroll;
            rerollLabel.text = $"Reroll ({rerollsLeft})";
            rerollButton.interactable = rerollsLeft > 0;
            levelLabel.text = $"Lv {level}";
            foreach (var o in spawned)
                if (o != null) { o.SetActive(false); Destroy(o); }
            spawned.Clear();
            cardButtons.Clear();
            shown.Clear();
            if (cards != null)
                foreach (var c in cards) if (c != null) shown.Add(c);
            // active first: text measurement needs the canvas
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            Layout();
            openedAt = Time.unscaledTime;
        }

        public void Hide() => root.SetActive(false);

        // Ignore picks in the first 0.25 s so a held drag or key can't pick a card by accident.
        /// <summary>Taps are ignored this long after the cards open (longer right after the evolution reveal, whose closing tap may repeat).</summary>
        public float ReadyDelay = 0.25f;
        bool Ready => Time.unscaledTime - openedAt >= ReadyDelay;

        void Pick(int index)
        {
            if (!Ready || !root.activeSelf || index < 0 || index >= shown.Count) return;
            if (index < cardButtons.Count && cardButtons[index] != null)
            {
                // the hover feel would fight the punch for the scale; the card is rebuilt on the next Show anyway
                var feel = cardButtons[index].GetComponent<ButtonFeel>();
                if (feel != null) feel.enabled = false;
                UIKit.Punch(cardButtons[index], 0.06f, 0.16f);
            }
            onPick?.Invoke(shown[index]);
        }

        void Reroll()
        {
            if (!Ready || !rerollButton.interactable) return;
            onReroll?.Invoke();
        }

        void Update()
        {
            if (!root.activeSelf) return;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            int n = kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame ? 0
                  : kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame ? 1
                  : kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame ? 2 : -1;
            if (n >= 0 && n < shown.Count) { Pick(n); return; }
            if (kb.rKey.wasPressedThisFrame) Reroll();
        }

        // ---------------------------------------------------------------- layout

        /// <summary>All cards share the tallest card's height; if the stack is too tall for the space, evolution
        /// hints lose their divider; the stack is centred between the plaque and Reroll.</summary>
        void Layout()
        {
            int n = shown.Count;
            if (n == 0) return;
            float avail = StackBottom - StackTop;
            bool roomy = true;
            float cardH = PlanAll(true);
            if (n * cardH + (n - 1) * Gap > avail) { roomy = false; cardH = PlanAll(false); }
            float gap = n * cardH + (n - 1) * Gap > avail ? 32f : Gap;
            float total = n * cardH + (n - 1) * gap;
            float top = StackTop + Mathf.Max(0f, Snap4((avail - total) / 2f));
            for (int i = 0; i < n; i++)
                BuildCard(shown[i], i, top + i * (cardH + gap) + cardH / 2f, cardH, plans[i], roomy);
        }

        float PlanAll(bool roomy)
        {
            plans.Clear();
            float tallest = MinCardH;
            foreach (var c in shown)
            {
                var p = PlanFor(c, roomy);
                plans.Add(p);
                tallest = Mathf.Max(tallest, Ceil8(p.ContentH + 2f * Inset));
            }
            return tallest;
        }

        Plan PlanFor(Card c, bool roomy)
        {
            var p = new Plan();
            p.TitleH = Mathf.Max(KeySize, Ceil8(MeasureH(c.Title, 50, true, TitleW)));
            p.DescH = Ceil8(MeasureH(c.Description, 36, false, ColW));
            float column = p.TitleH + RowGap + PillH + (p.DescH > 0f ? DescGap + p.DescH : 0f);
            p.TopH = Mathf.Max(column, PlateSize);
            bool lit;
            p.Hint = HintFor(c, out lit);
            p.HintLit = lit;
            p.HintH = string.IsNullOrEmpty(p.Hint) ? 0f : Ceil8(MeasureH(p.Hint, 36, false, roomy ? HintWRoomy : HintWCompact));
            p.ContentH = p.TopH + (p.HintH > 0f ? HintGap + (roomy ? DividerH + RowGap : 0f) + p.HintH : 0f);
            return p;
        }

        void BuildCard(Card c, int index, float cy, float cardH, Plan p, bool roomy)
        {
            bool evo = c.Type == CardType.Evolution;
            bool isNew = c.Type == CardType.NewWeapon || c.Type == CardType.NewPassive;
            bool passive = c.Type == CardType.PassiveUpgrade || c.Type == CardType.NewPassive;
            bool tea = c.Type == CardType.Tea;
            float delay = FirstCard + index * Stagger;

            if (evo)
            {
                // white-hot light behind the card (an ellipse in whole pixels: 6 x 3 units per glow texel at 1152 x 576)
                float gh = Mathf.Ceil((cardH + 160f) / 192f) * 192f;
                var g = UIKit.Glow(back, UIKit.WithAlpha(UIKit.HearthGold, 0.5f), CardX, cy, 192f);
                UIKit.Place(g.rectTransform, CardX, cy, 1152f, gh);
                var breathe = g.gameObject.AddComponent<Breathe>();
                breathe.Min = 0.5f;
                breathe.Period = 1.8f;
                UIKit.RevealIn(g, delay, Slide, -60f);
                spawned.Add(g.gameObject);
            }

            var btn = UIKit.Button(deck, "", UIKit.Secondary, null, 10);
            var img = btn.GetComponent<Image>();
            UIKit.Framed(img, evo ? UIKit.Frame.Evo : isNew ? UIKit.Frame.ParchmentNew : UIKit.Frame.Parchment);
            if (evo) btn.gameObject.AddComponent<HotFlicker>();
            UIKit.Place((RectTransform)btn.transform, CardX, cy, CardW, cardH);
            btn.name = "Card_" + (index + 1);
            var card = btn.transform;

            // content is centred vertically when this card is shorter than the tallest
            float y0 = Inset + Mathf.Max(0f, Snap4((cardH - 2f * Inset - p.ContentH) / 2f));

            // icon plate: gold for weapons, teal for passives, dim iron for tea, a faint family light behind the icon
            var plate = UIKit.FramedImage(card, "Plate", tea ? UIKit.Frame.Slot : passive ? UIKit.Frame.SlotTeal : UIKit.Frame.SlotGold);
            UIKit.Place(plate.rectTransform, Inset + PlateSize / 2f, y0 + PlateSize / 2f, PlateSize, PlateSize);
            Color family = passive ? UIKit.WitchTeal : evo ? UIKit.GoldLight : UIKit.HearthGold;
            UIKit.Glow(plate.transform, UIKit.WithAlpha(family, evo ? 0.4f : 0.25f), PlateSize / 2f, PlateSize / 2f, 192f);
            if (tea) UIKit.IconImage(plate.transform, UIKit.Icon.Cure, PlateSize / 2f, PlateSize / 2f, 12f);
            else UIKit.ItemIcon(plate.transform, IconId(c), c.ShortName, c.Color, 8f); // 16 px at 8 units = 128

            // title, beside the plate and short of the keycap
            var title = UIKit.Text(card, c.Title, 50, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(title.rectTransform, ColX + TitleW / 2f, y0 + p.TitleH / 2f, TitleW, p.TitleH);

            // iron type tag, then level pips (filled = now, white-hot = the level this card gives)
            float rowY = y0 + p.TitleH + RowGap + PillH / 2f;
            string kind = KindLabel(c);
            float pillW = Ceil8(MeasureW(kind, 40, true) + 40f);
            var pill = UIKit.FramedImage(card, "Tag", UIKit.Frame.IronGold);
            UIKit.Place(pill.rectTransform, ColX + pillW / 2f, rowY, pillW, PillH);
            UIKit.Raise(pill, 1);
            var pillText = UIKit.Text(pill.transform, kind, 40, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(pillText.rectTransform);
            float after = ColX + pillW + 20f;
            int filled, total;
            if (Levels(c, out filled, out total))
                UIKit.Pips(card, after + total * 16f, rowY, filled, total, UIKit.Px, passive ? UIKit.PipKind.Teal : UIKit.PipKind.Gold, filled);
            else if (!evo && !tea && !string.IsNullOrEmpty(c.LevelText) && MeasureW(c.LevelText, 36, false) <= ColR - after)
            {
                // levels unknown: the card's own level line, in ink-brown
                var lv = UIKit.Text(card, c.LevelText, 36, InkBrown, TextAnchor.MiddleLeft);
                UIKit.Place(lv.rectTransform, after + (ColR - after) / 2f, rowY, ColR - after, PillH);
            }

            if (p.DescH > 0f)
            {
                float descY = y0 + p.TitleH + RowGap + PillH + DescGap;
                var desc = UIKit.Text(card, c.Description, 36, UIKit.Ink, TextAnchor.UpperLeft);
                UIKit.Place(desc.rectTransform, ColX + ColW / 2f, descY + p.DescH / 2f, ColW, p.DescH);
            }

            if (p.HintH > 0f)
            {
                // the evolution this card feeds: Ink when its pair is owned, ink-brown when not
                float hy = y0 + p.TopH + HintGap;
                Color hintColor = p.HintLit ? UIKit.Ink : InkBrown;
                var pipKind = p.HintLit ? UIKit.PipKind.Gold : UIKit.PipKind.Empty;
                if (roomy)
                {
                    UIKit.Divider(card, CardW / 2f, hy + DividerH / 2f, HintWRoomy, pipKind);
                    var hint = UIKit.Text(card, p.Hint, 36, hintColor, TextAnchor.UpperCenter);
                    UIKit.Place(hint.rectTransform, CardW / 2f, hy + DividerH + RowGap + p.HintH / 2f, HintWRoomy, p.HintH);
                }
                else
                {
                    var pip = UIKit.Image(card, "HintPip", Color.white, UIKit.PipSprite(pipKind));
                    UIKit.Place(pip.rectTransform, Inset + 14f, hy + 22f, 28f, 28f);
                    var hint = UIKit.Text(card, p.Hint, 36, hintColor, TextAnchor.UpperLeft);
                    UIKit.Place(hint.rectTransform, Inset + 40f + HintWCompact / 2f, hy + p.HintH / 2f, HintWCompact, p.HintH);
                }
            }

            // keycap: the key that picks it, top-right inside the frame
            var key = UIKit.FramedImage(card, "Key", UIKit.Frame.Slot);
            UIKit.Place(key.rectTransform, ColR - KeySize / 2f, y0 + KeySize / 2f, KeySize, KeySize);
            var keyText = UIKit.Text(key.transform, (index + 1).ToString(), 40, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(keyText.rectTransform);

            if (isNew)
            {
                // a teal-rimmed iron tab breaking the top-left of the frame
                float tabW = Ceil8(MeasureW("New", 40, true) + 40f);
                var tab = UIKit.FramedImage(card, "NewTab", UIKit.Frame.SlotTeal);
                UIKit.Place(tab.rectTransform, Inset + tabW / 2f, 0f, tabW, PillH);
                UIKit.Raise(tab, 2);
                var tabText = UIKit.Text(tab.transform, "New", 40, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIKit.Stretch(tabText.rectTransform);
            }

            btn.onClick.AddListener(() => Pick(index));
            UIKit.RevealIn(btn, delay, Slide, -60f);
            spawned.Add(btn.gameObject);
            cardButtons.Add(btn);
        }

        // ---------------------------------------------------------------- card facts

        static string KindLabel(Card c)
        {
            switch (c.Type)
            {
                case CardType.Evolution: return "Evolution";
                case CardType.Tea: return "Heal";
                case CardType.PassiveUpgrade:
                case CardType.NewPassive: return "Passive";
                default: return "Weapon";
            }
        }

        /// <summary>Current and max level for the pips, or false when unknown (no def, not owned, odd data).</summary>
        static bool Levels(Card c, out int filled, out int total)
        {
            filled = 0;
            total = 0;
            var inv = RunContext.Inventory;
            switch (c.Type)
            {
                case CardType.WeaponUpgrade:
                    if (c.Weapon == null || c.Weapon.levels == null || inv == null) return false;
                    var owned = inv.Get(c.Weapon);
                    if (owned == null) return false;
                    filled = owned.Level;
                    total = c.Weapon.MaxLevel;
                    break;
                case CardType.NewWeapon:
                    if (c.Weapon == null || c.Weapon.levels == null) return false;
                    total = c.Weapon.MaxLevel;
                    break;
                case CardType.PassiveUpgrade:
                    if (c.Passive == null || inv == null) return false;
                    var slot = inv.Get(c.Passive);
                    if (slot == null) return false;
                    filled = slot.level;
                    total = c.Passive.maxLevel;
                    break;
                case CardType.NewPassive:
                    if (c.Passive == null) return false;
                    total = c.Passive.maxLevel;
                    break;
                default:
                    return false;
            }
            return total > 0 && total <= 10 && filled >= 0 && filled < total;
        }

        /// <summary>The line under the card: its evolution hint, or an evolution's recipe.</summary>
        static string HintFor(Card c, out bool lit)
        {
            lit = c.EvoHintActive;
            if (!string.IsNullOrEmpty(c.EvoHint)) return c.EvoHint;
            if (c.Type == CardType.Evolution && c.Weapon != null && c.Weapon.evolvesInto != null && c.Weapon.evolutionPassive != null)
            {
                lit = true;
                return $"From {c.Weapon.displayName} + {c.Weapon.evolutionPassive.displayName}";
            }
            return null;
        }

        static string IconId(Card c)
        {
            if (c.Weapon != null)
            {
                // a real evolution card carries the base weapon; show what it becomes
                if (c.Type == CardType.Evolution && c.Weapon.evolvesInto != null) return c.Weapon.evolvesInto.id;
                return c.Weapon.id;
            }
            if (c.Passive != null) return c.Passive.id;
            return null;
        }

        // ---------------------------------------------------------------- measuring

        void Prepare(string s, int size, bool display, float width)
        {
            var f = display ? UIKit.DisplayFont : UIKit.BodyFont;
            measure.font = f;
            measure.fontSize = UIKit.Snap(size, f);
            measure.fontStyle = !f.dynamic || !display ? FontStyle.Normal : FontStyle.Bold;
            measure.text = s;
            measure.rectTransform.sizeDelta = new Vector2(width, 100f);
        }

        float MeasureH(string s, int size, bool display, float width)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            Prepare(s, size, display, width);
            return Mathf.Max(measure.preferredHeight, measure.fontSize * 1.1f);
        }

        float MeasureW(string s, int size, bool display)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            Prepare(s, size, display, 4000f);
            return measure.preferredWidth;
        }

        static float Ceil8(float v) => Mathf.Ceil(v / 8f) * 8f;
        static float Snap4(float v) => Mathf.Round(v / UIKit.Px) * UIKit.Px;
    }
}
