# Hearthwitch: Prototype GDD (Unity / C#)

Nov 9, 2026 · @AsteroidDestroyer · updated Nov 11, 2026 to match the built prototype (4:30 run) · Dec 7, 2026: evolution power-up designed (section 6), not built yet

> **About this revision.** This version describes the game as it is built in `D:\Prototype-LILA`, after the Nov 9 to Nov 11 playtest and tuning passes. Values match the live data assets. The day-by-day change log is in `Docs/BUILD_PLAN.md`. Ideas from the original GDD that were cut or deferred are listed at the end of each section and in section 15.

## 1. Overview

Hearthwitch is a one-thumb, 2D top-down survivor-like for the browser in which a good witch fights the Blight, an infection that has taken her neighbours. She gathers herbs, mushrooms and crystals in the Meadow, brings infected villagers home, brews cures at the Cauldron, and puts cured villagers to work in buildings that make her stronger. "Hearthwitch" is a working title.

**Design pillars**

- **One thumb.** Only movement is manual. Weapons fire on their own, so skill lives in positioning and build choices.
- **Every run feeds the village.** Ingredients cure villagers, and villagers staff buildings, so even a lost run moves the game forward.
- **Cozy but pressured.** Herbs, potions and a cat familiar against an overwhelming horde. Infected enemies are cured, not slaughtered.
- **Short sessions.** A run is 4.5 minutes plus the boss fight.

**Prototype scope (as built)**

| Area | Built |
| --- | --- |
| Platform | Web browser (Unity WebGL), desktop first. A portrait 9:16 column centred on the page. A mouse drag acts as the joystick and WASD also works. |
| Engine | Unity 6 (6000.6.8f1), URP, C#, Input System. All UI is uGUI built from code. |
| Session | One stage (Briar Meadow). The boss warning comes at 4:20 and the boss at 4:30 inside a walled arena. The run is won when the boss dies. |
| Content | 1 witch, 7 weapons (Thorn Bolt, Spore Missile, Frostdew Vial, Moonlight Wisps, Dawn Nova, Bramble Ball, and Ember the Cat as a familiar), 6 evolutions, 8 passives, 4 enemy types, 1 three-phase boss, 3 ingredients plus honey, 5 village buildings, 1 disease. |
| Meta | A walkable village with villager-staffed buildings, and a one-click brew at the Cauldron (the match-3 is deferred). |
| Saving | Progress is saved as JSON in PlayerPrefs (IndexedDB in WebGL builds). |
| Art and audio | Placeholder shapes generated at runtime. No audio yet. |

**Non-goals for the prototype:** native mobile builds, diseases beyond Disease 1, the match-3 brew, online features, monetization, extra stages or characters, localization, achievements, controller support, audio.

**Units.** All distances are Unity world units (u). The witch is 0.8 u wide (hit radius 0.35 u). The camera shows about 7.8 u by 13.8 u (orthographic size 6.9), so the screen edge sits about 3.9 u from the witch sideways and 6.9 u vertically.

## 2. Core loops

A run is a 4.5-minute fight plus a boss, whose loot and rescued villagers feed the Cauldron and the village, and those make the next run stronger.

**Run loop (one run)**

1. The witch leaves the village through the Meadow Gate. Every run starts with Thorn Bolt only (plus Ember the Cat while the Cat Shelter is staffed).
2. The witch moves with the joystick. Weapons fire on their own at enemies on screen.
3. Defeated infected drop XP gems and sometimes ingredients or honey. The witch collects them by walking near them.
4. Each level-up pauses the game and offers 3 cards: a new weapon, a weapon upgrade, a passive, or an evolution.
5. At 4:20 a warning appears. At 4:30 the boss arrives and the witch and boss are locked in a walled arena. The run is won the moment the boss dies, and lost when HP reaches 0 (after the revive, if owned).
6. The results screen banks the ingredients and the infected villagers rescued, then the witch is back at the village gate.

**Village loop (between runs)**

1. Rescued villagers are infected and wait by the Cauldron.
2. The witch walks to the Cauldron and brews exactly as many doses as she wants. Each dose cures one villager.
3. Cured villagers raise population, which unlocks buildings.
4. The witch walks up to buildings to upgrade them and to staff them with free villagers. Only staffed buildings give their bonus in runs.

**Run outcomes**

| Outcome | Ingredients banked | Infected rescued |
| --- | --- | --- |
| Victory | Everything collected, plus the boss reward (10 herbs, 6 mushrooms, 3 crystals) | floor(kills / 250) + 5 |
| Defeat | Everything collected, no boss reward | floor(floor(kills / 250) / 2) |

A typical victory has about 5,000 kills and rescues about 25 villagers.

## 3. Player and controls

The witch is steered with one floating joystick and has nine stats that weapons, passives and village buildings modify.

**Base stats**

| Stat | Base value | What it does |
| --- | --- | --- |
| Max HP | 100 | Health pool. |
| Regen | 0 HP/s | Health recovered per second. |
| Move speed | 3.2 u/s | Top speed at full joystick deflection. |
| Might | x1.0 | Multiplies all damage dealt. |
| Cooldown | x0.77 | Multiplies weapon cooldowns (the base is 0.77, so every weapon fires 30% faster than its listed cooldown). Floor of x0.4. |
| Area | x1.0 | Multiplies radius and size of weapon effects. |
| Magnet radius | 1.2 u | Distance at which gems and ingredients fly to the witch. |
| Foraging | x1.0 | Multiplies ingredient drop chances. |
| Rerolls | 1 per run | Level-up card rerolls. |

**Controls**

- **Floating joystick.** It appears wherever a touch or click starts, except on buttons. Maximum drag radius is 110 reference pixels on a 1080 x 1920 canvas, with a 10% dead zone. It tracks the first pointer only.
- **Analog speed.** Movement speed is base speed times joystick deflection (0 to 1).
- **Keyboard.** WASD or arrow keys. The larger deflection of keyboard and joystick wins.
- **Facing.** The witch sprite flips to match movement direction. Movement direction is also her **aim** for Frostdew throws (section 4).

**Camera.** Orthographic, size 6.9. It follows the witch with 0.1 s smoothing and stays inside the arena during the boss fight. The meadow is endless: a tiled background re-centres under the witch.

**Taking damage.** Enemy contact, enemy spores and boss mines deal damage (the arena walls only block). After any hit the witch is invulnerable for 0.6 s and flashes. At 0 HP the run ends in defeat unless the Herbalist's Hut revive is available.

**Pause.** A pause button sits top-left. The run also pauses when the browser tab loses focus or is hidden.

## 4. Weapons, passives and evolutions

The witch carries up to **6 weapons and 6 passives**. Ember the Cat is a familiar and does not use a weapon slot. Weapons level 1 to 5 (Thorn Bolt to 8), passives 1 to 5.

**Rules shared by all weapons**

- Final damage = weapon damage x Might. Final cooldown = weapon cooldown x Cooldown stat. Final radius or size = base x Area.
- Weapons only target enemies that are visible on screen. A weapon with no target stays ready and fires the moment one appears.
- Unless noted, each enemy can be hit once per projectile or effect instance.

**Weapons**

| Weapon | Behaviour | Level 1 | Level 2 | Level 3 | Level 4 | Level 5 |
| --- | --- | --- | --- | --- | --- | --- |
| Thorn Bolt (starter) | Bolts at the nearest enemy, 9 u/s, 1.5 s life | 1 bolt, 15 dmg, 0.8 s | 2 bolts | 22 dmg | 0.64 s | 3 bolts, pierce 1 |
| Spore Missile | Homing missiles at the nearest enemies in range; each detonates on contact (or after flying 1.5x its range) and bursts into fragments in a full circle that pierce everything for 2.5 u. 7 u/s, 2.5 s cooldown | 1 missile, range 4 u, blast 60 (1.6 u), 3 fragments x 20 | range 4.75 u, blast 1.7 u | 2 missiles, range 5.5 u, blast 80, 4 x 25 | range 6.25 u, 5 x 30 | 3 missiles, range 7 u, blast 100 (2.0 u), 6 x 35 |
| Frostdew Vial | Lobbed dew puddles that slow and hurt; thrown along the witch's aim (section 3), 3.5 u away, puddles last 4 s, 0.5 s ticks, 3.5 s cooldown | 1 puddle, 1.6 u, slow 40%, 3 dmg | 2 puddles, 1.85 u, 50%, 4 dmg | 3 puddles, 2.1 u, 60%, 5 dmg | 4 puddles, 2.35 u, 70%, 6 dmg | 5 puddles (pentagon), 2.6 u, 80%, 8 dmg |
| Moonlight Wisps | Large wisps (1.0 u) orbit at 1.6 u, 180 deg/s, hitting each enemy at most every 0.5 s; active then rest | 1 wisp, 12 dmg, 5 s / 2 s | 2 wisps, 5.5 s / 1.5 s | 3 wisps, 18 dmg, 6 s / 1 s | 4 wisps, 6.5 s / 0.75 s | 5 wisps, 24 dmg, 7 s / 0.5 s |
| Dawn Nova | Persistent aura that burns and pushes back every enemy inside on each tick | 1.6 u, 3 dmg per 0.5 s, knockback 0.3 u | 1.8 u | 4 dmg | ticks every 0.4 s | 2.1 u, 6 dmg, knockback 0.5 u |
| Bramble Ball | One spiked ball, always out, bouncing off the screen edges; hits each enemy at most every 0.5 s | 1.4 u wide, 5 u/s, 25 dmg | 1.6 u, 5.5 u/s, 32 | 1.8 u, 6 u/s, 40 | 2.0 u, 6.5 u/s, 50 | 2.2 u, 7 u/s, 60 |
| Ember the Cat (familiar) | Trails the witch and pounces on enemies within 4 u. Never offered on cards: it joins while the Cat Shelter is staffed, at the Shelter's active level (max 3) | Pounces on one enemy, 15 dmg, 1.6 s | Also slashes enemies up to 2 u behind its target for half damage, 18 dmg | Pounces through every enemy in its path, twice, 24 dmg, 1.4 s | | |

Thorn Bolt levels 6 to 8 each add about 15% fire rate (cooldown 0.56, 0.48, 0.42 s before the Cooldown stat).

The outer edge of the Moonlight Wisps (1.6 u orbit + 0.5 u wisp = 2.1 u) is also the top radius of Dawn Nova and Sunrise Ward, and Area scales all of them alike.

**Passives**

Bonuses of the same stat add together, then apply to the base. Cooldown is the exception: its multiplier is the base minus the total reduction, never below 0.4.

| Passive | Stat changed | Per level | At level 5 | Evolves |
| --- | --- | --- | --- | --- |
| Might | Might | +10% | +50% | Thorn Bolt |
| Alacrity | Cooldown | -8% | -40% | |
| Reach | Area | +10% | +50% | Spore Missile |
| Swiftness | Move speed | +8% | +40% | Moonlight Wisps |
| Vitality | Max HP | +20 | +100 | Bramble Ball |
| Mending | Regen | +0.4 HP/s | +2.0 HP/s | Dawn Nova |
| Magnetism | Magnet radius | +25% | +125% | |
| Foraging | Foraging | +10% | +50% | Frostdew Vial |

**Evolutions**

When a weapon reaches level 5 and its paired passive is owned (any level), a gold evolution card takes the first slot of every level-up until it is taken. The evolved weapon replaces the original in its slot.

| Evolution | Requires | Result |
| --- | --- | --- |
| Briar Tempest | Thorn Bolt 5 + Might | Fan of 5 thorns across 40 degrees, 30 dmg, pierce 3, 0.6 s cooldown. |
| Blightbane Barrage | Spore Missile 5 + Reach | 3 cluster missiles, range 7.5 u, blast 120 (2.0 u), 2 s cooldown. 8 fragments (40 dmg, 3 u) each explode where they stop (0.9 u, 40 dmg) and leave a 0.9 u toxic puddle dealing 5 every 0.5 s for 2 s. |
| Rimefrost Vial | Frostdew Vial 5 + Foraging | As level 5 with 10 dmg per tick; everything inside a puddle when it lands freezes for 3 s, then is slowed 80%. Bosses are never frozen. |
| Full Moon Halo | Moonlight Wisps 5 + Swiftness | 6 wisps (1.2 u), 30 dmg, never rest. |
| Sunrise Ward | Dawn Nova 5 + Mending | No pulse or knockback: a steady 2.1 u ward that burns everything inside for 20 dmg every 0.25 s (80 per second). |
| Thornwake Boulder | Bramble Ball 5 + Vitality | 2.4 u, 7 u/s, 70 dmg, and a trail of patches that last 2 s and deal 8 per 0.5 s. |

**Unlocks.** Every slot weapon is available from the first run. Ember the Cat is unlocked by the Cat Shelter (section 7). Passives are all available from the start.

**Cut from the original GDD:** the pre-run weapon pick, weapon unlocks from buildings, and the lobbed Spore Flask (replaced by Spore Missile).

## 5. Enemies, waves and boss

Four infected types plus one boss make up the stage, with a crowd of up to 500 enemies.

**Enemy types**

| Enemy | Behaviour | Size (u) | HP | Speed (u/s) | Contact dmg | XP |
| --- | --- | --- | --- | --- | --- | --- |
| Shambler | Walks straight at the witch. The swarm filler. | 0.56 | 10 | 1.1 | 8 | 1 |
| Sporeling | Fast, spawns in packs. | 0.35 | 10 | 2.0 | 5 | 1 |
| Rotbrute | Slow tank, 50% knockback resistance. | 0.98 | 20 | 0.8 | 15 | 15 |
| Spitter | Approaches to 4 u, stops, and fires a spore every 2.5 s (4 dmg, 4 u/s, 3 s life). Spawns in packs. | 0.56 | 30 | 0.9 | 4 | 10 |

Enemies keep at least 0.6 u apart, so there are always lanes through the swarm.

**Drop chances** (per defeated enemy, before the Foraging stat). Tuned so a run gives about 1.3x the herbs and mushrooms its rescued villagers cost to cure.

| Enemy | Herb | Mushroom | Crystal | Honey |
| --- | --- | --- | --- | --- |
| Shambler | 1.2% | 0.6% | 0.1% | 0% |
| Sporeling | 0.6% | 0% | 0% | 0% |
| Rotbrute | 2% | 2% | 5% | 15% |
| Spitter | 1.6% | 1.6% | 1% | 3% |

**Scaling.** HP and contact damage are set once at spawn:

- HP x (1 + 0.2 x minutes elapsed) x (1 + 0.08 x witch levels above 10).
- Contact damage x (1 + 0.1 x minutes elapsed).
- The boss skips the per-minute growth but gets the witch-level bonus (15,000 HP becomes about 42,600 at level 33).

**Spawn rules**

- Enemies appear on a ring 8.6 u from the witch, just outside the screen. An enemy more than 13.5 u away is moved back to the ring.
- At most 500 enemies are alive.
- A minimum population tops up with Shamblers (up to 60 per second): 12 alive at 0:00 rising to 30 at 2:00, then a steady climb to 500 when the boss arrives at 4:30. The wave table and rings spawn on top.

**Wave table** (non-basic enemies spawn 20% more often than the original GDD rates)

| Time | Enemy | Per spawn | Every (s) |
| --- | --- | --- | --- |
| 0:00 to 0:30 | Shambler | 1 | 1.2 |
| 0:30 to 1:30 | Shambler | 2 | 1.2 |
| 1:30 to 4:30 | Shambler | 3 | 1.0 |
| 0:45 to 2:00 | Sporeling pack | 6 | 12.5 |
| 2:00 to 4:30 | Sporeling pack | 10 | 8.3 |
| 1:00 to 2:00 | Spitter pack | 3 | 8.3 |
| 2:00 to 4:30 | Spitter pack | 5 | 6.7 |
| 2:00 to 4:30 | Rotbrute | 1 | 12.5 |

**Encirclement rings.** A ring of Shamblers closes in from 7 u, leaving a 60 degree gap to escape: 24 at 1:30 and 2:30, 30 at 3:30.

**Boss arrival**

- **4:20:** "Something is approaching..." pulses on screen over a faint red tint until the boss arrives.
- **4:30:** a 14 x 22 u rectangular arena (about 1.6x the screen each way) forms around the witch with red walls. Every regular enemy is cured at once with a green flash (their XP flies to the witch) and normal spawning stops. The camera keeps following the witch but never shows past the walls. The boss appears 5 u above her.
- **Walls:** the witch and boss cannot leave the arena. Walls only block; they deal no damage.

**Boss: the Blightbloom Stag**

15,000 HP (scaled by witch level), size 2.1 u, contact 20 dmg, chases at 2.9 u/s. Immune to knockback and freeze; slows work at half strength. A health bar shows under the timer.

| Phase | Health | Behaviour |
| --- | --- | --- |
| 1 | 100% to 60% | Chases. Every 3 s a 0.7 s red line, then a charge at 8 u/s for 1 s (25 dmg on contact). Every 3.5 s a 90 degree fan of 8 spores (10 dmg, 4 u/s, 4 s life). |
| 2 | 60% to 25% | Adds 6 summoned Sporelings every 6 s and a spore burst (16 slow spores in a ring, 2.5 u/s, 5 s life) every 6 s, offset from the summons. Charges and fans continue. |
| 3 | Below 25% | Moves 30% faster and every attack timer is 30% shorter. The fan becomes a full ring of 12 spores every 2.5 s. Toxic mines drop along its path every 0.8 s (1.2 u, 3 s, 5 dmg per 0.5 s, witch only). |

Each phase change shakes the screen.

**Boss death.** The arena lifts, everything left is cured with a green flash, the boss reward goes straight into the haul, pickups on the ground fly to the witch, and the results screen follows 1.5 s later.

**Cut from the original GDD:** the Bloater, and the "wait for dawn at 5:00" win rule.

## 6. In-run progression and pickups

XP gems drive level-ups, each level-up is a choice of 3 cards, and the XP curve is tuned for about level 30 when the boss arrives at 4:30.

**XP curve.** XP from level n to n+1 is 5 + 5n up to level 20 (the original GDD used 5 + 8n; it was made cheaper after playtests). From level 20, levels get steadily more expensive so that levels 20 to 40 cost 5,300 XP in total. Level cap is 40.

| Level | Cumulative XP |
| --- | --- |
| 5 | 70 |
| 10 | 270 |
| 15 | 595 |
| 20 | 1,045 |
| 25 | 1,781 |
| 30 | 2,909 |
| 33 | 3,775 |
| 35 | 4,431 |
| 40 | 6,345 |

A Nov 11 playtest reached the boss with 2,923 XP (most XP gems are never collected), which now lands on level 30; 2,400 XP gives 27 and 3,500 gives 32. The results screen and the console report the level and XP at boss arrival for tuning.

**Level-up flow**

1. Every level gained restores 20% of max HP (`levelUpHealPercent`). The game pauses and shows 3 cards. Several level-ups in a row show one after another.
2. Eligible cards: an upgrade for each owned weapon below max, a new weapon (only with a free weapon slot), an upgrade for each owned passive below level 5, and a new passive (only with a free passive slot). Ember the Cat is never offered.
3. Cards are drawn by weight: weapon upgrade 4, passive upgrade 3, new weapon 3, new passive 2. No card repeats in one draw. Weight modifiers:
   - Spore Missile and Frostdew Vial cards x2.5.
   - Dawn Nova cards x3 up to witch level 5.
   - Evolution partners x3: a new passive that evolves a weapon you own, or a weapon (new, or below its evolve level) whose passive you own.
4. A ready evolution takes the first card slot.
5. Once a weapon has reached its evolve level without its passive, that passive is always offered while a passive slot is free (rerolls included).
6. If fewer than 3 cards are eligible, the rest are Restorative Tea (heals 40% of max HP).
7. Reroll redraws all 3 cards, avoiding the previous ones when possible.
8. Choosing a card resumes play with 0.5 s of invulnerability. Choosing an evolution card plays the evolution power-up first (below).

Each card shows an icon, a name, the level change, a one-line effect and, where relevant, the evolution pair (for example "Evolves at Lv 5 with Might", gold when the other half is owned).

**Evolution power-up** *(designed Dec 7, 2026; not built yet. Animated reference: the "Witch animations" boards in the art style frames.)*

An evolution is the biggest moment in a run, so it gets a short beat of its own that also clears space around the witch. Ordinary cards just resume play. All times are real seconds from the moment the card is picked.

1. **Trigger.** Only an evolution card. If more level-ups are queued, their cards show first and the power-up plays once, after the last pick (two evolutions in one chain still play it once).
2. **Time nearly stops.** Game time eases from x1 to x0.03 over 0.2 s, holds, then eases back to x1 between 2.6 s and 3.1 s. The witch's animation, the ring and the screen effects run on real time, so she moves at full speed in a frozen world. She can't move until she lands at 2.6 s.
3. **She rises.** She gathers for 0.42 s, then bursts: she lifts about 0.6 u off the ground, hovers with her hair floating, and drifts down to land at 2.6 s. Her hair glows bright teal from the burst until 3.8 s, then fades by 4.6 s. The lift is visual only; her hit position stays on the ground.
4. **The ring.** At the burst (0.42 s) a teal ring sweeps out along the floor from her feet, reaching 3.6 u to each side and 2.2 u up and down (an ellipse that matches the floor perspective) in 0.5 s. It fades out by 0.75 s after the burst.
5. **Knockback.** The ring pushes every enemy it reaches out to its edge, leaving a clear space around her. Each pushed enemy also gets a parting knockback of about 1 u, reduced by `knockbackResist` (half for Rotbrutes), which plays out once time returns. The boss is never pushed, and enemies inside the arena stay inside its walls. Enemy spore shots the ring touches are destroyed. The ring deals no damage.
6. **Safety.** The witch can't be hurt from the pick until 0.5 s after time is back to x1 (3.6 s). This replaces the usual 0.5 s of invulnerability.

**Pickups**

| Pickup | Comes from | Effect | Look |
| --- | --- | --- | --- |
| XP gem | Every enemy | +XP equal to the enemy's value | Blue diamond: 0.25 u (1 XP), 0.35 u (2 to 4), 0.5 u (5 or more) |
| Moonpetal Herb | Drop table | +1 herb banked after the run | Green circle |
| Glowcap Mushroom | Drop table | +1 mushroom banked after the run | Violet circle |
| Starshard Crystal | Drop table | +1 crystal banked after the run | Cyan diamond |
| Honey Jar | Rotbrute 15%, Spitter 3% | Heals 20 HP | Yellow square |

**Collecting.** A pickup inside the magnet radius flies to the witch, accelerating from 4 u/s to 12 u/s, and is collected within 0.3 u. Gems never merge and never fly in on their own. At most 500 gems exist; past that, the oldest uncollected gem disappears. All pickups fly in once when the boss arena forms and when the boss dies.

**Run counters.** The run tracks time, kills, level, XP, level and XP at boss arrival, and ingredients collected.

## 7. Village (meta layer)

The village is a small walkable map. The witch walks between five buildings, the Cauldron and the Meadow Gate, and each building only works while villagers staff it.

**Title screen.** The game opens on the village behind a see-through title layer: the "Hearthwitch" logo, the tagline "Save Briar Meadow from the Blight" and one Play button. Play hands control to the witch. Until the player has started a first run, four story popups follow (The Blight has come; You are the Hearthwitch; Cure and rebuild; To the Meadow!) and a gold arrow bobs over the Meadow Gate. The Menu button in the village returns to the title. Coming back from a run skips the title and puts the witch at the gate.

**Map.** A meadow with a dirt plaza and the Cauldron in the middle, paths to five buildings, a tree border, and the Meadow Gate at the south. Free villagers wander as small gold dots, infected villagers gather by the Cauldron as grey dots, and up to 6 worker dots stand in front of each staffed building. The camera follows the witch.

**Interaction.** Walking up to a building, the Cauldron or the gate shows a gold ring under it and an action card at the bottom of the screen:

- **Building:** level, staff (current / needed and free villagers), the buff it gives now, the next level's effect and its villager need, and three buttons: **Upgrade** (or Build), **Staff** and **Unstaff**.
- **Cauldron:** villagers waiting and a **Brew** button (section 8).
- **Meadow Gate:** a **Start Run** button.

**Resources.** Ingredients (Moonpetal Herb, Glowcap Mushroom, Starshard Crystal) are only spent on brewing. **Population** is the lifetime total of villagers cured and never drops; it unlocks buildings. **Free villagers** are cured villagers not working in a building.

**Staffing rules**

- Each building level needs a number of villagers to run it (table below).
- **Upgrade** only checks that enough villagers exist for the next level (free plus those already in the building). It moves nobody.
- **Staff** fills the building up to its current level's need with free villagers (as many as there are). **Unstaff** sends all of its villagers back to the free pool.
- A building works at the **highest level its staff covers**. Fully staffed, it gives its current level's bonus; short-staffed, a lower level's; with no staff, nothing. Its label shows "Working as Lv N" or "Idle" in orange.
- A building below its population threshold is a locked silhouette ("Locked (N villagers)"). An unbuilt one shows as grey ruins.
- Bonuses are the totals for that level (they replace lower levels' bonuses) and apply at the start of every run.

**Buildings**

| Building | Needs population | Level 1 (staff) | Level 2 (staff) | Level 3 (staff) |
| --- | --- | --- | --- | --- |
| Hearth Cottage | 0 | Might +5% (0) | Might +10% (25) | Might +15% (60) |
| Herbalist's Hut | 5 | Max HP +15 (15) | Max HP +30, Regen +0.3/s (50) | Max HP +45, Regen +0.6/s, one revive per run (110) |
| Apothecary | 12 | Foraging +10% (30) | Foraging +20%, +1 reroll (80) | Foraging +20%, +1 reroll, Area +10% (150) |
| Moon Library | 25 | Cooldown -3% (50) | Cooldown -5% (120) | Cooldown -8% (200) |
| Cat Shelter | 40 | Ember the Cat joins (level 1), Magnet +20% (80) | Cat level 2, Magnet +20%, Foraging +15% (160) | Cat level 3, Magnet +30%, Foraging +15%, Move speed +5% (250) |

Running every building at level 3 takes 770 villagers. Hearth Cottage level 1 needs no staff, so it always works once built.

The revive (Herbalist's Hut level 3, while staffed for it) restores 50% max HP, grants 2 s of invulnerability and pushes nearby enemies back 3 u.

**Cut from the original GDD:** ingredient costs for buildings, weapon unlocks from buildings, and the static village menu.

## 8. Cauldron (one-click brew)

Villagers rescued in a run arrive infected. The witch cures them at the Cauldron by choosing how many doses to brew, so no dose is wasted. The match-3 mini-game from the original GDD is deferred behind the same brewing interface.

**Disease 1 (built).** One dose cures one villager and costs **2 herbs + 1 mushroom**. Each crystal added saves 2 herbs, up to 5 crystals per brew.

**Pre-brew screen**

- **Doses** stepper (- / +). It starts at the number of villagers waiting, or as many as the ingredients cover, and can never go above either ("max N" is shown).
- **Crystals** stepper (- / +), optional. If herbs alone cannot cover the chosen doses, the fewest crystals needed are added automatically.
- **Cost** lines for herbs and mushrooms against what the witch owns, red when short.
- A rules line, the doses, "Will cure N of M waiting", and a note when nobody is waiting or ingredients are short.
- **Brew** (disabled when nobody is waiting or ingredients do not cover one dose) and **Back**.

**Result screen.** "Everyone cured!" when the brew cures everyone waiting, otherwise "Potion brewed". It shows the doses, the villagers cured and the population counting up over 1.5 s, and any building that just unlocked. Buttons: Village and Brew again.

**Deferred (design kept for later):** the match-3 board, potion qualities by score, Diseases 2 and 3 with harder boards and bigger recipes. A match-3 resolver can replace the one-click resolver without changing the village code (section 13).

## 9. UI and screens

All UI is uGUI built from code on a 1080 x 1920 reference canvas, letterboxed to a fixed 9:16 column in any window.

**Flow.** Boot loads the Menu scene, which opens on the title over the village. Play gives control to the witch in the village. The Meadow Gate starts a run (Run scene). A run ends on the results screen: Village returns to the village at the gate, Retry starts a new run. The Cauldron opens as a full-screen panel from the village.

| Screen | Contents |
| --- | --- |
| Title | See-through layer over the village: logo, tagline, Play. |
| Village | Walkable map, top bar (herbs, mushrooms, crystals, "Villagers: N free / total", infected waiting), a Menu button, a hint line, the action card and the intro popups (section 7). |
| Cauldron | Pre-brew and Result (section 8). |
| HUD (in run) | See the layout below. |
| Level-up | Dimmed overlay, 3 cards stacked vertically with icon, name, level change, effect and evolution hint, and a Reroll button. Evolution cards are gold. |
| Pause | Resume and Quit run (asks to confirm; the run's loot is lost and the witch returns to the village). |
| Results | Victory or Defeat, time survived, kills, level reached, level at boss, ingredients and infected rescued counting up. Buttons: Village (primary) and Retry. |

**HUD layout**

- XP bar across the top with the level.
- Pause button on the left, the timer in the centre, kills on the right.
- Weapon slots (6) and passive slots (6), each with a short name and level; Ember the Cat in its own badge.
- Ingredient counters.
- Boss health bar while the boss lives.
- Witch HP: a bar under the witch in the world.
- Joystick: floats under the thumb anywhere not covered by buttons.

**Game feel (built)**

- Enemies flash white when hit (throttled so the swarm does not strobe).
- Damage numbers float up for 0.6 s, at most 60 on screen (can be turned off).
- Screen shake on hits, boss charges, phase changes and explosions.
- Gold sparkle bursts on level-ups and victory; a green flash when the swarm is cured.

## 10. Art and audio (placeholder spec)

Every object is a flat-coloured shape generated at runtime (circle, square, diamond, triangle, hexagon, ring), so the game runs before any art exists. Each keeps a fixed size and colour so it can be swapped for sprites later.

**Sizes and colours**

| Object | Shape | Size (u) | Colour |
| --- | --- | --- | --- |
| Witch | Circle with a triangle hat | 0.8 | #8E5BD9 |
| Shambler | Circle | 0.56 | #6FA05A |
| Sporeling | Circle | 0.35 | #C4D84A |
| Rotbrute | Square | 0.98 | #7A4A3A |
| Spitter | Diamond | 0.56 | #C46FA0 |
| Blightbloom Stag | Hexagon with antlers, red outline | 2.1 | #4A7A2E |
| Ember the Cat | Triangle | 0.5 | #F28C28 |
| Thorn Bolt | Slim diamond | 0.3 | #E8F5C8 |
| Spore Missile | Triangle pointing along its flight | 0.4 | #8FE05F |
| Missile fragment | Slim triangle | 0.22 | #8FE05F |
| Moonlight Wisp | Circle | 1.0 | #7FE0F0 |
| Dawn Nova / Sunrise Ward | Faint disc with a pulsing ring | aura radius | #FFD966, 40% opacity |
| Bramble Ball | Spiked circle | 1.4 to 2.2 | #8A6A3A |
| Dew Puddle | Circle | weapon radius | #6FB6FF, 35% opacity |
| Toxic puddle (Barrage) | Circle | 0.9 | #A6F06F, 38% opacity |
| Enemy spore shot | Circle | 0.3 | #B3E04A |
| Boss mine | Circle | 1.2 | #8A5FB0, 40% opacity |
| Boss charge line | Thin rectangle | charge length | #E04040, 50% opacity |
| Arena wall | Four bars | 0.18 thick, 14 x 22 | #E05050 |

Background: a green meadow tile (#3E6B3A with lighter and darker specks), 4 x 4 u, tiled. The village uses the same meadow with a dirt plaza and paths (#8A6E4A) and dark green trees.

**Sorting** (back to front): Background, Ground effects (clouds, puddles), Pickups, Enemies, Player, Projectiles, Overhead effects, UI. The boss draws above the swarm.

**Audio.** Not built. The original event list (casts, hits, pickups, level-up, boss stingers, jingles, village and run music with a boss layer) still stands for when audio is added. Browsers block audio until the first click, so the title's Play button is the place to unlock it.

## 11. Unity architecture

Three scenes share one persistent services object. All gameplay numbers live in ScriptableObjects, systems talk through static events, and hits are distance checks rather than physics.

**Project setup**

- Unity 6 (6000.6.8f1), URP (the default Universal renderer), Input System only. C# namespace `Hearthwitch`, with assemblies `Hearthwitch`, `Hearthwitch.Editor` and `Hearthwitch.Tests`.
- Packages: Input System, uGUI, and `com.unity.pipeline` for command-line control of the Editor. The Unity AI Assistant and Inference packages were removed (their App UI dependency broke the WebGL link step).
- Portrait 9:16 only. Pausing sets `Time.timeScale = 0`; pause, level-up and results UI use unscaled time.
- WebGL with a custom 9:16 page template (`Assets/WebGLTemplates/Hearthwitch`).

**Scenes**

| Scene | Contents |
| --- | --- |
| Boot | Loads Menu. `GameServices` is already created before the first scene loads, so Play works from any scene. |
| Menu | `MenuController`: the title overlay, the walkable village (`VillageWorld`) and the Cauldron panel. |
| Run | `RunController`: the meadow, the witch, enemies, pickups, HUD and the level-up, pause, warning and results overlays. |

Each scene holds one controller object that builds everything else from code. `RunConfig` passes flags between scenes (for example, "open the village at the gate"). Run hands a `RunResult` to `MetaProgress`, which banks and saves it.

**Folders** under `Assets/Hearthwitch/`: `Scripts` (Core, Data, Enemies, Meta, Pickups, Player, Run, UI, Weapons), `Editor`, `Tests`, `Data` (assets), `Resources` (`HearthwitchDatabase`), `Scenes`.

**Rules for the code**

- No gameplay number is hard-coded. Values come from the data assets in section 12 or from `BalanceConfig`.
- `GameEvents` holds static C# events (enemy killed, player damaged, XP gained, level up, pickup collected, boss spawned and defeated, run ended).
- `RunContext` holds static references to the run's systems (player, health, stats, enemies, combat, pickups, inventory, XP, camera, effects) and the arena. The only singleton is `GameServices`.
- No physics: enemies live on a 1 u spatial hash grid and every hit, contact and pickup is a distance check.
- Everything spawned repeatedly (enemies, bolts, missiles, flasks, clouds, rings, shots, gems, damage numbers) comes from a pool.

**Core classes**

| Class | Responsibility |
| --- | --- |
| `GameServices` | Persistent object created before the first scene. Loads the database and `MetaProgress`, owns the EventSystem and letterbox camera, saves when the app is hidden or closed. |
| `MetaProgress` | The profile and every village rule: building levels, staffing (`StaffBuilding`, `UnstaffBuilding`, `GetActiveLevel`), upgrades, village stat bonuses, revive, rescue formula, `ApplyRunResult`, `ApplyBrewResult`. Saves after every change. |
| `SaveSystem` | JSON in PlayerPrefs (key `Hearthwitch.Profile.v1`), with sanitising of old or edited saves. |
| `VillageWorld` | The walkable village: map, witch movement, building visuals, wandering villagers, action card, intro popups, gate arrow. |
| `MenuController` | Title, village and Cauldron flow. |
| `CauldronUI`, `Brewing` | Dose picker and result; `IBrewResolver` with `InstantBrewResolver` and `BrewMath`. |
| `RunController` | Run state machine (Playing, LevelUp, Paused, Victory, Defeat), clock, counters, boss warning, arena, run end. |
| `PlayerController`, `PlayerStats`, `PlayerHealth` | Movement and arena walls; stat totals; HP, regen, invulnerability and revive. |
| `WeaponInventory`, `Weapon` | Up to 6 weapons and 6 passives, levelling and evolution. Weapon subclasses: `ProjectileWeapon`, `MissileWeapon`, `PotionWeapon`, `OrbitWeapon`, `PulseWeapon`, `BouncerWeapon`, `FamiliarWeapon`. |
| `CombatManager` | Owns and updates every pooled bolt, missile, fragment, flask, cloud, ring, enemy shot and hazard. |
| `XPSystem`, `LevelUpManager` | XP and levels; card candidates, weights, evolution help, rerolls and applying a pick. |
| `EnemySpawner`, `EnemyManager`, `Enemy`, `BossController` | Spawn table, population top-up and rings; the grid, queries, movement, separation, contact damage and cures; per-enemy data; boss phases and attacks. |
| `CameraRig`, `FxManager`, `VirtualJoystick` | Camera follow, shake and arena hold; damage numbers and sparkles; the floating joystick. |
| UI classes | `HUDController`, `LevelUpUI`, `PauseUI`, `ResultsUI`, `UIKit` (code-built uGUI helpers). |
| `HearthwitchSetup` (Editor) | Menu **Hearthwitch**: Setup Project (creates missing data), Rebuild Data Assets (overwrites tuning), Build WebGL, and **Clear Data** (editor-only reset of the save). |

## 12. Data definitions (ScriptableObjects)

Every number in sections 3 to 8 maps to a field below, so tuning means editing assets, not code. `GameDatabase` (in `Resources`) links them all.

**Enums**

```csharp
public enum WeaponBehavior { Projectile, Potion, Orbit, Pulse, Familiar, Explosive, Bouncer, Missile }
public enum EnemyBehavior { Chase, Boss, Ranged }
public enum TargetRule { Nearest, Random, Self }
public enum BuildingId { HearthCottage, HerbalistHut, Apothecary, MoonLibrary, CatShelter }
public enum PotionQuality { Spoiled, Weak, Good, Perfect }
```

**Weapons.** A weapon asset holds full values for each level. Fields that do not apply stay at 0.

```csharp
public class WeaponDef : ScriptableObject {
  public string id, displayName, shortName;
  public WeaponBehavior behavior; public TargetRule targeting; public float targetRange;
  public WeaponLevel[] levels;              // index 0 = level 1
  public bool startsUnlocked, isEvolution, usesSlot, steadyAura;
  public WeaponDef evolvesInto; public PassiveDef evolutionPassive; public int evolveAtLevel;
  public float cardWeightMultiplier, earlyCardWeightMultiplier; public int earlyUntilLevel;
  public float patternRotation;
}

public struct WeaponLevel {
  public float damage, cooldown; public int count, pierce;
  public float speed, radius, duration, tickInterval, travelTime, restTime;
  public float slowPercent, freezeTime, knockback, spreadAngle, throwDistance;
  public float cloudDamage, cloudRadius, splashPercent;
  public float range; public int fragments;                  // missiles
  public float fragmentDamage, fragmentRange, clusterRadius, clusterDamage;
  public string cardText;
}
```

**Enemies and spawning**

```csharp
public class EnemyDef : ScriptableObject {
  public string id; public EnemyBehavior behavior; public float size, maxHP, moveSpeed, contactDamage;
  public int xpValue; public float knockbackResist;
  public float herbChance, mushroomChance, crystalChance, honeyChance;
  public float preferredRange, shotInterval, shotDamage, shotSpeed, shotLife;   // Spitter and boss shots
  // Boss: fan, phases, charge, summons, burst, ring, mines, drops
  public float fanInterval, fanAngle, phase2At, phase3At, phase3SpeedMultiplier;
  public float chargeInterval, chargeTelegraph, chargeSpeed, chargeDuration, chargeDamage;
  public EnemyDef summonEnemy; public float summonInterval, burstInterval, burstSpeed, burstLife, ringInterval;
  public float mineInterval, mineRadius, mineLife, mineTickDamage;
}

public class SpawnTable : ScriptableObject {
  public SpawnEntry[] entries; public RingEvent[] rings; public EnemyDef boss;
  public float bossTime = 270f; public int maxAlive = 500;
  public EnemyDef fillerEnemy;                  // minimum-population top-up
  public int minAliveStart, minAliveAtRampStart, minAliveEnd, minAliveDuringBoss;
  public float rampStartSeconds, rampEndSeconds, maxFillPerSecond;
}
```

**Village, brewing and balance**

```csharp
public struct BuildingLevel { public int villagers; public StatBonus[] statBonuses; public bool grantsRevive; public string description; }

public class DiseaseDef : ScriptableObject {
  public int herbsPerDose = 2, mushroomsPerDose = 1;
  public int herbsSavedPerCrystal = 2, maxCrystalExtra = 5;
}

public class BalanceConfig : ScriptableObject {
  // Witch: baseMaxHP 100, baseMoveSpeed 3.2, baseMagnet 1.2, baseCooldown 0.77, weaponSlots 6, passiveSlots 6
  // XP: xpBase 5, xpPerLevel 5, levelCap 40, xpCurveBreakLevel 20, xpFromBreakToCap 5300
  // Enemies: hpScalePerMinute 0.2, damageScalePerMinute 0.1, hpScalePerLevel 0.08, hpLevelThreshold 10,
  //          spawnRingRadius 8.6, relocateDistance 13.5, enemyMinGap 0.6
  // Boss arena: bossWarningSeconds 10, arenaSize (14, 22), arenaWallDamage 0 (walls only block), arenaWallPush 0
  // Cards: weights 4 / 3 / 3 / 2, evoPartnerWeightMultiplier 3, restorativeTeaPercent 0.4, levelUpHealPercent 0.2
  // Pickups and village: maxGems 500, killsPerRescue 250, victoryRescueBonus 5, defeatRescueFactor 0.5
  // Camera and feel: cameraSize 6.9, damageNumbers, shake
}
```

**Profile data (saved)**

```csharp
public class ProfileData {
  public int herbs, mushrooms, crystals;
  public int population;                      // cured, lifetime (never drops)
  public int infectedWaiting;
  public int[] buildingLevels = new int[5];   // upgrade level, indexed by BuildingId
  public int[] buildingStaff = new int[5];    // villagers working there; free = population - sum
  public int assignedVillagers;               // legacy total, kept equal to the sum
  public int runsPlayed, victories, brewsMade; public float bestSurvivalSeconds;
}
```

**Asset ids**

| Type | Ids |
| --- | --- |
| Weapons | `thorn_bolt`, `spore_flask` (Spore Missile), `frostdew_vial`, `moonlight_wisps`, `dawn_nova`, `bramble_ball`, `ember_cat` |
| Evolutions | `briar_tempest`, `blightbane_bloom` (Blightbane Barrage), `rimefrost_vial`, `full_moon_halo`, `sunrise_ward`, `thornwake_boulder` |
| Passives | `might`, `alacrity`, `reach`, `swiftness`, `vitality`, `mending`, `magnetism`, `foraging` |
| Enemies | `shambler`, `sporeling`, `rotbrute`, `spitter`, `blightbloom_stag` |
| Disease | `disease_1` |

Spore Missile and Blightbane Barrage keep their old ids so saves and evolution links stay valid.

## 13. System implementation notes

**Stats.** Each stat is (base + flat bonuses) x (1 + percent bonuses), from `BalanceConfig`, staffed village buildings and passives. Cooldown starts at 0.77 and is clamped to at least 0.4. Recomputed when passives change.

**Damage.** `DamageInfo { amount, knockbackDir, knockback }` sent to `IDamageable`. Knockback decays quickly and is reduced by `knockbackResist`. The hit flash is throttled to once per 0.25 s per enemy.

**Enemies.** Moved by `EnemyManager` each frame: steer at the witch (Spitters stop at their range), keep the 0.6 u minimum gap, relocate past 13.5 u (not in the arena), and stay inside the arena while it is up. Contact damage is a distance check against the witch's hit radius; her invulnerability limits the rate. On death: XP gem, ingredient and honey rolls, kill counter, return to the pool.

**Targeting.** `GetNearest`, `GetNearestN` (missiles) and `GetRandom` scan the active list and only return on-screen enemies. Called when a weapon is ready, not every frame.

**Weapons**

- `ProjectileWeapon`: Thorn Bolt fires `count` bolts 0.1 s apart; Briar Tempest fires all at once across `spreadAngle`.
- `MissileWeapon`: picks up to `count` nearest enemies within `range` and launches a homing missile at each (540 deg/s turn rate). A missile retargets if its target dies, detonates on contact or after 1.5x `range`, deals the blast, and fires `fragments` piercing fragments in a full circle. With `clusterRadius` each fragment explodes where it stops, and with `cloudDamage` it leaves a puddle.
- `PotionWeapon`: throws `count` flasks using fixed patterns (1; up/down; + left; cross; pentagon) turned to face the aim (movement direction, or the nearest enemy when standing still), `throwDistance` from the witch. Each lands as a slowing, damaging puddle; `freezeTime` freezes everything inside on impact.
- `OrbitWeapon`, `PulseWeapon`, `BouncerWeapon`, `FamiliarWeapon` as in section 4. A `steadyAura` pulse (Sunrise Ward) burns continuously with no ring or knockback.

**Evolution power-up (not built yet).** `Time.timeScale` gives the slow-down, with a floor of 0.03 rather than 0, so the world still drifts. The witch's animation, the ring, its push and the hair glow run on unscaled time. While the ring grows, the push moves enemies straight to the ring's edge every frame instead of going through `DamageInfo`, so it works while game time is almost stopped. The parting knockback goes through normal knockback, so `knockbackResist` applies. The push measures distance in the ring's flattened ellipse (vertical distance divided by 0.62).

**Spawner.** Each entry spawns on its own timer between `startTime` and `endTime`; packs scatter within 0.8 u of one point on the ring. Rings place enemies evenly around 360 degrees minus the gap. The population top-up adds Shamblers up to `MinAliveAt(t)`. At `bossTime` the boss spawns once and the arena forms.

**Boss.** `BossController` runs Chase, Telegraph and Charge states with a phase from current HP. Each attack has its own timer, divided by the phase 3 speed multiplier in phase 3.

**Run end.** Victory 1.5 s after the boss dies; defeat at 0 HP with no revive. `RunController` builds the `RunResult` once, `MetaProgress.ApplyRunResult` banks and saves it, and the results screen shows.

**Saving.** The profile is saved after every banked run, brew, upgrade and staffing change, and when the page is hidden or closed (`PlayerPrefs.Save` flushes it to IndexedDB in WebGL). Old saves that only stored a total of assigned villagers hand it out to built buildings in order. **Hearthwitch > Clear Data** in the Editor wipes the save (in Play mode it also resets the running game).

**Tests.** 31 edit-mode tests cover stats, XP, level-up cards and evolution help, brewing costs, staffing and saving.

**Performance.** Distance checks on the spatial grid instead of colliders, pooled objects, and runtime-generated sprites. The target is 60 FPS in desktop browsers with 500 enemies; a performance pass is still to do.

## 14. Build order

The prototype was built in milestones, each playable in the Editor and committed when it passed.

| Milestone | Built |
| --- | --- |
| M0. Project setup | Project, scenes, data classes, pools, `GameServices`, setup tool, 9:16 page template. |
| M1. Witch and camera | Joystick, movement, stats, health, camera, endless meadow. |
| M2. Enemies | Enemy grid, chase, spawner, contact damage, defeat. |
| M3. First weapon and XP | Thorn Bolt, XP gems, levels, HUD. |
| M4. Level-up and builds | Cards, rerolls, all weapons and passives, evolutions, pause. |
| M5. Full run | All enemies, wave table and rings, the three-phase boss, arena, results. |
| M6. Village | Ingredient drops, village, building effects, rescues; later the walkable village with staffing. |
| M7. Cauldron | One-click brew; later the dose picker. |
| M8. Polish and tuning | Game feel, playtest tuning, save system, title and intro. |

**Still open:** a verified WebGL build (the AI packages that broke linking are gone, but a new build has not been checked), audio, and a performance pass.

## 15. Tuning, QA and open questions

**Balance targets**

- The witch reaches the boss at 4:30 around level 30.
- A run gives about 1.3x the herbs and mushrooms needed to cure the villagers it rescues.
- The boss fight feels aggressive: a charge every 3 s and a new attack every few seconds.
- A full village (770 villagers) takes many winning runs; the first buildings come within the first few.

**Tuning knobs**

| To change | Edit | Where |
| --- | --- | --- |
| Difficulty ramp | Wave entries, rings, minimum population | `SpawnTable` |
| Enemy toughness | `hpScalePerMinute`, `hpScalePerLevel`, `hpLevelThreshold`, `damageScalePerMinute` | `BalanceConfig` |
| Level-up pace | `xpFromBreakToCap`, `xpBase`, `xpPerLevel`, `levelCap` | `BalanceConfig` |
| Weapon power | Level entries, card weights | `WeaponDef` |
| Evolution frequency | `evoPartnerWeightMultiplier` | `BalanceConfig` |
| Evolution power-up (not built yet) | `evoTimeScale` (0.03), `evoSlowIn` (0.2 s), `evoHold` (2.6 s), `evoSlowOut` (0.5 s), `evoRingRadius` (3.6 u), `evoRingSweep` (0.5 s), `evoKnockback` (1 u) | `BalanceConfig` |
| Ingredient income | Drop chances | `EnemyDef` |
| Brew cost | `herbsPerDose`, `mushroomsPerDose`, `herbsSavedPerCrystal` | `DiseaseDef` |
| Boss fight | HP, attack timers, speed | boss `EnemyDef` |
| Arena | `arenaSize`, `arenaWallDamage`, `arenaWallCooldown`, `arenaWallPush`, `bossWarningSeconds` | `BalanceConfig` |
| Village pace | Staff needs, population thresholds | `BuildingDef` |
| Villagers rescued | `killsPerRescue`, `victoryRescueBonus` | `BalanceConfig` |

**QA checklist**

- [ ] A run can be won and lost; results show the right time, kills, level, ingredients and villagers rescued, banked once.
- [ ] The joystick works with mouse and touch, ignores a second finger, and does not stick after pause or level-up.
- [ ] Every weapon, passive and evolution matches section 4; evolution cards appear only when earned, and a missing evolution passive is always offered.
- [ ] Only an evolution pick plays the power-up (section 6): time nearly stops, the ring clears space around the witch, the boss is not pushed, arena walls hold, she takes no damage until 0.5 s after time returns, and the joystick works afterwards.
- [ ] The boss warning shows at 4:20, the arena forms at 4:30, walls block without hurting, the camera stays inside the arena, and every boss phase works.
- [ ] Upgrade, Staff and Unstaff follow the staffing rules; unstaffed buildings give no bonus in the next run, including the Cat.
- [ ] A brew makes exactly the chosen doses, spends the right ingredients, never cures more than are waiting, and unlocks buildings at the population thresholds.
- [ ] Progress survives closing and reopening the game; Clear Data resets it.
- [ ] Switching browser tabs pauses the run.
- [ ] The 9:16 column stays centred at several window sizes.
- [ ] The WebGL build loads and plays in desktop Chrome and Firefox.

**Risks**

| Risk | Fallback |
| --- | --- |
| 500 enemies is too heavy for some browsers. | Lower `maxAlive` and the minimum population. |
| Level-scaled HP makes the boss fight drag (about 42,600 HP at level 33). | Lower `hpScalePerLevel` or exclude the boss. |
| Ingredients become a hard bottleneck. | Raise drop chances or lower the dose cost. |
| One weapon dominates. | Adjust its level entries or card weight. |

**Decisions to confirm**

1. Names for the witch, the village and Disease 1.
2. The lowest-spec browser and PC to support, which sets the enemy cap.
3. Whether the boss should scale with the witch's level long term.
4. The art direction once placeholders are replaced.
5. When to bring back the match-3 brew and Diseases 2 and 3.

**Tabled for later**

- Audio.
- The match-3 brew and Diseases 2 and 3.
- Phone-browser and native mobile builds, and the performance pass they need.
