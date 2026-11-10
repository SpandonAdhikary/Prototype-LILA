using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hearthwitch
{
    /// <summary>
    /// Menu scene: Main Menu, Village and Cauldron as panels in one scene.
    /// Opens straight to the Village when coming back from a run's results screen.
    /// </summary>
    public class MenuController : MonoBehaviour
    {
        GameObject mainPanel;
        VillageUI village;
        CauldronUI cauldron;

        void Start()
        {
            Time.timeScale = 1f;
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x24, 0x1F, 0x38, 0xFF);
            cam.gameObject.AddComponent<AspectCamera>();

            var column = UIKit.CreateColumn("MenuCanvas", 0);
            BuildMainMenu(column);

            var services = GameServices.Instance;
            if (services != null)
            {
                village = VillageUI.Create(column, services.Database, services.Meta, ShowMain, StartRun, OpenCauldron);
                village.SetCauldronAvailable(true, "Cauldron");
                village.Refresh();
                cauldron = CauldronUI.Create(column, services.Database, services.Meta, ShowVillage);
                cauldron.gameObject.SetActive(false);
            }

            if (RunConfig.openVillageOnMenu && village != null) ShowVillage();
            else ShowMain();
            RunConfig.openVillageOnMenu = false;
        }

        void BuildMainMenu(RectTransform column)
        {
            var panel = UIKit.Panel(column, "MainMenu", new Color32(0x24, 0x1F, 0x38, 0xFF));
            mainPanel = panel.gameObject;
            var title = UIKit.Text(panel.transform, "Hearthwitch", 130, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 520, 1000, 200);
            var sub = UIKit.Text(panel.transform, "Prototype", 56, UIKit.Muted);
            UIKit.Place(sub.rectTransform, 540, 650, 1000, 80);

            var play = UIKit.Button(panel.transform, "Play", UIKit.Primary, StartRun, 72);
            UIKit.Place((RectTransform)play.transform, 540, 1100, 640, 160);
            var villageBtn = UIKit.Button(panel.transform, "Village", UIKit.Secondary, ShowVillage, 64);
            UIKit.Place((RectTransform)villageBtn.transform, 540, 1300, 640, 140);

            // Reset progress, with a confirmation step (progress is saved between sessions).
            var reset = UIKit.Button(panel.transform, "Reset progress", new Color32(0x4A, 0x2E, 0x34, 0xFF), null, 40);
            UIKit.Place((RectTransform)reset.transform, 540, 1760, 460, 100);
            var confirm = UIKit.Panel(panel.transform, "ResetConfirm", new Color(0.04f, 0.03f, 0.08f, 0.92f));
            var q = UIKit.Text(confirm.transform, "Erase all saved progress?\nIngredients, villagers and buildings will be lost.", 52, UIKit.TextColor);
            UIKit.Place(q.rectTransform, 540, 760, 960, 220);
            var yes = UIKit.Button(confirm.transform, "Erase", new Color32(0xB0, 0x40, 0x48, 0xFF), () =>
            {
                GameServices.Instance?.Meta.ResetProgress();
                village?.Refresh();
                confirm.gameObject.SetActive(false);
            }, 60);
            UIKit.Place((RectTransform)yes.transform, 540, 1020, 520, 140);
            var no = UIKit.Button(confirm.transform, "Cancel", UIKit.Secondary, () => confirm.gameObject.SetActive(false), 52);
            UIKit.Place((RectTransform)no.transform, 540, 1200, 520, 120);
            confirm.gameObject.SetActive(false);
            reset.onClick.AddListener(() => { confirm.gameObject.SetActive(true); confirm.transform.SetAsLastSibling(); });
        }

        void ShowMain()
        {
            mainPanel.SetActive(true);
            if (village != null) village.gameObject.SetActive(false);
            if (cauldron != null) cauldron.gameObject.SetActive(false);
        }

        void ShowVillage()
        {
            if (village == null) return;
            mainPanel.SetActive(false);
            if (cauldron != null) cauldron.gameObject.SetActive(false);
            village.gameObject.SetActive(true);
            village.Refresh();
        }

        void StartRun() => SceneManager.LoadScene(SceneNames.Run);

        void OpenCauldron()
        {
            if (cauldron == null) return;
            mainPanel.SetActive(false);
            village.gameObject.SetActive(false);
            cauldron.gameObject.SetActive(true);
            cauldron.ShowPreBrew();
        }
    }
}
