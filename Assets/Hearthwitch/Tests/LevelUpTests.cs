using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hearthwitch.Tests
{
    public class LevelUpTests
    {
        BalanceConfig cfg;
        readonly List<Object> made = new List<Object>();
        List<WeaponDef> weapons;
        List<PassiveDef> passives;

        T Make<T>() where T : ScriptableObject { var t = ScriptableObject.CreateInstance<T>(); made.Add(t); return t; }

        [SetUp]
        public void SetUp()
        {
            cfg = Make<BalanceConfig>();
            weapons = new List<WeaponDef>();
            for (int i = 0; i < 2; i++)
            {
                var w = Make<WeaponDef>();
                w.displayName = "W" + i; w.behavior = WeaponBehavior.Projectile; w.startsUnlocked = true;
                w.levels = new WeaponLevel[5];
                weapons.Add(w);
            }
            passives = new List<PassiveDef>();
            for (int i = 0; i < 8; i++)
            {
                var p = Make<PassiveDef>();
                p.displayName = "P" + i; p.maxLevel = 5;
                passives.Add(p);
            }
        }

        [TearDown] public void TearDown() { foreach (var o in made) Object.DestroyImmediate(o); made.Clear(); }

        [Test]
        public void Draw_GivesThreeDistinctCards()
        {
            var inv = new WeaponInventory(cfg);
            inv.AddWeapon(weapons[0]);
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 1);
            for (int run = 0; run < 50; run++)
            {
                var cards = mgr.Draw(3);
                Assert.AreEqual(3, cards.Count);
                for (int i = 0; i < 3; i++)
                for (int j = i + 1; j < 3; j++)
                    Assert.IsFalse(cards[i].SameChoiceAs(cards[j]), "duplicate card in one draw");
            }
        }

        [Test]
        public void EverythingMaxed_GivesTea()
        {
            var inv = new WeaponInventory(cfg);
            foreach (var w in weapons) { inv.AddWeapon(w); for (int l = 1; l < 5; l++) inv.LevelWeapon(w); }
            for (int i = 0; i < cfg.passiveSlots; i++) { inv.AddPassive(passives[i]); for (int l = 1; l < 5; l++) inv.LevelPassive(passives[i]); }
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 2);
            var cards = mgr.Draw(3);
            foreach (var c in cards) Assert.AreEqual(CardType.Tea, c.Type);
        }

        [Test]
        public void FullPassiveSlots_OfferNoNewPassives()
        {
            var inv = new WeaponInventory(cfg);
            for (int i = 0; i < cfg.passiveSlots; i++) inv.AddPassive(passives[i]);
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 3);
            foreach (var c in mgr.Candidates()) Assert.AreNotEqual(CardType.NewPassive, c.Type);
        }

        [Test]
        public void FullWeaponSlots_OfferNoNewWeapons()
        {
            cfg.weaponSlots = 2; // fill every slot with the two test weapons, then add a third to the pool
            var extra = Make<WeaponDef>();
            extra.displayName = "W2"; extra.behavior = WeaponBehavior.Projectile; extra.startsUnlocked = true;
            extra.levels = new WeaponLevel[5];
            var pool = new List<WeaponDef>(weapons) { extra };
            var inv = new WeaponInventory(cfg);
            inv.AddWeapon(weapons[0]);
            inv.AddWeapon(weapons[1]);
            var mgr = new LevelUpManager(inv, pool, passives, cfg, 7);
            foreach (var c in mgr.Candidates()) Assert.AreNotEqual(CardType.NewWeapon, c.Type);
            for (int i = 0; i < 100; i++)
                foreach (var c in mgr.Draw(3)) Assert.AreNotEqual(CardType.NewWeapon, c.Type);
        }

        [Test]
        public void ReadyEvolution_TakesFirstSlot_AndReplacesWeapon()
        {
            var evolved = Make<WeaponDef>();
            evolved.displayName = "Evo"; evolved.behavior = WeaponBehavior.Projectile; evolved.isEvolution = true;
            evolved.levels = new WeaponLevel[1];
            weapons[0].evolvesInto = evolved; weapons[0].evolutionPassive = passives[0];
            var inv = new WeaponInventory(cfg);
            inv.AddWeapon(weapons[0]);
            for (int l = 1; l < 5; l++) inv.LevelWeapon(weapons[0]);
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 5);
            Assert.IsNull(mgr.EvolutionCard(), "needs the passive too");
            inv.AddPassive(passives[0]);
            var cards = mgr.Draw(3);
            Assert.AreEqual(CardType.Evolution, cards[0].Type);
            mgr.Apply(cards[0]);
            Assert.IsNull(inv.Get(weapons[0]));
            Assert.IsNotNull(inv.Get(evolved));
            Assert.AreEqual(0, inv.Weapons.IndexOf(inv.Get(evolved)), "evolution keeps the slot");
        }

        [Test]
        public void WeaponAtEvolveLevel_AlwaysOffersItsMissingPassive()
        {
            var evolved = Make<WeaponDef>();
            evolved.displayName = "Evo"; evolved.isEvolution = true; evolved.levels = new WeaponLevel[1];
            weapons[0].evolvesInto = evolved; weapons[0].evolutionPassive = passives[7];
            var inv = new WeaponInventory(cfg);
            inv.AddWeapon(weapons[0]);
            for (int l = 1; l < 5; l++) inv.LevelWeapon(weapons[0]);
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 8);
            for (int run = 0; run < 30; run++)
            {
                var first = mgr.Draw(3);
                Assert.IsTrue(first.Exists(c => c.Passive == passives[7]), "missing evolution passive must be offered");
                Assert.IsTrue(mgr.Draw(3, first).Exists(c => c.Passive == passives[7]), "rerolls keep it");
            }
        }

        [Test]
        public void EvolutionPartner_IsWeightedUp()
        {
            var evolved = Make<WeaponDef>();
            evolved.displayName = "Evo"; evolved.isEvolution = true; evolved.levels = new WeaponLevel[1];
            weapons[0].evolvesInto = evolved; weapons[0].evolutionPassive = passives[3];
            var inv = new WeaponInventory(cfg);
            inv.AddWeapon(weapons[0]);
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 9);
            var cards = mgr.Candidates();
            var partner = cards.Find(c => c.Type == CardType.NewPassive && c.Passive == passives[3]);
            var other = cards.Find(c => c.Type == CardType.NewPassive && c.Passive == passives[4]);
            Assert.AreEqual(mgr.Weight(other) * cfg.evoPartnerWeightMultiplier, mgr.Weight(partner), 0.001f);
        }

        [Test]
        public void Reroll_AvoidsPreviousCards_WhenPossible()
        {
            var inv = new WeaponInventory(cfg);
            inv.AddWeapon(weapons[0]);
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 6);
            for (int run = 0; run < 30; run++)
            {
                var first = mgr.Draw(3);
                var second = mgr.Draw(3, first);
                foreach (var c in second) Assert.IsFalse(first.Exists(f => f.SameChoiceAs(c)));
            }
        }

        [Test]
        public void Apply_LevelsAndAdds()
        {
            var inv = new WeaponInventory(cfg);
            inv.AddWeapon(weapons[0]);
            var mgr = new LevelUpManager(inv, weapons, passives, cfg, 4);
            mgr.Apply(new Card { Type = CardType.WeaponUpgrade, Weapon = weapons[0] });
            mgr.Apply(new Card { Type = CardType.NewWeapon, Weapon = weapons[1] });
            mgr.Apply(new Card { Type = CardType.NewPassive, Passive = passives[0] });
            Assert.AreEqual(2, inv.Get(weapons[0]).Level);
            Assert.IsNotNull(inv.Get(weapons[1]));
            Assert.AreEqual(1, inv.Get(passives[0]).level);
        }
    }
}
