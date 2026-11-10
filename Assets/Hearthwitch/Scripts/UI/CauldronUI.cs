using System;
using UnityEngine;
using UnityEngine.UI;

namespace Hearthwitch
{
    /// <summary>
    /// Cauldron, one-click brew (build plan): Pre-brew (recipe rows with owned / needed and +/- extras,
    /// potency, doses, villagers it would cure, Brew and Back) and Result (potion, doses, villagers cured
    /// counting up, new population, buildings unlocked, Village and Brew again). The match-3 is deferred
    /// behind IBrewResolver.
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
        int herbs, mushrooms, crystals;
        Row herbRow, mushRow, crystalRow;
        Text waitingText, potencyText, dosesText, cureText, noteText;
        Button brewButton;

        Text resTitle, resDoses, resCured, resPopulation, resUnlocks;
        BrewResult last;
        int populationBefore;
        float resultShownAt = -1f;

        class Row
        {
            public Text Owned, Amount;
            public Button Minus, Plus;
        }

        public static CauldronUI Create(RectTransform parent, GameDatabase db, MetaProgress meta, Action back)
        {
            var bg = UIKit.Panel(parent, "Cauldron", new Color32(0x26, 0x1E, 0x36, 0xFF));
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

            var title = UIKit.Text(p, "The Cauldron", 90, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(title.rectTransform, 540, 170, 1000, 120);
            var dname = UIKit.Text(p, $"Brewing a cure for {disease.displayName}", 44, UIKit.Muted);
            UIKit.Place(dname.rectTransform, 540, 260, 1000, 60);
            waitingText = UIKit.Text(p, "", 50, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(waitingText.rectTransform, 540, 350, 1000, 70);

            var hdr = UIKit.Text(p, "Ingredient            Owned     Using", 36, UIKit.Muted, TextAnchor.MiddleLeft);
            UIKit.Place(hdr.rectTransform, 540, 460, 900, 50);
            herbRow = MakeRow(p, 560, "Herbs", UIKit.HerbColor, ShapeType.Circle, () => Adjust(ref herbs, -1, HerbMin, HerbMax), () => Adjust(ref herbs, +1, HerbMin, HerbMax));
            mushRow = MakeRow(p, 690, "Mushrooms", UIKit.MushroomColor, ShapeType.Circle, () => Adjust(ref mushrooms, -1, MushMin, MushMax), () => Adjust(ref mushrooms, +1, MushMin, MushMax));
            crystalRow = MakeRow(p, 820, "Crystals", UIKit.CrystalColor, ShapeType.Diamond, () => Adjust(ref crystals, -1, () => 0, CrystalMax), () => Adjust(ref crystals, +1, () => 0, CrystalMax));
            var recipe = UIKit.Text(p, $"Recipe: at least {disease.recipeHerbs} herbs and {disease.recipeMushrooms} mushrooms. Extras (up to double) and up to {disease.maxCrystalExtra} crystals make a stronger potion.", 34, UIKit.Muted);
            UIKit.Place(recipe.rectTransform, 540, 930, 960, 100);

            potencyText = UIKit.Text(p, "", 48, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(potencyText.rectTransform, 540, 1060, 1000, 70);
            dosesText = UIKit.Text(p, "", 56, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(dosesText.rectTransform, 540, 1150, 1000, 80);
            cureText = UIKit.Text(p, "", 42, UIKit.TextColor);
            UIKit.Place(cureText.rectTransform, 540, 1235, 1000, 60);
            noteText = UIKit.Text(p, "", 38, new Color32(0xE8, 0x8A, 0x8A, 0xFF));
            UIKit.Place(noteText.rectTransform, 540, 1320, 1000, 60);

            brewButton = UIKit.Button(p, "Brew", UIKit.Primary, Brew, 72);
            UIKit.Place((RectTransform)brewButton.transform, 540, 1500, 620, 160);
            var back = UIKit.Button(p, "Back", UIKit.Secondary, () => onBack?.Invoke(), 52);
            UIKit.Place((RectTransform)back.transform, 540, 1720, 420, 120);

            // ---------------- Result
            result = UIKit.NewRect("Result", root).gameObject;
            UIKit.Stretch((RectTransform)result.transform);
            var r = result.transform;
            resTitle = UIKit.Text(r, "", 100, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(resTitle.rectTransform, 540, 420, 1000, 140);
            resDoses = UIKit.Text(r, "", 52, UIKit.TextColor);
            UIKit.Place(resDoses.rectTransform, 540, 580, 1000, 70);
            var curedLabel = UIKit.Text(r, "Villagers cured", 46, UIKit.Muted);
            UIKit.Place(curedLabel.rectTransform, 540, 720, 1000, 60);
            resCured = UIKit.Text(r, "0", 140, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(resCured.rectTransform, 540, 850, 600, 180);
            resPopulation = UIKit.Text(r, "", 50, UIKit.TextColor);
            UIKit.Place(resPopulation.rectTransform, 540, 1010, 1000, 70);
            resUnlocks = UIKit.Text(r, "", 46, UIKit.Gold, TextAnchor.UpperCenter, FontStyle.Bold);
            UIKit.Place(resUnlocks.rectTransform, 540, 1160, 980, 200);
            var villageBtn = UIKit.Button(r, "Village", UIKit.Primary, () => onBack?.Invoke(), 64);
            UIKit.Place((RectTransform)villageBtn.transform, 540, 1500, 620, 150);
            var again = UIKit.Button(r, "Brew again", UIKit.Secondary, ShowPreBrew, 56);
            UIKit.Place((RectTransform)again.transform, 540, 1690, 620, 130);
            result.SetActive(false);
        }

        Row MakeRow(Transform parent, float y, string label, Color color, ShapeType shape, UnityEngine.Events.UnityAction minus, UnityEngine.Events.UnityAction plus)
        {
            var bg = UIKit.Image(parent, "Row_" + label, UIKit.CardColor);
            UIKit.Place(bg.rectTransform, 540, y, 960, 110);
            var icon = UIKit.Image(bg.transform, "Icon", color, ShapeLibrary.Get(shape));
            UIKit.Place(icon.rectTransform, 60, 55, 56, 56);
            var name = UIKit.Text(bg.transform, label, 42, UIKit.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Place(name.rectTransform, 240, 55, 260, 60);
            var owned = UIKit.Text(bg.transform, "0", 42, UIKit.Muted, TextAnchor.MiddleCenter);
            UIKit.Place(owned.rectTransform, 460, 55, 140, 60);
            var m = UIKit.Button(bg.transform, "-", UIKit.Secondary, minus, 56);
            UIKit.Place((RectTransform)m.transform, 640, 55, 90, 90);
            var amount = UIKit.Text(bg.transform, "0", 50, UIKit.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Place(amount.rectTransform, 755, 55, 130, 70);
            var pl = UIKit.Button(bg.transform, "+", UIKit.Secondary, plus, 56);
            UIKit.Place((RectTransform)pl.transform, 870, 55, 90, 90);
            return new Row { Owned = owned, Amount = amount, Minus = m, Plus = pl };
        }

        // Limits: the recipe minimum (or what you own, if less), up to double the recipe and what you own.
        int HerbMin() => Mathf.Min(disease.recipeHerbs, meta.Profile.herbs);
        int HerbMax() => Mathf.Min(disease.MaxHerbs, meta.Profile.herbs);
        int MushMin() => Mathf.Min(disease.recipeMushrooms, meta.Profile.mushrooms);
        int MushMax() => Mathf.Min(disease.MaxMushrooms, meta.Profile.mushrooms);
        int CrystalMax() => Mathf.Min(disease.maxCrystalExtra, meta.Profile.crystals);

        void Adjust(ref int value, int delta, Func<int> min, Func<int> max)
        {
            value = Mathf.Clamp(value + delta, min(), Mathf.Max(min(), max()));
            RefreshPreBrew();
        }

        public void ShowPreBrew()
        {
            herbs = HerbMin();
            mushrooms = MushMin();
            crystals = 0;
            result.SetActive(false);
            preBrew.SetActive(true);
            resultShownAt = -1f;
            RefreshPreBrew();
        }

        void RefreshPreBrew()
        {
            var p = meta.Profile;
            waitingText.text = $"Infected villagers waiting: {p.infectedWaiting}";
            SetRow(herbRow, p.herbs, herbs, disease.recipeHerbs, HerbMin(), HerbMax());
            SetRow(mushRow, p.mushrooms, mushrooms, disease.recipeMushrooms, MushMin(), MushMax());
            SetRow(crystalRow, p.crystals, crystals, 0, 0, CrystalMax());

            bool recipeMet = BrewMath.RecipeMet(disease, herbs, mushrooms);
            int potency = BrewMath.Potency(disease, herbs, mushrooms, crystals);
            int doses = recipeMet ? BrewMath.Doses(disease, potency) : 0;
            int cures = Mathf.Min(doses, p.infectedWaiting);
            potencyText.text = $"Potency {potency}";
            dosesText.text = recipeMet ? (doses >= disease.maxDoses ? $"{doses} doses (Perfect)" : $"{doses} doses") : "No potion";
            cureText.text = recipeMet ? $"Will cure {cures} of {p.infectedWaiting} waiting" + (doses > p.infectedWaiting ? $" ({doses - p.infectedWaiting} doses wasted)" : "") : "";

            string note = "";
            if (!recipeMet) note = $"Need {disease.recipeHerbs} herbs and {disease.recipeMushrooms} mushrooms";
            else if (p.infectedWaiting <= 0) note = "No infected villagers are waiting. Rescue some in a run!";
            noteText.text = note;
            brewButton.interactable = recipeMet && p.infectedWaiting > 0;
        }

        static void SetRow(Row r, int owned, int amount, int needed, int min, int max)
        {
            r.Owned.text = needed > 0 ? $"{owned}" : $"{owned}";
            r.Amount.text = amount.ToString();
            r.Amount.color = needed > 0 && amount < needed ? (Color)new Color32(0xE8, 0x6F, 0x6F, 0xFF) : UIKit.TextColor;
            r.Minus.interactable = amount > min;
            r.Plus.interactable = amount < max;
        }

        void Brew()
        {
            var p = meta.Profile;
            if (!BrewMath.RecipeMet(disease, herbs, mushrooms) || p.infectedWaiting <= 0) return;
            if (!meta.CanAfford(herbs, mushrooms, crystals)) return;
            meta.SpendIngredients(herbs, mushrooms, crystals);
            last = resolver.Resolve(disease, herbs, mushrooms, crystals, p.infectedWaiting);
            populationBefore = p.population;
            var unlocked = meta.ApplyBrewResult(last);

            resTitle.text = last.quality == PotionQuality.Perfect ? "Perfect potion!" : "Good potion";
            resDoses.text = $"{last.doses} doses brewed";
            resPopulation.text = $"Village population: {meta.Profile.population}";
            string u = "";
            foreach (var b in unlocked) u += $"{b.displayName} can now be built!\n";
            resUnlocks.text = u;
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
