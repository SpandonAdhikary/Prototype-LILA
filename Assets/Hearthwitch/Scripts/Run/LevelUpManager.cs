using System.Collections.Generic;
using UnityEngine;

namespace Hearthwitch
{
    public enum CardType { WeaponUpgrade, NewWeapon, PassiveUpgrade, NewPassive, Tea, Evolution }

    /// <summary>One level-up choice.</summary>
    public class Card
    {
        public CardType Type;
        public WeaponDef Weapon;
        public PassiveDef Passive;
        public string Title, LevelText, Description, ShortName;
        public Color Color;
        /// <summary>Which evolution this card feeds, e.g. "Evolves Thorn Bolt into Briar Tempest". Empty if none.</summary>
        public string EvoHint = "";
        /// <summary>True when the other half of the evolution pair is already owned.</summary>
        public bool EvoHintActive;

        public bool SameChoiceAs(Card o) =>
            o != null && o.Type == Type && o.Weapon == Weapon && o.Passive == Passive;
    }

    /// <summary>
    /// Builds the 3 level-up cards by weight (weapon upgrade 4, passive upgrade 3, new weapon 3,
    /// new passive 2), without repeats, filling any gap with Restorative Tea, and applies the pick.
    /// </summary>
    public class LevelUpManager
    {
        readonly WeaponInventory inventory;
        readonly IList<WeaponDef> weapons;
        readonly IList<PassiveDef> passives;
        readonly BalanceConfig cfg;
        readonly System.Random rng;

        /// <summary>The level being reached by this level-up (for early-game card boosts). Set before Draw.</summary>
        public int PlayerLevel { get; set; } = 1;

        public LevelUpManager(WeaponInventory inventory, IList<WeaponDef> weapons, IList<PassiveDef> passives, BalanceConfig cfg, int seed)
        {
            this.inventory = inventory; this.weapons = weapons; this.passives = passives; this.cfg = cfg;
            rng = new System.Random(seed);
        }

        public List<Card> Candidates()
        {
            var list = new List<Card>();
            foreach (var w in inventory.Weapons)
                if (!w.IsMaxLevel && w.Def.usesSlot) // familiars (Ember the Cat) level from the Cat Shelter only
                    list.Add(new Card
                    {
                        Type = CardType.WeaponUpgrade, Weapon = w.Def, Title = w.Def.displayName, ShortName = w.Def.shortName,
                        LevelText = $"Lv {w.Level} to Lv {w.Level + 1}", Description = w.Def.Level(w.Level + 1).cardText, Color = w.Def.color,
                    });
            foreach (var d in weapons)
                if (d != null && d.usesSlot && d.startsUnlocked && !d.isEvolution && inventory.CanAdd(d) && !OwnsEvolutionOf(d))
                        list.Add(new Card
                        {
                            Type = CardType.NewWeapon, Weapon = d, Title = d.displayName, ShortName = d.shortName,
                            LevelText = "New weapon", Description = d.Level(1).cardText, Color = d.color,
                        });
            foreach (var p in inventory.Passives)
                if (p.level < p.def.maxLevel)
                    list.Add(new Card
                    {
                        Type = CardType.PassiveUpgrade, Passive = p.def, Title = p.def.displayName, ShortName = p.def.shortName,
                        LevelText = $"Lv {p.level} to Lv {p.level + 1}", Description = p.def.cardText, Color = p.def.color,
                    });
            if (inventory.HasFreePassiveSlot)
                foreach (var d in passives)
                    if (d != null && inventory.Get(d) == null)
                        list.Add(new Card
                        {
                            Type = CardType.NewPassive, Passive = d, Title = d.displayName, ShortName = d.shortName,
                            LevelText = "New passive", Description = d.cardText, Color = d.color,
                        });
            foreach (var c in list) AddEvoHint(c);
            return list;
        }

        /// <summary>Tells the player which weapon a passive evolves, or which passive a weapon needs.</summary>
        void AddEvoHint(Card c)
        {
            if (c.Passive != null)
            {
                // Prefer a weapon the player owns, so the hint (and the weight boost) matches their build.
                WeaponDef match = null;
                foreach (var w in weapons)
                {
                    if (w == null || w.isEvolution || w.evolvesInto == null || w.evolutionPassive != c.Passive) continue;
                    if (match == null || inventory.Get(w) != null) match = w;
                    if (inventory.Get(w) != null) break;
                }
                if (match != null)
                {
                    c.EvoHintActive = inventory.Get(match) != null;
                    c.EvoHint = $"Evolves {match.displayName} into {match.evolvesInto.displayName}" + (c.EvoHintActive ? " (you have it)" : "");
                }
            }
            else if (c.Weapon != null && c.Weapon.evolvesInto != null && c.Weapon.evolutionPassive != null)
            {
                var p = c.Weapon.evolutionPassive;
                c.EvoHintActive = inventory.Get(p) != null;
                c.EvoHint = $"Evolves at Lv {c.Weapon.EvolveLevel} with {p.displayName}" + (c.EvoHintActive ? " (you have it)" : "");
            }
        }

        /// <summary>Type weight from BalanceConfig, times the weapon's own card weight multiplier.</summary>
        public float Weight(Card c)
        {
            float w;
            switch (c.Type)
            {
                case CardType.WeaponUpgrade: w = cfg.weightWeaponUpgrade; break;
                case CardType.NewWeapon: w = cfg.weightNewWeapon; break;
                case CardType.PassiveUpgrade: w = cfg.weightPassiveUpgrade; break;
                case CardType.NewPassive: w = cfg.weightNewPassive; break;
                default: return 0f;
            }
            if (c.Weapon != null)
            {
                w *= Mathf.Max(0f, c.Weapon.cardWeightMultiplier);
                // Early-game boost (e.g. Dawn Nova x3 up to level 5).
                if (c.Weapon.earlyUntilLevel > 0 && PlayerLevel <= c.Weapon.earlyUntilLevel)
                    w *= Mathf.Max(0f, c.Weapon.earlyCardWeightMultiplier);
            }
            if (IsEvoPartner(c)) w *= Mathf.Max(0f, cfg.evoPartnerWeightMultiplier);
            return Mathf.Max(0f, w);
        }

        /// <summary>
        /// True when the card brings an evolution closer and the other half is already owned:
        /// a new passive that evolves an owned weapon, or a weapon (new, or below its evolve level)
        /// whose evolution passive is owned.
        /// </summary>
        bool IsEvoPartner(Card c)
        {
            if (!c.EvoHintActive) return false;
            switch (c.Type)
            {
                case CardType.NewPassive:
                case CardType.NewWeapon:
                    return true;
                case CardType.WeaponUpgrade:
                    var owned = inventory.Get(c.Weapon);
                    return owned != null && owned.Level < c.Weapon.EvolveLevel;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The missing passive of a weapon already at its evolve level, as a New passive card from the pool
        /// (needs a free passive slot), or null.
        /// </summary>
        Card MissingEvoPassive(List<Card> pool)
        {
            foreach (var w in inventory.Weapons)
            {
                var d = w.Def;
                if (d.evolvesInto == null || d.evolutionPassive == null || w.Level < d.EvolveLevel) continue;
                if (inventory.Get(d.evolutionPassive) != null) continue;
                var card = pool.Find(c => c.Type == CardType.NewPassive && c.Passive == d.evolutionPassive);
                if (card != null) return card;
            }
            return null;
        }

        bool OwnsEvolutionOf(WeaponDef d) => d.evolvesInto != null && inventory.Get(d.evolvesInto) != null;

        /// <summary>The first weapon ready to evolve, as a gold card, or null.</summary>
        public Card EvolutionCard()
        {
            foreach (var w in inventory.Weapons)
            {
                if (!inventory.CanEvolve(w)) continue;
                var e = w.Def.evolvesInto;
                return new Card
                {
                    Type = CardType.Evolution, Weapon = w.Def, Title = e.displayName, ShortName = e.shortName,
                    LevelText = $"Evolution: {w.Def.displayName} + {w.Def.evolutionPassive.displayName}",
                    Description = e.Level(1).cardText, Color = e.color,
                };
            }
            return null;
        }

        /// <summary>
        /// Draws `count` distinct cards by weight; a ready evolution takes the first slot and counts as one,
        /// and a missing evolution passive (weapon already at its evolve level) is always included.
        /// Cards in `avoid` (the previous draw, for rerolls) are skipped when enough others exist.
        /// Any shortfall becomes Restorative Tea.
        /// </summary>
        public List<Card> Draw(int count = 3, List<Card> avoid = null)
        {
            var pool = Candidates();
            var picked = new List<Card>(count);
            var evo = EvolutionCard();
            if (evo != null) picked.Add(evo);
            // A weapon waiting on its passive always gets that passive offered (rerolls included).
            var needed = picked.Count < count ? MissingEvoPassive(pool) : null;
            if (needed != null) { picked.Add(needed); pool.Remove(needed); }
            if (avoid != null)
            {
                var kept = pool.FindAll(c => !avoid.Exists(a => a.SameChoiceAs(c)));
                if (kept.Count >= count - picked.Count) pool = kept;
            }
            while (picked.Count < count && pool.Count > 0)
            {
                float total = 0f;
                foreach (var c in pool) total += Weight(c);
                if (total <= 0f) break;
                float roll = (float)rng.NextDouble() * total;
                int chosen = pool.Count - 1; // float rounding fallback
                for (int i = 0; i < pool.Count; i++)
                {
                    roll -= Weight(pool[i]);
                    if (roll < 0f) { chosen = i; break; }
                }
                picked.Add(pool[chosen]);
                pool.RemoveAt(chosen);
            }
            while (picked.Count < count) picked.Add(Tea());
            return picked;
        }

        Card Tea() => new Card
        {
            Type = CardType.Tea, Title = "Restorative Tea", ShortName = "TEA", LevelText = "Heal",
            Description = $"Restores {Mathf.RoundToInt(cfg.restorativeTeaPercent * 100)}% of max HP",
            Color = new Color32(0xC8, 0xA0, 0x6E, 0xFF),
        };

        public void Apply(Card c)
        {
            switch (c.Type)
            {
                case CardType.WeaponUpgrade: inventory.LevelWeapon(c.Weapon); break;
                case CardType.NewWeapon: inventory.AddWeapon(c.Weapon); break;
                case CardType.PassiveUpgrade: inventory.LevelPassive(c.Passive); break;
                case CardType.NewPassive: inventory.AddPassive(c.Passive); break;
                case CardType.Evolution: inventory.Evolve(c.Weapon); break;
                case CardType.Tea:
                    var h = RunContext.Health;
                    if (h != null) h.Heal(h.Max * cfg.restorativeTeaPercent);
                    break;
            }
        }
    }
}
