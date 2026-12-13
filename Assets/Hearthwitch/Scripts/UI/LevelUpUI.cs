using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Ink veil with "Level up!" and 3 scorched-parchment cards stacked vertically (900 x 280 each) in iron frames;
    /// evolution cards burn white-hot with a teal-gold flicker. Keys 1, 2, 3 pick a card, R rerolls.
    /// </summary>
    public class LevelUpUI : MonoBehaviour
    {
        GameObject root;
        Text title;
        readonly List<GameObject> cardObjects = new List<GameObject>();
        readonly List<Card> shown = new List<Card>();
        Action<Card> onPick;
        Action onReroll;
        Button rerollButton;
        Text rerollLabel;
        float openedAt;

        static readonly Color InkBrown = new Color32(0x5A, 0x3E, 0x24, 0xFF);

        public static LevelUpUI Create(RectTransform column)
        {
            var ui = column.gameObject.AddComponent<LevelUpUI>();
            var veil = UIKit.Veil(column, "LevelUp", 0.8f);
            ui.root = veil.gameObject;
            veil.gameObject.AddComponent<Appear>();
            ui.title = UIKit.Text(veil.transform, "Level up!", 110, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(ui.title.rectTransform, 540, 480, 1000, 160);
            UIKit.InkOutline(ui.title);
            ui.rerollButton = UIKit.Button(veil.transform, "Reroll", UIKit.Secondary, ui.Reroll, 50);
            UIKit.Place((RectTransform)ui.rerollButton.transform, 540, 1640, 520, 130);
            ui.rerollLabel = UIKit.ButtonLabel(ui.rerollButton);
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
            foreach (var o in cardObjects) Destroy(o);
            cardObjects.Clear();
            shown.Clear();
            shown.AddRange(cards);
            title.text = $"Level up!  Lv {level}";
            for (int i = 0; i < cards.Count; i++) cardObjects.Add(BuildCard(cards[i], i, 700 + i * 310));
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            openedAt = Time.unscaledTime;
        }

        public void Hide() => root.SetActive(false);

        // Ignore picks in the first 0.25 s so a held drag or key can't pick a card by accident.
        bool Ready => Time.unscaledTime - openedAt >= 0.25f;

        void Pick(Card c)
        {
            if (!Ready || !root.activeSelf) return;
            onPick?.Invoke(c);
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
            if (n >= 0 && n < shown.Count) { Pick(shown[n]); return; }
            if (kb.rKey.wasPressedThisFrame) Reroll();
        }

        GameObject BuildCard(Card c, int index, float y)
        {
            bool evo = c.Type == CardType.Evolution;
            bool isNew = c.Type == CardType.NewWeapon || c.Type == CardType.NewPassive;
            var btn = UIKit.Button(root.transform, "", UIKit.Secondary, null, 10);
            var img = btn.GetComponent<Image>();
            UIKit.Framed(img, evo ? UIKit.Frame.Evo : UIKit.Frame.Parchment);
            if (evo) btn.gameObject.AddComponent<HotFlicker>();
            var rt = (RectTransform)btn.transform;
            UIKit.Place(rt, 540, y, 900, 280);
            btn.name = "Card_" + (index + 1);

            // icon in a dark iron plate
            var plate = UIKit.FramedImage(btn.transform, "Plate", UIKit.Frame.Slot);
            UIKit.Place(plate.rectTransform, 140, 140, 180, 180);
            UIKit.ItemIcon(plate.transform, IconId(c), c.ShortName, c.Color, 12f);

            bool hint = !string.IsNullOrEmpty(c.EvoHint);
            // text column from x 270 to 850, inside the frame; with an evolution hint the description drops to the small body size
            var name = UIKit.Text(btn.transform, c.Title, 40, UIKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(name.rectTransform, 560, 50, 580, 56);
            var tag = UIKit.Text(btn.transform, c.LevelText, 27, evo ? (Color)new Color32(0x12, 0x70, 0x66, 0xFF) : isNew ? (Color)new Color32(0x8A, 0x5A, 0x10, 0xFF) : InkBrown,
                TextAnchor.MiddleLeft, isNew || evo ? FontStyle.Bold : FontStyle.Normal);
            UIKit.Place(tag.rectTransform, 560, 94, 580, 40);
            var desc = UIKit.Text(btn.transform, c.Description, hint ? 27 : 36, UIKit.Ink, TextAnchor.UpperLeft);
            UIKit.Place(desc.rectTransform, 560, hint ? 152 : 186, 580, hint ? 72 : 148);
            if (hint)
            {
                // Evolution hint: gold-dark when the other half of the pair is already owned.
                var h = UIKit.Text(btn.transform, c.EvoHint, 27, c.EvoHintActive ? (Color)new Color32(0x8A, 0x5A, 0x10, 0xFF) : InkBrown, TextAnchor.MiddleLeft);
                h.alignment = TextAnchor.LowerLeft; // a long hint wraps upward, ending above the frame
                UIKit.Place(h.rectTransform, 560, 216, 580, 72);
            }
            // the key that picks it
            var key = UIKit.Text(btn.transform, (index + 1).ToString(), 30, InkBrown, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(key.rectTransform, 840, 50, 40, 40);

            btn.onClick.AddListener(() => Pick(c));
            return btn.gameObject;
        }

        static string IconId(Card c)
        {
            if (c.Weapon != null) return c.Weapon.id;
            if (c.Passive != null) return c.Passive.id;
            return null;
        }
    }
}
