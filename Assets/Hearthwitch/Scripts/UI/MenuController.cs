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
            cam.backgroundColor = new Color32(0x0E, 0x0E, 0x11, 0xFF);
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

        // ---------------------------------------------------------------- title layer (visual only)

        const int EmberCount = 20;
        const float LogoBobUnits = 6f, LogoBobPeriod = 3f;

        RectTransform logoRt;
        Vector2 logoHome;
        float logoBob = float.NaN;

        // ember motes, pooled: created once in BuildTitle, recycled forever
        RectTransform[] emberRt;
        Image[] emberImg;
        Color[] emberColor;
        float[] emberX, emberY, emberSpeed, emberPhase, emberLife, emberAge;
        int[] emberStep;

        void BuildTitle()
        {
            // Its own canvas above the village HUD. The light tint keeps the village visible behind.
            var column = UIKit.CreateColumn("TitleCanvas", 20);
            title = column.parent.gameObject;
            var panel = UIKit.Panel(column, "Title", UIKit.WithAlpha(UIKit.Ink, 0.2f));
            panel.gameObject.AddComponent<Appear>().Seconds = 0.4f;
            var p = panel.transform;

            // dithered dark round the edges (top and bottom most), the witch in the clear middle
            UIKit.Vignette(p, 1f);
            BuildEmbers(p);

            // the logo in Flame White, forged: an ink outline, then a gold-dark underside one glyph pixel down,
            // lit from behind by a breathing gold glow; it bobs in whole UI pixels
            var logoGroup = Group(p, "LogoGroup");
            var logoGlow = UIKit.Glow(logoGroup, UIKit.WithAlpha(UIKit.HearthGold, 0.32f), 540, 420, 960);
            logoGlow.rectTransform.sizeDelta = new Vector2(960, 384); // 48 texels: 5 x 2 UI pixels each
            BreatheOn(logoGlow, 0.5f, 1f, 3.2f);
            var logo = UIKit.Text(logoGroup, "Hearthwitch", 150, UIKit.FlameWhite, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(logo.rectTransform, 540, 420, 1060, 220);
            float gp = UIKit.GlyphPx(logo);
            var under = logo.gameObject.AddComponent<Shadow>();
            under.effectColor = UIKit.GoldDark;
            under.effectDistance = new Vector2(0, -gp);
            UIKit.InkOutline(logo, 1f);
            logoRt = logo.rectTransform;
            logoHome = logoRt.anchoredPosition;
            logoBob = float.NaN;
            UIKit.RevealIn(logoGroup, 0f, 0.4f);

            // the tagline over a gold divider
            var tagGroup = Group(p, "TaglineGroup");
            var tagline = UIKit.Text(tagGroup, "Save Briar Meadow from the Blight", 40, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(tagline.rectTransform, 540, 568, 1000, 64);
            UIKit.InkOutline(tagline, 1f);
            UIKit.Raise(tagline, 1);
            UIKit.Divider(tagGroup, 540, 624, 560);
            UIKit.RevealIn(tagGroup, 0.15f, 0.4f);

            // PLAY in the thumb zone, well below the witch, on a breathing glow
            var playGroup = Group(p, "PlayGroup");
            var playGlow = UIKit.Glow(playGroup, UIKit.WithAlpha(UIKit.HearthGold, 0.3f), 540, 1520, 960);
            playGlow.rectTransform.sizeDelta = new Vector2(960, 384);
            BreatheOn(playGlow, 0.4f, 1f, 2.4f);
            var play = UIKit.Button(playGroup, "Play", UIKit.Primary, OnPlay, 80);
            UIKit.Place((RectTransform)play.transform, 540, 1520, 680, 176);
            UIKit.RevealIn(playGroup, 0.3f, 0.4f);

            var version = UIKit.Text(p, "v" + Application.version, 36, UIKit.WithAlpha(UIKit.FlameWhite, 0.4f), TextAnchor.MiddleRight);
            UIKit.Place(version.rectTransform, 760, 1872, 600, 48);
            UIKit.InkOutline(version, 0.9f);
        }

        static RectTransform Group(Transform parent, string name) => UIKit.Stretch(UIKit.NewRect(name, parent));

        static void BreatheOn(Graphic g, float min, float max, float period)
        {
            var b = g.gameObject.AddComponent<Breathe>();
            b.Min = min; b.Max = max; b.Period = period;
        }

        void BuildEmbers(Transform parent)
        {
            var root = UIKit.Stretch(UIKit.NewRect("Embers", parent));
            emberRt = new RectTransform[EmberCount];
            emberImg = new Image[EmberCount];
            emberColor = new Color[EmberCount];
            emberX = new float[EmberCount]; emberY = new float[EmberCount]; emberSpeed = new float[EmberCount];
            emberPhase = new float[EmberCount]; emberLife = new float[EmberCount]; emberAge = new float[EmberCount];
            emberStep = new int[EmberCount];
            for (int i = 0; i < EmberCount; i++)
            {
                float size = (i % 3 == 0 ? 2f : 1f) * UIKit.Px;
                Color c = i % 4 == 0 ? UIKit.FlameWhite : i % 2 == 0 ? UIKit.GoldLight : UIKit.HearthGold;
                var img = UIKit.Image(root, "Ember", UIKit.WithAlpha(c, 0f));
                UIKit.Place(img.rectTransform, 0, 0, size, size);
                emberRt[i] = img.rectTransform;
                emberImg[i] = img;
                emberColor[i] = c;
                SpawnEmber(i, true);
            }
        }

        // embers rise from the lower screen at the sides, clear of the witch's column
        void SpawnEmber(int i, bool anywhere)
        {
            emberX[i] = Random.value < 0.5f ? Random.Range(60f, 400f) : Random.Range(680f, 1020f);
            emberY[i] = anywhere ? Random.Range(400f, 1900f) : Random.Range(1500f, 1940f);
            emberSpeed[i] = Random.Range(28f, 64f);
            emberPhase[i] = Random.Range(0f, Mathf.PI * 2f);
            emberLife[i] = Random.Range(7f, 13f);
            emberAge[i] = anywhere ? Random.Range(0f, emberLife[i] * 0.8f) : 0f;
            emberStep[i] = -1;
        }

        void Update()
        {
            if (title == null || !title.activeInHierarchy || logoRt == null) return;
            float now = Time.unscaledTime, dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            // logo bob: +-6 units on a 3 s sine, in whole UI pixels, moved only when the step changes
            float bob = Mathf.Round(Mathf.Sin(now * Mathf.PI * 2f / LogoBobPeriod) * LogoBobUnits / UIKit.Px) * UIKit.Px;
            if (bob != logoBob)
            {
                logoBob = bob;
                logoRt.anchoredPosition = logoHome + new Vector2(0f, bob);
            }

            for (int i = 0; i < EmberCount; i++)
            {
                emberAge[i] += dt;
                if (emberAge[i] >= emberLife[i]) SpawnEmber(i, false);
                emberY[i] -= emberSpeed[i] * dt;
                float k = emberAge[i] / emberLife[i];
                float ex = emberX[i] + Mathf.Sin(emberAge[i] * 0.9f + emberPhase[i]) * 20f;
                var pos = new Vector2(Mathf.Round(ex / UIKit.Px) * UIKit.Px, -Mathf.Round(emberY[i] / UIKit.Px) * UIKit.Px);
                if (pos != emberRt[i].anchoredPosition) emberRt[i].anchoredPosition = pos;
                // fade in over the first 15%, out over the last 40%, in 4 hard steps (alpha up to 0.8)
                float a = Mathf.Min(1f, k / 0.15f) * Mathf.Clamp01((1f - k) / 0.4f);
                int step = Mathf.RoundToInt(a * 4f);
                if (step != emberStep[i])
                {
                    emberStep[i] = step;
                    emberImg[i].color = UIKit.WithAlpha(emberColor[i], step * 0.2f);
                }
            }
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
