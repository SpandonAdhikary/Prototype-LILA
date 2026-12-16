# Power icon brief

Hearthwitch is a portrait survivor-like for phones. It has dark, brutal pixel art, and the witch (teal and gold) is the one light. The level-up cards and HUD slots show one icon per weapon and passive.

**The problem:** the old 11×11 icons don't say what the power does. Examples:
- Vitality and Mending are twin hearts.
- Spore Missile is a green blob.
- Briar Tempest is a gold spiral.
- Reach reads as a holy cross.
- Moonlight Wisps is an unreadable smear.

## Two drawings per power
| | Size | Shown | Job |
|---|---|---|---|
| **Big** | 16×16 | Level-up card plate (128 units = 8 px/pixel at 1080 wide) and the pause build | Says what the power *does* in under 1 second, to a player reading 3 cards |
| **Mini** | 11×11 | HUD slots, 44 units (2 screen px per pixel on a phone) | The same idea cut to its silhouette, recognisable mid-fight |

## Rules
1. **Palette:** use only the keys in `Assets/Hearthwitch/Scripts/UI/ItemIcons.cs` `Palette`, and don't edit that file. If you truly need a colour, say so in your report.
2. **No red, anywhere.**
   - Heat is gold or ember orange.
   - Blight violet (`v`, `V`) is the enemy's colour. Never use it for her powers' own light.
3. **Big outline:** a 1-pixel ink (`k`) outline runs round the outside of the silhouette. Inner lines use the darker tone of the local ramp, not `k`, except where two shapes must separate.
4. **Big framing:** leave at least 1 clear pixel of margin. The subject's longest side is 12–14 px. Centre it optically.
5. **Mini:** no full outline (it eats the shape). Use `k` only where shapes must separate. The silhouette must match the Big one's idea.
6. **Light:** light comes from the top-left.
   - Use 3-tone ramps: light, mid, dark.
   - Use at most 1–4 `w` pixels, as the focal glint.
7. **Weapons** sit on a gold plate.
   - Draw the thing the player sees act in game (see the reference captures), plus one motion or effect cue: a trail, a burst or an arc.
   - An **evolution** is the same subject as its base, so the family is obvious, but grander: more of it, bigger, and white-hot or gold accents.
8. **Passives** sit on a teal plate.
   - Use the universal genre convention for the stat, so a survivor-like veteran knows it instantly. Examples: max HP = a big heart, regen = a heart plus a healing-over-time cue, cooldown = an hourglass or clock, area = an expanding ring with outward arrows, move speed = a winged boot, pickup radius = a magnet pulling gems, damage = a fist, blade or impact.
   - A passive must not look like a weapon you fire.
   - Mostly teal, plus one accent colour that names the stat.
9. **Readability tests**, all run on the preview sheet:
   - (a) The silhouette column alone suggests the subject.
   - (b) The phone-size column (Big ×4, Mini ×2) still reads.
   - (c) No two icons anywhere in the set share a silhouette, above all Vitality and Mending.
   - (d) No one-pixel noise: clusters of 2 or more pixels, and no orphan pixels except deliberate sparks.

## Fixed cross-family decisions
These are fixed, so families don't collide:
- **Vitality (+20 max HP):** one BIG full teal heart that fills the frame and bulges past a thin gold "container" line, or carries an up-chevron. It means *more heart*.
- **Mending (+0.4 HP/s):** a SMALLER teal heart, with a sprig or leaf and 2–3 rising `+` motes. It means *healing over time*. Different silhouette from Vitality.
- **Reach (+10% area):** a ring with 4 outward arrows. Not a cross, not a compass.
- **Might (+10% damage):** a clenched gauntlet fist with an impact burst. Not a sword (the thorns are pointy already).
- **Swiftness (+8% move speed):** a winged boot with speed lines.
- **Alacrity (−8% cooldown):** an hourglass with a circular arrow wrapped round it.
- **Magnetism (+25% pickup radius):** a tilted horseshoe magnet with gold gems being pulled in. Pole tips are white or teal, not red.
- **Foraging (+10% ingredient drops):** a small woven basket or pouch spilling the three ingredients: a green herb, a mushroom and a teal crystal.

## File format
`new Def("id", big, mini)`. Each drawing is rows joined by `|`, written one row per line as a `"....|" +` chain, as the seeded file already shows. The last row has no `|`. A `.` is clear.

## Preview: use it, iterate at least 3 times
```
powershell -NoProfile -ExecutionPolicy Bypass -File design/art/icons/preview-icons.ps1 -Out <scratchpad>/<family>_v1.png -Only id1,id2,id3
```
Run it from the repo root `D:\Prototype-LILA\.claude\worktrees\art-89398c`. Then `Read` the PNG.

Each row of the sheet is one icon:
1. id;
2. Big ×8 on its plate;
3. Big ×4, the phone card size;
4. Mini ×4 in a HUD slot;
5. Mini ×2, the phone HUD size;
6. the Big silhouette;
7. the Mini silhouette.

The tool prints any size or palette problems. The final run must say `problems: 0`. When you finish, render the whole set without `-Only` and compare against the other families. Other agents are drawing at the same time.
