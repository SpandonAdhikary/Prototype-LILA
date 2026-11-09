using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>Dimmed overlay with "Level up!" and 3 cards stacked vertically (about 900 x 280 each).</summary>
    public class LevelUpUI : MonoBehaviour
    {
        GameObject root;
        Text title;
        readonly List<GameObject> cardObjects = new List<GameObject>();
        Action<Card> onPick;
        Action onReroll;
        Button rerollButton;
        Text rerollLabel;
        float openedAt;

        public static LevelUpUI Create(RectTransform column)
        {
            var ui = column.gameObject.AddComponent<LevelUpUI>();
            var dim = UIKit.Panel(column, "LevelUp", new Color(0.04f, 0.03f, 0.08f, 0.82f));
            ui.root = dim.gameObject;
            ui.title = UIKit.Text(dim.transform, "Level up!", 110, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(ui.title.rectTransform, 540, 480, 1000, 160);
            ui.rerollButton = UIKit.Button(dim.transform, "Reroll", UIKit.Secondary, () =>
            {
                if (Time.unscaledTime - ui.openedAt < 0.25f) return;
                ui.onReroll?.Invoke();
            }, 52);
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
            title.text = $"Level up!  Lv {level}";
            for (int i = 0; i < cards.Count; i++) cardObjects.Add(BuildCard(cards[i], 700 + i * 310));
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            openedAt = Time.unscaledTime;
        }

        public void Hide() => root.SetActive(false);

        GameObject BuildCard(Card c, float y)
        {
            var btn = UIKit.Button(root.transform, "", UIKit.CardColor, null, 10);
            var rt = (RectTransform)btn.transform;
            UIKit.Place(rt, 540, y, 900, 280);
            bool evo = c.Type == CardType.Evolution;
            var outline = btn.gameObject.AddComponent<Outline>();
            outline.effectColor = evo ? UIKit.Gold : UIKit.WithAlpha(c.Color, 0.9f);
            outline.effectDistance = evo ? new Vector2(10, -10) : new Vector2(4, -4);
            if (evo) btn.GetComponent<Image>().color = new Color32(0x4A, 0x3A, 0x1E, 0xFF);

            var icon = UIKit.Image(btn.transform, "Icon", c.Color);
            UIKit.Place(icon.rectTransform, 140, 140, 190, 190);
            var iconText = UIKit.Text(icon.transform, c.ShortName, 64, new Color32(0x1E, 0x1A, 0x2E, 0xFF), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(iconText.rectTransform);

            var name = UIKit.Text(btn.transform, c.Title, 58, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(name.rectTransform, 590, 70, 580, 70);
            var lvl = UIKit.Text(btn.transform, c.LevelText, evo ? 34 : 42,
                c.Type == CardType.NewWeapon || c.Type == CardType.NewPassive || evo ? UIKit.Gold : UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(lvl.rectTransform, 590, 135, 580, 56);
            var desc = UIKit.Text(btn.transform, c.Description, 40, UIKit.TextColor, TextAnchor.UpperLeft);
            UIKit.Place(desc.rectTransform, 590, 210, 580, 100);

            btn.onClick.AddListener(() =>
            {
                // Ignore taps in the first 0.25 s so a held drag can't pick a card by accident.
                if (Time.unscaledTime - openedAt < 0.25f) return;
                onPick?.Invoke(c);
            });
            return btn.gameObject;
        }
    }
}
