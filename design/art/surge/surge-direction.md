# Witch Surge — the power-up

The anime power-up moment, made ours: the world goes dark, the witch is the only light, and she charges until she breaks the ground. It uses the genre's techniques (bow, tremor, cracks, lifting stones, pulled-in wind, stepped aura tiers, crackling arcs, hit-stop, release). It copies no franchise's character, hair, attacks, sprites or sounds.

## When it plays

| Moment | Kind | Frozen | Skip |
|---|---|---|---|
| First evolution of a run, after the evolution reveal closes | Full | 1.95 s (to Release), afterglow to 4.5 s | a tap above the bottom 40 % of the screen after 0.6 s jumps to the hit-stop; the climax always plays |
| Later evolutions | Repeat | 1.07 s, afterglow to 3.8 s | same |
| Every ordinary level-up card, as play resumes | Mini | none | none |

Time resumes at **Release**: the shockwave throws the horde back as play restarts. Grace period after an evolution: 1 s more than a card.

## Beats (Full; seconds; `SurgeBeats` in `Scripts/Run/Surge/SurgeStage.cs`)

| t | Beat | What happens |
|---|---|---|
| 0.00 | Still | World dims (0.4 s to ~35 %), bars slide in, camera pulls back a hair |
| 0.15 | Clench | She bows (power clip frames 0-4); first 1 px tremor |
| 0.35 | Gather | Wind and motes pulled IN; pebbles lift and tremble; cracks draw out in steps; push-in zoom starts |
| 0.85 | Tier 1 | Aura ignites (white silhouette pulse, then a small aura); flicker 8 fps; shake 1 art px; cracks wake dim teal |
| 1.25 | Tier 2 | Aura x1.7, flicker 12 fps, first arcs, cracks glow teal, stones higher |
| 1.55 | Tier 3 | Aura x2.9 (40 px over her head), flicker 15 fps, 3-5 arcs, her strain frames, shake to 8 art px |
| 1.80 | Hit-stop | Everything holds; the world goes black; she is a white-hot silhouette in a black flame edged in gold; no shake |
| 1.95 | Release | Shockwave ellipses (5 u, hits ripple with the ring: 40 % max HP, bosses 3 %), beam to the sky, debris blasted out, horde thrown and hurt, zoom snaps out past normal, trauma 1.0; **time resumes** |
| 2.45 | Settle | Burst landed; a light aura (45 %) follows her into play, embers rise, cracks and crater cool |
| 4.50 | End | Cleanup (Repeat 3.8 s, Mini 1.6 s) |

## Rules

- **Escalation in steps, never ramps.** Every tier raises scale, flicker rate, shake and arc count, and adds one new element. Pull inward while charging, push outward on release: that reversal is the payoff.
- **Darkness is the flash.** No full-screen white. The impact frame is ink with her silhouette white-hot. White areas stay under 25 % of the screen. At most 3 flashes a second. `ctx.ReduceFlashing` turns flashes into a dim.
- **Pixel discipline.** Baked pixel sprites at 35 px/u, point filtered. Positions snap to 1/35 u. Animate by swapping frames or redrawing a small canvas (on twos, 12-15 fps), never by smooth scaling or alpha tweening of detailed art. Hard colour bands, Bayer dither only on seams.
- **Palette.** Hers: flame white #FFF2D6, gold light #FFE08A, gold #FFC857, gold dark #B9862E, teal light #A8F0DC, teal #5FE0C0, teal dark #1E5A50. World: ink #0B0A0E, iron char #1A1714, stone #5A554C, bone #C8BCA0. The evolved weapon's family accent (`ctx.Accent*`) only tints sparks and debris glints. **No red. No violet** (the Blight's).
- **Readable.** Her silhouette is never lost. Text-free. The afterglow must not hide enemies in play (low alpha, small).
- **Cheap.** WebGL. No per-frame allocations in Tick. Reuse arrays and renderers. Prefer one canvas texture redrawn every other frame over hundreds of renderers (under 60 renderers per layer). No LineRenderer, no ParticleSystem.

## Layers (one file each in `Scripts/Run/Surge/`, drawn back to front by `SurgeOrder`)

| Layer | Owns |
|---|---|
| SurgeCamera | zoom curve, trauma floor per tier, tier kicks, release punch, lift |
| SurgeDim | world darkness and vignette, letterbox bars, the ink impact frame at the hit-stop |
| SurgeGround | cracks growing in steps (glowing teal at Tier 2), crater at release, cooling afterwards |
| SurgeDebris | 3/4-view stones that lift, tremble and are blasted out with fake height and shadows |
| SurgeWind | converging motes and inward speed lines while charging, dust kicked at her feet |
| SurgeAuraBack | the flame aura behind her: procedural stepped tongues, three tiers, ignition frames |
| SurgeRim | her outline glow (silhouette copies), the white-hot silhouette at the hit-stop, afterimages |
| SurgeAuraFront | front tongues wrapping her and wisps that pinch off and rise |
| SurgeLightning | pixel arcs crackling through the aura; radial bolts at release |
| SurgeShockwave | release rings (2:1 ellipses), dust wave, knockback and damage to the horde |
| SurgeBeam | the light column shooting up off-screen at release, stepping thinner |
| SurgeAfterglow | after release: a smaller aura following her into play, rising embers, then out |

Research briefs behind these numbers: beats, aura, camera, ground, energy and UX (written during the build; not kept in the repo).
