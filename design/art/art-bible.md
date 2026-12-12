# Art Bible: Hearthwitch

> **Status**: Draft
> **Owned By**: art-director
> **Last Updated**: 2026-12-06
> **Art Director Sign-Off (AD-ART-BIBLE)**: [Not yet reviewed]
> **Source**: `Docs/Hearthwitch_GDD.md` (no concept brief exists). **Medium**: pixel art.
> **Tone (user, 2026-12-06)**: dark and brutal. The GDD pillar "Cozy but pressured" is replaced by **"Last light, brutal cure: one witch burns the Blight out of an overwhelming horde, and the people underneath live."** The GDD is not yet updated.

`/art-bible` writes these nine sections in this order and replaces each
section's `[To be designed]` line as that section is approved. A section still
holding its placeholder is incomplete; a later run fills only those.

## 1. Visual Identity Statement

**Rule: One light in the dark.** The witch and everything of hers is the only
light: saturated teal and gold, and it glows. The world is ash and char. The
Blight is pale dead matter (rot, Blight-grown bone, black ichor); her light
reveals it and burns it. The Blight's only light is its attack, in violet.

- Lightness separates the sides: the ground is darkest, the horde is pale and
  nearly colourless, everything of hers is bright and saturated.
- Darkness is for the ground, not for anything that moves. Nothing the player
  must read sits in the dark.

**Principles**

1. **Saturation and light are hers** (Pillar: One thumb).
   - Ground L* 10–24, desaturated. Horde pale, L* 42–58, nearly colourless.
   - She, her pickups and her spells are L* 65 or brighter, and saturated. The
     Blight's violet attack core is the only other light.
   - *Test:* whatever the thumb must react to gives off light. Swarm filler
     never does.
2. **The cure is a burning** (Pillar: Last light, brutal cure). In order: her hit
   flares gold-white and the Blight's bone cracks; black ichor and ash tear out,
   silhouetted against her flame; the villager collapses whole and their colour
   comes back; a gold spark pulses over them and they streak home as light.
   - *Test:* every defeat shows violence done to the Blight and a whole, living
     person afterwards. If a viewer can't tell the person lived, redo it.
3. **The refuge burns brighter** (Pillar: Every run feeds the village). The
   village is a small firelit refuge inside burned ruins. Each rebuild adds
   contained light: windows glowing behind boards, braziers on the palisade,
   chimney fire. Scars stay: patches, bracing, boards.
   - *Test:* show an upgrade with light first and repair second. Never erase a
     scar.

**Character rule: someone is always underneath** (Pillar: Last light, brutal cure)

- Every infected sprite keeps a readable piece of its villager (hat, apron, ears,
  tail) in a dulled version of their true colour.
- The horror is grafted on: Blight-grown bone (spurs, jaw plates, ribcages
  growing outside the body), rot, extra mouths. Never the villager's own body
  torn open.
- The bone is the Blight's growth, not their skeleton, so the cure can burn it
  off and leave the person whole.
- *Test:* when a design is ambiguous, choose the one where the horror can be
  burned away.
- Open point: horde sprite size is set in Section 8. Below 32 px, one horror
  feature per archetype.

## 2. Mood & Atmosphere

**Global rules**

- Mood changes only the environment layer: ground light, ambient tint, ash and
  fog, props, UI framing. Gameplay sprites keep a fixed palette and lightness
  (One thumb).
- Darkness never hides enemies. Dimming applies to the ground only.
- Her light pool goes wherever she goes. It lifts the ground to about L* 30–35
  with a gold cast, still below the horde. At low HP the pool shrinks and gutters
  (UX to confirm).
- A run is one night: cold dusk, then full night, then the dead hour at the boss,
  then dawn on victory or a single ember on defeat.
- Violet appears only where the Blight attacks or warns.

**Title screen (over the village)**

- Target: the last fire against the dark. Dread and defiance in one image.
- Light: deep night, indigo-black ambient. One warm point (the Cauldron) plus lit
  windows. Extreme contrast around those points.
- Descriptors: besieged, smouldering, silent, ominous, defiant.
- Energy: 1/5.
- Carries the mood: the Cauldron's fire inside the palisade; burned ruins, some
  smouldering, dim and casting no light pool; pale shapes barely visible among
  the dead trees beyond. Lit windows match the real rebuild count, if feasible.

**Village between runs (including brewing)**

- Target: a refuge holding out. Relief with an edge of grim resolve.
- Light: smoky amber dusk. Many contained gold fire pools in a cold ash ambient.
  Medium contrast, so walking around stays easy.
- Descriptors: firelit, scarred, guarded, smoky, hard-won.
- Energy: 2/5, rising to 4/5 while brewing.
- Carries the mood: braziers on the palisade, boarded windows glowing, patched
  walls. Infected villagers wait by the Cauldron, pale and hunched. Cured
  villagers work, scarred but in colour.
- Brewing: the Cauldron roars gold-white and the waiting villager convulses as
  the Blight burns out. Black ichor and ash rise with the steam, then the
  villager stands, scarred, in their own colours. The most violent and the
  brightest moment in the village.
- Construction (approved 2026-12-12): built the way farming RPGs build a town,
  never their assets or look. Front-facing buildings with big shingle, thatch
  or moss roofs; a 1 px dark outline on every baked sprite; a 16 px tile ground
  (dead-olive grass with tufts, worn dirt, flagstone paths gate → cobbled
  Cauldron square → every door); a fenced herb garden; dense makeshift props;
  three rows of dark firs and dead oaks outside the stakes. Dusk and grim stay.
  Locked buildings are roofless charred walls, black rafters, a standing stone
  chimney and orange coals (never white). No spore fog inside the stakes.
- Day zero, before the first run (approved 2026-12-12): population 0, so no
  villagers and no infected. All five buildings are ruins. Three lights only:
  the Cauldron, the two gate braziers, her lantern; lantern posts cold. Half
  the flagstones gone, the garden dead behind a fallen fence, no tents or
  stores. One pale thing in the dark: new planks and stakes by the Hearth
  Cottage ruin, the first building she can raise.
- Brewing in the world (approved 2026-12-12; Unity's brew is one click, one
  dose per waiting villager, all at once): she throws in herb, mushroom and a
  teal crystal; the pot rattles and boils over; it roars a jagged gold-white
  column of fire and steam (light kept inside the square, the dark holds);
  tendrils of her fire arc to each villager in turn; each convulses, flashing
  her gold-white over Blight violet (never pink), black ichor ripped up into
  the column with ash and violet embers that burn to gold; then a collapse to
  the knees inside a gold ring as their colours return, and they stand. No
  wanderers cross the brew.
- Rebuild stages (approved 2026-12-12; Unity: three levels, footprint
  2 + 0.25 u per level). Locked: ruin with the chimney standing and live coals.
  Level 1: desaturated about 50% and dimmed (lit panes stay gold), half the
  old charred boards still up, a burnt roof hole with bare rafters and a
  lashed tarp, one window boarded and dark, chimney cold with thin smoke.
  Level 2: about 20% desaturated, roof whole with a newer slate patch, lit
  dormer, both windows lit, door lantern, chimney burning, a pale brace.
  Level 3: full colour, porch on new posts with two lanterns, herb wreath,
  braces both sides. Scorch and pale patches never go.
- Staffed vs idle (Unity "working" / "idle, no buff"): idle is the same
  building gone dark: black panes, cold chimney, no lantern, no light pool.
- Villagers up close (approved 2026-12-12): drawn at shambler height (about
  40 px against her 60), never smaller. Each is the person under one horde
  type and wears its villager piece: straw hat (Shambler A, farmer, hoes),
  bonnet and apron (Shambler B, cook, sweeps), belt, boots and beard
  (Rotbrute, smith, splits wood), eared fur hood (Sporeling, child, carries
  kindling). Infected: hunched, arms hanging, colours at 20% saturation or
  less, hollow black eyes, violet Blight patches, ichor at the mouth, no
  spurs, jaws or sacs; still, with a convulsion and faint violet pulse every
  few seconds. Cured: upright, own colours, a cheek scar and a bandage, a
  working loop with a hit beat (dirt puff, wood chips). The villager piece is
  the same object on both sides. The run's cure (approved 2026-12-12) uses
  the same people kneeling (about 24 px): Shambler A gives the farmer, Shambler B the cook,
  breathing for 1.7 s before the gold streak home. The village scenes use
  them too (approved 2026-12-12): cured walk the paths on an 8-frame cycle
  and stand when they pause, infected wait hunched at the Cauldron, and the
  brew drops each to their knees for about 1.4 s before they stand.
- Ruin fires follow the "loose fire" rule in Section 4 (matches the FTUE build's
  burning rubble).

**Run early (0:00–2:00)**

- Target: cold resolve. Night is coming and she walks into it.
- Light: cold slate dusk, the last grey light. Medium contrast. Her pool is
  already the warmest thing on screen.
- Descriptors: cold, watchful, desolate, still, uneasy.
- Energy: 2/5, rising to 3.
- Carries the mood: an open dark field of dead briars and ash. Sparse pale shapes
  step out of the dark, each readable as a person gone wrong.

**Run late swarm (2:00–4:20)**

- Target: besieged but unbroken. One light against a flood.
- Light: full night. The ambient drops so her pool dominates; ash drifts; high
  contrast. Ground outside the pool darkens; anything that moves keeps its
  lightness.
- Descriptors: suffocating, relentless, brutal, frantic, defiant.
- Energy: 4/5, peaking at 5.
- Carries the mood: a pale tide closing on her light. Cures flash gold-white
  through it like sparks off a forge. Ash marks build up on the ground, up to a
  capped number.

**Boss warning (4:20)**

- Target: dread. The thing behind the horde is coming.
- Light: the ambient collapses toward black; violet light bleeds in from the
  Stag's direction.
- Descriptors: ominous, choking, hushed, foreboding.
- Energy: dips to 3, then surges to 5.
- Carries the mood: splintered bone and rot creep in from the screen edges (the
  only UI drawn in Blight shapes) and a violet warning banner appears. If design
  confirms where the arena forms, a violet ring traces its footprint.

**Boss arena fight**

- Target: a duel between two lights. Terrifying but fair.
- Light: the dead hour, the darkest state. The only lights are her teal-and-gold
  pool and the Stag's violet antler fire. Highest contrast of any state.
- Descriptors: enclosed, monstrous, ritual, desperate, spotlit.
- Energy: 5/5.
- Carries the mood: a ring of giant Blight ribs and rot. The antlers burn
  brighter each phase. As the Stag is cured its violet dims and her gold spreads
  across the arena floor.

**Level-up pause overlay**

- Target: a stolen breath. Grim relief and a deliberate choice.
- Light: the world freezes and dims to a cool near-black. She stays lit. The
  cards glow like embers.
- Descriptors: suspended, hushed, ember-lit, focused.
- Energy: 1/5.
- Carries the mood: scorched-parchment cards in iron frames with gold edges. Rare
  and evolution cards are white-hot with a teal-gold flicker. Proposed: keep the
  witch and nearby threats undimmed so resuming isn't blind (UX to confirm).

**Victory results**

- Target: a hard-won dawn. Exhausted triumph, not giddy joy.
- Light: low dawn gold breaking over an ash-grey field. The warmest state, medium
  contrast.
- Descriptors: hard-won, solemn, radiant, ashen, triumphant.
- Energy: 3–4/5.
- Carries the mood: dawn light sweeping across the ash. The cured Stag and
  villagers rise and walk toward the refuge. The haul is carried home, and the
  building it pays for lights a window.

**Defeat results (losses still pay)**

- Target: grim and heavy, but unbroken. "The ember survived."
- Light: her light gutters down to one dying ember in black, then cut to the
  refuge: cold blue ambient and one fire. The haul is at full saturation and is
  the brightest thing on screen.
- Descriptors: grim, heavy, smouldering, defiant, resolute.
- Energy: 2/5.
- Carries the mood: the ember that doesn't go out, the haul glowing by the fire,
  the gold progress bar still filling.
- Allowed: the horde looming over her, Blight bone including skull-like growths,
  ash.
- Banned: villager corpses (they live), red blood, the witch's body harmed or
  gored.

**Distinctness check**

| State | Main light | Ambient | Contrast | Saturation | Energy |
|---|---|---|---|---|---|
| Title | Cauldron fire | indigo-black night | extreme, single point | near-monochrome + gold | 1 |
| Village | many contained fires | smoky amber dusk | medium | warm, rises with rebuilds | 2 (4 brewing) |
| Run early | her pool | cold slate dusk | medium | low environment | 2→3 |
| Run late | her pool, dominant | night, ash haze | high | environment near-mono; spells and violet pop | 4–5 |
| Boss warning | violet bleed | collapsing to black | rising | violet pulses | 3→5 |
| Boss arena | her pool vs Stag violet | dead-hour black | highest | two lights | 5 |
| Level-up | ember-lit cards | cool near-black dim | high on UI | world muted | 1 |
| Victory | low dawn gold | ash grey warming | medium | warmest | 3–4 |
| Defeat | dying ember, then refuge fire | black, then cold blue | extreme, then low | near-mono; haul full | 2 |

## 3. Shape Language

**Core split: order vs rot**

- **Hers is ordered:** upright, symmetrical, clean edges. Points are combed, line
  up with the direction of motion, and glow. Feels: defiant, precise, unbroken
  (Pillar: Last light, brutal cure).
- **The Blight is chaos:** hunched, lopsided, swollen. Splintered bone breaks the
  silhouette at random angles, edges are ragged, nothing glows. Feels: wrong,
  violated, overwhelming.
- **Sharpness rule** (holds in black silhouette and in greyscale):

  | Shape | Meaning |
  |---|---|
  | Sharp and moving | hers (bolts, thorns) |
  | Round and moving | Blight attack (pustule spores, bud mines) |
  | Sharp and attached to a body | Blight bone |

- **Silhouette test:** fill everything black. Ordered means hers; broken means
  Blight. If the silhouette doesn't say which side, redesign.
- **Someone underneath:** the villager's piece stays clean and intact; bone and
  rot are grafted over it.

**Character silhouettes** (Pillar: One thumb)

- Every sprite reads at the smallest horde size and at 50% zoom. One trait per
  archetype; at horde scale that trait is also its one horror feature.
- Assumes front-facing 3/4 sprites on a top-down plane (Section 5 confirms).
- **Witch:** the only upright, symmetrical, intact silhouette, with a tall pointed
  hat. Also teal and gold, her light pool, the brightest pixels on screen, and
  drawn above every enemy. Target: found in under 0.5 s in a 500-body
  screenshot. Feels: a lone lantern in a flood.
- **Ember:** small round body, curled tail, ears. Proposed: coal-black fur with
  glowing Ember Orange eyes, stripes and tail tip, so Ember reads as a living
  coal and the glow carries readability.
- **Shambler:** hunched forward, one arm dragging, bone spurs along the spine.
  Villager piece: hat or apron.
- **Sporeling:** small, low, scuttling, with a cap of bone plates. Packs read as
  one cluster. Villager piece: ears or tail.
- **Rotbrute:** a bloated mass with its ribcage grown outside the body. Its trait
  is breadth. Villager piece: belt or boots.
- **Spitter:** long neck, split jaw, a swelling throat sac that lights violet when
  it stops. The warning lives in the trait.
- **Blightbloom Stag:** a bone wraith built to ram. Heavy, hunched old bone
  with thick legs; a wide crown of antlers with burning tines; an open ribcage
  with Blight fire inside; rotting flesh hanging in strips. More bone and more
  violet each phase. Lowering its head is the charge wind-up (Section 5).

**Her spiky weapons must not read as Blight**

- **Thorn Bolt:** straight, symmetrical, tapering to a clean point, gold-white
  trail.
- **Bramble Ball:** perfectly even radial spikes, a charred core rim-lit in gold,
  burning tips, a smooth roll.
- **Blight bone:** splintered, uneven, at random angles, matte. Never even radial
  symmetry, never a projectile.
- Feels: her thorns are a weapon made with order; the Blight's bone is a body
  breaking wrong.

**Environment geometry**

- **Briar Meadow** (Pillar: One thumb): flat, open and dark. Dead briars as low
  flat clumps, charred stumps, Blight bone fragments as flat decals, all below
  L* 28. No straight lines (straight lines belong to gameplay: Thorn Bolt, charge
  lanes). No tall objects that block the view. Feels: open ground the dark is
  closing over.
- **Village** (Pillar: Every run feeds the village): a radial refuge around the
  Cauldron, inside a palisade of upright sharpened stakes (her ordered language).
  Ruins are jagged, collapsed, charred, some smouldering. Rebuilt buildings are
  braced, patched, boarded and upright; repairs are visibly a different material.
  Dead trees stand as black silhouettes beyond the palisade. The Meadow Gate is
  the one fortified opening. Feels: a small place being held.
- **Boss arena** (Pillar: Last light, brutal cure): a closed ring of giant Blight
  ribs and rot, so the fight happens inside the beast. The only closed space in a
  run. Feels: trapped, a duel.

**UI shape grammar**

- **Combat HUD:** flat, minimal, solid bars on opaque backings, pinned to the
  screen edges.
- **Menus and meta screens:** "refuge-craft": forged iron frames, scorched
  parchment, wax seals, candle glow.
- **Shared:** her ordered language. Symmetrical, clean, chamfered corners that
  look forged. Points appear only on arrows. Rare and evolution get a 4-point
  white-hot star.
- **Warnings** are the only UI drawn in Blight shapes: splintered bone and rot
  creeping in from the edges, round violet pustules as off-screen threat markers.

**Hero vs supporting shapes**

- **Heroes** (witch, Ember, Stag, Cauldron, pickups, Blight attacks): unique
  silhouettes, strongest edge contrast, most detail. Anything of hers glows.
- **Supporting** (horde, ground props, ruins, dead trees): a few repeated shapes.
  Horde detail is limited to the villager piece plus one horror feature, with a
  shared black outline, so the horde reads as one pale tide and the heroes pop.
- **Size ladder:** Stag > Rotbrute > Witch (hat tip) ≥ Shambler ≈ Spitter >
  Ember ≈ Sporeling > pickups.

## 4. Color System

L* is perceived lightness (0 = black, 100 = white). Check it with a greyscale
screenshot.

**Primary palette**

| Name | Hex | L* | Meaning |
|---|---|---|---|
| Ashfield | #262B2E | ~17 | Ground, char, the dark world. Ground stays at L* 10–24. |
| Rot Pallor | #7E8070 | ~53 | Infected flesh; the horde's base colour. |
| Ichor Black | #110D12 | ~4 | Black ichor, enemy outlines. |
| Blight Violet | #82009C body / #D45CFF core | 32 / 61 | Blight attacks and warnings only, always both tones. No attack ships without its core. |
| Witch Teal | #22B8A8 | ~68 | Her magic and her life: cloak, HP. |
| Hearth Gold | #FFC857 | ~84 | Her fire and home: lantern, light pool, XP, cure burn, refuge light. |
| Flame White | #FFF2D6 | ~96 | White-hot cores, the cure flare, light text. |

**Support colours**

| Name | Hex | L* | Use |
|---|---|---|---|
| Blight Bone | #A89F86 | ~66 | Horde accent, at most 15% of a sprite |
| Smoulder | #7A3A22 | ~32 | Loose fire, environment only, casts no light pool |
| Cold Ash | #2E3644 | ~22 | Night and village ambient |

**Her light comes in two families**

| Family | Colour | Hex | L* | Used on |
|---|---|---|---|---|
| Teal (her magic) | Witch Teal | #22B8A8 | 68 | cloak, HP |
| Lime (her spores) | Spore Lime | #A8E83A | 85 | Spore Missile family (was Spore Teal #5FE0C0 until 2026-12-09) |
| | Ice Cyan | #8FD8E8 | — | Frostdew vial, rims, snowflakes, frozen crystals |
| | Frost Blue | #0B2441 → #A6D6FF, sheet at 30–40% | — | Frostdew ice sheet only (decided 2026-12-09); hue ~210, kept well short of Blight violet |
| | Moon White | #E6F4F2 | 95 | Wisps, with a teal edge |
| | Pale teal | — | — | Glowcap |
| Gold (her fire) | Hearth Gold | #FFC857 | 84 | lantern, light pool, XP, home light |
| | Thorn Gold | #FFE08A | 90 | Thorn Bolt |
| | Ember Orange | #F28C28 | 68 | Ember's markings |
| | Honey Amber | #F0A030 | — | honey |
| | Charred wood + gold tips | — | — | Bramble Ball |

- She is the only sprite that wears both families at once: teal cloak plus gold
  lantern and hat band. Each spell uses one family, never both.
- Her teal is mid-lightness (68) with dark shading. Her cool spells are lighter
  (82–95) or translucent on the ground: Wisps are orbiting moon-white orbs with a
  teal edge; Frostdew is jagged pale ice on the ground layer and never reaches
  sprite lightness.
- Gold XP gems are small faceted diamonds that sit still, bob and glint with a
  star. Her gold is one lantern point plus a hat band, at screen centre.
- Dawn Nova is a gold ring with a fill of 20% or less, so gems inside it stay
  readable.
- Evolved powers are the one exception to "one family per spell" (decided
  2026-12-08). An evolution keeps its base shape and colour and gains a white-hot
  core with a teal edge on one side and a gold edge on the other, like the
  evolution cards: white-hot means evolved. White-hot goes on cores, rims and tips
  only. Fills stay faint (ground fills at 20% or less). Frozen enemies (Rimefrost)
  sit in a see-through jagged crystal with shards jutting out. Reference: the "Powers and evolutions" board.
- Lime green (`#1F3308` → `#DBFF8A`) belongs to the Spore Missile family only
  (decided 2026-12-09): missile, trail, gas burst, fragments and spore clouds
  are all one lime, base and evolved alike; the evolved form adds only a
  white-hot core and flash. Missiles are pointed (pointed reads as dangerous).
  Bursts are gas, never rings and never sparks. Spore clouds are tiny and
  see-through, hovering over their own shadow, never a flat floor disc. Lime is
  never used for the cure, the Blight or the UI.
- Thornwake Boulder leaves rows of sharp wooden stakes (decided 2026-12-11): two
  or three per row across its path, leaning back like caltrops, dark wood with a
  gold point and a white-hot tip glinting teal or gold; they punch up, then crumble
  into splinters after about 1.6 s. No scorched patches or sprigs.
- Thornwake stakes stay readable on dark ground (decided 2026-12-11): pale lit
  bark (#9A6A3A) on one side and a gold rim light down that edge, ink on the
  shadow edge. The ball's own thorns are solid Thorn Gold (picked over dark wood,
  bone and ember), short and thick: about half the old length, about 1.6x wider at the base
  (the hit size is unchanged).
- Frostdew is jagged ice (decided 2026-12-09): the vial is an icicle shard that
  spins on its arc and shatters into ice shards and tiny pixel snowflakes, never
  sparks or dots. The puddle is a thin, see-through slab of Frost Blue ice sized to its real
  radius: a saw-tooth edge all the way round (no smooth stretches) with a solid
  pale rim and white frost rime, and a longer spike here and there; it is cold
  and glossy (paler at the back, slow sliding glare streaks, low mist) so it reads
  as slippery, snow keeps falling on it, and enemies leave pale skid marks, a dark side face along its front
  edge, a sheen band and faint cracks (cracks stay quiet, never bright lines).
  Evolved, clusters of short ice crystals stand up at the edge, and frozen
  enemies sit in a crystal with slender crystals growing out of it that bursts
  into shards and snowflakes on thaw. Jagged reads as dangerous; round ice reads as soft.

**Dark-on-dark mud: the main risk and the rules that prevent it**

A dark horde, dark threats, black ichor, dark UI and dark ground can collapse
into one low-lightness mud, worse on a small portrait column, at 500 sprites, and
on dim laptop screens or browser gamma.

1. Fixed lightness ladder:

   | Element | L* |
   |---|---|
   | Ground | 10–24 |
   | Environment props | 28 max |
   | Ground inside her light pool | 35 max |
   | Horde | 42–58 (bone up to 66) |
   | Hers | 65–96, saturated |
   | Blight attack | body 32, core 61 |

2. No gameplay sprite is mostly darker than L* 40. Dark bodies (Bramble Ball,
   Ember, the attack body) always carry a glowing rim or core.
3. Saturation is hers. The horde and the environment stay at 15–20% saturation
   or less.
4. Black ichor appears only silhouetted against her flame, or as capped, fading
   decals on the ground layer.
5. Fog, ash haze and night dimming draw beneath sprites, never over them.
6. Test every screen in greyscale and at 50% screen brightness.

**Semantic colour usage**

| Meaning | Colour and form | Never |
|---|---|---|
| Blight attack / danger | Two-tone violet. Lumpy pulsing pustules, bud mines, a charge lane with chevrons. | On anything of hers, on pickups, or in UI other than warnings |
| Horde body | Rot Pallor + Blight Bone, Ichor Black outline, matte, never glows | Saturation above 20% |
| Villager piece (infected) | The villager's true colour at 20% saturation or less | — |
| Her | Witch Teal + Hearth Gold + light pool | — |
| Her spells | One family each, Flame White core, glowing | Violet; dark outlines without a glowing rim |
| Reward / XP | Hearth Gold faceted diamond; tier shown by size and facet count | Tiers coded by hue |
| Resources | Moonpetal (moon-white), Glowcap (pale teal), Starshard (white-hot), honey (amber); unique silhouette plus a shared glint | — |
| Healing | Honey pickup; her pool swells; gold sparks | Red |
| Her damage | White flash; her light pool gutters | Red anywhere |
| Cure | Gold-white flare, ichor and ash torn out, collapse with colour returning to full, gold spark, streak home within about 0.8 s. Ash decal lasts 2 s or less. | Red blood, a villager left lying, a villager's body torn apart |
| Rare / evolution | White-hot core, teal-gold flicker, 4-point star. The only thing that animates between her two colours. | — |
| Village progress | Contained gold light plus a saturation step on that building. Scars stay. | Erasing scars |
| Fire | Contained fire (hearth, brazier, window) is gold and casts a light pool: home. Loose fire (ruins) is dim Smoulder with smoke and no light pool: the siege. | — |

**Colour temperature by area**

- **Briar Meadow:** cold slate dusk to night, environment layer only. Ground
  outside the pool falls from about L* 24 to 14, never below 10. Her pool is the
  only warm light.
- **Village:** cold ash ambient with warm contained fire pools; the warm-against-
  cold contrast is the refuge holding against the siege. Each rebuild adds a
  warm pool. Title screen variant: indigo-black ambient.
- **Boss arena:** the darkest area, ground L* 10–16 with violet bleeding from the
  Stag. Her pool is the only warm light; her gold spreads across the floor as
  the Stag is cured.

**UI palette**

| Name | Hex | Use |
|---|---|---|
| Iron Char | #1A1A1E | Opaque bar backings and frames, always with a 1 px Flame White or gold border |
| Scorched Parchment | #D9C9A3 | Cards and menus |
| Ink | #1A1416 | Text on parchment |
| Flame White | #FFF2D6 | Text on dark (above 15:1 contrast) |
| Hearth Gold | #FFC857 | Main button, XP bar, currency |
| Witch Teal | #22B8A8 | HP bar |
| Blight Violet | two-tone | Warnings and boss bar only |
| White-hot | — | Rare cards only |

Where the UI breaks from the world:

- Red is gone from the game entirely. HP is teal: her light.
- Parchment is the only large light surface in the game, so cards stand out.
- Ashfield and Rot Pallor are never used as UI fills.
- Every dark panel gets a light border (the anti-mud rule applies to UI).
- Proposed boss bar (UX to confirm): violet, burned away by gold from the left as
  the Stag is cured.

**Colourblind safety: pairs that can fail, and their backups**

1. **Violet threats vs Witch Teal, Wisps and Frostdew** (red-green
   colourblindness pushes all toward blue). Backups: two-tone dark body with a
   bright core vs her even glow; lumpy pustules vs crisp shapes; spores fly at
   her, wisps orbit her, she is always at screen centre; a sound cue for the
   Spitter wind-up (request from audio).
2. **Boss mines vs Frostdew puddles** (both on the ground). Mines are
   raised, opaque, with a countdown pulse that speeds up. Puddles are flat,
   translucent slabs of ice with a saw-tooth edge and never pulse.
3. **The gold family: XP gems vs Thorn Bolt vs Ember's markings vs ruin
   smoulder** (red-green colourblindness merges orange and yellow). Gems are
   faceted, still and bobbing; Thorn Bolt is a moving needle; Ember has a cat
   silhouette; Smoulder stays on the environment layer below L* 35 and casts no
   light.
4. **Violet threats vs gold gems** (tritanopia, rare). Faceted, still, glinting
   gems vs round, moving, pulsing pustules.
5. **Pale horde and bone vs moon-white Wisps** (lightness risk on dim screens).
   Wisps glow, have a halo and orbit; the horde is matte with black outlines.

**Placeholder changes** (from GDD section 10)

| Element | Target |
|---|---|
| Shambler, Sporeling, Rotbrute, Spitter | Rot Pallor + Blight Bone + Ichor Black outline (Spitter's sac turns violet while charging) |
| Blightbloom Stag | Old bone `#3D372C → #B3A888`, dark-mauve rot `#170E15 → #634259` (never red), dark horn hooves, Blight violet `#3A0A48 → #F0B8FF` for fire, eyes and ribs; drop the red outline |
| Enemy spore shot, boss mine, charge line | Two-tone violet |
| Arena wall | Ring of Blight ribs; violet inner edge only if touching it hurts |
| Witch (#8E5BD9) | Witch Teal + Hearth Gold + light pool |
| Ground and village dirt | Ashfield; trodden dark earth |
| Thorn Bolt, Spore Missile, Wisp, Bramble Ball, Dawn Nova | Thorn Gold, Spore Lime, Moon White, charred wood with gold tips, gold ring |
| Ember | Coal-black with Ember Orange markings (proposed) |

**Open questions for the technical artist** (answered in Section 8)

1. 2D lighting at 500 sprites in WebGL: can her pool and the village fire pools be
   additive light on the ground layer only, with sprites unlit so palettes stay
   fixed? What does rim-lighting enemies inside her pool cost?
2. Cure effect budget at peak rates (dozens per second): pooled sprite-sheet
   effects or a particle system? Cap and fade time for ichor and ash decals?
3. Dark-tone fidelity in WebGL: banding, crushed blacks below L* 10, texture
   compression on dark gradients. Can the cured-colour swap and the rare
   teal/gold flicker run as a runtime palette-swap shader?

**Flags for other owners**

- Narrative: how defeat is framed (the ember survives; she is never shown harmed).
- UX: light pool size as an HP display, the burn-away boss bar, the undimmed
  radius on the level-up screen.
- Game design: does touching the arena wall hurt? Does a ~0.8 s cure animation
  work at peak cure rates?
- Audio: cues for the Spitter wind-up and mine countdown, as colourblind backup.

## 5. Character Design Direction

**The witch (player)**

- Archetype: the lone lantern-bearer. Teal cloak, tall pointed hat with a gold
  band, and a gold lantern that is the source of her light pool. Upright,
  symmetrical, intact: the only whole silhouette on the field (Pillar: Last
  light, brutal cure).
- A determined, weathered herbalist. Not cute, not glamorous. Her face is 2–3
  pixels (lantern-lit eyes); identity lives in hat + lantern + cloak.
- View: front-facing 3/4 on a top-down plane, left/right mirrored.
- Motion: smooth, even timing (order). Idle: lantern sways, cloak hem moves.
  Hit: white flash and her pool gutters. Defeat shows her light guttering to an
  ember, never her body harmed.
- *Test:* if a frame of her could be mistaken for an enemy in black silhouette,
  redraw it.

**Telling sides apart at a glance** (Pillar: One thumb)

| Group | Palette | Outline | Light | Motion |
|---|---|---|---|---|
| Hers (witch, Ember, spells) | saturated teal / gold | none or light | glows | smooth, even timing |
| Horde | Rot Pallor + Blight Bone | Ichor Black | none | lurching, uneven timing |
| Boss | pallor + bone + violet fire | Ichor Black | violet only | heavy, telegraphed |
| Infected villagers (village) | horde palette, villager colour at ≤20% saturation, Blight patches, no attack features | Ichor Black | none | hunched, still, occasional convulsion |
| Cured villagers | true colours, bandages and scars | none | lit by nearby fires | upright, working loops |

- Infected villagers waiting in the village carry no spurs, jaws or sacs: they
  read as patients, not threats.

**Pose and expression**

- Exaggerated poses that read at thumbnail size.
- Horde: forward lean, dragged limbs, at most 4 walk frames with one hitch frame
  (a stutter that makes the motion feel wrong).
- Hers: clean arcs, symmetrical timing.
- Cure collapse: one shared effect for every enemy type (flare, ichor and ash
  burst, a kneeling villager silhouette tinted to that villager's colour, streak
  home). A new enemy type never needs new cure frames.
- Horror limits: hollow dark eyes without pupils, extra mouths as dark slits, no
  teeth detail below 24 px. No organs, no blood, no human gore.

**Detail budget by on-screen size (LOD)**

The run camera shows 13.8 u of height (orthographic size 6.9, `BalanceConfig`).
At a proposed 32 art pixels per unit (Section 8 confirms):

| Sprite | Size (u) | Art size | Detail allowed |
|---|---|---|---|
| Sporeling | 0.35 | ~11 px | silhouette, bone cap, villager piece (ears or tail) |
| Shambler, Spitter | 0.56 | ~18 px | + one horror feature |
| Ember | 0.5 | ~16 px | glowing eyes, tail tip |
| Witch | 0.8 | ~26 px | hat band, lantern, cloak fold, eyes |
| Rotbrute | 0.98 | ~31 px | ribcage outside the body, belt or boots |
| Blightbloom Stag | 2.1 | ~67 px | full detail; growth increases each phase |

**Blightbloom Stag (approved 2026-12-11; mock on the "Effects, part 2" board)**

- Body: a stag skeleton in old, dirty bone, hunched, with heavy bones (legs,
  hooves and neck 1.45× a plain skeleton). A heavy brow, hollow sockets lit
  violet, a hanging jaw of jagged teeth, tall spine spurs.
- Flesh: dark-mauve rot hangs off the back, neck and thighs in long torn strips
  and drips ichor. Never red.
- Antlers: a wide crown, four jagged tines a side, every tip burning violet.
- Fire: violet flame on every tine, flames licking up from the back between
  the spurs, Blight fire breathing inside the open ribs. A hit flares the ribs;
  no pale whole-body flash.
- Faces eight ways, so a charge can come straight at the camera; the eyes draw
  over the crown so the face reads head-on.
- Motion at Unity speed: a loping run with the head half down while it chases
  (2.9 u/s); never a walk.
- Charge wind-up (0.7 s): braced wide, head down, the crown pitched fully
  forward like a battering ram. It tosses its skull, paws the dirt, snorts
  violet breath and trembles, and its fire flares, while the violet lane fills
  on the ground with chevrons running toward her.
- Charge (1 s, 8 u/s on average): a violet shockwave and a heavy screen jolt at
  launch, fastest off the mark, a flexing gallop. It rams like a bull: head
  ducked, then a violent hook up and to one side every stride, alternating
  sides. Violet afterimages, dust, and a skid at the end that throws dirt ahead.
- Spores (approved 2026-12-12): pointed violet barbs, never round. A dart
  along its flight: dark ichor rim, violet body, hot violet core, white-violet
  point, a violet vapour trail and a glow; a spent barb bursts into vapour.
  Before every volley the Stag inhales for 0.4 s (its fire flares), then the
  barbs erupt from its body with a puff of violet vapour and a violet ground
  flash. Fan: 8 over 90° at her. Phase 3: rings of 12, plus the slow ring of 16.
- Summons (approved 2026-12-12): each Sporeling comes from a thorn bud. For
  0.8 s violet cracks spread and a dark knot swells with four hooked violet
  thorns, then it splits (violet vapour, ichor shards, small shake) and leaves
  a husk of four pointed petals that fades over 1.6 s.
- Sporeling (redrawn 2026-12-12): not a small stag. A crawling lump of dark
  mauve rotting flesh (`#170E15 → #634259`) with tumours, two jagged bone
  splinters, and five violet boils glowing through the skin. The boils throb
  like a fuse, faster and hotter as it nears her; on death it bursts (violet
  flash, spore vapour, flesh chunks). Unity has no explosion yet: the look
  promises one.
- Toxic mines, phase 3 (approved 2026-12-12): a spore pod, not a puddle. A
  pointed rot-flesh seed with three bone barbs and violet slits that blink
  like a fuse as it swells for 0.45 s, then explodes (white-violet flash,
  light spikes, violet shockwave, shards, vapour, hard shake). It leaves a
  toxic pool: violet, hotter centre, a hard glowing edge exactly at the
  damage radius, splash spikes thrown outward; fades over its last 0.5 s.
  Unity damages at spawn: the fuse means damage should start at the blast.
- Phase breaks (approved 2026-12-12): at 60% and 25% HP, a 1 s break that is
  look only (it keeps moving and attacking). 0.4 s flare and shudder, then a
  burst: solid violet shockwave ring, hard shake, flesh and bone thrown, jagged
  violet ground cracks fading over 2.4 s. It stays hotter after: phase 2,
  glowing cracks through its bones and higher fire; phase 3, a bigger burst,
  violet drips bleeding from its ribs, vapour streaming off its back.
- Warning and rib arena (approved 2026-12-12): replaces Unity's red tint, red
  text, red walls and green cure flash. Warning (10 s from 4:20): a heartbeat
  that shakes harder each beat, a dark violet pulse closing in from the
  screen edges, jagged Blight veins cracking down toward her from where it
  comes, "SOMETHING IS APPROACHING" in pale violet (final type in the UI
  pass). At 4:30 it erupts 5 u above her in violet, flesh and bone; a wave of
  curved bone ribs bursts up from that point both ways round a full
  14 × 22 u arena (larger than the 7.8 × 13.8 u screen, which follows her),
  leaning inward in a glowing Blight seam, some broken, some burning violet
  at the tip. At the same moment a gold wave from her cures the whole horde.
- Its fall and the mass cure (approved 2026-12-12): replaces Unity's green
  flash. Killing blow: 0.55 s lock-up, shudder growing, fire flaring, gold
  sparks breaking out of its bones. Then the Blight burns out of it in gold,
  pixel by pixel; flesh and bone thrown wide; its violet fire rises off as
  vapour and is gone. A soft gold flash fills the screen and a gold wave rolls
  out from where it fell: each Sporeling burns away in gold (no explosion, no
  drops) and the ribs crumble to dust as it passes. Left behind: its skull and
  antler crown in a heap of bones, the violet in its sockets going dark.

- Below 16 px: no interior lines except the villager piece.
- Shading: 3 tones per material (shadow, base, light) plus outline. Her sprites
  add one glow tone.
- Characters (L* 42+) always sit on ground of L* 24 or darker and props of L* 28
  or darker (Sections 4 and 6), so they read without extra effects.

## 6. Environment Design Language

**Architecture and its history** (Pillar: Every run feeds the village)

- Briar Meadow was a village of herbalists and beekeepers: timber frames,
  wattle-and-daub, thatch, fieldstone chimneys, bee skeps. The Blight burned it:
  charred frames, collapsed thatch, scorched stone.
- Rebuilding uses salvage: raw planks, rope lashings, iron straps, palisade
  stakes. Repairs are fresh, lighter wood, visibly a different material from the
  charred original.
- Each building keeps one identity feature from ruin to level 3:

  | Building | Identity feature |
  |---|---|
  | Hearth Cottage | big fieldstone chimney |
  | Herbalist's Hut | drying racks and herb bundles |
  | Apothecary | bottle shelves, a hanging sign with no text |
  | Moon Library | round stone tower with a crescent |
  | Cat Shelter | low roof with cat doors |

- Building states: locked (dark silhouette) → ruin (charred, loose Smoulder fire,
  no light) → level 1–3 (each level adds one contained light and one repair
  layer; scars stay).
- The Cauldron is the refuge's hearth: the brightest fixed light, ringed by
  stones.
- *Test:* when a rebuilt building looks too clean, add back a scar.

**Texture philosophy: stylised pixel art**

- Hand-placed flat colour clusters. No photo or noise textures; no gradients
  except light pools.
- 3–4 shade ramps per material, hue-shifted: shadows toward Cold Ash
  (blue-violet), lights toward Hearth Gold inside light pools.
- Ground tiles: low contrast, L* 24 or darker, large variation so repetition
  doesn't show. No fine checker dithering on scrolling ground.
- Why: pixel art keeps hundreds of sprites cheap and readable, and dark, quiet
  ground leaves the lightness budget to characters (Pillar: One thumb).

**Prop density**

- **Briar Meadow:** sparse. Flat decals only (dead briar clumps, flat-topped
  charred stumps, bone shards), about one small cluster per 3 × 3 u. Nothing
  taller than the witch's ankle; nothing occludes gameplay.
- **Boss arena:** the floor stays empty except Blight bone decals thickening
  toward the centre. The rib ring is the only structure.
- **Village:** medium. Props cluster along buildings and the palisade (barrels,
  crates, herb racks, braziers, bee skeps from burned to restored, boards). The
  plaza and paths stay clear. Interactables (buildings, Cauldron, gate) get the
  highest contrast.
- Props stay at L* 28 or darker unless lit, and never use Rot Pallor, Blight Bone
  lightness or her saturated colours, so nothing reads as an enemy or pickup.

**Environmental storytelling (no text)**

- The deeper into the meadow, the more bone grows from the ground; densest near
  the arena.
- Dropped lanterns, overturned baskets and a burned cart mark villagers who fled.
- Ash builds up over a run (capped decals): the fight's cost stays visible.
- In the village: lit windows match the rebuild count, herb racks fill as
  buildings are staffed, cats appear on the Cat Shelter roof, chimneys smoke.
- Ruins smoulder until rebuilt: loose fire means the siege is still here.
- Never: villager corpses (they live), red blood, text signage.

## 7. UI/HUD Visual Direction

All UI is uGUI on a 1080 × 1920 reference canvas, letterboxed to the 9:16 column
(GDD section 9). Sizes below are reference-canvas pixels.

### Art view

- **Combat HUD (screen-space):** flat, solid bars and chips on opaque Iron Char
  backings with a 1 px light border, pinned to the screen edges. HP stays a
  world-space bar under the witch: Witch Teal, segmented. Her light pool gutters
  at low HP as a second cue.
- **Menus and meta screens** (level-up, pause, results, Cauldron, village action
  card, title): "refuge-craft". Forged iron frames, scorched parchment, wax seals,
  candle glow, chamfered corners. Evolution and rare cards are white-hot with a
  teal-gold flicker (replaces the GDD's plain gold evolution cards).
- **Typography:** pixel fonts everywhere (user decision, below). A forged,
  sharp-cut pixel display face for the logo and headings; a plain, high-x-height
  pixel face for body text and HUD numbers. Two families at most.

  | Use | Size |
  |---|---|
  | Logo / title | 96 |
  | Screen headings | 56 |
  | Card names | 44 |
  | HUD numbers | 40 |
  | Body text | 36 (minimum) |
  | Secondary labels, damage numbers | 32 (absolute minimum) |

- **Iconography:** pixel silhouettes, 64–96 px, in the spell's own family colour
  (teal or gold) with a 1 px light outline. Blight shapes appear only in
  warnings.
- **Animation feel:** quick and weighty, forged rather than bouncy. Combat UI
  animates in 200 ms or less, menus in 400 ms or less; no elastic or squash
  easing. Cards slide in with a short heat flare; buttons press with a 1-frame
  ember glow; results count up with spark ticks; the boss warning's bone creep
  takes about 0.5 s.
- **Feedback colours:** damage numbers Flame White with a 1 px Ichor Black
  outline; critical hits Hearth Gold and larger; never red. The built "swarm
  cured" green flash becomes a gold-white flare.

### UX view

- **Interaction fit:** flat combat bars suit fast reads under pressure. Ornate
  frames stay out of the run HUD; menus can be ornate because level-up and
  results pause the game.
- **Readability:** the scorch texture stays on card edges, never behind text.
  Ink on parchment at 7:1 contrast or better; Flame White on Iron Char above
  15:1.
- **Minimum size:** body text 36 px, labels 32 px. In a 650 px-tall browser
  window that is about 12 px and 11 px on screen.
- **Not by colour alone:** HP (teal, under the witch, heart icon, segmented) and
  XP (gold, top bar, gem icon) differ by position, icon and shape. Low HP also
  pulses and plays a sound.
- **Damage feedback without red:** HP bar flash + pool gutter + hit sound, so a
  hit registers in peripheral vision. The light pool is never the only HP
  display.
- **Keyboard:** every button and card has a visible gold focus rim; menus work
  with keyboard only (1/2/3 pick level-up cards).
- **Level-up overlay:** the witch and threats within about 3 u stay undimmed so
  resuming isn't blind.

### Decisions on art vs UX conflicts (user, 2026-12-06)

1. **Pixel fonts everywhere.** Chosen for a fully cohesive pixel look.
   Trade-off: the column scales smoothly, so small pixel text (HUD numbers, card
   effects) can render unevenly at non-integer scales. Mitigation: author each
   font at sizes that are whole multiples of its base size; Section 8 settles
   integer-scale snapping.
2. **Cure flashes: small flares, capped, with Reduce Flashing ON by default.**
   - Cure flares stay sprite-sized, never screen-area.
   - Concurrent flares are capped so no more than 3 large-area flashes happen
     per second (photosensitivity guideline). The existing hit-flash throttle
     extends to cure flares.
   - A **Reduce flashing** setting, **on by default**, dims flares further
     (glow instead of white flash). Players opt in to the full flare.
   - Proposed (UX, not yet decided): a matching setting to reduce screen shake.

## 8. Asset Standards

### Art view

- **Source and export:** pixel art exported as 32-bit PNG. Every asset uses only
  bible colours and their ramps, kept in one master palette file next to the
  sources.
- **Pixel density:** 32 art pixels per unit (confirms Section 5's detail budget).
- **Naming:** `category_name_variant_frame.png`, lowercase snake_case. Code and
  ScriptableObjects keep PascalCase (`project.yaml`).

  | Category | Example |
  |---|---|
  | char | `char_witch_walk_01.png` |
  | enemy | `enemy_shambler_walk_01.png` |
  | boss | `boss_stag_phase2_charge_03.png` |
  | vfx | `vfx_blightspore_core_01.png`, `vfx_sporemissile_01.png`, `vfx_cure_05.png` |
  | pickup | `pickup_xpgem_t2.png` |
  | env | `env_meadow_ground_a.png`, `env_meadow_briar_02.png` |
  | bld | `bld_herbalist_ruin.png`, `bld_herbalist_lv2.png` |
  | ui / icon / font | `ui_card_frame_rare.png`, `icon_weapon_thornbolt.png` |

- **UI art scale:** drawn at ×4 (1 UI art pixel = 4 reference-canvas pixels),
  close to the world's ~4.3, so UI and world pixels match.
- **Frame counts:** witch walk 6, idle 4; horde walk 4 (including the hitch
  frame); boss per phase as needed; VFX 4–8 frames at 12 fps; one shared 8-frame
  cure effect.
- **LOD:** none. The camera distance is fixed, so each asset has one resolution
  and no mipmaps.

### Technical view

- **Engine and target:** Unity 6.6 (6000.6.8f1), URP with the standard Universal
  renderer (`Mobile_Renderer` for WebGL, `PC_Renderer` on desktop). WebGL,
  desktop browsers first.
- **Budgets:** 60 fps / 16.6 ms per frame (`project.yaml`). **No draw-call budget
  and no memory ceiling are set** (`technical-preferences.md`). The 2026-11-21
  Windows baseline is 3–6 ms frames at 500 enemies; **WebGL is unmeasured**.
  Every art feature with a cost gets profiled in WebGL before it ships.
- **Importer:** Sprite (2D and UI), Point filter, no mipmaps, compression None
  (RGBA32). Block compression smears pixel art. Max texture size 2048.
- **Pivots:** gameplay sprites keep a centre pivot. Hits are distance checks from
  the sprite centre (GDD section 11), so a moved pivot moves the hitbox.
- **Atlases:** one Sprite Atlas per group: `atlas_horde` (enemies + shared cure
  effect), `atlas_hers` (witch, Ember, spells, pickups), `atlas_meadow`,
  `atlas_village`, `atlas_ui`. Goal: a run's gameplay sprites sit in 2–3 atlases
  so SpriteRenderers batch. A 1024² RGBA32 atlas is 4 MB; 2048² is 16 MB.
- **Materials:** one shared unlit sprite material for all gameplay sprites. The
  cure colour snap and villager tints use the SpriteRenderer colour (vertex
  colour), which keeps batching. A palette-swap shader on the horde would need a
  second material and break batching; avoid it.
- **Overdraw:** at most 1–2 large translucent layers in a run (her light pool,
  the edge haze). Ash and ichor decals are capped (fade 2 s or less, Section 4)
  and pooled.
- **Fonts:** fixed-size pixel fonts as static atlases. This also removes the
  3–4 ms dynamic font-atlas rebuilds measured on 2026-11-21.
- **Unverified (not in `Docs/engine-reference/unity/`):** URP Pixel Perfect
  Camera support on the Universal renderer in 6.6, Light2D requirements, and
  WebGL texture-format behaviour. Check before implementing.

### Decisions on art vs technical conflicts (user, 2026-12-06)

1. **Integer scale + letterbox.** The game renders at a low reference
   resolution and scales to the window by whole numbers only; the camera
   position snaps to the art-pixel grid so nothing shimmers while it follows the
   witch. Pixel fonts render crisp under the same rule (Section 7).
   - Reference: the run camera shows 13.8 u of height at 32 px per unit, so the
     game image is about 442 art px tall (9:16).
   - Trade-off: the black border changes with window height. Example: a 950 px
     tall window shows the game at ×2 (884 px) with 66 px of border; a 1300 px
     window is also ×2, with 416 px of border.
   - Open question: whether the art-pixel height may flex within a band (the
     camera showing slightly more or less world) to shrink large borders. That
     changes the visible play area, so it is a design call, not an art one.
2. **Fake light on the ground.** Her light pool, village fire pools and the
   boss's violet bleed are additive or multiply light sprites on the ground layer
   only. No renderer switch. Gameplay sprites stay unlit with their rims baked
   in, which also keeps Section 2's fixed-palette rule. Trade-off: no dynamic rim
   light on enemies entering her pool.

## 9. Reference Direction

[To be designed] — 3–5 references (games, films, art styles or artists). For
each: the specific element to take from it, and what to avoid so the result
does not read as a copy.
