using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Menu scene: the game opens on the village with a see-through title layer (logo and one Play
    /// button). Play hands control to the witch; until the first run, intro popups explain the story
    /// and point to the Meadow Gate. Coming back from a run skips the title and starts at the gate.
    /// The Cauldron is a full-screen panel opened from the village.
    /// </summary>
    public class MenuController : MonoBehaviour
    {
        GameObject title;
        VillageWorld village;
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
            var services = GameServices.Instance;
            if (services == null) return;

            village = VillageWorld.Create(services.Database, services.Meta, ShowTitle, StartRun, OpenCauldron);
            cauldron = CauldronUI.Create(column, services.Database, services.Meta, ShowVillage);
            cauldron.gameObject.SetActive(false);
            cauldron.OnBrewed = PlayBrew;
            BuildTitle();

            if (RunConfig.openVillageOnMenu) { RunConfig.openVillageOnMenu = false; ShowVillage(true); }
            else ShowTitle();
        }

        void BuildTitle()
        {
            // Its own canvas above the village HUD. The light tint keeps the village visible behind.
            var column = UIKit.CreateColumn("TitleCanvas", 20);
            title = column.parent.gameObject;
            var panel = UIKit.Panel(column, "Title", new Color(0.05f, 0.04f, 0.1f, 0.25f));

            var logo = UIKit.Text(panel.transform, "Hearthwitch", 150, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(logo.rectTransform, 540, 430, 1060, 220);
            var shadow = logo.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0.1f, 0.05f, 0.2f, 0.9f);
            shadow.effectDistance = new Vector2(5, -5);
            var tagline = UIKit.Text(panel.transform, "Save Briar Meadow from the Blight", 46, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(tagline.rectTransform, 540, 580, 1000, 70);
            tagline.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);

            var play = UIKit.Button(panel.transform, "Play", UIKit.Primary, OnPlay, 80);
            UIKit.Place((RectTransform)play.transform, 540, 960, 600, 180);
        }

        void ShowTitle()
        {
            if (cauldron != null) cauldron.gameObject.SetActive(false);
            village.Show(false);
            village.SetControls(false);
            title.SetActive(true);
        }

        void OnPlay()
        {
            title.SetActive(false);
            village.SetControls(true);
            if (GameServices.Instance.Meta.Profile.runsPlayed == 0) village.PlayIntro();
        }

        void ShowVillage() => ShowVillage(false);

        void ShowVillage(bool atGate)
        {
            title.SetActive(false);
            if (cauldron != null) cauldron.gameObject.SetActive(false);
            village.Show(atGate);
            village.SetControls(true);
        }

        void StartRun() => SceneManager.LoadScene(SceneNames.Run);

        // the brew plays in the village at the pot, then the Cauldron's result screen
        void PlayBrew(BrewResult r, int waitingBefore, System.Action showResult)
        {
            cauldron.gameObject.SetActive(false);
            village.Show(false);
            village.SetControls(true);
            village.PlayBrew(r.villagersCured, waitingBefore, () =>
            {
                village.Hide();
                cauldron.gameObject.SetActive(true);
                showResult();
            });
        }

        void OpenCauldron()
        {
            if (cauldron == null) return;
            village.Hide();
            cauldron.gameObject.SetActive(true);
            cauldron.ShowPreBrew();
        }
    }
}
