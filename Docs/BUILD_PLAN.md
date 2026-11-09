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

**In:** core run loop, WebGL build with a 9:16 page, main menu, Thorn Bolt and Spore Flask, 8 passives, Shambler, Sporeling and Rotbrute, full wave table with encirclement rings, a simple one-phase boss (chase + spore fan), ingredient and honey drops, village with 5 buildings, one-click brew, game feel (hit flash, damage numbers, shake, sparkles), balance pass.

**Out:** pause button and tab-hidden pause, Frostdew Vial, Moonlight Wisps, Dawn Nova, Ember the Cat, evolutions, rerolls, Spitter, Bloater, boss phases 2 and 3, pre-run weapon pick, DebugStartState, audio, performance pass.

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
