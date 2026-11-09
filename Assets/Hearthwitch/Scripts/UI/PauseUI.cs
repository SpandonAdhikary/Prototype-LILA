using System;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>Pause overlay: Resume, and Quit with a confirmation (the run's loot is lost).</summary>
    public class PauseUI : MonoBehaviour
    {
        GameObject root, confirm;

        public static PauseUI Create(RectTransform column, Action resume, Action quit)
        {
            var ui = column.gameObject.AddComponent<PauseUI>();
            var dim = UIKit.Panel(column, "Pause", new Color(0.04f, 0.03f, 0.08f, 0.82f));
            ui.root = dim.gameObject;
            var title = UIKit.Text(dim.transform, "Paused", 120, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 620, 1000, 180);
            var resumeBtn = UIKit.Button(dim.transform, "Resume", UIKit.Primary, () => resume(), 64);
            UIKit.Place((RectTransform)resumeBtn.transform, 540, 960, 620, 150);
            var quitBtn = UIKit.Button(dim.transform, "Quit run", UIKit.Secondary, () => ui.confirm.SetActive(true), 56);
            UIKit.Place((RectTransform)quitBtn.transform, 540, 1150, 620, 130);

            var box = UIKit.Panel(dim.transform, "Confirm", new Color(0.04f, 0.03f, 0.08f, 0.92f));
            ui.confirm = box.gameObject;
            var q = UIKit.Text(box.transform, "Quit this run?\nIngredients and villagers from it are lost.", 54, UIKit.TextColor);
            UIKit.Place(q.rectTransform, 540, 760, 960, 200);
            var yes = UIKit.Button(box.transform, "Quit", new Color32(0xB0, 0x40, 0x48, 0xFF), () => quit(), 60);
            UIKit.Place((RectTransform)yes.transform, 540, 1000, 560, 140);
            var no = UIKit.Button(box.transform, "Keep playing", UIKit.Secondary, () => ui.confirm.SetActive(false), 52);
            UIKit.Place((RectTransform)no.transform, 540, 1180, 560, 130);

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
        }

        public void Hide() => root.SetActive(false);
    }
}
