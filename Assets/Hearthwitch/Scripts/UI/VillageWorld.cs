using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Walkable village. The witch moves with the joystick or WASD. Walking up to a building, the Cauldron
    /// or the Meadow Gate pops up its actions at the bottom: Upgrade / Staff / Unstaff for buildings,
    /// Brew for the Cauldron, Start Run for the gate. Buildings only give their buff while staffed.
    /// </summary>
    public class VillageWorld : MonoBehaviour
    {
        // Map, in world units. The walkable area is the inside of the tree border.
        const float HalfW = 8.5f, HalfH = 11f;
        const float CamSize = 6.2f;
        const float WitchRadius = 0.35f;
        const float InteractExtra = 1.0f; // how far past a spot's edge the popup still shows
        const int MaxWanderers = 20;

        static readonly Vector2 CauldronPos = new Vector2(0f, 0f);
        static readonly Vector2 GatePos = new Vector2(0f, -9.8f);
        static readonly Vector2 WitchStart = new Vector2(0f, -3.2f);
        // Indexed by BuildingId: Hearth Cottage, Herbalist's Hut, Apothecary, Moon Library, Cat Shelter.
        static readonly Vector2[] BuildingSpots =
        {
            new Vector2(-4.4f, 3.4f), new Vector2(4.4f, 3.4f),
            new Vector2(-4.8f, -3.6f), new Vector2(4.8f, -3.6f),
            new Vector2(0f, 7.6f),
        };

        static readonly Color Dirt = new Color32(0x8A, 0x6E, 0x4A, 0xFF);
        static readonly Color Red = new Color32(0xE8, 0x6F, 0x6F, 0xFF);
        static readonly Color Orange = new Color32(0xF2, 0xA0, 0x4E, 0xFF);
        static readonly Color VillagerColor = new Color32(0xF2, 0xD0, 0x8A, 0xFF);
        static readonly Color InfectedColor = new Color32(0x9A, 0x9A, 0x9A, 0xFF);

        enum SpotKind { Building, Cauldron, Gate }

        class Spot
        {
            public SpotKind Kind;
            public BuildingDef Def;
            public Vector2 Pos;
            public float Radius;            // blocks the witch
            public float LabelHeight;       // label offset above Pos
            public Transform Root;
            public SpriteRenderer Body, Roof, Door;
            public Text Label;
            public readonly List<SpriteRenderer> StaffDots = new List<SpriteRenderer>();
        }

        class Wanderer
        {
            public Transform T;
            public Vector2 Pos, Target;
            public float Speed;
            public bool Infected;
        }

        GameDatabase db;
        MetaProgress meta;
        BalanceConfig cfg;
        Action onBack, onStartRun, onCauldron;

        Camera cam;
        Transform world, witch, witchVisual;
        SpriteRenderer focusRing;
        readonly List<Spot> spots = new List<Spot>();
        readonly List<Wanderer> wanderers = new List<Wanderer>();
        Spot focus;
        bool controls = true;
        SpriteRenderer guideArrow;
        VillageLooks art;          // the approved art (BalanceConfig.useEnvArt), or null: the placeholder shapes
        WitchAnimator witchArt;
        Vector2 witchVel;
        bool brewing;              // the brew plays at the Cauldron: no controls, the camera on the pot
        Vector2 brewSpot;
        Vector3 camBase;
        float brewT;

        // Intro popups (shown after Play until the first run)
        GameObject introPanel;
        Text introTitle, introBody, introPage;
        Button introNext;
        int introStep = -1;

        static readonly string[][] IntroPages =
        {
            new[] { "The Blight has come",
                "A creeping sickness swept through Briar Meadow. Most of the villagers have fallen ill, and the fields beyond the gate are crawling with blighted creatures." },
            new[] { "You are the Hearthwitch",
                "Only your magic can push the Blight back. Head into the Meadow, survive the swarm and rescue the infected villagers you find." },
            new[] { "Cure and rebuild",
                "Bring the infected home and brew cures at the Cauldron. Healthy villagers can work in your buildings, and staffed buildings make you stronger." },
            new[] { "To the Meadow!",
                "Walk down to the glowing Meadow Gate at the south of the village to start your first run." },
        };

        // HUD
        RectTransform hud, labelLayer;
        Text herbText, mushText, crystalText, popText, infectedText, hintText;
        GameObject popup;
        Text popTitle, popStatus, popInfo, popNote;
        Button upgradeButton, staffButton, unstaffButton, actionButton;

        public static VillageWorld Create(GameDatabase db, MetaProgress meta, Action back, Action startRun, Action cauldron)
        {
            var go = new GameObject("Village");
            var v = go.AddComponent<VillageWorld>();
            v.db = db; v.meta = meta; v.cfg = db.balance;
            v.onBack = back; v.onStartRun = startRun; v.onCauldron = cauldron;
            v.BuildWorld();
            v.BuildHud();
            v.Refresh();
            return v;
        }

        /// <summary>Shows the village. `atGate` puts the witch at the gate (coming back from a run).</summary>
        public void Show(bool atGate = false)
        {
            gameObject.SetActive(true);
            witch.position = atGate ? GatePos + new Vector2(0f, 1.6f) : WitchStart;
            SnapCamera();
            focus = null;
            popup.SetActive(false);
            Refresh();
        }

        public void Hide() => gameObject.SetActive(false);

        /// <summary>Turns the HUD and the witch's controls on or off (off under the title screen).</summary>
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        /// <summary>Art capture: puts her at a spot with the camera on her.</summary>
        public void DebugGoTo(Vector2 p) { witch.position = p; witchVel = Vector2.zero; SnapCamera(); }
        /// <summary>Art capture: plays a building's rebuild flare at its current level.</summary>
        public void DebugRaise(int id) { foreach (var b in db.buildings) if ((int)b.id == id) art?.PlayRaise(id, meta.GetBuildingLevel(b.id)); }
#endif

        public bool Brewing => brewing;

        /// <summary>The brew, played in the village at the Cauldron: she walks up and throws the ingredients in, the pot roars,
        /// and `cured` of the `waitingBefore` infected there are cured. The profile already holds the result. `done` runs after
        /// (a tap skips). Without the art it just calls `done`.</summary>
        public void PlayBrew(int cured, int waitingBefore, Action done)
        {
            if (art == null || cured <= 0) { done?.Invoke(); return; }
            brewing = true;
            brewT = 0f;
            focus = null;
            popup.SetActive(false);
            focusRing.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
            if (VirtualJoystick.Instance != null) VirtualJoystick.Instance.Release();
            // the crowd as it was before the brew
            art.SyncFolk(Mathf.Min(MaxWanderers, Mathf.Max(0, meta.FreeVillagers - cured)), Mathf.Min(MaxWanderers, waitingBefore));
            brewSpot = (Vector2)world.TransformPoint(art.CauldronAt) + new Vector2(-48f, -26f) / art.Vu;
            witch.position = brewSpot + new Vector2(-1.1f, 0f);
            SnapCamera();
            art.PlayBrew(cured, () =>
            {
                brewing = false;
                hud.gameObject.SetActive(controls);
                Refresh();
                done?.Invoke();
            });
        }

        void StepBrew(float dt)
        {
            Vector2 from = witch.position, to = Vector2.MoveTowards(from, brewSpot, 2.8f * dt);
            witch.position = to;
            witchVel = dt > 0f ? (to - from) / dt : Vector2.zero;
            brewT += dt;
            if (brewT < 1.2f) return;
            var ptr = UnityEngine.InputSystem.Pointer.current;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if ((ptr != null && ptr.press.wasPressedThisFrame) || (kb != null && kb.anyKey.wasPressedThisFrame)) art.SkipBrew();
        }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
#endif

        public void SetControls(bool on)
        {
            controls = on;
            hud.gameObject.SetActive(on);
            if (!on)
            {
                focus = null;
                popup.SetActive(false);
                introPanel.SetActive(false);
                introStep = -1;
                if (VirtualJoystick.Instance != null) VirtualJoystick.Instance.Release();
            }
            Refresh();
        }

        bool FirstRunPending => meta.Profile.runsPlayed == 0;

        /// <summary>Story popups that end by pointing the player to the Meadow Gate.</summary>
        public void PlayIntro()
        {
            introStep = 0;
            ShowIntroPage();
        }

        void ShowIntroPage()
        {
            if (introStep < 0 || introStep >= IntroPages.Length)
            {
                introStep = -1;
                introPanel.SetActive(false);
                return;
            }
            introTitle.text = IntroPages[introStep][0];
            introBody.text = IntroPages[introStep][1];
            introPage.text = $"{introStep + 1} / {IntroPages.Length}";
            UIKit.ButtonLabel(introNext).text = introStep == IntroPages.Length - 1 ? "Let's go" : "Next";
            introPanel.SetActive(true);
            introPanel.transform.SetAsLastSibling();
        }

        void NextIntroPage()
        {
            introStep++;
            ShowIntroPage();
        }

        // ------------------------------------------------------------------ world

        void BuildWorld()
        {
            world = new GameObject("World").transform;
            world.SetParent(transform, false);

            cam = new GameObject("VillageCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.orthographic = true;
            cam.orthographicSize = CamSize;
            cam.depth = 1;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x24, 0x3A, 0x22, 0xFF);
            cam.gameObject.AddComponent<AspectCamera>();

            art = EnvLooks.On(cfg) ? VillageLooks.Create(world) : null;
            if (art != null)
            {
                // the refuge's floor, forest, palisade, props and lights are baked; standing things sort by their feet
                cam.backgroundColor = EnvLooks.VillageBack;
                cam.transparencySortMode = TransparencySortMode.CustomAxis;
                cam.transparencySortAxis = Vector3.up;
            }
            else
            {
                var ground = ShapeLibrary.MakeSprite("Ground", ShapeType.Square, Color.white, 1f, Sorting.Background, world);
                ground.sprite = ShapeLibrary.Meadow();
                ground.drawMode = SpriteDrawMode.Tiled;
                ground.size = new Vector2(HalfW * 2f + 14f, HalfH * 2f + 14f);
                ground.transform.localScale = Vector3.one;

                // Plaza and dirt paths from it to every building and the gate.
                var plaza = ShapeLibrary.MakeSprite("Plaza", ShapeType.Circle, Dirt, 5.4f, Sorting.Background + 2, world);
                plaza.transform.position = CauldronPos;
                foreach (var p in BuildingSpots) Path(CauldronPos, p);
                Path(CauldronPos, GatePos);

                Trees();
            }
            BuildCauldron();
            BuildGate();
            foreach (var b in db.buildings)
            {
                int i = (int)b.id;
                if (i >= 0 && i < BuildingSpots.Length) BuildBuilding(b, BuildingSpots[i]);
            }
            BuildWitch();

            focusRing = ShapeLibrary.MakeSprite("FocusRing", ShapeType.Ring, UIKit.WithAlpha(UIKit.Gold, 0.8f), 1f, Sorting.Background + 5, world);
            focusRing.gameObject.SetActive(false);

            // Bobbing arrow over the gate until the first run.
            guideArrow = ShapeLibrary.MakeSprite("GuideArrow", ShapeType.Triangle, UIKit.Gold, 1f, Sorting.Overhead, world);
            guideArrow.transform.localScale = new Vector3(0.7f, -0.6f, 1f); // flipped to point down
            guideArrow.gameObject.SetActive(false);
        }

        void Path(Vector2 a, Vector2 b)
        {
            var sr = ShapeLibrary.MakeSprite("Path", ShapeType.Square, Dirt, 1f, Sorting.Background + 1, world);
            Vector2 d = b - a;
            sr.transform.position = (a + b) * 0.5f;
            sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            sr.transform.localScale = new Vector3(d.magnitude, 1.0f, 1f);
        }

        void Trees()
        {
            var rng = new System.Random(11);
            void Tree(Vector2 p)
            {
                float s = 1.3f + (float)rng.NextDouble() * 0.6f;
                var trunk = ShapeLibrary.MakeSprite("Tree", ShapeType.Circle, new Color32(0x24, 0x44, 0x22, 0xFF), s, Sorting.Background + 3, world);
                trunk.transform.position = p;
                var top = ShapeLibrary.MakeSprite("Leaves", ShapeType.Circle, new Color32(0x3A, 0x66, 0x34, 0xFF), s * 0.7f, Sorting.Background + 4, trunk.transform);
                top.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
                top.transform.localPosition = new Vector3(-0.08f, 0.1f, 0f);
            }
            for (float x = -HalfW - 1f; x <= HalfW + 1f; x += 1.5f)
            {
                Tree(new Vector2(x, HalfH + 1.1f + (float)rng.NextDouble() * 0.4f));
                if (Mathf.Abs(x) > 1.6f) Tree(new Vector2(x, -HalfH - 1.1f - (float)rng.NextDouble() * 0.4f)); // gap for the gate
            }
            for (float y = -HalfH; y <= HalfH; y += 1.5f)
            {
                Tree(new Vector2(-HalfW - 1.1f - (float)rng.NextDouble() * 0.4f, y));
                Tree(new Vector2(HalfW + 1.1f + (float)rng.NextDouble() * 0.4f, y));
            }
        }

        void BuildCauldron()
        {
            var s = new Spot { Kind = SpotKind.Cauldron, Pos = CauldronPos, Radius = 0.8f, LabelHeight = 1.3f };
            s.Root = new GameObject("Cauldron").transform;
            s.Root.SetParent(world, false);
            s.Root.position = CauldronPos;
            if (art != null) { spots.Add(s); return; }
            s.Body = ShapeLibrary.MakeSprite("Pot", ShapeType.Circle, new Color32(0x3A, 0x2E, 0x4A, 0xFF), 1.6f, Sorting.Enemies, s.Root);
            var brew = ShapeLibrary.MakeSprite("Brew", ShapeType.Circle, new Color32(0x6F, 0xCF, 0x4F, 0xFF), 1f, Sorting.Enemies + 1, s.Root);
            brew.transform.localScale = new Vector3(1.15f, 0.45f, 1f);
            brew.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            spots.Add(s);
        }

        void BuildGate()
        {
            var s = new Spot { Kind = SpotKind.Gate, Pos = GatePos, Radius = 0f, LabelHeight = 1.5f };
            s.Root = new GameObject("Gate").transform;
            s.Root.SetParent(world, false);
            s.Root.position = GatePos;
            if (art != null) { spots.Add(s); return; }
            var portal = ShapeLibrary.MakeSprite("Portal", ShapeType.Circle, new Color32(0x8E, 0x5B, 0xD9, 0x90), 1.6f, Sorting.Background + 6, s.Root);
            s.Body = portal;
            foreach (float x in new[] { -1.1f, 1.1f })
            {
                var post = ShapeLibrary.MakeSprite("Post", ShapeType.Square, new Color32(0x5A, 0x44, 0x30, 0xFF), 1f, Sorting.Enemies, s.Root);
                post.transform.localPosition = new Vector3(x, 0.3f, 0f);
                post.transform.localScale = new Vector3(0.3f, 1.6f, 1f);
            }
            var arch = ShapeLibrary.MakeSprite("Arch", ShapeType.Square, new Color32(0x5A, 0x44, 0x30, 0xFF), 1f, Sorting.Enemies, s.Root);
            arch.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            arch.transform.localScale = new Vector3(2.6f, 0.3f, 1f);
            spots.Add(s);
        }

        void BuildBuilding(BuildingDef b, Vector2 pos)
        {
            var s = new Spot { Kind = SpotKind.Building, Def = b, Pos = pos };
            s.Root = new GameObject("Building_" + b.id).transform;
            s.Root.SetParent(world, false);
            s.Root.position = pos;
            if (art != null) { spots.Add(s); return; }
            s.Body = ShapeLibrary.MakeSprite("Body", ShapeType.Square, b.color, 1f, Sorting.Enemies, s.Root);
            s.Roof = ShapeLibrary.MakeSprite("Roof", ShapeType.Triangle, b.color, 1f, Sorting.Enemies + 1, s.Root);
            s.Door = ShapeLibrary.MakeSprite("Door", ShapeType.Square, new Color32(0x3A, 0x2A, 0x20, 0xFF), 1f, Sorting.Enemies + 2, s.Root);
            for (int i = 0; i < 6; i++)
            {
                var dot = ShapeLibrary.MakeSprite("Worker", ShapeType.Circle, VillagerColor, 0.28f, Sorting.Enemies + 3, s.Root);
                dot.gameObject.SetActive(false);
                s.StaffDots.Add(dot);
            }
            spots.Add(s);
        }

        void BuildWitch()
        {
            witch = new GameObject("Witch").transform;
            witch.SetParent(world, false);
            witchVisual = new GameObject("Visual").transform;
            witchVisual.SetParent(witch, false);
            var sheet = art != null && cfg.useCharacterArt ? CharacterSheet.Load(cfg.witchLook == WitchLook.NoHat ? "witch_nohat" : "witch_hat") : null;
            if (sheet != null)
            {
                // the baked witch, feet on her position, sorted with the buildings and villagers by her feet
                witch.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder = VillageLooks.Standing;
                var body = new GameObject("Body").AddComponent<SpriteRenderer>();
                body.transform.SetParent(witchVisual, false);
                body.sharedMaterial = SpriteFx.Witch;
                body.color = SpriteFx.None;
                witchArt = WitchAnimator.Attach(witch.gameObject, sheet, body, () => witchVel);
                art.Follow(witch);
            }
            else
            {
                ShapeLibrary.MakeSprite("Body", ShapeType.Circle, cfg.witchColor, cfg.witchSize, Sorting.Player, witchVisual);
                var hat = ShapeLibrary.MakeSprite("Hat", ShapeType.Triangle, new Color32(0x3C, 0x2A, 0x5E, 0xFF), 1f, Sorting.Player + 1, witchVisual);
                hat.transform.localPosition = new Vector3(0.08f, cfg.witchSize * 0.62f, 0f);
                hat.transform.localScale = new Vector3(cfg.witchSize * 0.65f, cfg.witchSize * 0.6f, 1f);
            }
            witch.position = WitchStart;
        }

        // ------------------------------------------------------------------ HUD

        void BuildHud()
        {
            hud = UIKit.CreateColumn("VillageHUD", 5, transform);
            VirtualJoystick.Create(hud);

            labelLayer = UIKit.NewRect("Labels", hud);
            UIKit.Stretch(labelLayer);
            foreach (var s in spots)
            {
                s.Label = UIKit.Text(labelLayer, "", 32, UIKit.TextColor, TextAnchor.LowerCenter, FontStyle.Bold);
                UIKit.Place(s.Label.rectTransform, 0, 0, 420, 100);
                s.Label.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
            }

            var bar = UIKit.Image(hud, "TopBar", new Color(0.08f, 0.06f, 0.14f, 0.85f));
            UIKit.Place(bar.rectTransform, 540, 75, 1080, 150);
            herbText = Counter(bar.transform, 80, UIKit.HerbColor, ShapeType.Circle);
            mushText = Counter(bar.transform, 230, UIKit.MushroomColor, ShapeType.Circle);
            crystalText = Counter(bar.transform, 380, UIKit.CrystalColor, ShapeType.Diamond);
            popText = UIKit.Text(bar.transform, "", 38, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(popText.rectTransform, 800, 50, 480, 60);
            infectedText = UIKit.Text(bar.transform, "", 34, new Color32(0xC8, 0xC8, 0xC8, 0xFF), TextAnchor.MiddleLeft);
            UIKit.Place(infectedText.rectTransform, 800, 105, 480, 50);

            var menu = UIKit.Button(hud, "Menu", UIKit.Secondary, () => onBack?.Invoke(), 38);
            UIKit.Place((RectTransform)menu.transform, 110, 215, 180, 80);
            hintText = UIKit.Text(hud, "Walk up to a building to manage it", 34, UIKit.TextColor);
            UIKit.Place(hintText.rectTransform, 600, 215, 760, 60);
            hintText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);

            BuildPopup();
            BuildIntro();
        }

        static Text Counter(Transform parent, float x, Color color, ShapeType shape)
        {
            var icon = UIKit.Image(parent, "Icon", color, ShapeLibrary.Get(shape));
            UIKit.Place(icon.rectTransform, x - 40, 75, 46, 46);
            var t = UIKit.Text(parent, "0", 44, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(t.rectTransform, x + 45, 75, 100, 60);
            return t;
        }

        void BuildPopup()
        {
            var card = UIKit.Image(hud, "ActionCard", UIKit.PanelColor);
            card.raycastTarget = true; // taps on the card don't move the witch
            UIKit.Place(card.rectTransform, 540, 1580, 1020, 600);
            popup = card.gameObject;
            var c = card.transform;
            popTitle = UIKit.Text(c, "", 58, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(popTitle.rectTransform, 510, 55, 960, 80);
            popStatus = UIKit.Text(c, "", 40, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(popStatus.rectTransform, 510, 120, 960, 56);
            popInfo = UIKit.Text(c, "", 36, UIKit.TextColor, TextAnchor.UpperLeft);
            UIKit.Place(popInfo.rectTransform, 510, 265, 940, 210);
            popNote = UIKit.Text(c, "", 32, Red, TextAnchor.MiddleCenter);
            UIKit.Place(popNote.rectTransform, 510, 400, 960, 50);

            upgradeButton = UIKit.Button(c, "Upgrade", UIKit.Primary, OnUpgrade, 46);
            UIKit.Place((RectTransform)upgradeButton.transform, 175, 515, 300, 120);
            staffButton = UIKit.Button(c, "Staff", new Color32(0x4E, 0x8E, 0x5A, 0xFF), OnStaff, 46);
            UIKit.Place((RectTransform)staffButton.transform, 510, 515, 300, 120);
            unstaffButton = UIKit.Button(c, "Unstaff", UIKit.Secondary, OnUnstaff, 46);
            UIKit.Place((RectTransform)unstaffButton.transform, 845, 515, 300, 120);
            actionButton = UIKit.Button(c, "", UIKit.Primary, OnAction, 56);
            UIKit.Place((RectTransform)actionButton.transform, 510, 515, 560, 120);
            popup.SetActive(false);
        }

        void BuildIntro()
        {
            var dim = UIKit.Panel(hud, "Intro", new Color(0.04f, 0.03f, 0.08f, 0.6f)); // blocks the joystick
            introPanel = dim.gameObject;
            var card = UIKit.Image(dim.transform, "Card", UIKit.PanelColor);
            UIKit.Place(card.rectTransform, 540, 960, 940, 760);
            var c = card.transform;
            introTitle = UIKit.Text(c, "", 66, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(introTitle.rectTransform, 470, 110, 860, 110);
            introBody = UIKit.Text(c, "", 44, UIKit.TextColor, TextAnchor.UpperCenter);
            UIKit.Place(introBody.rectTransform, 470, 360, 840, 330);
            introPage = UIKit.Text(c, "", 34, UIKit.Muted);
            UIKit.Place(introPage.rectTransform, 470, 560, 400, 50);
            introNext = UIKit.Button(c, "Next", UIKit.Primary, NextIntroPage, 60);
            UIKit.Place((RectTransform)introNext.transform, 470, 670, 480, 130);
            introPanel.SetActive(false);
        }

        // ------------------------------------------------------------------ refresh

        public void Refresh()
        {
            if (meta == null) return;
            var p = meta.Profile;
            herbText.text = p.herbs.ToString();
            mushText.text = p.mushrooms.ToString();
            crystalText.text = p.crystals.ToString();
            popText.text = $"Villagers: {meta.FreeVillagers} free / {p.population}";
            infectedText.text = $"Infected waiting: {p.infectedWaiting}";
            foreach (var s in spots) RefreshSpot(s);
            if (art != null)
            {
                int built = 0;
                foreach (var b in db.buildings) if (meta.GetBuildingLevel(b.id) > 0) built++;
                art.SetLit(built, FirstRunPending);
            }
            SyncWanderers();
            if (focus != null) FillPopup(focus);
            hintText.text = FirstRunPending ? "Walk down to the glowing Meadow Gate" : "Walk up to a building to manage it";
        }

        void RefreshSpot(Spot s)
        {
            switch (s.Kind)
            {
                case SpotKind.Cauldron:
                    s.Label.text = meta.Profile.infectedWaiting > 0 ? $"Cauldron\n{meta.Profile.infectedWaiting} waiting" : "Cauldron";
                    return;
                case SpotKind.Gate:
                    s.Label.text = "To the Meadow";
                    return;
            }

            var b = s.Def;
            bool unlocked = meta.IsBuildingUnlocked(b);
            int lvl = meta.GetBuildingLevel(b.id);
            int active = meta.GetActiveLevel(b);
            int staff = meta.GetStaff(b.id);

            if (art != null)
            {
                // locked: a dark silhouette; ruin: smouldering; built: lit when anyone works there
                var m = art.SetHouse((int)b.id, unlocked ? lvl : -1, active > 0);
                float w = m != null ? (m.bw > 0 ? m.bw : m.w - 20) * PowerArt.PxU : 2.6f;
                s.Radius = w * 0.4f;
                s.LabelHeight = (m != null ? m.top * PowerArt.PxU : 2.6f) - 26f / art.Vu + 0.3f;
            }
            else
            {
            float size = 2.0f + 0.25f * lvl;
            s.Radius = size * 0.55f;
            s.LabelHeight = size * 0.5f + size * 0.45f + 0.15f;
            s.Body.transform.localScale = new Vector3(size, size * 0.8f, 1f);
            s.Roof.transform.localPosition = new Vector3(0f, size * 0.4f + size * 0.2f, 0f);
            s.Roof.transform.localScale = new Vector3(size * 1.15f, size * 0.45f, 1f);
            s.Door.transform.localPosition = new Vector3(0f, -size * 0.25f, 0f);
            s.Door.transform.localScale = new Vector3(size * 0.22f, size * 0.3f, 1f);
            }

            Color body;
            string label;
            if (!unlocked) { body = new Color(0.08f, 0.08f, 0.1f, 0.75f); label = $"{b.displayName}\nLocked ({b.populationRequired} villagers)"; }
            else if (lvl == 0) { body = new Color32(0x6E, 0x6A, 0x66, 0xFF); label = $"{b.displayName}\nRuins"; }
            else if (active == lvl) { body = b.color; label = $"{b.displayName}  Lv {lvl}"; }
            else if (active == 0) { body = Color.Lerp(b.color, new Color(0.4f, 0.4f, 0.42f), 0.7f); label = $"{b.displayName}  Lv {lvl}\nIdle: no villagers"; }
            else { body = Color.Lerp(b.color, new Color(0.4f, 0.4f, 0.42f), 0.4f); label = $"{b.displayName}  Lv {lvl}\nWorking as Lv {active}"; }
            if (unlocked && meta.CanUpgrade(b)) label += "  (+)";
            if (art == null)
            {
                s.Body.color = body;
                s.Roof.color = Color.Lerp(body, Color.black, 0.35f);
                s.Door.gameObject.SetActive(unlocked && lvl > 0);
            }
            s.Label.text = label;
            s.Label.color = unlocked && lvl > 0 && active < lvl ? Orange : (Color)UIKit.TextColor;

            // Up to 6 workers stand in front: one per 10 staff (at least one if anyone works here).
            int dots = staff <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(staff / 10f), 1, s.StaffDots.Count);
            for (int i = 0; i < s.StaffDots.Count; i++)
            {
                var d = s.StaffDots[i];
                d.gameObject.SetActive(i < dots);
                d.transform.localPosition = new Vector3((i - (dots - 1) * 0.5f) * 0.36f, -(2.0f + 0.25f * lvl) * 0.4f - 0.3f, 0f);
            }
        }

        // ------------------------------------------------------------------ popup

        void FillPopup(Spot s)
        {
            upgradeButton.gameObject.SetActive(false);
            staffButton.gameObject.SetActive(false);
            unstaffButton.gameObject.SetActive(false);
            actionButton.gameObject.SetActive(false);
            popNote.text = "";
            popStatus.color = UIKit.Gold;

            if (s.Kind == SpotKind.Cauldron)
            {
                popTitle.text = "Cauldron";
                popStatus.text = $"Infected waiting: {meta.Profile.infectedWaiting}";
                popInfo.text = "Brew a cure to turn rescued, infected villagers into healthy ones who can work in your buildings.";
                ShowAction("Brew");
                return;
            }
            if (s.Kind == SpotKind.Gate)
            {
                popTitle.text = "Meadow Gate";
                popStatus.text = "Start a run";
                popInfo.text = "Head into the Blight, survive the swarm and rescue infected villagers. Staffed buildings power you up.";
                ShowAction("Start Run");
                return;
            }

            var b = s.Def;
            int lvl = meta.GetBuildingLevel(b.id);
            int active = meta.GetActiveLevel(b);
            int staff = meta.GetStaff(b.id);
            int need = meta.RequiredStaff(b);
            int free = meta.FreeVillagers;
            bool max = meta.IsMaxLevel(b);
            popTitle.text = b.displayName;

            if (!meta.IsBuildingUnlocked(b))
            {
                popStatus.text = "Locked";
                popStatus.color = Red;
                popInfo.text = $"Unlocks when {b.populationRequired} villagers are cured " +
                               $"({b.populationRequired - meta.Profile.population} more).\nFirst level: {b.levels[0].description}";
                return;
            }

            int nextNeed = meta.StaffForNext(b);
            if (lvl == 0)
            {
                popStatus.text = "Ruins";
                popStatus.color = UIKit.Muted;
                popInfo.text = $"Build it: {b.levels[0].description}\nNeeds {nextNeed} villagers to build and to run.";
            }
            else
            {
                if (active == lvl) popStatus.text = $"Level {lvl} of {b.levels.Length}: working";
                else if (active == 0) { popStatus.text = $"Level {lvl} of {b.levels.Length}: idle, no buff"; popStatus.color = Red; }
                else { popStatus.text = $"Level {lvl} of {b.levels.Length}: working as Lv {active}"; popStatus.color = Orange; }
                string now = active > 0 ? b.levels[active - 1].description : "none";
                string next = max ? "Fully upgraded" : $"Next: {b.levels[lvl].description} (needs {nextNeed})";
                popInfo.text = $"Staff: {staff} / {need}    Free villagers: {free}\nBuff now: {now}\n{next}";
            }

            upgradeButton.gameObject.SetActive(true);
            upgradeButton.interactable = meta.CanUpgrade(b);
            UIKit.ButtonLabel(upgradeButton).text = max ? "Max" : lvl == 0 ? "Build" : "Upgrade";

            if (lvl > 0)
            {
                staffButton.gameObject.SetActive(true);
                unstaffButton.gameObject.SetActive(true);
                bool full = staff >= need;
                staffButton.interactable = meta.CanStaff(b);
                UIKit.ButtonLabel(staffButton).text = full ? "Staffed" : $"Staff +{Mathf.Min(need - staff, free)}";
                unstaffButton.interactable = staff > 0;
            }

            if (!max && !meta.CanUpgrade(b))
                popNote.text = $"Upgrading needs {nextNeed} villagers here or free (you have {meta.AvailableFor(b)})";
            else if (lvl > 0 && staff < need && free == 0)
                popNote.text = "No free villagers: unstaff another building or cure more";
            else if (lvl > 0 && staff < need)
                popNote.text = "Tap Staff to put villagers to work";
        }

        void ShowAction(string label)
        {
            actionButton.gameObject.SetActive(true);
            actionButton.interactable = true;
            UIKit.ButtonLabel(actionButton).text = label;
        }

        void OnUpgrade()
        {
            var def = focus?.Def;
            if (def == null || !meta.TryUpgrade(def)) return;
            Refresh();
            art?.PlayRaise((int)def.id, meta.GetBuildingLevel(def.id));
        }

        void OnStaff()
        {
            if (focus?.Def != null && meta.StaffBuilding(focus.Def) > 0) Refresh();
        }

        void OnUnstaff()
        {
            if (focus?.Def != null && meta.UnstaffBuilding(focus.Def) > 0) Refresh();
        }

        void OnAction()
        {
            if (focus == null) return;
            if (focus.Kind == SpotKind.Cauldron) onCauldron?.Invoke();
            else if (focus.Kind == SpotKind.Gate) onStartRun?.Invoke();
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (meta == null) return; // a script reload during Play wipes runtime references; restart Play
            float dt = Time.deltaTime;
            bool canMove = controls && introStep < 0 && !brewing;
            if (canMove) { MoveWitch(dt); UpdateFocus(); }
            else witchVel = Vector2.zero;
            if (brewing) StepBrew(dt);
            FollowCamera(dt);
            UpdateLabels();
            UpdateWanderers(dt);
            UpdateGuideArrow();
        }

        void MoveWitch(float dt)
        {
            Vector2 stick = VirtualJoystick.Instance != null ? VirtualJoystick.Instance.Value : Vector2.zero;
            Vector2 keys = PlayerController.ReadKeyboard();
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (PlayerController.DebugInput.HasValue) keys = PlayerController.DebugInput.Value;
#endif
            Vector2 input = keys.sqrMagnitude > stick.sqrMagnitude ? keys : stick;
            Vector2 from = witch.position;
            Vector2 pos = from + input * cfg.baseMoveSpeed * 1.3f * dt;

            // Push out of buildings and the Cauldron.
            foreach (var s in spots)
            {
                if (s.Radius <= 0f) continue;
                Vector2 d = pos - s.Pos;
                float min = s.Radius + WitchRadius;
                if (d.sqrMagnitude < min * min)
                    pos = s.Pos + (d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.down) * min;
            }
            pos.x = Mathf.Clamp(pos.x, -HalfW, HalfW);
            pos.y = Mathf.Clamp(pos.y, -HalfH, HalfH);
            witch.position = pos;
            witchVel = (pos - from) / dt;

            if (witchArt == null && Mathf.Abs(input.x) > 0.01f)
            {
                var sc = witchVisual.localScale;
                sc.x = Mathf.Abs(sc.x) * (input.x < 0 ? -1f : 1f);
                witchVisual.localScale = sc;
            }
        }

        void UpdateGuideArrow()
        {
            bool show = controls && introStep < 0 && FirstRunPending && focus?.Kind != SpotKind.Gate;
            guideArrow.gameObject.SetActive(show);
            if (show) guideArrow.transform.position = GatePos + new Vector2(0f, 2.3f + 0.2f * Mathf.Sin(Time.time * 4f));
        }

        Vector3 CameraTarget()
        {
            float halfViewW = CamSize * AspectCamera.Aspect;
            Vector2 c = brewing && art != null ? (Vector2)world.TransformPoint(art.CauldronAt) + new Vector2(0f, 1.6f) : (Vector2)witch.position;
            float x = Mathf.Clamp(c.x, -(HalfW + 1.5f - halfViewW), HalfW + 1.5f - halfViewW);
            float y = Mathf.Clamp(c.y, -(HalfH + 1.5f - CamSize), HalfH + 1.5f - CamSize);
            return new Vector3(x, y, -10f);
        }

        void SnapCamera() => cam.transform.position = camBase = CameraTarget();

        void FollowCamera(float dt)
        {
            camBase = Vector3.Lerp(camBase, CameraTarget(), 1f - Mathf.Exp(-8f * dt));
            Vector3 p = camBase;
            // the roar and a building landing shake the view (whole px)
            if (art != null && art.Shake > 0f)
            {
                Vector2 s = UnityEngine.Random.insideUnitCircle * art.Shake * 10f;
                p += new Vector3(Mathf.Round(s.x), Mathf.Round(s.y), 0f) / art.Vu;
            }
            cam.transform.position = p;
        }

        void UpdateFocus()
        {
            Spot best = null;
            float bestGap = float.MaxValue;
            Vector2 w = witch.position;
            foreach (var s in spots)
            {
                float gap = Vector2.Distance(w, s.Pos) - Mathf.Max(s.Radius, 0.8f) - InteractExtra;
                if (gap <= 0f && gap < bestGap) { best = s; bestGap = gap; }
            }
            if (best != focus)
            {
                focus = best;
                popup.SetActive(focus != null);
                hintText.gameObject.SetActive(focus == null);
                if (focus != null) { FillPopup(focus); popup.transform.SetAsLastSibling(); }
            }
            focusRing.gameObject.SetActive(focus != null);
            if (focus != null)
            {
                float pulse = 1f + 0.05f * Mathf.Sin(Time.time * 5f);
                float r = (Mathf.Max(focus.Radius, 0.8f) + 0.5f) * 2f * pulse;
                // with the art: a flat ring on the ground round a building's front, not its middle
                Vector2 at = focus.Pos;
                if (art != null && focus.Kind == SpotKind.Building) at += new Vector2(0f, -26f / art.Vu);
                focusRing.transform.position = at;
                focusRing.transform.localScale = new Vector3(r, art != null ? r * 0.55f : r, 1f);
            }
        }

        void UpdateLabels()
        {
            foreach (var s in spots)
            {
                Vector3 vp = cam.WorldToViewportPoint(s.Pos + new Vector2(0f, s.LabelHeight));
                bool visible = vp.x > -0.2f && vp.x < 1.2f && vp.y > -0.1f && vp.y < 1.2f;
                s.Label.enabled = visible;
                if (visible) s.Label.rectTransform.anchoredPosition = new Vector2(vp.x * 1080f, -(1f - vp.y) * 1920f + 50f);
            }
        }

        // ------------------------------------------------------------------ villagers

        void SyncWanderers()
        {
            int wantFree = Mathf.Min(MaxWanderers, meta.FreeVillagers);
            int wantInfected = Mathf.Min(MaxWanderers, meta.Profile.infectedWaiting);
            if (art != null) { if (!brewing) art.SyncFolk(wantFree, wantInfected); return; }
            int haveFree = 0, haveInfected = 0;
            foreach (var d in wanderers) { if (d.Infected) haveInfected++; else haveFree++; }
            for (int i = haveFree; i < wantFree; i++) wanderers.Add(MakeWanderer(false));
            for (int i = haveInfected; i < wantInfected; i++) wanderers.Add(MakeWanderer(true));
            for (int i = wanderers.Count - 1; i >= 0; i--)
            {
                var d = wanderers[i];
                if (d.Infected && haveInfected > wantInfected) { Destroy(d.T.gameObject); wanderers.RemoveAt(i); haveInfected--; }
                else if (!d.Infected && haveFree > wantFree) { Destroy(d.T.gameObject); wanderers.RemoveAt(i); haveFree--; }
            }
        }

        Wanderer MakeWanderer(bool infected)
        {
            var sr = ShapeLibrary.MakeSprite(infected ? "Infected" : "Villager", ShapeType.Circle,
                infected ? InfectedColor : VillagerColor, 0.3f, Sorting.Pickups, world);
            var d = new Wanderer { T = sr.transform, Infected = infected, Speed = UnityEngine.Random.Range(0.5f, 1.1f) };
            d.Pos = NextTarget(d);
            d.Target = NextTarget(d);
            d.T.position = d.Pos;
            return d;
        }

        static Vector2 NextTarget(Wanderer d) => d.Infected
            ? CauldronPos + UnityEngine.Random.insideUnitCircle * 2.4f + new Vector2(0f, -0.6f)
            : new Vector2(UnityEngine.Random.Range(-HalfW + 1f, HalfW - 1f), UnityEngine.Random.Range(-HalfH + 2f, HalfH - 2f));

        void UpdateWanderers(float dt)
        {
            if (art != null) return; // VillageLooks walks its own villagers
            foreach (var d in wanderers)
            {
                d.Pos = Vector2.MoveTowards(d.Pos, d.Target, (d.Infected ? d.Speed * 0.35f : d.Speed) * dt);
                if ((d.Pos - d.Target).sqrMagnitude < 0.01f) d.Target = NextTarget(d);
                d.T.position = d.Pos;
            }
        }
    }
}
