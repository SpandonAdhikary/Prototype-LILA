# UI upgrade spec (2026-12-15)

Goal: move the UI from "flat iron box + thin gold line + centred text" to forged, lit, moving refuge-craft UI,
inside the art bible (dark brutal pixel art, the witch is the only light, Blight = violet, **no red anywhere**).
Sources: genre research (Vampire Survivors, Brotato, Halls of Torment, Hades, Slay the Spire, Balatro,
Darkest Dungeon, Survivor.io) and an art-director critique of the 18 current screens. Techniques only, never assets.

## Shared kit (Scripts/UI/UIKitDeco.cs + UIKit.cs)

| Piece | Call | Use |
|---|---|---|
| Forged sheet | `UIKit.OrnateSheet(parent, name, x, y, w, h, Frame.Ornate / OrnateDanger / OrnateTeal)` | every menu panel (double gold border, rivets, inner shadow, drop shadow) |
| Header plaque | `UIKit.Header(parent, text, x, y, size, w)` | screen and panel titles; straddle the top border of a sheet |
| Divider | `UIKit.Divider(parent, x, y, w, PipKind)` | between sections |
| Level pips | `UIKit.Pips(parent, x, y, filled, total, scale, on, highlight)` | levels, steps, rarity; `highlight` = next level (white-hot) |
| Slots | `Frame.Slot` (empty, dim) / `SlotGold` (weapons) / `SlotTeal` (passives, new) | item wells |
| Cards | `Frame.Parchment` (upgrade) / `ParchmentNew` (new item) / `Evo` (evolution) | level-up |
| Vignette | `UIKit.Vignette(parent, strength)` | every overlay, behind its content |
| Glow | `UIKit.Glow(parent, color, x, y, size)` + `Breathe` | light behind logos, hero numbers, evolution |
| Shadow | `UIKit.Raise(graphic, pixels)` | anything that should sit above what is behind |
| Motion | `UIKit.RevealIn(c, delay)`, `UIKit.CountTo(text, n, delay)`, `UIKit.Punch(c)`, `Appear`, `Breathe` | stagger 0.06 s per row, count-ups, punches on change |
| Buttons | `UIKit.Button` now has a drop shadow and `ButtonFeel` (hover 1.03, press 0.94) | automatic |

Rules:
1. Text floor is now 4x the font em: body 36 (then 45, 54, 72), display 40 (then 50, 60, 80, 100, 120). `Snap` enforces it.
2. On parchment, text is Ink (or ink-brown #5A3E24) only. Type tags on parchment are iron pills with Flame White text.
3. Overlays: `Veil` 0.8+ plus `Vignette`, and nothing from the HUD shows through.
4. Primary buttons at least 600 x 150, secondary at least 420 x 110; touch targets at least 120 units.
5. All motion on unscaled time; hold the pixel grid (positions in whole `UIKit.Px`).
6. Violet means Blight or a warning. Shortfalls are `UIKit.Warning`, never red.

## Screens

- **Run HUD**: one iron band; full-width XP bar with a lit leading edge and a flash on level-up; LV chip; big
  timer; kills with a punch; closed slots (gold weapons, teal passives, dim empties) with level pips; resource chips;
  boss bar with a plaque name, ghost (delayed) damage bar, notches, a fill-in entrance and the gold burn edge.
- **Level-up**: plaque header with the level; cards by kind (parchment / teal-edged new / white-hot evolution with a
  glow); iron type tags; `old -> new` level pips; icon plates with a family glow; keycaps 1/2/3; staggered entrance.
- **Pause**: tall forged sheet, run stats strip, the current build with level pips, Resume / Quit run; the quit
  confirmation lists what is lost as icon chips.
- **Results**: opaque backdrop, title plaque (gold victory / violet defeat) with a glow, villagers rescued as the hero
  number, stat rows with leaders revealed one by one, "Brought home" chips counting up, Village / Retry.
- **Title**: dithered vignette, the logo lit by a breathing glow and bobbing in whole pixels, embers rising,
  PLAY in the thumb zone, version bottom-right.
- **Cauldron**: forged sheet with a plaque header, 120-unit steppers with hold-to-repeat, have/need cost chips,
  hero dose line; result screen counts up under a glow.
- **Village**: framed top bar with resource chips, a hint toast instead of overlapping text, building cards as forged
  sheets with plaque, level pips, now -> next, a have/need bar instead of a violet sentence; world labels on signboards;
  intro letter with pips and an iron Next button over a veil.
