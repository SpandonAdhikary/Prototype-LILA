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

The Cauldron keeps the GDD's pre-brew screen and economy, but the match-3 step is skipped and a Brew button resolves the result at once.

- **Recipe (Disease 1):** at least 20 herbs and 8 mushrooms. Extras up to twice each, plus up to 5 crystals (unchanged).
- **Potency:** 1 per herb, 2 per mushroom, 4 per crystal (unchanged). The minimum recipe is potency 36.
- **Doses:** `baseDoses + floor((potency - minPotency) / potencyPerDose)`, capped at `maxDoses`.
  - First tuning values: `baseDoses = 10`, `potencyPerDose = 6`, `maxDoses = 15`.
  - Minimum recipe: 10 doses (the GDD's Good potion). Potency 66 or higher: 15 doses (the GDD's Perfect potion).
- **Quality label:** Good below max doses, Perfect at max doses. Spoiled and Weak cannot happen without the match-3.
- **Cure:** cures min(doses, infected waiting). Extra doses are lost, as in the GDD. Population rises and the building unlock check runs.
- **Brew button** is disabled until the recipe is met and at least one infected villager is waiting.
- **Screens:** Pre-brew, then Result. There is no Brew screen.
- **Data:** the new fields live on `DiseaseDef`. The match-3 fields stay in the class, unused, so the board can be added later.
- **Code seam:** `CauldronController` asks an `IBrewResolver` for a `BrewResult`. `InstantBrewResolver` implements it now. A later `Match3BrewResolver` would plug in between Start Brew and Result without changing the village code.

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
