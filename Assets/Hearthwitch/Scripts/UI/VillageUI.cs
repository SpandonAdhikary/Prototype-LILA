using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Village screen (GDD section 7): top bar with ingredients, population and infected waiting; five
    /// buildings (locked silhouette, grey ruins at level 0, coloured and 10% bigger per level); a panel
    /// to upgrade the tapped building; villager dots wandering (cured) and grey dots near the Cauldron.
    /// </summary>
    public class VillageUI : MonoBehaviour
    {
        // Building tile centres in the 1080 x 1920 column (2-1-2 layout around the Cauldron).
        static readonly Vector2[] TileSpots =
        {
            new Vector2(270, 600), new Vector2(810, 600),
            new Vector2(540, 900),
            new Vector2(270, 1200), new Vector2(810, 1200),
        };
        static readonly Vector2 CauldronSpot = new Vector2(540, 1470);
        const float TileSize = 260f;
        const int MaxDots = 25;

        GameDatabase db;
        MetaProgress meta;
        Action onBack, onStartRun, onCauldron;

        Text herbText, mushText, crystalText, popText, infectedText;
        readonly List<Tile> tiles = new List<Tile>();
        RectTransform dotsLayer;
        readonly List<Dot> dots = new List<Dot>();
        Button cauldronButton;

        // Building panel
        GameObject panel;
        Text panelTitle, panelLevel, panelCurrent, panelNext, panelCostH, panelCostM, panelCostC, panelNote;
        Button upgradeButton;
        BuildingDef selected;

        class Tile
        {
            public BuildingDef Def;
            public Image Body;
            public Text Name, Level, Lock;
            public RectTransform Rt;
        }

        class Dot
        {
            public RectTransform Rt;
            public Image Img;
            public Vector2 Pos, Target;
            public float Speed;
            public bool Infected;
        }

        public static VillageUI Create(RectTransform parent, GameDatabase db, MetaProgress meta, Action back, Action startRun, Action cauldron)
        {
            var bg = UIKit.Panel(parent, "Village", new Color32(0x2E, 0x4A, 0x2C, 0xFF));
            var ui = bg.gameObject.AddComponent<VillageUI>();
            ui.db = db; ui.meta = meta; ui.onBack = back; ui.onStartRun = startRun; ui.onCauldron = cauldron;
            ui.Build((RectTransform)bg.transform);
            return ui;
        }

        void Build(RectTransform root)
        {
            // Top bar
            var bar = UIKit.Image(root, "TopBar", new Color(0.08f, 0.06f, 0.14f, 0.85f));
            UIKit.Place(bar.rectTransform, 540, 75, 1080, 150);
            herbText = Counter(bar.transform, 80, UIKit.HerbColor, ShapeType.Circle);
            mushText = Counter(bar.transform, 230, UIKit.MushroomColor, ShapeType.Circle);
            crystalText = Counter(bar.transform, 380, UIKit.CrystalColor, ShapeType.Diamond);
            popText = UIKit.Text(bar.transform, "", 38, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(popText.rectTransform, 800, 50, 480, 60);
            infectedText = UIKit.Text(bar.transform, "", 34, new Color32(0xC8, 0xC8, 0xC8, 0xFF), TextAnchor.MiddleLeft);
            UIKit.Place(infectedText.rectTransform, 800, 105, 480, 50);

            var title = UIKit.Text(root, "The Village", 84, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 250, 1000, 110);
            var hint = UIKit.Text(root, "Tap a building to upgrade it", 38, UIKit.Muted);
            UIKit.Place(hint.rectTransform, 540, 330, 1000, 50);

            // Dots under the buildings
            dotsLayer = UIKit.NewRect("Villagers", root);
            UIKit.Stretch(dotsLayer);

            // Cauldron
            var cauldron = UIKit.Image(root, "Cauldron", new Color32(0x3A, 0x2E, 0x4A, 0xFF), ShapeLibrary.Get(ShapeType.Circle));
            UIKit.Place(cauldron.rectTransform, CauldronSpot.x, CauldronSpot.y - 10, 170, 150);
            var brew = UIKit.Image(cauldron.transform, "Brew", new Color32(0x6F, 0xCF, 0x4F, 0xFF), ShapeLibrary.Get(ShapeType.Circle));
            UIKit.Place(brew.rectTransform, 85, 45, 120, 40);
            cauldronButton = UIKit.Button(root, "Cauldron", UIKit.Primary, () => onCauldron?.Invoke(), 44);
            UIKit.Place((RectTransform)cauldronButton.transform, CauldronSpot.x, CauldronSpot.y + 110, 420, 90);

            for (int i = 0; i < db.buildings.Length && i < TileSpots.Length; i++)
                tiles.Add(MakeTile(root, db.buildings[i], TileSpots[i]));

            // Bottom buttons
            var back = UIKit.Button(root, "Back", UIKit.Secondary, () => onBack?.Invoke(), 52);
            UIKit.Place((RectTransform)back.transform, 230, 1780, 340, 130);
            var run = UIKit.Button(root, "Start Run", UIKit.Primary, () => onStartRun?.Invoke(), 60);
            UIKit.Place((RectTransform)run.transform, 720, 1780, 560, 130);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Test helper (Editor and development builds only): progress resets every Play.
            var dev = UIKit.Button(root, "+ test ingredients & villagers", new Color32(0x55, 0x3A, 0x3A, 0xFF), () =>
            {
                var p = meta.Profile;
                p.herbs += 200; p.mushrooms += 120; p.crystals += 60;
                p.population += 10; p.infectedWaiting += 10;
                Refresh();
            }, 30);
            UIKit.Place((RectTransform)dev.transform, 540, 1655, 520, 60);
#endif
            BuildPanel(root);
        }

        static Text Counter(Transform parent, float x, Color color, ShapeType shape)
        {
            var icon = UIKit.Image(parent, "Icon", color, ShapeLibrary.Get(shape));
            UIKit.Place(icon.rectTransform, x - 40, 75, 46, 46);
            var t = UIKit.Text(parent, "0", 44, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, x + 45, 75, 100, 60);
            return t;
        }

        Tile MakeTile(RectTransform root, BuildingDef b, Vector2 spot)
        {
            var body = UIKit.Image(root, "Building_" + b.id, b.color);
            body.raycastTarget = true;
            var rt = body.rectTransform;
            UIKit.Place(rt, spot.x, spot.y, TileSize, TileSize);
            var btn = body.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => OpenPanel(b));
            var roof = UIKit.Image(body.transform, "Roof", Color.Lerp(b.color, Color.black, 0.35f), ShapeLibrary.Get(ShapeType.Triangle));
            UIKit.Place(roof.rectTransform, TileSize * 0.5f, -10, TileSize * 1.05f, TileSize * 0.55f);
            var name = UIKit.Text(body.transform, b.displayName, 34, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(name.rectTransform, TileSize * 0.5f, TileSize + 30, 340, 50);
            var shadow = name.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0, 0, 0, 0.8f);
            var level = UIKit.Text(body.transform, "", 40, new Color32(0x1E, 0x1A, 0x2E, 0xFF), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(level.rectTransform);
            var lockText = UIKit.Text(body.transform, "", 32, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(lockText.rectTransform, 10, 10, 0, 0);
            return new Tile { Def = b, Body = body, Name = name, Level = level, Lock = lockText, Rt = rt };
        }

        void BuildPanel(RectTransform root)
        {
            var dim = UIKit.Panel(root, "BuildingPanel", new Color(0.04f, 0.03f, 0.08f, 0.75f));
            panel = dim.gameObject;
            var close = dim.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.onClick.AddListener(() => panel.SetActive(false)); // tap outside to close

            var card = UIKit.Image(dim.transform, "Card", UIKit.PanelColor);
            card.raycastTarget = true; // swallow taps on the card itself
            UIKit.Place(card.rectTransform, 540, 960, 940, 980);
            var c = card.transform;
            panelTitle = UIKit.Text(c, "", 70, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(panelTitle.rectTransform, 470, 90, 880, 100);
            panelLevel = UIKit.Text(c, "", 44, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(panelLevel.rectTransform, 470, 170, 880, 60);

            var nowLabel = UIKit.Text(c, "Now", 36, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(nowLabel.rectTransform, 470, 250, 820, 50);
            panelCurrent = UIKit.Text(c, "", 42, UIKit.TextColor, TextAnchor.UpperLeft);
            UIKit.Place(panelCurrent.rectTransform, 470, 330, 820, 100);
            var nextLabel = UIKit.Text(c, "Next level", 36, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(nextLabel.rectTransform, 470, 420, 820, 50);
            panelNext = UIKit.Text(c, "", 42, UIKit.TextColor, TextAnchor.UpperLeft);
            UIKit.Place(panelNext.rectTransform, 470, 500, 820, 100);

            var costLabel = UIKit.Text(c, "Cost", 36, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(costLabel.rectTransform, 470, 600, 820, 50);
            panelCostH = PanelCost(c, 180, UIKit.HerbColor, ShapeType.Circle);
            panelCostM = PanelCost(c, 470, UIKit.MushroomColor, ShapeType.Circle);
            panelCostC = PanelCost(c, 760, UIKit.CrystalColor, ShapeType.Diamond);
            panelNote = UIKit.Text(c, "", 36, new Color32(0xE8, 0x8A, 0x8A, 0xFF), TextAnchor.MiddleCenter);
            UIKit.Place(panelNote.rectTransform, 470, 750, 880, 50);

            upgradeButton = UIKit.Button(c, "Upgrade", UIKit.Primary, Upgrade, 60);
            UIKit.Place((RectTransform)upgradeButton.transform, 470, 860, 560, 130);
            var x = UIKit.Button(c, "X", UIKit.Secondary, () => panel.SetActive(false), 44);
            UIKit.Place((RectTransform)x.transform, 880, 60, 90, 90);
            panel.SetActive(false);
        }

        static Text PanelCost(Transform parent, float x, Color color, ShapeType shape)
        {
            var icon = UIKit.Image(parent, "Icon", color, ShapeLibrary.Get(shape));
            UIKit.Place(icon.rectTransform, x - 50, 670, 54, 54);
            var t = UIKit.Text(parent, "0", 50, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, x + 85, 670, 160, 70);
            return t;
        }

        void OnEnable()
        {
            if (db != null) Refresh();
        }

        public void Refresh()
        {
            var p = meta.Profile;
            herbText.text = p.herbs.ToString();
            mushText.text = p.mushrooms.ToString();
            crystalText.text = p.crystals.ToString();
            popText.text = $"Villagers cured: {p.population}";
            infectedText.text = $"Infected waiting: {p.infectedWaiting}";
            foreach (var t in tiles) RefreshTile(t);
            SyncDots();
            if (panel.activeSelf && selected != null) OpenPanel(selected);
        }

        void RefreshTile(Tile t)
        {
            var b = t.Def;
            bool unlocked = meta.IsBuildingUnlocked(b);
            int lvl = meta.GetBuildingLevel(b.id);
            bool canUp = meta.CanUpgrade(b);
            if (!unlocked)
            {
                t.Body.color = new Color(0.05f, 0.05f, 0.07f, 0.75f);
                t.Level.text = "";
                t.Lock.text = $"Needs {b.populationRequired} villagers";
            }
            else if (lvl == 0)
            {
                t.Body.color = new Color32(0x6E, 0x6A, 0x66, 0xFF); // grey ruins
                t.Level.text = canUp ? "Build!" : "Ruins";
                t.Lock.text = "";
            }
            else
            {
                t.Body.color = b.color;
                t.Level.text = meta.IsMaxLevel(b) ? "MAX" : (canUp ? $"Lv {lvl}  +" : $"Lv {lvl}");
                t.Lock.text = "";
            }
            foreach (var g in t.Body.GetComponentsInChildren<Image>())
                if (g != t.Body) g.color = unlocked ? Color.Lerp(t.Body.color, Color.black, 0.35f) : new Color(0, 0, 0, 0.6f);
            float s = TileSize * (1f + 0.1f * lvl);
            t.Rt.sizeDelta = new Vector2(s, s);
            t.Level.color = canUp || meta.IsMaxLevel(b) ? UIKit.Gold : new Color32(0x1E, 0x1A, 0x2E, 0xFF);
        }

        void OpenPanel(BuildingDef b)
        {
            selected = b;
            int lvl = meta.GetBuildingLevel(b.id);
            bool unlocked = meta.IsBuildingUnlocked(b);
            bool max = meta.IsMaxLevel(b);
            panelTitle.text = b.displayName;
            panelLevel.text = unlocked ? (max ? $"Level {lvl} (max)" : $"Level {lvl} of {b.levels.Length}") : $"Needs {b.populationRequired} villagers";
            panelCurrent.text = lvl > 0 ? b.levels[lvl - 1].description : "Not built yet";
            if (max)
            {
                panelNext.text = "Fully upgraded";
                panelCostH.text = panelCostM.text = panelCostC.text = "-";
            }
            else
            {
                var next = b.levels[lvl];
                panelNext.text = next.description;
                var p = meta.Profile;
                SetCost(panelCostH, next.herbs, p.herbs);
                SetCost(panelCostM, next.mushrooms, p.mushrooms);
                SetCost(panelCostC, next.crystals, p.crystals);
            }
            bool can = meta.CanUpgrade(b);
            upgradeButton.interactable = can;
            UIKit.ButtonLabel(upgradeButton).text = lvl == 0 ? "Build" : "Upgrade";
            panelNote.text = !unlocked ? $"Cure {b.populationRequired - meta.Profile.population} more villagers to unlock"
                : max ? "" : can ? "" : "Not enough ingredients";
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }

        static void SetCost(Text t, int cost, int owned)
        {
            t.text = cost.ToString();
            t.color = owned >= cost ? UIKit.TextColor : (Color)new Color32(0xE8, 0x6F, 0x6F, 0xFF);
        }

        void Upgrade()
        {
            if (selected == null || !meta.TryUpgrade(selected)) return;
            Refresh();
        }

        // ------------------------------------------------------------------ villager dots

        void SyncDots()
        {
            var p = meta.Profile;
            int cured = Mathf.Min(MaxDots, p.population);
            int infected = Mathf.Min(MaxDots, p.infectedWaiting);
            int wantCured = cured, wantInfected = infected;
            foreach (var d in dots) { if (d.Infected) wantInfected--; else wantCured--; }
            for (int i = 0; i < wantCured; i++) dots.Add(MakeDot(false));
            for (int i = 0; i < wantInfected; i++) dots.Add(MakeDot(true));
            // Remove extras (infected cured by a brew, for example).
            for (int i = dots.Count - 1; i >= 0 && (wantCured < 0 || wantInfected < 0); i--)
            {
                var d = dots[i];
                if (d.Infected && wantInfected < 0) { Destroy(d.Rt.gameObject); dots.RemoveAt(i); wantInfected++; }
                else if (!d.Infected && wantCured < 0) { Destroy(d.Rt.gameObject); dots.RemoveAt(i); wantCured++; }
            }
        }

        Dot MakeDot(bool infected)
        {
            var img = UIKit.Image(dotsLayer, infected ? "Infected" : "Villager",
                infected ? new Color32(0x9A, 0x9A, 0x9A, 0xFF) : new Color32(0xF2, 0xD0, 0x8A, 0xFF), ShapeLibrary.Get(ShapeType.Circle));
            var d = new Dot { Rt = img.rectTransform, Img = img, Infected = infected, Speed = UnityEngine.Random.Range(30f, 70f) };
            d.Pos = infected ? CauldronSpot + UnityEngine.Random.insideUnitCircle * 140f : RandomVillagePoint();
            d.Target = NextTarget(d);
            UIKit.Place(d.Rt, d.Pos.x, d.Pos.y, 28, 28);
            return d;
        }

        static Vector2 RandomVillagePoint() => new Vector2(UnityEngine.Random.Range(90f, 990f), UnityEngine.Random.Range(430f, 1380f));

        static Vector2 NextTarget(Dot d) =>
            d.Infected ? CauldronSpot + new Vector2(UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-90f, 60f)) : RandomVillagePoint();

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var d in dots)
            {
                d.Pos = Vector2.MoveTowards(d.Pos, d.Target, (d.Infected ? d.Speed * 0.4f : d.Speed) * dt);
                if ((d.Pos - d.Target).sqrMagnitude < 4f) d.Target = NextTarget(d);
                d.Rt.anchoredPosition = new Vector2(d.Pos.x, -d.Pos.y);
            }
        }

        public void SetCauldronAvailable(bool available, string label)
        {
            cauldronButton.interactable = available;
            UIKit.ButtonLabel(cauldronButton).text = label;
        }
    }
}
