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
            var veil = UIKit.Veil(column, "Pause", 0.8f);
            ui.root = veil.gameObject;
            veil.gameObject.AddComponent<Appear>();
            UIKit.Sheet(veil.transform, "Sheet", 540, 930, 760, 640);
            var title = UIKit.Text(veil.transform, "Paused", 120, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 730, 700, 150);
            var resumeBtn = UIKit.Button(veil.transform, "Resume", UIKit.Primary, () => resume(), 64);
            UIKit.Place((RectTransform)resumeBtn.transform, 540, 920, 600, 150);
            var quitBtn = UIKit.Button(veil.transform, "Quit run", UIKit.Secondary, () => ui.confirm.SetActive(true), 56);
            UIKit.Place((RectTransform)quitBtn.transform, 540, 1100, 600, 130);

            var box = UIKit.Veil(veil.transform, "Confirm", 0.9f);
            ui.confirm = box.gameObject;
            box.gameObject.AddComponent<Appear>();
            UIKit.Sheet(box.transform, "Sheet", 540, 940, 880, 700, UIKit.Frame.Danger);
            var head = UIKit.Text(box.transform, "Quit this run?", 70, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(head.rectTransform, 540, 700, 800, 100);
            var q = UIKit.Text(box.transform, "Ingredients and villagers from it are lost.", 45, UIKit.Muted);
            UIKit.Place(q.rectTransform, 540, 810, 760, 130);
            var no = UIKit.Button(box.transform, "Keep playing", UIKit.Primary, () => ui.confirm.SetActive(false), 56);
            UIKit.Place((RectTransform)no.transform, 540, 980, 600, 140);
            var yes = UIKit.Button(box.transform, "Quit", UIKit.Danger, () => quit(), 56);
            UIKit.Place((RectTransform)yes.transform, 540, 1150, 600, 130);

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
