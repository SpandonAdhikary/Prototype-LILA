using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Run scene. M0 placeholder: orthographic camera (size 6) over the tiled meadow,
    /// the witch as a static shape, and a button back to the menu. The run itself arrives in M1 to M5.
    /// </summary>
    public class RunController : MonoBehaviour
    {
        void Start()
        {
            var db = GameServices.Instance != null ? GameServices.Instance.Database : null;
            var cfg = db != null ? db.balance : null;

            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.orthographicSize = 6f;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x3E, 0x6B, 0x3A, 255);
            cam.gameObject.AddComponent<AspectCamera>();

            var bg = ShapeLibrary.MakeSprite("Meadow", ShapeType.Square, Color.white, 1f, Sorting.Background);
            bg.sprite = ShapeLibrary.Meadow();
            bg.drawMode = SpriteDrawMode.Tiled;
            bg.size = new Vector2(40f, 40f);
            bg.transform.localScale = Vector3.one;

            Color witchColor = cfg != null ? cfg.witchColor : (Color)new Color32(0x8E, 0x5B, 0xD9, 0xFF);
            var witch = ShapeLibrary.MakeSprite("Witch", ShapeType.Circle, witchColor, 0.8f, Sorting.Player);
            var hat = ShapeLibrary.MakeSprite("Hat", ShapeType.Triangle, new Color32(0x3C, 0x2A, 0x5E, 0xFF), 0.45f, Sorting.Player + 1, witch.transform);
            hat.transform.localPosition = new Vector3(0, 0.55f, 0);
            hat.transform.localScale = new Vector3(0.55f, 0.55f, 1f);

            var column = UIKit.CreateColumn("RunCanvas", 0);
            var label = UIKit.Text(column, "Run scene (M0 placeholder)\nThe witch, enemies and weapons arrive in M1 to M5.", 44, UIKit.TextColor);
            UIKit.Place(label.rectTransform, 540, 260, 1000, 160);
            var back = UIKit.Button(column, "Back to menu", UIKit.Secondary, () => SceneManager.LoadScene(SceneNames.Menu), 52);
            UIKit.Place((RectTransform)back.transform, 540, 1760, 560, 130);
        }
    }
}
