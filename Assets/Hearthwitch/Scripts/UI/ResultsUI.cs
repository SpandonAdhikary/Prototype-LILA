using System;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Results: "Victory" or "Defeat", time survived, kills, level reached, then ingredients gained and
    /// infected villagers rescued counting up over 1.5 s (unscaled time). Village (primary) and Retry.
    /// </summary>
    public class ResultsUI : MonoBehaviour
    {
        const float CountSeconds = 1.5f;
        Text herbText, mushText, crystalText, rescuedText;
        RunResult result;
        float shownAt = -1f;

        public static ResultsUI Show(RectTransform column, RunResult r, Action village, Action retry)
        {
            var dim = UIKit.Panel(column, "Results", new Color(0.04f, 0.03f, 0.08f, 0.9f));
            dim.transform.SetAsLastSibling();
            var ui = dim.gameObject.AddComponent<ResultsUI>();
            ui.result = r;

            var title = UIKit.Text(dim.transform, r.victory ? "Victory" : "Defeat", 140,
                r.victory ? UIKit.Gold : (Color)new Color32(0xE8, 0x6F, 0x6F, 0xFF), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 330, 1000, 200);
            var sub = UIKit.Text(dim.transform, r.victory ? "The Blightbloom Stag falls. Briar Meadow is safe." : "The Blight overwhelmed you.", 44, UIKit.Muted);
            UIKit.Place(sub.rectTransform, 540, 450, 1000, 70);

            Row(dim.transform, 560, "Time survived", UIKit.Clock(r.seconds));
            Row(dim.transform, 635, "Infected cured", r.kills.ToString());
            Row(dim.transform, 710, "Level reached", r.level.ToString());
            Row(dim.transform, 785, "Level at boss", r.levelAtBoss > 0 ? $"{r.levelAtBoss}  ({r.xpAtBoss} XP)" : "-");

            var gained = UIKit.Text(dim.transform, "Brought home", 48, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(gained.rectTransform, 540, 920, 1000, 70);
            ui.herbText = Counter(dim.transform, 300, UIKit.HerbColor, ShapeType.Circle);
            ui.mushText = Counter(dim.transform, 540, UIKit.MushroomColor, ShapeType.Circle);
            ui.crystalText = Counter(dim.transform, 780, UIKit.CrystalColor, ShapeType.Diamond);
            var rescuedLabel = UIKit.Text(dim.transform, "Infected villagers rescued", 44, UIKit.Muted);
            UIKit.Place(rescuedLabel.rectTransform, 540, 1130, 1000, 60);
            ui.rescuedText = UIKit.Text(dim.transform, "0", 90, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(ui.rescuedText.rectTransform, 540, 1220, 600, 110);

            var villageBtn = UIKit.Button(dim.transform, "Village", UIKit.Primary, () => village(), 64);
            UIKit.Place((RectTransform)villageBtn.transform, 540, 1500, 620, 150);
            var retryBtn = UIKit.Button(dim.transform, "Retry", UIKit.Secondary, () => retry(), 56);
            UIKit.Place((RectTransform)retryBtn.transform, 540, 1690, 620, 130);

            ui.shownAt = Time.unscaledTime;
            return ui;
        }

        static void Row(Transform parent, float y, string label, string value)
        {
            var l = UIKit.Text(parent, label, 50, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(l.rectTransform, 400, y, 520, 70);
            var v = UIKit.Text(parent, value, 50, UIKit.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(v.rectTransform, 700, y, 420, 70);
        }

        static Text Counter(Transform parent, float x, Color color, ShapeType shape)
        {
            var icon = UIKit.Image(parent, "Icon", color, ShapeLibrary.Get(shape));
            UIKit.Place(icon.rectTransform, x - 55, 1020, 60, 60);
            var t = UIKit.Text(parent, "0", 60, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, x + 55, 1020, 140, 80);
            return t;
        }

        void Update()
        {
            if (shownAt < 0f) return;
            float k = Mathf.Clamp01((Time.unscaledTime - shownAt) / CountSeconds);
            herbText.text = Mathf.RoundToInt(result.herbs * k).ToString();
            mushText.text = Mathf.RoundToInt(result.mushrooms * k).ToString();
            crystalText.text = Mathf.RoundToInt(result.crystals * k).ToString();
            rescuedText.text = Mathf.RoundToInt(result.infectedRescued * k).ToString();
            if (k >= 1f) shownAt = -1f;
        }
    }
}
