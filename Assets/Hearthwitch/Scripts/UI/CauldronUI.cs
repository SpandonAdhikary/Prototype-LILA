using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Cauldron, one-click brew: pick how many doses to brew (one per villager, starting at the number
    /// waiting) and optionally crystals to save herbs; the herb and mushroom cost is worked out. Then the
    /// Result screen (doses, villagers cured counting up, new population, buildings unlocked).
    /// The match-3 is deferred behind IBrewResolver.
    /// </summary>
    public class CauldronUI : MonoBehaviour
    {
        const float CountDelay = 0.3f, CountSeconds = 1.2f;
        // hold-to-repeat on the steppers: starts after 0.4 s at 8 steps/s, rising to 20/s over 1.2 s
        const float RepeatDelay = 0.4f, RepeatStart = 8f, RepeatMax = 20f, RepeatRamp = 1.2f;

        GameDatabase db;
        MetaProgress meta;
        DiseaseDef disease;
        readonly IBrewResolver resolver = new InstantBrewResolver();
        Action onBack;

        GameObject preBrew, result;
        int doses, crystals;
        Row doseRow, crystalRow;
        Chip herbChip, mushChip;
        Text waitingText, heroText, noteText;
        Button brewButton;

        // what the texts show now (they are rewritten only on change)
        int shownWaiting = -1, heroDoses = -1, heroCure = -1, heroWaiting = -1, noteKind = -1, noteMax = -1, noteWaiting = -1;

        // the stepper held down by a pointer
        Button heldButton;
        Action heldStep;
        float heldSince, repeatAcc;
        int pointerUpFrame = -1;

        Text resTitle, resDoses, resCured, resPopulation, resUnlocks;
        BrewResult last;
        int populationBefore;

        /// <summary>Set by the menu: plays the brew in the village (result, infected waiting before, then show the result).</summary>
        public Action<BrewResult, int, Action> OnBrewed;

        class Row
        {
            public Text Owned, Amount;
            public Button Minus, Plus;
            public int Shown = int.MinValue, ShownOwned = int.MinValue;
        }

        class Chip
        {
            public Image Back, Icon;
            public Text Label;
            public int Need = -1, Have = -1, Short = -1;
        }

        public static CauldronUI Create(RectTransform parent, GameDatabase db, MetaProgress meta, Action back)
        {
            var bg = UIKit.Panel(parent, "Cauldron", new Color32(0x0E, 0x0E, 0x11, 0xFF));
            var ui = bg.gameObject.AddComponent<CauldronUI>();
            ui.db = db; ui.meta = meta; ui.disease = db.disease; ui.onBack = back;
            ui.Build((RectTransform)bg.transform);
            return ui;
        }

        void Build(RectTransform root)
        {
            UIKit.Vignette(root, 0.9f);

            // ---------------- Pre-brew: a forged sheet 120..1552, its plaque header straddling the top
            preBrew = UIKit.NewRect("PreBrew", root).gameObject;
            UIKit.Stretch((RectTransform)preBrew.transform);
            var p = preBrew.transform;
            preBrew.AddComponent<Appear>();
            UIKit.OrnateSheet(p, "Sheet", 540, 836, 1000, 1432);

            // the cauldron vignette: the pot on a breathing teal glow, a little hearth warmth under it
            var teal = UIKit.Glow(p, UIKit.WithAlpha(UIKit.WitchTeal, 0.45f), 540, 296, 384);
            BreatheOn(teal, 0.55f, 1f, 2.8f);
            var warm = UIKit.Glow(p, UIKit.WithAlpha(UIKit.HearthGold, 0.3f), 540, 344, 192);
            BreatheOn(warm, 0.5f, 1f, 1.9f);
            var potSp = CauldronSprite();
            var pot = UIKit.Image(p, "Icon_Cauldron", Color.white, potSp);
            UIKit.Place(pot.rectTransform, 540, 296, potSp.rect.width * 2f * UIKit.Px, potSp.rect.height * 2f * UIKit.Px);
            UIKit.RevealIn(pot, 0.06f);

            var header = UIKit.Header(p, "The Cauldron", 540, 120, 60);
            UIKit.RevealIn(header.transform.parent, 0f);

            var dname = UIKit.Text(p, $"Brewing a cure for {disease.displayName}", 36, UIKit.Muted);
            UIKit.Place(dname.rectTransform, 540, 416, 880, 52);
            waitingText = UIKit.Text(p, "", 40, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(waitingText.rectTransform, 540, 468, 880, 56);

            doseRow = MakeRow(p, 596, "Doses", UIKit.Icon.Cure, () => SetDoses(doses - 1), () => SetDoses(doses + 1));
            UIKit.RevealIn(doseRow.Amount.transform.parent, 0.12f);
            crystalRow = MakeRow(p, 764, "Crystals", UIKit.Icon.Crystal, () => SetCrystals(crystals - 1), () => SetCrystals(crystals + 1));
            UIKit.RevealIn(crystalRow.Amount.transform.parent, 0.18f);

            var chipCaption = UIKit.Text(p, "need / have", 36, UIKit.Muted);
            UIKit.Place(chipCaption.rectTransform, 540, 876, 880, 44);
            herbChip = MakeChip(p, 304, 956, UIKit.Icon.Herb, "Herbs");
            mushChip = MakeChip(p, 776, 956, UIKit.Icon.Mushroom, "Mushrooms");
            UIKit.RevealIn(herbChip.Back, 0.24f);
            UIKit.RevealIn(mushChip.Back, 0.27f);

            // the old footnote, folded into one readable line
            var rule = UIKit.Text(p, $"1 dose: {disease.herbsPerDose} herbs + {disease.mushroomsPerDose} mushroom. " +
                                     $"A crystal saves {disease.herbsSavedPerCrystal} herbs (up to {disease.maxCrystalExtra}).", 36, UIKit.Muted);
            UIKit.Place(rule.rectTransform, 540, 1064, 860, 92);
            noteText = UIKit.Text(p, "", 36, UIKit.Warning);
            UIKit.Place(noteText.rectTransform, 540, 1148, 860, 48);

            UIKit.Divider(p, 540, 1204, 800);
            heroText = UIKit.Text(p, "", 54, UIKit.Gold);
            UIKit.Place(heroText.rectTransform, 540, 1268, 880, 72);
            UIKit.InkOutline(heroText, 0.9f);
            UIKit.RevealIn(heroText, 0.3f);

            brewButton = UIKit.Button(p, "Brew", UIKit.Primary, Brew, 72);
            UIKit.Place((RectTransform)brewButton.transform, 540, 1416, 640, 152);
            UIKit.RevealIn(brewButton, 0.36f);
            var back = UIKit.Button(p, "Back", UIKit.Secondary, () => onBack?.Invoke(), 52);
            UIKit.Place((RectTransform)back.transform, 540, 1664, 440, 112);
            UIKit.RevealIn(back, 0.42f);

            // ---------------- Result: a forged sheet 260..1380, the cured count rising under a gold glow
            result = UIKit.NewRect("Result", root).gameObject;
            UIKit.Stretch((RectTransform)result.transform);
            var r = result.transform;
            result.AddComponent<Appear>().Seconds = 0.35f;
            UIKit.OrnateSheet(r, "Sheet", 540, 820, 1000, 1120);
            resTitle = UIKit.Header(r, "Potion brewed", 540, 260, 60, 760);
            UIKit.RevealIn(resTitle.transform.parent, 0f);
            resDoses = UIKit.Text(r, "", 45, UIKit.TextColor);
            UIKit.Place(resDoses.rectTransform, 540, 372, 920, 60);
            UIKit.RevealIn(resDoses, 0.06f);
            var curedLabel = UIKit.Text(r, "Villagers cured", 45, UIKit.Muted);
            UIKit.Place(curedLabel.rectTransform, 540, 456, 920, 56);
            UIKit.RevealIn(curedLabel, 0.12f);
            var glow = UIKit.Glow(r, UIKit.WithAlpha(UIKit.HearthGold, 0.4f), 540, 600, 384);
            BreatheOn(glow, 0.5f, 1f, 2.4f);
            resCured = UIKit.Text(r, "0", 150, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(resCured.rectTransform, 540, 600, 640, 200);
            UIKit.InkOutline(resCured, 1f);
            UIKit.RevealIn(resCured, 0.18f);
            resPopulation = UIKit.Text(r, "", 45, UIKit.TextColor);
            UIKit.Place(resPopulation.rectTransform, 540, 752, 920, 60);
            UIKit.RevealIn(resPopulation, 0.24f);
            resUnlocks = UIKit.Text(r, "", 40, UIKit.Gold, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(resUnlocks.rectTransform, 540, 880, 900, 160);
            UIKit.RevealIn(resUnlocks, 0.3f);
            var rule2 = UIKit.Divider(r, 540, 1000, 760);
            UIKit.RevealIn(rule2, 0.36f);
            var villageBtn = UIKit.Button(r, "Village", UIKit.Primary, () => onBack?.Invoke(), 64);
            UIKit.Place((RectTransform)villageBtn.transform, 540, 1112, 640, 152);
            UIKit.RevealIn(villageBtn, 0.42f);
            var again = UIKit.Button(r, "Brew again", UIKit.Secondary, ShowPreBrew, 56);
            UIKit.Place((RectTransform)again.transform, 540, 1272, 480, 120);
            UIKit.RevealIn(again, 0.48f);
            result.SetActive(false);
        }

        // a stepper row 880 x 148: icon, name over "max 5" / "have 6", then [-] amount [+]
        Row MakeRow(Transform parent, float y, string label, UIKit.Icon iconKind, Action minus, Action plus)
        {
            var bg = UIKit.FramedImage(parent, "Row_" + label, UIKit.Frame.Slot);
            UIKit.Place(bg.rectTransform, 540, y, 880, 148);
            UIKit.IconImage(bg.transform, iconKind, 64, 74, 2f * UIKit.Px);
            var name = UIKit.Text(bg.transform, label, 40, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(name.rectTransform, 240, 52, 220, 52);
            var owned = UIKit.Text(bg.transform, "", 36, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(owned.rectTransform, 240, 104, 220, 44);
            var m = Stepper(bg.transform, "-", 496, 74, minus);
            var amount = UIKit.Text(bg.transform, "0", 80, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(amount.rectTransform, 644, 74, 176, 100);
            var pl = Stepper(bg.transform, "+", 792, 74, plus);
            return new Row { Owned = owned, Amount = amount, Minus = m, Plus = pl };
        }

        // a 120 x 120 stepper: a pointer steps on press and repeats while held (its click is then swallowed);
        // keyboard and gamepad submit step once through onClick
        Button Stepper(Transform parent, string label, float x, float y, Action step)
        {
            var b = UIKit.Button(parent, label, UIKit.Secondary, null, 60);
            UIKit.Place((RectTransform)b.transform, x, y, 120, 120);
            b.onClick.AddListener(() => { if (Time.frameCount != pointerUpFrame) step(); });
            var et = b.gameObject.AddComponent<EventTrigger>();
            AddTrigger(et, EventTriggerType.PointerDown, e => PressStepper(b, step, e));
            AddTrigger(et, EventTriggerType.PointerUp, e => ReleaseStepper(b, true));
            AddTrigger(et, EventTriggerType.PointerExit, e => ReleaseStepper(b, false));
            return b;
        }

        static void AddTrigger(EventTrigger et, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> callback)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(callback);
            et.triggers.Add(entry);
        }

        void PressStepper(Button b, Action step, BaseEventData e)
        {
            if (e is PointerEventData pe && pe.button != PointerEventData.InputButton.Left) return;
            if (!b.IsInteractable()) return;
            heldButton = b;
            heldStep = step;
            heldSince = Time.unscaledTime;
            repeatAcc = 0f;
            step();
        }

        void ReleaseStepper(Button b, bool up)
        {
            if (up) pointerUpFrame = Time.frameCount;
            if (heldButton == b) { heldButton = null; heldStep = null; }
        }

        // a have/need chip 432 x 96: icon, then "need / have"
        static Chip MakeChip(Transform parent, float x, float y, UIKit.Icon icon, string name)
        {
            var back = UIKit.FramedImage(parent, "Chip_" + name, UIKit.Frame.Slot);
            UIKit.Place(back.rectTransform, x, y, 432, 96);
            var ic = UIKit.IconImage(back.transform, icon, 60, 48, 2f * UIKit.Px);
            var t = UIKit.Text(back.transform, "", 45, UIKit.TextColor, TextAnchor.MiddleLeft);
            UIKit.Place(t.rectTransform, 264, 48, 312, 64);
            return new Chip { Back = back, Icon = ic, Label = t };
        }

        int Waiting => meta.Profile.infectedWaiting;
        int MaxDoses => BrewMath.MaxDoses(disease, meta.Profile.herbs, meta.Profile.mushrooms, MaxCrystalsFor(Waiting), Waiting);
        int MaxCrystalsFor(int d) => BrewMath.MaxCrystals(disease, d, meta.Profile.crystals);

        void SetDoses(int value)
        {
            doses = value;
            RefreshPreBrew();
        }

        void SetCrystals(int value)
        {
            crystals = Mathf.Clamp(value, 0, MaxCrystalsFor(doses));
            RefreshPreBrew();
        }

        public void ShowPreBrew()
        {
            crystals = 0;
            // Start at everyone waiting, or as many as the herbs and mushrooms cover without crystals.
            doses = BrewMath.MaxDoses(disease, meta.Profile.herbs, meta.Profile.mushrooms, 0, Waiting);
            result.SetActive(false);
            preBrew.SetActive(true);
            RefreshPreBrew();
        }

        void RefreshPreBrew()
        {
            var p = meta.Profile;
            int max = MaxDoses;
            doses = Mathf.Clamp(doses, Mathf.Min(1, max), max);
            crystals = Mathf.Clamp(crystals, 0, MaxCrystalsFor(doses));
            // If herbs alone can't cover the chosen doses, add the fewest crystals that make it affordable.
            while (crystals < MaxCrystalsFor(doses) && p.herbs < BrewMath.HerbCost(disease, doses, crystals)) crystals++;

            int herbCost = BrewMath.HerbCost(disease, doses, crystals);
            int mushCost = BrewMath.MushroomCost(disease, doses);
            bool affordable = BrewMath.CanAfford(disease, doses, crystals, p);
            int waiting = p.infectedWaiting;

            if (waiting != shownWaiting) { shownWaiting = waiting; waitingText.text = $"Infected villagers waiting: {waiting}"; }
            SetRow(doseRow, doses, max, "max ");
            doseRow.Minus.interactable = doses > 1;
            doseRow.Plus.interactable = doses < max;
            SetRow(crystalRow, crystals, p.crystals, "have ");
            crystalRow.Minus.interactable = crystals > 0 && p.herbs >= BrewMath.HerbCost(disease, doses, crystals - 1);
            crystalRow.Plus.interactable = crystals < MaxCrystalsFor(doses);

            // have/need chips: a shortfall reads in the Blight's violet with a dimmed icon, never red
            SetChip(herbChip, herbCost, p.herbs);
            SetChip(mushChip, mushCost, p.mushrooms);

            int cure = Mathf.Min(doses, waiting);
            if (doses != heroDoses || cure != heroCure || waiting != heroWaiting)
            {
                bool changed = heroDoses >= 0;
                heroDoses = doses; heroCure = cure; heroWaiting = waiting;
                heroText.text = doses <= 0 ? "No potion" : doses == 1 ? $"1 dose cures {cure} of {waiting}" : $"{doses} doses cure {cure} of {waiting}";
                if (changed) UIKit.Punch(heroText, 0.08f, 0.14f);
            }

            int kind = waiting <= 0 ? 1 : max <= 0 ? 2 : max < waiting ? 3 : 0;
            if (kind != noteKind || max != noteMax || waiting != noteWaiting)
            {
                noteKind = kind; noteMax = max; noteWaiting = waiting;
                noteText.text = kind == 1 ? "No one is waiting: rescue villagers in a run"
                              : kind == 2 ? "Not enough ingredients for one dose"
                              : kind == 3 ? $"Ingredients cover {max} of {waiting}: gather more in runs"
                              : "";
            }
            brewButton.interactable = affordable && waiting > 0;
        }

        // the amount punches whenever it changes (not on the first fill)
        static void SetRow(Row row, int amount, int owned, string ownedPrefix)
        {
            if (row.Shown != amount)
            {
                bool first = row.Shown == int.MinValue;
                row.Shown = amount;
                row.Amount.text = amount.ToString();
                if (!first) UIKit.Punch(row.Amount, 0.25f, 0.18f);
            }
            if (row.ShownOwned != owned)
            {
                row.ShownOwned = owned;
                row.Owned.text = ownedPrefix + owned;
            }
        }

        static void SetChip(Chip c, int need, int have)
        {
            if (c.Need == need && c.Have == have) return;
            c.Need = need; c.Have = have;
            c.Label.text = $"{need} / {have}";
            int shortNow = have >= need ? 0 : 1;
            if (shortNow == c.Short) return;
            c.Short = shortNow;
            bool ok = shortNow == 0;
            UIKit.Framed(c.Back, ok ? UIKit.Frame.SlotGold : UIKit.Frame.Slot);
            c.Label.color = ok ? UIKit.FlameWhite : UIKit.Warning;
            c.Icon.color = ok ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        }

        void Brew()
        {
            var p = meta.Profile;
            if (p.infectedWaiting <= 0 || !BrewMath.CanAfford(disease, doses, crystals, p)) return;
            int waitingBefore = p.infectedWaiting;
            last = resolver.Resolve(disease, doses, crystals, p.infectedWaiting);
            meta.SpendIngredients(last.herbs, last.mushrooms, last.crystals);
            populationBefore = p.population;
            var unlocked = meta.ApplyBrewResult(last);

            resTitle.text = last.quality == PotionQuality.Perfect ? "Everyone cured!" : "Potion brewed";
            resDoses.text = last.doses == 1 ? "1 dose brewed" : $"{last.doses} doses brewed";
            resPopulation.text = $"Village population: {meta.Profile.population}";
            string u = "";
            foreach (var b in unlocked) u += $"{b.displayName} can now be built!\n";
            resUnlocks.text = u;
            preBrew.SetActive(false);
            if (OnBrewed != null) { OnBrewed(last, waitingBefore, ShowResult); return; }
            ShowResult();
        }

        void ShowResult()
        {
            preBrew.SetActive(false);
            result.SetActive(true);
            int before = populationBefore;
            UIKit.CountTo(resCured, last.villagersCured, CountDelay, CountSeconds);
            UIKit.CountTo(resPopulation, last.villagersCured, CountDelay, CountSeconds, v => "Village population: " + (before + v));
        }

        void Update()
        {
            if (heldButton == null || heldStep == null) return;
            if (!heldButton.IsInteractable() || !heldButton.gameObject.activeInHierarchy) { heldButton = null; heldStep = null; return; }
            float held = Time.unscaledTime - heldSince;
            if (held < RepeatDelay) return;
            repeatAcc += Time.unscaledDeltaTime * Mathf.Lerp(RepeatStart, RepeatMax, (held - RepeatDelay) / RepeatRamp);
            while (repeatAcc >= 1f && heldStep != null && heldButton != null && heldButton.IsInteractable())
            {
                repeatAcc -= 1f;
                heldStep();
            }
            if (repeatAcc > 1f) repeatAcc = 0f; // hit a limit mid-burst: drop the rest
        }

        void OnDisable()
        {
            heldButton = null;
            heldStep = null;
        }

        static void BreatheOn(Graphic g, float min, float max, float period)
        {
            var b = g.gameObject.AddComponent<Breathe>();
            b.Min = min; b.Max = max; b.Period = period;
        }

        // ---------------------------------------------------------------- the pot (17 x 16 string art)

        static Sprite potSprite;
        static readonly string[] PotArt =
        {
            "......w....u.....",
            "...u......w......",
            "........u...w....",
            "...kkkkkkkkkkk...",
            "..koooooooooook..",
            ".kuuTTuTTTTuTTtk.",
            "kYYyyyyyyyyyyyyok",
            "koooooooooooooook",
            ".kiihiiiiiiiiiik.",
            "kiihiiiiiiiiiiiik",
            "kiihiiiiiiiiiiiik",
            "kiihiiiiiiiiiiiik",
            ".kiihiiiiiiiiiik.",
            "..kkiiiiiiiiikk..",
            "...kkkkkkkkkkk...",
            "...kk.......kk...",
        };

        static Color32 PotColor(char c)
        {
            switch (c)
            {
                case 'k': return UIKit.Ink;
                case 'o': return UIKit.GoldDark;
                case 'y': return UIKit.HearthGold;
                case 'Y': return UIKit.GoldLight;
                case 'u': return UIKit.TealLight;
                case 'T': return UIKit.WitchTeal;
                case 't': return UIKit.TealDark;
                case 'w': return UIKit.FlameWhite;
                case 'i': return UIKit.IronHi;
                case 'h': return UIKit.GoldDark; // the hearth's light caught on the iron
                default: return new Color32(0, 0, 0, 0);
            }
        }

        static Sprite CauldronSprite()
        {
            if (potSprite != null) return potSprite;
            int h = PotArt.Length, w = PotArt[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Icon_Cauldron" };
            var px = new Color32[w * h];
            for (int row = 0; row < h; row++)
                for (int col = 0; col < w; col++)
                    px[(h - 1 - row) * w + col] = col < PotArt[row].Length ? PotColor(PotArt[row][col]) : new Color32(0, 0, 0, 0);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            potSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f / UIKit.Px, 0, SpriteMeshType.FullRect);
            potSprite.name = tex.name;
            return potSprite;
        }
    }
}
