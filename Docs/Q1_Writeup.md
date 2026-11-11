# Question 1: Hearthwitch, a playable prototype

> **Draft for you to edit.** Every fact below comes from the project and its playtest log. Lines marked **[YOU]** need your own words or a check before you submit. Delete this box when done.

**Play in the browser:** [YOU: itch.io link]
**Code:** https://github.com/SpandonAdhikary/Prototype-LILA (make sure the repo is public)
**Design doc:** `Docs/Hearthwitch_GDD.md` in the repo · **Change log with every playtest decision:** `Docs/BUILD_PLAN.md`

Controls: drag anywhere (or WASD) to move. Everything else is automatic. A run takes about 5 minutes.

---

## 1. The pitch

**Hearthwitch is a one-thumb survivor-like where every run brings your village back to life.** You play a witch fighting the Blight, a sickness that has turned your neighbours into a shambling horde. You don't kill them, you cure them. Each run you bring infected villagers home, brew them a cure, and put them to work in buildings that make your next run stronger.

**Who it's for:** players who enjoy Survivor.io or Vampire Survivors in short sessions on their phone, but drop them once the only reason to return is a bigger number in an upgrade shop. It's also for cozy-game players who would never pick up a "horde shooter" but will happily rebuild a village.

**Why they'd play it:**
- **Five-minute runs you can play with one thumb.** Movement is the only input; weapons fire on their own, so skill is positioning and build choices.
- **A home that visibly grows.** Your meta progress isn't a stat screen. It's a village you walk around in, with people you rescued working in the buildings.
- **A warm tone in a crowded genre.** Herbs, potions, a cat familiar, and "cured" instead of "killed". It stands out on a store page full of skulls.

[YOU: one or two sentences on why *you* wanted to make this.]

## 2. Core loop and first session

**The run loop (about 4.5 minutes plus the boss):**
move → weapons auto-fire → enemies drop XP gems and ingredients → level up every few seconds early on → pick 1 of 3 cards (new weapon, upgrade, passive, or evolution) → survive a growing swarm → warning at 4:20 → boss arena at 4:30 → win or lose → bank loot and rescued villagers.

**The village loop (between runs):**
walk to the Cauldron → brew exactly as many doses as villagers waiting → cured villagers raise your population → walk to a building → upgrade it and staff it with free villagers → its bonus applies on your next run → walk out through the Meadow Gate.

**The first few minutes, as built:**
1. The game opens straight onto the village, with the logo and one Play button over it. No menus.
2. Four short story popups (about 15 seconds in total) explain the Blight, then a gold arrow points to the Meadow Gate.
3. The first run starts with one weapon, Thorn Bolt. Early enemies die in one hit, levels come every few seconds, and every level-up heals 20% of max HP. The first two minutes are about learning that build choices matter, not about surviving.
4. From 0:45 new enemy types arrive (fast Sporeling packs, ranged Spitters, then tanky Rotbrutes), and encirclement rings at 1:30, 2:30 and 3:30 teach "keep moving".
5. The swarm grows to 500 enemies by 4:30. A warning flashes, every regular enemy is cured in one green flash, and the witch is locked in an arena with the Blightbloom Stag: three phases with charges, spore fans, summons and toxic mines.
6. Win or lose, the results screen shows the villagers you rescued, and the player lands back at the village gate with the Cauldron in sight.

**What brings them back tomorrow:** the villagers they rescued are waiting, and the next building needs more workers than one run can rescue. The Cat Shelter, which adds Ember the Cat as a permanent ally in every run, needs 40 cured villagers to unlock and 80 working there to run. That's a concrete goal a few days away (more in section 3).

## 3. Progression and metagame

**The day-1 hook I built: rescue → cure → staff.**
- Defeated enemies count toward **rescued villagers** (one per 250 kills, plus 5 for beating the boss). They come home infected and wait by the Cauldron.
- At the Cauldron the player **chooses how many doses to brew** (2 herbs + 1 mushroom each; crystals save herbs). No dose is wasted, so ingredients feel valuable.
- Cured villagers **raise population**, which unlocks buildings, and become **free workers**.
- Buildings need **staff to function**. Upgrading only checks you have enough people; you then choose who works where. Unstaffing a building turns its bonus off. That makes the village a reversible loadout, not a one-way stat shop: "Do I staff the Herbalist's Hut for the revive, or the Moon Library for faster weapons?"
- Progress is **saved**, so the village you left is the village you come back to.

Five buildings with three levels each give stat bonuses, a once-per-run revive, extra rerolls, and the cat familiar. Maxing everything takes 770 villagers, so the first buildings come within a session or two and the last ones take weeks.

**In-run progression:** 7 weapons, 8 passives and 6 evolutions. A weapon evolves at level 5 if you own its paired passive. Cards show which passive evolves which weapon, partner cards are three times more likely, and once a weapon is ready its missing passive is always offered. I added those after playtests where I almost never finished an evolution.

**What would keep someone playing for months** (designed, not built):
- **Diseases 2 and 3:** harder cures with bigger recipes, brewed in a short match-3 mini-game whose result sets how many doses you get. It's fully designed in the GDD and kept behind the same brewing interface as the current one-click brew.
- **New stages,** each with its own enemies, boss and villagers to rescue.
- **Villagers with names and traits** (see AI, section 5), so the people you staff with matter beyond the number.
- **Weekly Blight events** with modifiers (fog, double spawns, cursed cards) and village decorations as rewards.
- **Mastery goals per weapon:** evolve X, win with only Y.

## 4. Money

The rule I'd hold to: **never sell power that skips the core loop, and never punish the player for leaving.** No energy timers, no paywalled runs.

- **Cosmetics that fit the cozy tone:** witch outfits and hats, cat skins, spell colours, and village decorations. Decorations are the big one, because players spend time walking around their own village.
- **A seasonal pass:** a free track plus a paid track of mostly cosmetics and some convenience (an extra Cauldron slot, faster brewing animations). The weekly Blight events feed it.
- **Opt-in rewarded ads,** never forced:
  - a second revive in a run;
  - double villagers rescued after a win;
  - one extra card reroll.
  Each has a daily cap so it stays a bonus, not a chore.
- **A one-time "Supporter" purchase** that removes ads and adds a cosmetic, for players who'd rather pay once.

Where I'd draw the line: no buying villagers or building levels directly. The village is the reward for playing, and selling it would empty the hook.

[YOU: add your own view on what feels fair vs. a cash grab, if different.]

## 5. AI

**How I used AI to build it:** almost all the code was written by an AI coding agent (Claude Code), working inside my Unity project through the Unity command line. It could change code and data, compile, run tests and play the game.

**How we split the work:**
- **My part:**
  - picked the idea and scope from my design document;
  - made every design call;
  - playtested between steps and decided what felt wrong and how to fix it.
- **The agent's part:**
  - implemented systems and wrote 31 edit-mode tests;
  - ran an automated balance bot that plays runs and reports level, kills and boss time;
  - applied my tuning directly to the live data;
  - kept the design document in sync with the build.

**What working this way looked like.** The change log (`Docs/BUILD_PLAN.md`) shows each iteration. Some examples:
- **Early game too hard:** I shortened the run from 7 minutes to 4.5 and rolled the enemy spawns back.
- **Levelling too slow:** my run reached the boss at level 25 with only 2,923 XP from 8,843 kills, because most XP gems are never collected. We rebuilt the XP curve so that 2,923 XP lands on level 30.
- **Too much loot:** a run gave about six times the herbs needed to cure the villagers it rescued, so drops were cut to about 1.3×.
- **Boss underwhelming:** it now charges from the start and switches attacks faster.

The AI made iteration fast. I could try a change, play it, and roll it back in minutes. The judgement about what was fun stayed with me.

**Is AI part of the game?** Not in this prototype; the build has no AI features. Here's where I'd put it, in order:
1. **Rescued villagers as characters.** Each cured villager gets a generated name, trade and short personality, and the village speaks in barks that react to your runs ("Mira the baker says the Stag nearly had you today"). It turns a population number into people you chose to save, which strengthens the D1 hook directly.
2. **A run recap narrator.** A short storybook paragraph after each run, written from what actually happened (weapons used, close calls, the boss phase that nearly killed you). It's shareable and cheap to generate.
3. **An adaptive Blight director.** It tunes spawn mixes and card offers to the player's skill using telemetry, so new players aren't crushed and veterans aren't bored. It needs guard rails so it never feels like cheating.

[YOU: check this matches how you actually worked with the AI, and add anything you did by hand.]

## 6. Shipping

**What I'd test first:**
1. **Does the first run feel good to strangers?** Ten to twenty people play cold, without my explanation. I'd watch where they die, whether they understand cards and evolutions, and whether they reach the boss.
2. **Does the village hook land?** After one run, do players brew and staff a building without being told, and do they say they'd come back for the next building?

**What would make me kill it or change direction:**
- **Players skip the village** (they don't brew or staff in their first session). The hook isn't working. I'd change direction toward a simpler meta, for example automatic staffing with clear choices.
- **D1 retention well below the genre's usual range** after two iteration cycles on onboarding. That's a kill signal for this version of the concept.
- **Runs feel samey by run 5:** too few meaningful build paths. Fix the content before spending on scale.

**Numbers I'd watch at soft launch:**
- **D1 retention**, alongside **D7**: does the hook outlast novelty?
- **First-session funnel:** % of new players who reach the boss, finish a brew, and staff a building in session 1.
- **Runs per player per day**, and **average run length** (to check the 5-minute promise holds).
- Later: **rewarded-ad opt-in rate** and **ARPDAU**, once retention is healthy.

[YOU: add target numbers if you have benchmarks you trust.]

## 7. Reference games

[YOU: list only games you actually played and pulled apart. Below are the ones the design borrows from; keep, cut or add to match your experience.]

| Game | What I took | What I did differently |
| --- | --- | --- |
| **Vampire Survivors** | Auto-attacking weapons, level-up cards, weapon + passive evolutions, a swarm that grows to overwhelm you. | A cozy, non-violent framing (you cure, not kill); evolution help so players finish builds; a boss arena instead of a 30-minute survival clock. |
| **Survivor.io** | Portrait one-thumb control, short mobile-sized runs, a boss at the end of a run. | The meta is a village you walk around and staff, not menus of gear and chests. |
| **[YOU: a cozy / village game, e.g. one you played]** | A home base that changes as you play; people you know by name. | It's fed directly by combat runs: every villager in town came from a run. |
| **[YOU: optional: a match-3 or brewing game]** | The planned match-3 brew for later diseases. | Cut from the prototype in favour of a one-click dose picker, to test the hook first. |

---

**Prototype scope, honestly:** placeholder shapes, no audio, one stage, one disease. It was built in about 4 days. It's a tuning prototype for the core loop and the D1 hook, not a vertical slice.
