using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Menu scene. M0 placeholder: title, Play (loads Run) and a disabled Village button.
    /// The Village and Cauldron panels arrive in M6 and M7.
    /// </summary>
    public class MenuController : MonoBehaviour
    {
        void Start()
        {
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x24, 0x1F, 0x38, 0xFF);
            cam.gameObject.AddComponent<AspectCamera>();

            var column = UIKit.CreateColumn("MenuCanvas", 0);
            var title = UIKit.Text(column, "Hearthwitch", 130, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 520, 1000, 200);
            var sub = UIKit.Text(column, "Prototype", 56, UIKit.Muted);
            UIKit.Place(sub.rectTransform, 540, 650, 1000, 80);

            var play = UIKit.Button(column, "Play", UIKit.Primary, () => SceneManager.LoadScene(SceneNames.Run), 72);
            UIKit.Place((RectTransform)play.transform, 540, 1100, 640, 160);

            var village = UIKit.Button(column, "Village", UIKit.Secondary, null, 64);
            UIKit.Place((RectTransform)village.transform, 540, 1300, 640, 140);
            village.interactable = false;

            var note = UIKit.Text(column, "M0 build: Village arrives in M6", 40, UIKit.Muted);
            UIKit.Place(note.rectTransform, 540, 1800, 1000, 60);
        }
    }
}
