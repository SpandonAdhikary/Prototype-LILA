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
        static readonly Color Red = UIKit.Warning; // the Blight's violet: the UI has no red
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
            public Text Label;              // the signboard's name line
            public Text Sub;                // its status line (hidden when empty)
            public RectTransform Sign;      // an iron signboard, its pivot at the bottom centre
            public Image UpMark;            // a breathing gold pip: an upgrade is ready
            public float SignW, SignH;
            public bool SignOn;
            public Vector2 SignAt = new Vector2(float.NaN, float.NaN);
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
        Text introTitle, introBody;
        RectTransform introPipsRoot;
        Image[] introPips;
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

        // HUD layout, in column units (1080 x 1920, origin top-left), every edge on whole UIKit.Px
        const float BarY = 72f, BarH = 152f, BarBottom = 148f;          // the iron band, 4 units over the top edge
        const float ChipY = 76f, ChipPlate = 88f, ChipGap = 16f, ChipMargin = 36f, MinChipGap = 24f;
        const float MenuX = 144f, MenuY = 228f, MenuW = 240f, MenuH = 120f;
        const float HintY = 1840f, HintH = 88f, HintIn = 0.25f, HintHold = 4f, HintOut = 0.5f;
        const float SignPadX = 20f, SignPadY = 12f, SignLine = 44f, SignSubLine = 48f;
        const float CardX = 540f, CardW = 1032f, CardBottom = 1896f, CardPad = 44f, CardInner = 944f;
        const float CardTopPad = 64f, CardBottomPad = 40f, RowGap = 12f;
        const float HalfCell = 232f, NowNextW = 436f, BarInner = 928f, PipScale = 8f;
        const float IntroW = 944f, IntroH = 800f;
        static readonly Color DimTint = new Color(0.58f, 0.58f, 0.62f, 1f); // a locked card, darkened

        /// <summary>A top-bar chip: an icon on a slot plate and a number.</summary>
        class Chip
        {
            public RectTransform Root;
            public Text Num;
            public bool Pair, Compact;      // Pair: "free/total free"; Compact drops the word when the bar is full
            public int A = int.MinValue, B = int.MinValue;
            public float W;
        }

        /// <summary>A row of the building card; its body slides in when the card opens.</summary>
        class CardRow
        {
            public RectTransform Root, Body;
            public Reveal Rise;
            public bool Used;
        }

        RectTransform hud, labelLayer;
        readonly List<Chip> chips = new List<Chip>();
        Chip herbChip, mushChip, crystalChip, folkChip, waitChip;
        bool chipsDirty;
        RectTransform hintRoot, hintSlide;
        CanvasGroup hintGroup;
        Text hintText;
        float hintT = -1f;                 // seconds the hint toast has shown; below 0: hidden

        GameObject popup;
        Image cardImg, plaqueImg;
        UIKit.Frame cardFrame;
        float cardTop = CardBottom;
        readonly List<CardRow> cardRows = new List<CardRow>();
        CardRow rowStatus, rowGrid, rowChips, rowInfo, rowReq, rowStaff, rowPrimary;
        float layY;
        int layIdx;
        Spot cardFor, filling;
        int lastStaff = -1, lastFree = -1, lastHave = -1;
        Text popTitle, popStatus, popInfo;
        Image statusIcon;
        RectTransform cardPipsRoot;
        Image[] cardPips;
        Image staffCell;
        bool staffCellGold;
        Text staffVal, freeVal;
        Image nowChip, nextChip, arrowImg;
        Text nowText, nextText;
        Text reqCaption, reqNum;
        Image reqFill;
        Text staffWhy, unstaffWhy, upgradeWhy;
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
            ShowHint();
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
            HideHint();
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
                HideHint();
                if (VirtualJoystick.Instance != null) VirtualJoystick.Instance.Release();
            }
            Refresh();
            if (on) ShowHint();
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
                ShowHint();
                return;
            }
            // the card of whatever she stands by waits until the letter is read (UpdateFocus brings it back)
            focus = null;
            popup.SetActive(false);
            focusRing.gameObject.SetActive(false);
            HideHint();

            introTitle.text = IntroPages[introStep][0];
            FitPlaque(introTitle);
            introBody.text = IntroPages[introStep][1];
            PaintPips(introPips, introStep, introStep, introStep); // pages read gold, this one white-hot
            UIKit.ButtonLabel(introNext).text = introStep == IntroPages.Length - 1 ? "Let's go" : "Next";
            introPanel.SetActive(true);
            introPanel.transform.SetAsLastSibling();
            // each page comes in, staggered
            UIKit.RevealIn(introTitle.transform.parent, 0f, 0.24f, -24f);
            UIKit.RevealIn(introBody, 0.05f, 0.24f, -24f);
            UIKit.RevealIn(introPipsRoot, 0.10f, 0.24f, -24f);
            UIKit.RevealIn(introNext, 0.15f, 0.24f, -24f);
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

            // world labels: small iron signboards that follow their spot (UpdateLabels)
            labelLayer = UIKit.NewRect("Labels", hud);
            UIKit.Stretch(labelLayer);
            foreach (var s in spots) MakeSign(s);

            // the top band: resource chips and the villagers on one baseline, raised over the world
            var bar = UIKit.FramedImage(hud, "TopBar", UIKit.Frame.Bar);
            UIKit.Place(bar.rectTransform, 540f, BarY, 1088f, BarH);
            UIKit.Raise(bar, 3);
            UIKit.RevealIn(bar, 0f, 0.24f, 24f);
            herbChip = MakeChip(bar.transform, UIKit.Icon.Herb);
            mushChip = MakeChip(bar.transform, UIKit.Icon.Mushroom);
            crystalChip = MakeChip(bar.transform, UIKit.Icon.Crystal);
            folkChip = MakeChip(bar.transform, UIKit.Icon.Villager);
            folkChip.Pair = true;
            waitChip = MakeChip(bar.transform, UIKit.Icon.Infected);
            waitChip.Num.color = UIKit.Muted;

            var menu = UIKit.Button(hud, "Menu", UIKit.Secondary, () => onBack?.Invoke(), 40);
            UIKit.Place((RectTransform)menu.transform, MenuX, MenuY, MenuW, MenuH);
            UIKit.RevealIn(menu, 0.05f * (chips.Count + 1), 0.24f, -24f);

            BuildHint();
            BuildPopup();
            BuildIntro();
        }

        /// <summary>A chip on the top band: the icon on a slot plate, then its number (laid out by LayoutChips).</summary>
        Chip MakeChip(Transform bar, UIKit.Icon icon)
        {
            var c = new Chip { Root = UIKit.NewRect("Chip_" + icon, bar) };
            UIKit.Place(c.Root, ChipMargin + ChipPlate / 2f, ChipY, ChipPlate, ChipPlate);
            var slide = UIKit.NewRect("Slide", c.Root);
            UIKit.Stretch(slide);
            var plate = UIKit.FramedImage(slide, "Plate", UIKit.Frame.Slot);
            var prt = plate.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 0.5f);
            prt.sizeDelta = new Vector2(ChipPlate, ChipPlate);
            prt.anchoredPosition = new Vector2(ChipPlate / 2f, 0f);
            var sp = UIKit.IconSprite(icon);
            var ic = UIKit.Image(plate.transform, "Icon", Color.white, sp);
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            ic.rectTransform.sizeDelta = new Vector2(sp.rect.width * PipScale, sp.rect.height * PipScale);
            c.Num = UIKit.Text(slide, "0", 40, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            c.Num.horizontalOverflow = HorizontalWrapMode.Overflow;
            var nrt = c.Num.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 0.5f);
            nrt.sizeDelta = new Vector2(24f, ChipPlate);
            nrt.anchoredPosition = new Vector2(ChipPlate + ChipGap + 12f, 0f);
            UIKit.RevealIn(slide, 0.05f * (chips.Count + 1), 0.24f, -24f);
            chips.Add(c);
            return c;
        }

        void SetChip(Chip c, int a, int b)
        {
            if (c.A == a && c.B == b) return;
            bool first = c.A == int.MinValue;
            c.A = a; c.B = b;
            WriteChip(c);
            chipsDirty = true;
            if (!first) UIKit.Punch(c.Num, 0.3f, 0.22f);
        }

        static void WriteChip(Chip c)
        {
            c.Num.text = !c.Pair ? c.A.ToString() : c.Compact ? $"{c.A}/{c.B}" : $"{c.A}/{c.B} free";
        }

        /// <summary>Sizes each chip to its number and spreads them with equal gaps; the villagers chip drops
        /// its word if the band would get crowded.</summary>
        void LayoutChips()
        {
            chipsDirty = false;
            folkChip.Compact = false;
            WriteChip(folkChip);
            for (int pass = 0; pass < 2; pass++)
            {
                float total = 0f;
                for (int i = 0; i < chips.Count; i++)
                {
                    var c = chips[i];
                    float tw = Mathf.Max(8f, Mathf.Ceil(c.Num.preferredWidth / 8f) * 8f);
                    c.W = ChipPlate + ChipGap + tw;
                    var nrt = c.Num.rectTransform;
                    nrt.sizeDelta = new Vector2(tw, ChipPlate);
                    nrt.anchoredPosition = new Vector2(ChipPlate + ChipGap + tw / 2f, 0f);
                    total += c.W;
                }
                float room = 1080f - 2f * ChipMargin - total;
                if (pass == 0 && room < MinChipGap * (chips.Count - 1))
                {
                    folkChip.Compact = true;
                    WriteChip(folkChip);
                    continue;
                }
                float gap = Mathf.Max(8f, Mathf.Floor(room / Mathf.Max(1, chips.Count - 1) / UIKit.Px) * UIKit.Px);
                float left = ChipMargin + 4f; // bar-local: the band starts 4 units left of the screen
                for (int i = 0; i < chips.Count; i++)
                {
                    var c = chips[i];
                    c.Root.sizeDelta = new Vector2(c.W, ChipPlate);
                    c.Root.anchoredPosition = new Vector2(left + c.W / 2f, -ChipY);
                    left += c.W + gap;
                }
                break;
            }
        }

        /// <summary>The "walk up to a building" toast, in the thumb zone under the world labels.</summary>
        void BuildHint()
        {
            hintRoot = UIKit.NewRect("Hint", hud);
            UIKit.Place(hintRoot, 540f, HintY, 800f, HintH);
            hintGroup = hintRoot.gameObject.AddComponent<CanvasGroup>();
            hintGroup.blocksRaycasts = false;
            hintGroup.interactable = false;
            hintSlide = UIKit.NewRect("Slide", hintRoot);
            UIKit.Stretch(hintSlide);
            var plate = UIKit.FramedImage(hintSlide, "Plate", UIKit.Frame.Bar);
            UIKit.Stretch(plate.rectTransform);
            UIKit.Raise(plate, 2);
            hintText = UIKit.Text(plate.transform, "", 36, UIKit.TextColor);
            hintText.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Stretch(hintText.rectTransform, 32f, 32f, 0f, 0f);
            UIKit.RevealIn(hintSlide, 0f, 0.3f, -24f);
            hintRoot.gameObject.SetActive(false);
        }

        void SetHint(string text)
        {
            if (hintText.text == text) return;
            hintText.text = text;
            float w = Mathf.Ceil((hintText.preferredWidth + 64f) / 8f) * 8f;
            hintRoot.sizeDelta = new Vector2(Mathf.Min(w, CardW), HintH);
        }

        /// <summary>Shows the hint toast for a few seconds (only while she is free to walk and no card is up).</summary>
        void ShowHint()
        {
            if (!controls || brewing || introStep >= 0 || focus != null) return;
            hintT = 0f;
            hintGroup.alpha = 0f;
            hintRoot.gameObject.SetActive(true);
            UIKit.RevealIn(hintSlide, 0f, 0.3f, -24f);
        }

        void HideHint()
        {
            hintT = -1f;
            if (hintRoot.gameObject.activeSelf) hintRoot.gameObject.SetActive(false);
        }

        void UpdateHint()
        {
            if (hintT < 0f) return;
            hintT += Time.unscaledDeltaTime;
            float a = hintT < HintIn ? hintT / HintIn : hintT < HintIn + HintHold ? 1f : 1f - (hintT - HintIn - HintHold) / HintOut;
            if (a <= 0f) { HideHint(); return; }
            if (!Mathf.Approximately(hintGroup.alpha, a)) hintGroup.alpha = a;
        }

        /// <summary>A world label: an iron signboard (name, then a status line) sized to its text.</summary>
        void MakeSign(Spot s)
        {
            var sign = UIKit.NewRect("Sign", labelLayer);
            sign.anchorMin = sign.anchorMax = new Vector2(0f, 1f);
            sign.pivot = new Vector2(0.5f, 0f);
            sign.sizeDelta = new Vector2(160f, SignPadY * 2f + SignLine);
            var plate = UIKit.FramedImage(sign, "Plate", UIKit.Frame.Bar);
            UIKit.Stretch(plate.rectTransform);
            UIKit.Raise(plate, 2);
            s.Label = UIKit.Text(sign, "", 40, UIKit.TextColor, TextAnchor.UpperCenter, FontStyle.Bold);
            s.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            TopRow(s.Label.rectTransform, SignPadY, SignLine);
            s.Sub = UIKit.Text(sign, "", 36, UIKit.Muted, TextAnchor.UpperCenter);
            s.Sub.horizontalOverflow = HorizontalWrapMode.Overflow;
            TopRow(s.Sub.rectTransform, SignPadY + SignLine, SignSubLine);
            s.UpMark = UIKit.Image(sign, "UpgradeReady", Color.white, UIKit.PipSprite(UIKit.PipKind.Gold));
            var u = s.UpMark.rectTransform;
            u.anchorMin = u.anchorMax = new Vector2(1f, 1f);
            u.sizeDelta = new Vector2(7f * UIKit.Px, 7f * UIKit.Px);
            u.anchoredPosition = new Vector2(-2f, -2f);
            s.UpMark.gameObject.AddComponent<Breathe>();
            s.UpMark.gameObject.SetActive(false);
            sign.gameObject.AddComponent<Appear>();
            s.Sign = sign;
            s.SignOn = false;
            sign.gameObject.SetActive(false);
        }

        static void TopRow(RectTransform rt, float top, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, h);
            rt.anchoredPosition = new Vector2(0f, -top);
        }

        void SetSign(Spot s, string title, string sub, Color titleColor, Color subColor, bool upgradeReady)
        {
            if (sub == null) sub = "";
            if (s.Label.text != title || s.Sub.text != sub)
            {
                s.Label.text = title;
                s.Sub.text = sub;
                bool two = sub.Length > 0;
                s.Sub.gameObject.SetActive(two);
                float w = Mathf.Max(s.Label.preferredWidth, two ? s.Sub.preferredWidth : 0f) + 2f * SignPadX;
                s.SignW = Mathf.Ceil(w / 8f) * 8f;
                s.SignH = SignPadY * 2f + SignLine + (two ? SignSubLine : 0f);
                s.Sign.sizeDelta = new Vector2(s.SignW, s.SignH);
                s.SignAt = new Vector2(float.NaN, float.NaN); // re-place it next frame
            }
            s.Label.color = titleColor;
            s.Sub.color = subColor;
            if (s.UpMark.gameObject.activeSelf != upgradeReady) s.UpMark.gameObject.SetActive(upgradeReady);
        }

        void BuildPopup()
        {
            // a forged sheet held to the bottom (its height follows its rows), its name on a plaque straddling the top
            cardImg = UIKit.OrnateSheet(hud, "ActionCard", CardX, CardBottom - 300f, CardW, 600f, UIKit.Frame.Ornate);
            cardImg.raycastTarget = true; // taps on the card don't move the witch
            cardFrame = UIKit.Frame.Ornate;
            popup = cardImg.gameObject;
            popup.AddComponent<Appear>();
            var c = cardImg.transform;

            rowStatus = CardRowOf(c, "Status");
            rowGrid = CardRowOf(c, "Stats");
            rowChips = CardRowOf(c, "NowNext");
            rowInfo = CardRowOf(c, "Info");
            rowReq = CardRowOf(c, "Need");
            rowStaff = CardRowOf(c, "Staffing");
            rowPrimary = CardRowOf(c, "Action");

            // the plaque goes on after the rows, so it sits over them
            popTitle = UIKit.Header(c, "", CardW / 2f, 0f, 50);
            plaqueImg = popTitle.transform.parent.GetComponent<Image>();
            UIKit.RevealIn(plaqueImg, 0f, 0.24f, -24f);

            // status: level pips (or an icon) and a word, centred as a group
            statusIcon = UIKit.Image(rowStatus.Body, "Icon", Color.white);
            popStatus = UIKit.Text(rowStatus.Body, "", 40, UIKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            popStatus.horizontalOverflow = HorizontalWrapMode.Overflow;

            // stats: a two-column grid of icon / name / value cells
            staffCell = StatCell(rowGrid.Body, CardPad + HalfCell, "Staff", out staffVal);
            StatCell(rowGrid.Body, CardW - CardPad - HalfCell, "Free villagers", out freeVal);

            // now -> next: two chips joined by an arrow
            nowChip = UIKit.FramedImage(rowChips.Body, "Now", UIKit.Frame.Slot);
            nextChip = UIKit.FramedImage(rowChips.Body, "Next", UIKit.Frame.SlotGold);
            nowText = ChipText(nowChip);
            nextText = ChipText(nextChip);
            arrowImg = UIKit.Image(rowChips.Body, "Arrow", Color.white, ArrowSprite);

            // a description
            popInfo = UIKit.Text(rowInfo.Body, "", 36, UIKit.TextColor, TextAnchor.UpperLeft);
            UIKit.Place(popInfo.rectTransform, CardW / 2f, 24f, CardInner, 48f);

            // have / need: a caption, the numbers, a gold bar in a well
            reqCaption = UIKit.Text(rowReq.Body, "", 36, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(reqCaption.rectTransform, CardPad + 310f, 22f, 620f, 44f);
            reqNum = UIKit.Text(rowReq.Body, "", 40, UIKit.Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(reqNum.rectTransform, CardW - CardPad - 160f, 22f, 320f, 44f);
            var well = UIKit.FramedImage(rowReq.Body, "Bar", UIKit.Frame.Slot);
            UIKit.Place(well.rectTransform, CardW / 2f, 72f, CardInner, 40f);
            reqFill = UIKit.Image(well.transform, "Fill", UIKit.HearthGold);
            var frt = reqFill.rectTransform;
            frt.anchorMin = frt.anchorMax = new Vector2(0f, 0.5f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.anchoredPosition = new Vector2(8f, 0f);
            frt.sizeDelta = new Vector2(0f, 24f);
            var lit = UIKit.Image(reqFill.transform, "Lit", UIKit.GoldLight);
            TopRow(lit.rectTransform, 0f, UIKit.Px);

            // staffing: a pair of secondary buttons, each with its reason under it when it is off
            staffButton = UIKit.Button(rowStaff.Body, "Staff", UIKit.Secondary, OnStaff, 50);
            UIKit.Place((RectTransform)staffButton.transform, CardPad + HalfCell, 56f, 2f * HalfCell, 112f);
            unstaffButton = UIKit.Button(rowStaff.Body, "Unstaff", UIKit.Secondary, OnUnstaff, 50);
            UIKit.Place((RectTransform)unstaffButton.transform, CardW - CardPad - HalfCell, 56f, 2f * HalfCell, 112f);
            staffWhy = WhyText(rowStaff.Body, CardPad + HalfCell, 140f, 2f * HalfCell + 32f);
            unstaffWhy = WhyText(rowStaff.Body, CardW - CardPad - HalfCell, 140f, 2f * HalfCell + 32f);

            // the one primary action, in the thumb zone
            upgradeButton = UIKit.Button(rowPrimary.Body, "Upgrade", UIKit.Primary, OnUpgrade, 60);
            UIKit.Place((RectTransform)upgradeButton.transform, CardW / 2f, 76f, 600f, 152f);
            actionButton = UIKit.Button(rowPrimary.Body, "", UIKit.Primary, OnAction, 60);
            UIKit.Place((RectTransform)actionButton.transform, CardW / 2f, 76f, 600f, 152f);
            upgradeWhy = WhyText(rowPrimary.Body, CardW / 2f, 180f, 720f);
            popup.SetActive(false);
        }

        CardRow CardRowOf(Transform parent, string label)
        {
            var r = new CardRow { Root = UIKit.NewRect(label, parent) };
            UIKit.Place(r.Root, CardW / 2f, 4f, CardW, 8f);
            r.Body = UIKit.NewRect("Body", r.Root);
            UIKit.Stretch(r.Body);
            r.Rise = UIKit.RevealIn(r.Body, 0f, 0.24f, -24f);
            cardRows.Add(r);
            return r;
        }

        static Image StatCell(Transform parent, float x, string label, out Text value)
        {
            var cell = UIKit.FramedImage(parent, "Cell_" + label, UIKit.Frame.Slot);
            UIKit.Place(cell.rectTransform, x, 36f, 2f * HalfCell, 72f);
            UIKit.IconImage(cell.transform, UIKit.Icon.Villager, 36f, 36f, PipScale);
            var cap = UIKit.Text(cell.transform, label, 36, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(cap.rectTransform, 72f + 184f, 36f, 368f, 72f);
            value = UIKit.Text(cell.transform, "", 40, UIKit.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            UIKit.Place(value.rectTransform, 2f * HalfCell - 16f - 100f, 36f, 200f, 72f);
            return cell;
        }

        static Text ChipText(Image chip)
        {
            var t = UIKit.Text(chip.transform, "", 36, UIKit.TextColor);
            UIKit.Stretch(t.rectTransform, 16f, 16f, 12f, 12f);
            return t;
        }

        static Text WhyText(Transform parent, float x, float y, float w)
        {
            var t = UIKit.Text(parent, "", 36, UIKit.Muted);
            UIKit.Place(t.rectTransform, x, y, w, 48f);
            return t;
        }

        void BuildIntro()
        {
            // a scorched letter with a plaque title, over an ink veil and vignette (they also block the joystick)
            var dim = UIKit.Veil(hud, "Intro", 0.7f);
            introPanel = dim.gameObject;
            UIKit.Vignette(dim.transform, 0.8f);
            dim.gameObject.AddComponent<Appear>().Seconds = 0.3f;
            var letter = UIKit.FramedImage(dim.transform, "Card", UIKit.Frame.Parchment);
            UIKit.Place(letter.rectTransform, 540f, 960f, IntroW, IntroH);
            UIKit.Raise(letter, 3);
            var c = letter.transform;
            introBody = UIKit.Text(c, "", 45, UIKit.Ink, TextAnchor.UpperCenter);
            UIKit.Place(introBody.rectTransform, IntroW / 2f, 304f, 824f, 384f);
            introPipsRoot = UIKit.Pips(c, IntroW / 2f, 556f, 0, IntroPages.Length, PipScale);
            introPips = PipImages(introPipsRoot, IntroPages.Length);
            introNext = UIKit.Button(c, "Next", UIKit.Secondary, NextIntroPage, 60);
            UIKit.Place((RectTransform)introNext.transform, IntroW / 2f, 680f, 480f, 128f);
            introTitle = UIKit.Header(c, "", IntroW / 2f, 0f, 50);
            introPanel.SetActive(false);
        }

        // ------------------------------------------------------------------ refresh

        public void Refresh()
        {
            if (meta == null) return;
            var p = meta.Profile;
            // chips change (and punch) only when their numbers do
            SetChip(herbChip, p.herbs, 0);
            SetChip(mushChip, p.mushrooms, 0);
            SetChip(crystalChip, p.crystals, 0);
            SetChip(folkChip, meta.FreeVillagers, p.population);
            SetChip(waitChip, p.infectedWaiting, 0);
            waitChip.Num.color = p.infectedWaiting > 0 ? UIKit.TextColor : UIKit.Muted;
            if (chipsDirty) LayoutChips();
            foreach (var s in spots) RefreshSpot(s);
            if (art != null)
            {
                int built = 0;
                foreach (var b in db.buildings) if (meta.GetBuildingLevel(b.id) > 0) built++;
                art.SetLit(built, FirstRunPending);
            }
            SyncWanderers();
            if (focus != null) FillPopup(focus);
            SetHint(FirstRunPending ? "Walk down to the glowing Meadow Gate" : "Walk up to a building to manage it");
        }

        void RefreshSpot(Spot s)
        {
            switch (s.Kind)
            {
                case SpotKind.Cauldron:
                    int waiting = meta.Profile.infectedWaiting;
                    SetSign(s, "Cauldron", waiting > 0 ? $"{waiting} waiting" : null, UIKit.TextColor, UIKit.Gold, false);
                    return;
                case SpotKind.Gate:
                    SetSign(s, "To the Meadow", null, FirstRunPending ? UIKit.Gold : UIKit.TextColor, UIKit.Muted, false);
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
            string title = b.displayName, sub = null;
            Color titleColor = UIKit.TextColor, subColor = UIKit.Muted;
            if (!unlocked) { body = new Color(0.08f, 0.08f, 0.1f, 0.75f); sub = $"Locked ({b.populationRequired} villagers)"; titleColor = UIKit.Muted; }
            else if (lvl == 0) { body = new Color32(0x6E, 0x6A, 0x66, 0xFF); sub = "Ruins"; }
            else if (active == lvl) { body = b.color; title = $"{b.displayName}  Lv {lvl}"; }
            else if (active == 0) { body = Color.Lerp(b.color, new Color(0.4f, 0.4f, 0.42f), 0.7f); title = $"{b.displayName}  Lv {lvl}"; sub = "Idle: no villagers"; subColor = Red; }
            else { body = Color.Lerp(b.color, new Color(0.4f, 0.4f, 0.42f), 0.4f); title = $"{b.displayName}  Lv {lvl}"; sub = $"Working as Lv {active}"; subColor = Red; }
            if (art == null)
            {
                s.Body.color = body;
                s.Roof.color = Color.Lerp(body, Color.black, 0.35f);
                s.Door.gameObject.SetActive(unlocked && lvl > 0);
            }
            // "(+)" became a breathing gold pip on the sign's corner
            SetSign(s, title, sub, titleColor, subColor, unlocked && meta.CanUpgrade(b));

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
            BeginCard(s);

            if (s.Kind == SpotKind.Cauldron)
            {
                int waiting = meta.Profile.infectedWaiting;
                SetCardLook(UIKit.Frame.OrnateTeal, false);
                SetTitle("Cauldron");
                SetStatus(UIKit.IconSprite(UIKit.Icon.Infected), 0, $"Infected waiting: {waiting}", waiting > 0 ? UIKit.Gold : UIKit.Muted);
                SetInfo("Brew a cure to turn rescued, infected villagers into healthy ones who can work in your buildings.", UIKit.TextColor);
                ShowAction("Brew");
                EndCard(s);
                return;
            }
            if (s.Kind == SpotKind.Gate)
            {
                SetCardLook(UIKit.Frame.OrnateTeal, false);
                SetTitle("Meadow Gate");
                SetStatus(null, 0, "Start a run", UIKit.Gold);
                SetInfo("Head into the Blight, survive the swarm and rescue infected villagers. Staffed buildings power you up.", UIKit.TextColor);
                ShowAction("Start Run");
                EndCard(s);
                return;
            }

            var b = s.Def;
            int lvl = meta.GetBuildingLevel(b.id);
            int active = meta.GetActiveLevel(b);
            int staff = meta.GetStaff(b.id);
            int need = meta.RequiredStaff(b);
            int free = meta.FreeVillagers;
            bool max = meta.IsMaxLevel(b);
            SetTitle(b.displayName);

            if (!meta.IsBuildingUnlocked(b))
            {
                // a dim card: the lock, what it would give, and how close the village is to opening it
                int pop = meta.Profile.population;
                SetCardLook(UIKit.Frame.Ornate, true);
                SetButtons(false, false, false);
                SetStatus(LockSprite, 0, "Locked", Red);
                SetInfo($"Unlocks when {b.populationRequired} villagers are cured ({b.populationRequired - pop} more).\nFirst level: {b.levels[0].description}", UIKit.Muted);
                SetNeed("Cured villagers", pop, b.populationRequired);
                EndCard(s);
                return;
            }

            SetCardLook(UIKit.Frame.Ornate, false);
            SetButtons(true, lvl > 0, false);
            int nextNeed = meta.StaffForNext(b);
            int have = meta.AvailableFor(b);
            bool canUp = meta.CanUpgrade(b);

            // level pips (staffed levels gold, built but unstaffed violet, the next one white-hot when it can be built)
            string status;
            Color statusColor;
            if (lvl == 0) { status = "Ruins"; statusColor = UIKit.Muted; }
            else if (active == lvl) { status = $"Lv {lvl}: working"; statusColor = UIKit.Gold; }
            else if (active == 0) { status = $"Lv {lvl}: idle, no buff"; statusColor = Red; }
            else { status = $"Lv {lvl}: working as Lv {active}"; statusColor = Red; }
            SetStatus(null, b.levels.Length, status, statusColor);
            PaintPips(cardPips, active, lvl, canUp ? lvl : -1);

            bool same = cardFor == s;
            if (lvl > 0)
            {
                staffVal.text = $"{staff} / {need}";
                staffVal.color = staff < need ? Red : UIKit.TextColor;
                freeVal.text = free.ToString();
                bool gold = staff >= need;
                if (gold != staffCellGold) { staffCellGold = gold; UIKit.Framed(staffCell, gold ? UIKit.Frame.SlotGold : UIKit.Frame.Slot); }
                if (same && staff != lastStaff) UIKit.Punch(staffVal);
                if (same && free != lastFree) UIKit.Punch(freeVal);
                PlaceRow(rowGrid, 72f);
            }

            string now = active > 0 ? $"Lv {active}: {b.levels[active - 1].description}" : lvl == 0 ? "No buff yet" : "No buff (idle)";
            Color nowColor = active > 0 ? UIKit.TextColor : lvl == 0 ? UIKit.Muted : Red;
            string next = max ? "Fully upgraded" : $"Lv {lvl + 1}: {b.levels[lvl].description}";
            SetNowNext(now, nowColor, next, max ? UIKit.Gold : UIKit.TextColor);

            if (!max) SetNeed(lvl == 0 ? "Villagers to build and run" : "Villagers here or free", have, nextNeed);

            if (lvl > 0)
            {
                bool full = staff >= need;
                staffButton.interactable = meta.CanStaff(b);
                UIKit.ButtonLabel(staffButton).text = full ? "Staffed" : $"Staff +{Mathf.Min(need - staff, free)}";
                unstaffButton.interactable = staff > 0;
                SetWhy(staffWhy, staffButton.interactable ? "" : full ? "All posts filled" : "No free villagers", full ? UIKit.Muted : Red);
                SetWhy(unstaffWhy, staff > 0 ? "" : "Nobody works here", UIKit.Muted);
                PlaceRow(rowStaff, staffWhy.text.Length > 0 || unstaffWhy.text.Length > 0 ? 168f : 112f);
            }

            upgradeButton.interactable = canUp;
            UIKit.ButtonLabel(upgradeButton).text = max ? "Max" : lvl == 0 ? "Build" : "Upgrade";
            int short_ = nextNeed - have;
            SetWhy(upgradeWhy, max ? "Fully upgraded" : canUp ? "" : $"Needs {short_} more villager{(short_ == 1 ? "" : "s")}", max ? UIKit.Muted : Red);
            PlaceRow(rowPrimary, upgradeWhy.text.Length > 0 ? 208f : 152f);

            lastStaff = staff;
            lastFree = free;
            EndCard(s);
        }

        void ShowAction(string label)
        {
            SetButtons(false, false, true);
            actionButton.interactable = true;
            UIKit.ButtonLabel(actionButton).text = label;
            SetWhy(upgradeWhy, "", UIKit.Muted);
            PlaceRow(rowPrimary, 152f);
        }

        // SetActive on the state it already has does nothing, so buttons keep their state across refreshes
        void SetButtons(bool upgrade, bool staffPair, bool action)
        {
            upgradeButton.gameObject.SetActive(upgrade);
            staffButton.gameObject.SetActive(staffPair);
            unstaffButton.gameObject.SetActive(staffPair);
            actionButton.gameObject.SetActive(action);
        }

        void BeginCard(Spot s)
        {
            filling = s;
            layY = CardTopPad;
            layIdx = 0;
            for (int i = 0; i < cardRows.Count; i++) cardRows[i].Used = false;
        }

        /// <summary>Hides the rows this card did not use and sizes the sheet to the rest, its bottom held 24 units off the edge.</summary>
        void EndCard(Spot s)
        {
            for (int i = 0; i < cardRows.Count; i++)
            {
                var r = cardRows[i];
                if (!r.Used && r.Root.gameObject.activeSelf) r.Root.gameObject.SetActive(false);
            }
            float h = Mathf.Ceil((layY + CardBottomPad) / 8f) * 8f;
            UIKit.Place(cardImg.rectTransform, CardX, CardBottom - h / 2f, CardW, h);
            cardTop = CardBottom - h;
            cardFor = s;
        }

        /// <summary>Puts a row next down the card; rows switched on slide in, staggered 0.05 s after the plaque.</summary>
        void PlaceRow(CardRow r, float h)
        {
            if (layIdx > 0) layY += RowGap;
            UIKit.Place(r.Root, CardW / 2f, layY + h / 2f, CardW, h);
            r.Rise.Delay = 0.05f * (layIdx + 1);
            r.Used = true;
            if (!r.Root.gameObject.activeSelf) r.Root.gameObject.SetActive(true);
            layY += h;
            layIdx++;
        }

        void SetCardLook(UIKit.Frame f, bool dim)
        {
            if (f != cardFrame) { cardFrame = f; UIKit.Framed(cardImg, f); }
            Color tint = dim ? DimTint : Color.white;
            cardImg.color = tint;
            plaqueImg.color = tint;
        }

        void SetTitle(string t)
        {
            if (popTitle.text == t) return;
            popTitle.text = t;
            FitPlaque(popTitle);
        }

        /// <summary>Re-fits a UIKit.Header plaque's width to its text (same rule as the kit).</summary>
        static void FitPlaque(Text t)
        {
            var plate = (RectTransform)t.transform.parent;
            float h = plate.sizeDelta.y;
            float w = Mathf.Max(h * 3f, t.preferredWidth + UIKit.Px * 24f);
            w = Mathf.Ceil(w / (2f * UIKit.Px)) * 2f * UIKit.Px;
            plate.sizeDelta = new Vector2(w, h);
        }

        /// <summary>The status row: level pips (pipTotal > 0) or an icon, then a word, centred as one group.</summary>
        void SetStatus(Sprite lead, int pipTotal, string text, Color color)
        {
            float leadW = 0f, leadH = 0f;
            if (pipTotal > 0)
            {
                EnsureCardPips(pipTotal);
                leadW = pipTotal * 8f * PipScale;
                leadH = 7f * PipScale;
            }
            else if (lead != null)
            {
                leadW = lead.rect.width * PipScale;
                leadH = lead.rect.height * PipScale;
            }
            if (cardPipsRoot != null) cardPipsRoot.gameObject.SetActive(pipTotal > 0);
            statusIcon.gameObject.SetActive(pipTotal <= 0 && lead != null);
            popStatus.text = text;
            popStatus.color = color;
            float tw = Mathf.Ceil(popStatus.preferredWidth / 8f) * 8f;
            float gap = leadW > 0f ? 24f : 0f;
            float h = Mathf.Max(56f, Mathf.Ceil(leadH / 8f) * 8f);
            float x0 = Mathf.Round((CardW - leadW - gap - tw) / 2f / UIKit.Px) * UIKit.Px;
            if (pipTotal > 0) UIKit.Place(cardPipsRoot, x0 + leadW / 2f, h / 2f, leadW, leadH);
            else if (lead != null)
            {
                statusIcon.sprite = lead;
                UIKit.Place(statusIcon.rectTransform, x0 + leadW / 2f, h / 2f, leadW, leadH);
            }
            UIKit.Place(popStatus.rectTransform, x0 + leadW + gap + tw / 2f, h / 2f, tw, h);
            PlaceRow(rowStatus, h);
        }

        void EnsureCardPips(int total)
        {
            if (cardPips != null && cardPips.Length == total) return;
            if (cardPipsRoot != null) Destroy(cardPipsRoot.gameObject);
            cardPipsRoot = UIKit.Pips(rowStatus.Body, 0f, 0f, 0, total, PipScale);
            cardPips = PipImages(cardPipsRoot, total);
        }

        static Image[] PipImages(RectTransform root, int n)
        {
            var imgs = new Image[n];
            for (int i = 0; i < n; i++) imgs[i] = root.GetChild(i).GetComponent<Image>();
            return imgs;
        }

        /// <summary>Pips below `gold` lit gold, then violet up to `violetTo`, `white` white-hot, the rest empty.</summary>
        static void PaintPips(Image[] imgs, int gold, int violetTo, int white)
        {
            if (imgs == null) return;
            for (int i = 0; i < imgs.Length; i++)
            {
                var k = i == white ? UIKit.PipKind.White : i < gold ? UIKit.PipKind.Gold : i < violetTo ? UIKit.PipKind.Violet : UIKit.PipKind.Empty;
                var sp = UIKit.PipSprite(k);
                if (imgs[i].sprite != sp) imgs[i].sprite = sp;
            }
        }

        void SetInfo(string text, Color color)
        {
            popInfo.text = text;
            popInfo.color = color;
            var rt = popInfo.rectTransform;
            rt.sizeDelta = new Vector2(CardInner, 48f); // width first, so the wrap is measured at it
            float h = Mathf.Max(48f, Mathf.Ceil(popInfo.preferredHeight / 8f) * 8f);
            UIKit.Place(rt, CardW / 2f, h / 2f, CardInner, h);
            PlaceRow(rowInfo, h);
        }

        void SetNowNext(string now, Color nowColor, string next, Color nextColor)
        {
            nowText.text = now;
            nowText.color = nowColor;
            nextText.text = next;
            nextText.color = nextColor;
            float nowX = CardPad + NowNextW / 2f, nextX = CardW - CardPad - NowNextW / 2f;
            // placed at one line first, so the texts know their width before measuring
            UIKit.Place(nowChip.rectTransform, nowX, 36f, NowNextW, 72f);
            UIKit.Place(nextChip.rectTransform, nextX, 36f, NowNextW, 72f);
            float th = Mathf.Max(nowText.preferredHeight, nextText.preferredHeight);
            float h = Mathf.Max(72f, Mathf.Ceil((th + 24f) / 8f) * 8f);
            UIKit.Place(nowChip.rectTransform, nowX, h / 2f, NowNextW, h);
            UIKit.Place(nextChip.rectTransform, nextX, h / 2f, NowNextW, h);
            UIKit.Place(arrowImg.rectTransform, CardW / 2f, h / 2f, 8f * PipScale, 7f * PipScale);
            PlaceRow(rowChips, h);
        }

        /// <summary>A have / need bar: gold fill, the numbers in Warning violet while short.</summary>
        void SetNeed(string caption, int have, int need)
        {
            reqCaption.text = caption;
            reqNum.text = $"{have} / {need}";
            reqNum.color = have < need ? Red : UIKit.Gold;
            float k = need > 0 ? Mathf.Clamp01(have / (float)need) : 1f;
            float w = Mathf.Round(BarInner * k / UIKit.Px) * UIKit.Px;
            reqFill.rectTransform.sizeDelta = new Vector2(w, 24f);
            if (reqFill.gameObject.activeSelf != w > 0f) reqFill.gameObject.SetActive(w > 0f);
            if (cardFor == filling && have != lastHave) UIKit.Punch(reqNum);
            lastHave = have;
            PlaceRow(rowReq, 96f);
        }

        static void SetWhy(Text t, string text, Color color)
        {
            t.text = text;
            t.color = color;
        }

        // the card's tiny pixel glyphs (string art, in the UIKit palette)
        const string LockArt = "..kkkkk..|.kSSSSSk.|.kSk.kSk.|.kSk.kSk.|.kSk.kSk.|kkkkkkkkk|kYyyyyyok|kyyykyyok|kyyykyyok|koyyyyook|kkkkkkkkk";
        const string ArrowArt = "....k...|....kk..|kkkkkYk.|kYYYYYyk|kkkkkyk.|....kk..|....k...";
        static Sprite lockSprite, arrowSprite;
        static Sprite LockSprite => lockSprite != null ? lockSprite : (lockSprite = PixelSprite("Lock", LockArt));
        static Sprite ArrowSprite => arrowSprite != null ? arrowSprite : (arrowSprite = PixelSprite("ArrowRight", ArrowArt));

        static Sprite PixelSprite(string spriteName, string art)
        {
            var rows = art.Split('|');
            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = spriteName };
            var pixels = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int col = 0; col < w; col++)
                    pixels[(h - 1 - row) * w + col] = ArtColor(rows[row][col]);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f / UIKit.Px, 0, SpriteMeshType.FullRect);
            sp.name = spriteName;
            return sp;
        }

        static Color32 ArtColor(char ch)
        {
            switch (ch)
            {
                case 'k': return UIKit.Ink;
                case 'S': return UIKit.Muted;
                case 'o': return UIKit.GoldDark;
                case 'y': return UIKit.HearthGold;
                case 'Y': return UIKit.GoldLight;
                default: return new Color32(0, 0, 0, 0);
            }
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
            UpdateHint();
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
                if (focus != null)
                {
                    HideHint();
                    popup.SetActive(false); // replays the entrance when she walks from one spot straight to the next
                    popup.SetActive(true);
                    FillPopup(focus);
                    popup.transform.SetAsLastSibling();
                }
                else
                {
                    popup.SetActive(false);
                    ShowHint();
                }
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
            // signs keep clear of the top band, the Menu button, the open card and the hint toast:
            // a small overlap nudges a sign, a big one (its spot is behind the HUD) hides it
            float floor = popup.activeSelf ? cardTop - 8f : hintT >= 0f ? HintY - HintH / 2f - 8f : 1912f;
            float ceiling = BarBottom + 8f;
            float menuTop = MenuY - MenuH / 2f, menuBottom = MenuY + MenuH / 2f, menuRight = MenuX + MenuW / 2f;
            foreach (var s in spots)
            {
                if (s.Sign == null) continue;
                Vector3 vp = cam.WorldToViewportPoint(s.Pos + new Vector2(0f, s.LabelHeight));
                float sx = vp.x * 1080f, sy = (1f - vp.y) * 1920f; // the sign's bottom centre, in column units
                // the spot whose card is open is named on the card's plaque: its sign steps aside
                bool on = s.SignW > 0f && vp.x > -0.05f && vp.x < 1.05f && !(popup.activeSelf && s == focus);
                if (on && sy > floor) { if (sy - floor <= 48f) sy = floor; else on = false; }
                if (on && sy - s.SignH < ceiling) { if (sy < ceiling + 24f) on = false; else sy = ceiling + s.SignH; }
                if (on)
                {
                    float half = s.SignW / 2f;
                    sx = Mathf.Clamp(sx, 8f + half, 1072f - half);
                    if (sy > menuTop - 8f && sy - s.SignH < menuBottom + 8f && sx - half < menuRight + 8f) sx = menuRight + 8f + half;
                    var at = new Vector2(Mathf.Round(sx / UIKit.Px) * UIKit.Px, -Mathf.Round(sy / UIKit.Px) * UIKit.Px);
                    if (at != s.SignAt) { s.SignAt = at; s.Sign.anchoredPosition = at; }
                }
                if (on != s.SignOn) { s.SignOn = on; s.Sign.gameObject.SetActive(on); }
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
