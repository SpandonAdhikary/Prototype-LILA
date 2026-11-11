# Hearthwitch prototype: build plan

Source: *Hearthwitch Prototype GDD (Unity C#)*, Nov 9, 2026. This file records where the build differs from the GDD and the order of work.

## Changes from the GDD

| Area | GDD | This build |
| --- | --- | --- |
| Cauldron | Match-3 brew (section 8) | **One-click brew** (below). The match-3 is deferred. |
| Renderer | 2D URP | Kept the existing Universal (3D) renderer. Unlit sprites render correctly on it, so the switch was not needed. |
| Physics2D gravity | (0, 0) | Set to (0, 0). |
| Scenes | Boot, Menu, Run | `Gameplay` moved to `Assets/Hearthwitch/Scenes/Run.unity` (same asset id); `Boot` and `Menu` added. Each scene holds one controller object. |
| Collision | Colliders + `OverlapCircleNonAlloc` | Distance checks on a 1 u spatial grid, no physics (the GDD's own fallback for WebGL performance). |
| Prefabs and sprites | Prefabs, generated sprite assets | Placeholder shapes generated at runtime (256 px, 256 PPU); enemies and effects built from their data assets. |
| UI | uGUI + TextMeshPro, prefabs | uGUI built from code on a 1080 x 1920 column; Unity's built-in font instead of TextMeshPro (no import step). |
| Sorting layers | Named sorting layers | Fixed sorting orders in `Sorting` (same back-to-front order). |
| Scope | Full GDD | Wednesday scope below. |

## Wednesday scope (due Wed Nov 11, 4pm)

**In (revised Nov 9, about 16.2 h total):** core run loop, WebGL build with a 9:16 page, main menu, pause button and tab-hidden pause, all 6 weapons (Thorn Bolt, Spore Flask, Frostdew Vial, Moonlight Wisps, Dawn Nova, Ember the Cat), both evolutions, rerolls, 8 passives, Shambler, Sporeling and Rotbrute, full wave table with encirclement rings, a simple one-phase boss (chase + spore fan), ingredient and honey drops, village with 5 buildings, one-click brew, game feel (hit flash, damage numbers, shake, sparkles), balance pass.

**Out:** Spitter, Bloater, weapon unlocks and the pre-run weapon pick (all 6 weapons are available from the first run), DebugStartState, audio, performance pass. (Saving was later added on request.)

**Run rules added on request:**
- Weapons only target enemies visible on screen.
- Enemy cap raised from 150 to 500.
- A minimum population tops up with Shamblers: a gentle start (12 alive at 0:00 rising to 30 at 2:00), then an overwhelming ramp to 500 by the boss at 4:00, and 200 during the boss fight (`SpawnTable` fields `minAlive*`, `rampStartSeconds`, `rampEndSeconds`, `fillerEnemy`, `maxFillPerSecond`). The wave table and rings still spawn on top.
- Enemy HP growth is back on at +20% per minute.
- Every run starts with Thorn Bolt only. Ember the Cat joins only once the Cat Shelter is built, at the Shelter's level (never from cards): level 1 pounces on one enemy (15 dmg, 1.6 s); level 2 also slashes enemies up to 2 u behind its target for half damage (18 dmg); level 3 pounces through every enemy in its path, twice (24 dmg, 1.4 s). The Shelter keeps its stat bonuses.
- Dawn Nova is offered 3x as often up to level 5 (`earlyCardWeightMultiplier`, `earlyUntilLevel`): about 48% of early level-ups instead of about 21%.
- New weapon **Bramble Ball**: one spiked ball, always out, bouncing off the screen edges and hitting each enemy at most every 0.5 s. Grows by level: 1.4 / 1.6 / 1.8 / 2.0 / 2.2 u wide, 5 to 7 u/s, 25 / 32 / 40 / 50 / 60 damage. Takes a weapon slot (6 slot weapons now fill the 6 slots).
- New evolution **Thornwake Boulder** (Bramble Ball 5 + Vitality): 2.4 u, 70 damage, and a trail of patches that last 2 s and deal 8 per 0.5 s.
- New evolution **Sunrise Ward** (Dawn Nova 5 + Mending): no pulse or knockback; a 4 u steady aura that burns everything inside for 20 damage every 0.25 s (80 per second).
- 6 weapon slots and 6 passive slots (GDD: 4 and 4); the HUD shows all 12.
- Base fire rate +30% for every weapon: the witch's base Cooldown multiplier is 0.77 (`BalanceConfig.baseCooldown`), still floored at 0.4 with Alacrity.
- Dawn Nova is a persistent aura instead of a 3 s pulse: it ticks every 0.5 s (0.4 s from level 4) for 3 to 6 damage with 0.3 to 0.5 u knockback, radius 2.5 to 3.75 u.
- Spore Flask cooldown 4 s to 2.5 s (2 s at level 5, and for Blightbane Bloom); Frostdew Vial 6 s to 3.5 s.
- Moonlight Wisps are 1.0 u wide (GDD 0.4 u) and gain a wisp per level (1 to 5). Active / rest per level: 5 / 2, 5.5 / 1.5, 6 / 1, 6.5 / 0.75, 7 / 0.5 s. Damage 12 / 12 / 18 / 18 / 24 (GDD 6 / 6 / 9 / 9 / 12).
- Spore Flask is an explosive: flasks per level 1 to 5 (nearest enemy; up/down; + left; + right; pentagon with one point up), landing 2 u from the witch, blast damage 60 / 60 / 80 / 80 / 100, radius 1.6 to 2.0 u, cooldown 2.5 s. No lingering cloud.
- Blightbane Bloom (Spore Flask 5 + Reach): pentagon of 5 blasts at 120 damage, each leaving a 2.2 u cloud that deals 10 per 0.5 s for 5 s.
- Frostdew Vial uses the same escalating throw patterns as Spore Flask (1 to 5 puddles) but lands further out, 3.5 u from the witch (Spore Flask 2 u): radius 1.6 / 1.85 / 2.1 / 2.35 / 2.6 u, slow 40 / 50 / 60 / 70 / 80%, damage 3 / 4 / 5 / 6 / 8 per 0.5 s tick, puddles last 4 s, cooldown 3.5 s.
- New evolution **Rimefrost Vial** (Frostdew 5 + Foraging): as level 5 with 10 damage per tick, and everything inside a puddle when it lands freezes for 3 s (tinted icy blue). Bosses are never frozen; they take slows at half strength.
- Level cap 40 (GDD 20). Levels 20 to 40 cost 10,000 XP in total (`xpFromBreakToCap`), spread as a smooth climb: each level from 20 costs a little more than the last (about 4,990 total XP for level 30, 7,780 for 35, 11,615 for 40). Target: level 30 to 35 when the boss arrives; the results screen and console report the level and XP at boss arrival.
- XP gems no longer merge (that built jackpot gems and sudden level jumps) and no longer fly to the witch on their own. Past the 500-gem cap (`maxGems`), the oldest uncollected gem disappears and its XP is lost. Gems only fly in inside the magnet radius, plus the one-time pull when the boss arena forms.
- One infected villager is rescued per 250 kills (GDD 60), plus 5 on a win: a typical ~5,100-kill victory rescues about 25 (re-tuned in the balance pass after enemy size and spacing changes cut kills per run).
- Enemies 30% smaller than the GDD (Shambler 0.56 u, Sporeling 0.35, Spitter 0.56, Rotbrute 0.98, boss 2.1) and kept at least 0.6 u apart (`enemyMinGap`) so there are lanes through the swarm. The camera shows about 15% more of the meadow (`cameraSize` 6.9, GDD 6); the spawn ring moved out to 8.6 u (relocate at 13.5 u) to stay off-screen.
- Village screen (M6) in the Menu scene: top bar (ingredients, villagers cured, infected waiting), five buildings in a 2-1-2 layout (locked silhouette with "Needs N villagers", grey ruins at level 0, coloured and 10% bigger per level, gold when an upgrade is affordable), a building panel with current and next effect, cost and Build/Upgrade, wandering villager dots (cured) and grey dots by the Cauldron (infected). Main menu Village and results Village buttons lead here; Start Run and Back at the bottom.
- Buildings cost villagers instead of ingredients: each level needs a number of villagers to run it (Cottage 0/25/60, Hut 15/50/110, Apothecary 30/80/150, Library 50/120/200, Shelter 80/160/250; `BuildingLevel.villagers`). Upgrading assigns the difference from free villagers; total population never drops and still unlocks buildings. Ingredients are now only for brewing. Maxing everything takes 770 cured villagers.
- Cauldron (M7, one-click brew) opens from the village: pre-brew rows for herbs, mushrooms and crystals (owned, amount used, -/+ within recipe minimum to double, crystals 0 to 5), live potency, doses and villagers it will cure (warns about wasted doses); Brew is disabled until the recipe is met and someone is waiting. The result screen shows Good or Perfect, doses, villagers cured and population counting up, and any building just unlocked, with Village and Brew again.
- Game feel (M8): damage numbers float up for 0.6 s (at most 60 on screen; `damageNumbers` toggle), gold sparkle bursts on level-ups and victory, plus the existing hit flash, screen shake and green cure flash. Pause "Quit run" returns to the village.
- Save system: progress (ingredients, population, staffing, infected waiting, building levels, stats) is saved as JSON in PlayerPrefs (IndexedDB in WebGL builds) after every banked run, brew and upgrade, and when the game is hidden or closed; it loads on start. The main menu has a Reset progress button with confirmation.
- Evolution help: a level-up card that completes an evolution you half-own (a new passive that evolves an owned weapon, or a weapon below its evolve level whose passive you own) is 3x more likely (`evoPartnerWeightMultiplier`). Once a weapon reaches its evolve level without its passive, that passive is always offered while a passive slot is free, rerolls included.
- Walkable village: the witch walks around the village (joystick or WASD). Walking up to a building shows Upgrade / Staff / Unstaff; the Cauldron shows Brew and the Meadow Gate shows Start Run. Each building level needs a number of villagers: upgrading only checks that many are available (free plus already there) and moves nobody; Staff fills the building from free villagers, Unstaff frees them all. A building gives the buff of the highest level its staff covers, so an unstaffed building gives none (Cat Shelter included). Older saves hand their assigned total to built buildings in order.
- Aimed throws: Frostdew and Rimefrost Vial throw where the witch aims: her movement direction while moving, the nearest enemy while standing still. A single flask lands `throwDistance` ahead when moving (on the nearest enemy when still); 2 to 5 flasks keep their shapes (up/down, cross, pentagon) turned so the first flask faces the aim. Thorn Bolt and Briar Tempest still auto-aim at the nearest enemy.
- Title over the village: the game opens on the village with a see-through title layer (logo, tagline, one Play button); the old main menu and the Reset progress button are gone. Play hands control to the witch. Until the first run, 4 intro popups tell the story and point to the Meadow Gate, and a gold arrow bobs over the gate. The village Menu button returns to the title; coming back from a run skips the title and starts at the gate.
- Spore Missile (replaces Spore Flask; same id, still evolves with Reach): homing missiles lock onto the nearest enemies within range, detonate on contact (or after flying 1.5x the range) and burst into fragments in a full circle that pierce everything for 2.5 u. Levels 1-5: missiles 1/1/2/2/3, range 4/4.75/5.5/6.25/7 u, blast 60/60/80/80/100, fragments 3/3/4/5/6 at 20/20/25/30/35. Evolution Blightbane Barrage: 3 cluster missiles, blast 120, 8 fragments (40 dmg, 3 u) that each explode where they stop (0.9 u, 40 dmg) and leave a 0.9 u toxic puddle dealing 5 every 0.5 s for 2 s.
- 7-minute run: the boss spawns at 7:00 and "Something is approaching" appears at 6:30 (`bossWarningSeconds` 30). Non-basic enemies spawn 50% more often than the original table (interval / 1.5) and arrive earlier for early-mid variety: Sporelings from 0:20 (was 0:45), Spitters from 0:40 (was 1:00), Rotbrutes from 1:15 (was 2:00). 4:00 to 7:00 escalates with bigger Sporeling and Spitter packs, 2 then 3 Rotbrutes per spawn, and a shambler ring every minute (34 to 42). XP from level 20 to 40 is now 8,000 (was 10,000): a playtest reached the boss with about 5,800 XP (level 26 at 30,000), which now lands around level 33.
- Aggressive boss and rectangular arena: the boss charges from phase 1 (every 3 s, 0.7 s wind-up, 1 s dash), fans every 3.5 s, summons and bursts every 6 s from phase 2, rings every 2.5 s in phase 3, and moves at 2.9 (was 2.2). Phase 3 also shortens every timer by its speed multiplier (1.3). The arena is a 7 x 12 rectangle that fits the view, and the camera holds on it; touching a wall deals 10 damage and shoves the witch 0.6 u back in, at most every 0.5 s (`arenaSize`, `arenaWallDamage`, `arenaWallCooldown`, `arenaWallPush`).
- Smaller auras: Dawn Nova radius 1.6 / 1.8 / 1.8 / 1.8 / 2.1 (was 2.5 / 3 / 3 / 3 / 3.75); Sunrise Ward 2.1 (was 4). The top radius matches the outer edge of the Moonlight Wisps (1.6 u orbit + 0.5 u wisp); Reach scales all of them alike.
- Level-scaled enemy HP: above witch level 10, every enemy spawns with +8% HP per level (`hpScalePerLevel`, `hpLevelThreshold`), multiplied on top of the 20% per minute growth. Level 20 = x1.8, level 33 = x2.84. The boss scales too, from its spawn level (15,000 x2.84 = about 42,600 at level 33).
- Economy pass: ingredient drop chances cut to a fifth so a run gives about 1.3x what its rescues cost to cure (~37 villagers per 7-minute run need ~74 herbs and ~37 mushrooms; drops now give roughly 90 herbs, 50 mushrooms and 15 crystals, was about 480 / 240 / 45). Shambler 1.2% / 0.6% / 0.1%, Sporeling 0.6% herbs, Rotbrute 2% / 2% / 5%, Spitter 1.6% / 1.6% / 1%. Honey and boss drops unchanged.
- Shorter run (Nov 11, early game too hard): the boss spawns at 4:30 and the warning appears at 4:20 (`bossWarningSeconds` 10). Non-basic enemies are back to their original start times (Sporelings 0:45, Spitters 1:00, Rotbrutes 2:00) at the original rates +20%; the 4:00+ escalation phases and the 4:30 to 6:30 rings are gone. The minimum population climbs to 500 by 4:30 (`rampEndSeconds` 270, was 240). XP from level 20 to 40 is 9,000, aiming at about level 30 at the boss (4,500 to 5,500 XP lands at 29 to 31). This replaces the 7-minute run below.
- Roomier arena (Nov 11): 14 x 22 u (was 7 x 12) and the walls no longer hurt or shove (`arenaWallDamage` 0, `arenaWallPush` 0); they only block. The camera follows the witch again, clamped so it never shows past the walls, and the boss appears 5 u above her.
- XP curve from playtest data (Nov 11): the boss was reached at level 25 with only 2,923 XP (8,843 kills; most gems are never collected). XP per level is now 5 + 5n below level 20 (was 5 + 8n) and levels 20 to 40 cost 5,300 in total (`xpPerLevel` 5, `xpFromBreakToCap` 5300), so 2,923 XP lands on level 30 (2,400 -> 27, 3,500 -> 32). Early levels come about a third faster (level 10 at 270 XP, was 405).
- Level-up heal (Nov 11): every level gained restores 20% of max HP (`levelUpHealPercent`), so a jump of several levels heals for each one.
- The Unity AI packages (`com.unity.ai.assistant`, `com.unity.ai.inference`) were removed; App UI, which broke the WebGL link step, went with them. `com.unity.pipeline` stays.
- Spitter is back in scope as an XP-rich enemy: 30 HP (2 hits), 10 XP, stops at 4 u and fires a spore every 2.5 s (4 damage; GDD 8). Spawns in packs: 3 every 10 s from 1:00, 5 every 8 s from 2:00 to 4:00, and 3 every 15 s during the boss fight.
- Rotbrute gives 15 XP (GDD 5) and spawns every 15 s from 2:00 (back to the GDD rate).
- Level-up cards show evolution pairs: passive cards say which weapon they evolve, weapon cards which passive they need (gold when the other half is owned).
- Ember the Cat is a familiar: shown in its own HUD badge and not counted against the 6 weapon slots.
- The boss has all three GDD phases plus spore mines, 15,000 HP (GDD 4,000) and chases at 2.2 u/s (GDD 1.4; 2.9 in phase 3). Phase 1 (100-60%): chase and a 90-degree fan of 8 spores every 6 s. Phase 2 (60-25%): adds a charge every 5 s (1 s red warning line, then 8 u/s for 1.5 s, 25 damage) and summons 6 Sporelings every 10 s. Phase 3 (below 25%): 30% faster, a ring of 12 spores every 4 s, and toxic mines dropped along its path (1.2 u, 3 s, 5 per 0.5 s, witch only). Each phase change shakes the screen.
- Boss arrival: a pulsing "Something is approaching..." banner and red screen pulse start 10 s before (3:50, `bossWarningSeconds`). At 4:00 a 7 u circular arena (`arenaRadius`) forms around the witch with a red ring wall: regular enemies are cured (their XP flies to the witch), normal spawning stops, and the witch and boss can't leave it (the charge stops at the wall). The boss's own Sporeling summons are the only other enemies. Phase 2+ also fires a spore burst (16 slow spores in a ring) every 10 s, offset 5 s from the summons. The arena lifts when the boss dies.
- The run ends in victory as soon as the boss dies (after a 1.5 s cure flash); the boss reward goes straight into the haul. The 5:00 "wait for dawn" rule is gone.
- New evolution **Full Moon Halo** (Moonlight Wisps level 5 + Swiftness): 6 wisps, 30 damage, 1.2 u, never rests.
- Once every weapon slot is full, no new-weapon cards are offered (upgrades for owned weapons continue).
- Thorn Bolt has 8 levels: levels 6 to 8 each add about +15% fire rate (cooldown 0.64 s to 0.56, 0.48, 0.42 s before the global boost; 0.32 s effective at level 8). Briar Tempest still unlocks at level 5 (`WeaponDef.evolveAtLevel`), and stays available while levelling further.
- Spore Flask and Frostdew Vial are offered more often on level-up cards: their card weight is ×2.5 (`WeaponDef.cardWeightMultiplier`), which lifts each from about 25% to about 46% of level-ups with the starting kit.
- Thorn Bolt damage raised so early enemies die in one hit: 15 at levels 1 and 2 (Shamblers and Sporelings have 14 HP at 2:00), 22 from level 3. Briar Tempest 30 (GDD 20). Rotbrutes still take two hits.

**Building effects without weapon unlocks** (the unlockable weapons are out, so their levels became stat bonuses):

| Building | Level 1 | Level 2 | Level 3 |
| --- | --- | --- | --- |
| Hearth Cottage | Might +5% | Might +10% | Might +15% |
| Herbalist's Hut | Max HP +15 | Max HP +30, Regen +0.3/s | Max HP +45, Regen +0.6/s, one revive |
| Apothecary | Foraging +10% | Foraging +20% | Foraging +20%, Area +10% |
| Moon Library | Cooldown -3% | Cooldown -5% | Cooldown -8% |
| Cat Shelter | Magnet +20% | Magnet +20%, Foraging +15% | Magnet +30%, Foraging +15%, Move speed +5% |

Costs and population thresholds are unchanged from the GDD.

**Tuning changes (Nov 9, after the M3 playtest):**

| Value | GDD | Now | Why |
| --- | --- | --- | --- |
| Shambler HP | 20 | 10 | Dies to one Thorn Bolt (10 dmg) |
| Sporeling HP | 10 | 10 | Dies to one Thorn Bolt |
| Rotbrute HP | 120 | 20 | Dies to two Thorn Bolts (also two at 15 dmg) |
| Enemy HP growth per minute | +20% | 0% | Keeps the shot counts true all run (contact damage still grows 10%/min) |
| Thorn Bolt cooldown | 1.2 s, 0.96 s at Lv 4 | 0.8 s, 0.64 s at Lv 4 | Faster attack rate |
| Rotbrute spawn (2:00 to 4:00) | 1 every 15 s | 1 every 30 s | Spawned sparingly (4 per run instead of 8) |

Might bonuses (passive and Hearth Cottage) raise bolt damage, so with them a Rotbrute can die in one hit.

## Tools

- **Hearthwitch > Setup Project**: creates data assets (only if missing), scenes, build list, gravity and WebGL settings. Safe to re-run.
- **Hearthwitch > Rebuild Data Assets**: resets every data asset to the GDD values (overwrites tuning).
- **Hearthwitch > Build WebGL**: builds to `Builds/WebGL`.

## One-click brew

The match-3 step is skipped and a Brew button resolves the result at once. You pick the number of doses, so nothing is wasted (Nov 10 change; the GDD's potency recipe is gone).

- **Doses:** one stepper, one dose cures one villager. It starts at the number waiting (or what the ingredients cover) and can't go above either.
- **Cost (Disease 1):** 2 herbs + 1 mushroom per dose (`herbsPerDose`, `mushroomsPerDose` on `DiseaseDef`).
- **Crystals (optional):** each saves 2 herbs, up to 5 per brew (`herbsSavedPerCrystal`, `maxCrystalExtra`). If herbs run short, the fewest crystals needed are added automatically.
- **Quality label:** "Everyone cured!" (Perfect) when the brew cures everyone waiting, otherwise "Potion brewed" (Good).
- **Brew button** is disabled when nobody is waiting or the ingredients don't cover one dose.
- **Screens:** Pre-brew, then Result.
- **Code seam:** the Cauldron asks an `IBrewResolver` for a `BrewResult` from (doses, crystals, waiting). `InstantBrewResolver` implements it now; a match-3 resolver could replace it later.

## Milestones

| Milestone | Build | Done when | Estimate |
| --- | --- | --- | --- |
| M0. Project setup | WebGL target and 9:16 page template, folders, Input System, Boot/Menu/Run scenes, layers and sorting layers, all ScriptableObject classes, `PoolManager`, `GameServices` with in-memory `ProfileData` and `DebugStartState`, Editor builder scripts | Boot loads Menu, Menu loads Run, and a WebGL build runs in Chrome and Firefox | 1.5 h |
| M1. Witch and camera | `VirtualJoystick`, `PlayerController`, `PlayerStats`, `PlayerHealth`, camera follow, background tiler | The witch moves by mouse drag and WASD, the meadow is endless, the HP bar shows | 1 h |
| M2. Enemies | `EnemyManager`, `Enemy` (chase), Shambler, simple spawner, contact damage, defeat | 150 Shamblers chase and spread out, HP 0 ends the run, 60 FPS in the browser | 1.5 h |
| M3. First weapon and XP | `Weapon` base, `ProjectileWeapon`, Thorn Bolt, `DamageInfo`, XP gems and magnet, `XPSystem`, HUD XP bar and timer | Thorn Bolt kills enemies, gems are collected, the level rises | 1.5 h |
| M4. Level-up and builds | `LevelUpManager` and UI, `WeaponInventory`, 8 passives, the other 5 weapons, 2 evolutions, rerolls | Every weapon and passive levels to 5 with the GDD's values, evolutions appear when earned | 3 h |
| M5. Full run | Remaining enemies, full wave table and rings, boss, run end, results screen | A full run can be won and lost, boss phases work, results show the right counts | 3 h |
| M6. Village | Ingredient and honey drops, `MetaProgress`, Village and Pre-run screens, building effects and unlocks | Loot and rescued villagers bank after a run, and buildings change the next run | 2 h |
| M7. Cauldron (one-click brew) | `CauldronController`, `IBrewResolver` and `InstantBrewResolver`, Disease 1 asset, Pre-brew and Result screens, edit-mode tests for the dose formula | A brew spends ingredients, cures the right number of villagers, raises population and unlocks buildings | 0.5 h |
| M8. Polish and tuning | Audio, hit flash, damage numbers, screen shake, pause and tab-hidden handling, balance pass, profiling | The QA checklist (GDD section 15, minus match-3 items) passes in Chrome and Firefox | 2 h |

**Total: about 16 hours of build time, about 3 to 4 days in calendar time with playtests.**

## Loop for every milestone

1. Branch `milestone/mN-name` and write the code and Editor builder scripts.
2. Compile and run edit-mode tests through the Unity CLI.
3. You playtest in the Editor.
4. Commit and tag `mN` once it passes. Do not start the next milestone with the current one broken.
