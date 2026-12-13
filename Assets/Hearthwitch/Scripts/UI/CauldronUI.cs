using System;
using UnityEngine;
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
        const float CountSeconds = 1.5f;

        GameDatabase db;
        MetaProgress meta;
        DiseaseDef disease;
        readonly IBrewResolver resolver = new InstantBrewResolver();
        Action onBack;

        GameObject preBrew, result;
        int doses, crystals;
        Row doseRow, crystalRow;
        Text waitingText, herbCostText, mushCostText, dosesText, cureText, noteText;
        Button brewButton;

        Text resTitle, resDoses, resCured, resPopulation, resUnlocks;
        BrewResult last;
        int populationBefore;
        float resultShownAt = -1f;

        /// <summary>Set by the menu: plays the brew in the village (result, infected waiting before, then show the result).</summary>
        public Action<BrewResult, int, Action> OnBrewed;

        class Row
        {
            public Text Owned, Amount;
            public Button Minus, Plus;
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
            // ---------------- Pre-brew
            preBrew = UIKit.NewRect("PreBrew", root).gameObject;
            UIKit.Stretch((RectTransform)preBrew.transform);
            var p = preBrew.transform;
            preBrew.AddComponent<Appear>();
            UIKit.Sheet(p, "Sheet", 540, 760, 1020, 1240);

            var title = UIKit.Text(p, "The Cauldron", 90, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 230, 940, 120);
            var dname = UIKit.Text(p, $"Brewing a cure for {disease.displayName}", 36, UIKit.Muted);
            UIKit.Place(dname.rectTransform, 540, 315, 940, 60);
            waitingText = UIKit.Text(p, "", 40, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(waitingText.rectTransform, 540, 390, 940, 70);

            doseRow = MakeRow(p, 510, "Doses", UIKit.Icon.Cure, () => SetDoses(doses - 1), () => SetDoses(doses + 1));
            crystalRow = MakeRow(p, 640, "Crystals", UIKit.Icon.Crystal, () => SetCrystals(crystals - 1), () => SetCrystals(crystals + 1));

            var costLabel = UIKit.Text(p, "Cost", 40, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(costLabel.rectTransform, 540, 755, 880, 50);
            herbCostText = CostLine(p, 820, UIKit.Icon.Herb);
            mushCostText = CostLine(p, 890, UIKit.Icon.Mushroom);
            var rule = UIKit.Text(p, $"One dose cures one villager: {disease.herbsPerDose} herbs + {disease.mushroomsPerDose} mushroom. " +
                                     $"Each crystal saves {disease.herbsSavedPerCrystal} herbs (up to {disease.maxCrystalExtra}).", 27, UIKit.Muted);
            UIKit.Place(rule.rectTransform, 540, 985, 900, 100);

            dosesText = UIKit.Text(p, "", 60, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(dosesText.rectTransform, 540, 1110, 940, 80);
            cureText = UIKit.Text(p, "", 36, UIKit.TextColor);
            UIKit.Place(cureText.rectTransform, 540, 1190, 940, 60);
            noteText = UIKit.Text(p, "", 36, UIKit.Warning);
            UIKit.Place(noteText.rectTransform, 540, 1280, 900, 90);

            brewButton = UIKit.Button(p, "Brew", UIKit.Primary, Brew, 72);
            UIKit.Place((RectTransform)brewButton.transform, 540, 1500, 620, 160);
            var back = UIKit.Button(p, "Back", UIKit.Secondary, () => onBack?.Invoke(), 52);
            UIKit.Place((RectTransform)back.transform, 540, 1720, 420, 120);

            // ---------------- Result
            result = UIKit.NewRect("Result", root).gameObject;
            UIKit.Stretch((RectTransform)result.transform);
            var r = result.transform;
            result.AddComponent<Appear>().Seconds = 0.35f;
            UIKit.Sheet(r, "Sheet", 540, 800, 1000, 940);
            resTitle = UIKit.Text(r, "", 100, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(resTitle.rectTransform, 540, 420, 1000, 140);
            UIKit.InkOutline(resTitle);
            resDoses = UIKit.Text(r, "", 45, UIKit.TextColor);
            UIKit.Place(resDoses.rectTransform, 540, 580, 1000, 70);
            var curedLabel = UIKit.Text(r, "Villagers cured", 45, UIKit.Muted);
            UIKit.Place(curedLabel.rectTransform, 540, 720, 1000, 60);
            resCured = UIKit.Text(r, "0", 140, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(resCured.rectTransform, 540, 850, 600, 180);
            resPopulation = UIKit.Text(r, "", 45, UIKit.TextColor);
            UIKit.Place(resPopulation.rectTransform, 540, 1010, 1000, 70);
            resUnlocks = UIKit.Text(r, "", 40, UIKit.Gold, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(resUnlocks.rectTransform, 540, 1150, 920, 180);
            var villageBtn = UIKit.Button(r, "Village", UIKit.Primary, () => onBack?.Invoke(), 64);
            UIKit.Place((RectTransform)villageBtn.transform, 540, 1500, 620, 150);
            var again = UIKit.Button(r, "Brew again", UIKit.Secondary, ShowPreBrew, 56);
            UIKit.Place((RectTransform)again.transform, 540, 1690, 620, 130);
            result.SetActive(false);
        }

        Row MakeRow(Transform parent, float y, string label, UIKit.Icon iconKind, UnityEngine.Events.UnityAction minus, UnityEngine.Events.UnityAction plus)
        {
            var bg = UIKit.FramedImage(parent, "Row_" + label, UIKit.Frame.Slot);
            UIKit.Place(bg.rectTransform, 540, y, 920, 110);
            UIKit.IconImage(bg.transform, iconKind, 60, 55, 6f);
            var name = UIKit.Text(bg.transform, label, 40, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(name.rectTransform, 240, 55, 260, 60);
            var owned = UIKit.Text(bg.transform, "0", 36, UIKit.Muted, TextAnchor.MiddleCenter);
            UIKit.Place(owned.rectTransform, 460, 55, 140, 60);
            var m = UIKit.Button(bg.transform, "-", UIKit.Secondary, minus, 50);
            UIKit.Place((RectTransform)m.transform, 620, 55, 90, 90);
            var amount = UIKit.Text(bg.transform, "0", 50, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(amount.rectTransform, 735, 55, 130, 70);
            var pl = UIKit.Button(bg.transform, "+", UIKit.Secondary, plus, 50);
            UIKit.Place((RectTransform)pl.transform, 850, 55, 90, 90);
            return new Row { Owned = owned, Amount = amount, Minus = m, Plus = pl };
        }

        static Text CostLine(Transform parent, float y, UIKit.Icon icon)
        {
            UIKit.IconImage(parent, icon, 130, y, 5f);
            var t = UIKit.Text(parent, "", 36, UIKit.TextColor, TextAnchor.MiddleLeft);
            UIKit.Place(t.rectTransform, 580, y, 820, 60);
            return t;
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
            resultShownAt = -1f;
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

            waitingText.text = $"Infected villagers waiting: {p.infectedWaiting}";
            doseRow.Owned.text = $"max {max}";
            doseRow.Amount.text = doses.ToString();
            doseRow.Minus.interactable = doses > 1;
            doseRow.Plus.interactable = doses < max;
            crystalRow.Owned.text = p.crystals.ToString();
            crystalRow.Amount.text = crystals.ToString();
            crystalRow.Minus.interactable = crystals > 0 && p.herbs >= BrewMath.HerbCost(disease, doses, crystals - 1);
            crystalRow.Plus.interactable = crystals < MaxCrystalsFor(doses);

            // a shortfall reads in the Blight's violet, never red
            herbCostText.text = $"Herbs: {herbCost}   (you have {p.herbs})";
            herbCostText.color = p.herbs >= herbCost ? UIKit.TextColor : UIKit.Warning;
            mushCostText.text = $"Mushrooms: {mushCost}   (you have {p.mushrooms})";
            mushCostText.color = p.mushrooms >= mushCost ? UIKit.TextColor : UIKit.Warning;

            dosesText.text = doses > 0 ? (doses == 1 ? "1 dose" : $"{doses} doses") : "No potion";
            cureText.text = doses > 0 ? $"Will cure {Mathf.Min(doses, p.infectedWaiting)} of {p.infectedWaiting} waiting" : "";

            string note = "";
            if (p.infectedWaiting <= 0) note = "No infected villagers are waiting. Rescue some in a run!";
            else if (max <= 0) note = $"Not enough ingredients for one dose ({disease.herbsPerDose} herbs + {disease.mushroomsPerDose} mushroom)";
            else if (max < p.infectedWaiting) note = $"Ingredients cover {max} of {p.infectedWaiting}: collect more in runs";
            noteText.text = note;
            brewButton.interactable = affordable && p.infectedWaiting > 0;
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
            resultShownAt = Time.unscaledTime;
            resCured.text = "0";
        }

        void Update()
        {
            if (resultShownAt < 0f) return;
            float k = Mathf.Clamp01((Time.unscaledTime - resultShownAt) / CountSeconds);
            resCured.text = Mathf.RoundToInt(last.villagersCured * k).ToString();
            resPopulation.text = $"Village population: {populationBefore + Mathf.RoundToInt(last.villagersCured * k)}";
            if (k >= 1f) resultShownAt = -1f;
        }
    }
}
