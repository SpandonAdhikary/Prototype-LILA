# Evolution reveal: direction and build brief

**Goal:** the most awesome evolution moment in the genre, in Hearthwitch's voice. It must be spectacular, readable, flash-safe and fast on a phone.

**Concept:** she feeds two powers to her lantern, and the last fire in the dark forges them into one. The world goes darker so her forge can burn brighter.

## Beats
Times are unscaled seconds, the `EvoBeat` constants in `Assets/Hearthwitch/Scripts/UI/Evo/EvoStage.cs`. Read the constants and never hard-code seconds.

| Beat | t | What happens |
|---|---|---|
| Open | 0 – 0.2 | Ink darkness falls over the frozen run (0.85 → 0.92). Her lantern glow is the only lit thing. The "Evolution" header plaque drops in. |
| Present | 0.2 – 0.6 | The weapon (gold plate) and its passive (teal plate) slide in apart, labelled WEAPON and PASSIVE, with a "+" between them. A sigil starts tracing itself under them. |
| Charge | 0.6 – 1.3 | Anticipation:<br>- the plates pull apart slightly (wind-up), then circle and spiral in, accelerating;<br>- a tremor builds;<br>- motes stream in (gold from the weapon, teal from the passive);<br>- the core grows in hard stepped bands of gold → gold light → flame white;<br>- the backdrop steps darker. |
| HitStop | 1.3 – 1.4 | Everything freezes for 6 frames. The core is brightest. |
| Impact | 1.4 | The **ink cut**:<br>- 2 frames where everything goes ink except a plate-sized flame-white core and a 4-point star;<br>- then a crisp shockwave ring (flame-white lead pixel, gold trailing row) and a burst of sparks;<br>- a shake of 8 → 0 units over 0.35 s;<br>- the evolved icon appears as its **white-hot silhouette** and cools to its true colours over 0.4 s;<br>- the rays snap open. |
| Name | 1.55 | The evolved name lands: display 80, gold light, ink outline, a short overshoot. Then the recipe ("Thorn Bolt + Might") and what it now does, 0.1 s apart. |
| Settle | 2.15 + | An idle loop until the tap:<br>- the rays breathe;<br>- embers rise in the family accent;<br>- a shimmer sweeps the name every 3 s;<br>- the icon bobs 1 px;<br>- "Tap to continue" breathes. |
| Close | 0.35 s | The rays pull back into the icon. The icon flies to its HUD slot (`ctx.HasHudSlot`, `ctx.HudSlot`). Everything fades out. |
| World | on resume | A light pillar rises from her, then a ring shockwave with ≤ 20 % fill. Enemies are pushed back (`RunContext.Enemies.PushAway(center, distance)`). The ground keeps a gold cast for 0.5 s. The HUD slot flares once. |

**Input and repeats** (the conductor handles these):
- A tap before Settle jumps every layer to Settle with no flash, via `SkipToSettle`.
- A tap after Settle closes. It auto-closes 4 s after Settle.
- The 2nd and later evolutions in a run play 2× faster.

## Colour script
Gold is the hero colour; the family accent only tints:
- the last 2–3 px of the ray tips;
- 1 spark in 3;
- the ring's trailing row;
- the rising motes.

The accent makes up at most 25 % of FX pixels.

- **Palette:**
  - gold #FFC857, gold light #FFE08A, gold dark #B9862E, bronze #5C401A;
  - flame white #FFF2D6;
  - teal #22B8A8, teal light #5FE0C0, teal dark #127066;
  - ink #1A1416, iron #34343B.
- **NO RED anywhere.** Blight violet is for enemies only and never appears in her forge.
- **Family accents** (`ctx.AccentLight` / `Accent` / `AccentDark`):

  | Family | Accent | FX character |
  |---|---|---|
  | Thorn / Briar | bark #9A6A3A | needle splinters |
  | Spore / Blightbane | spore lime #A8E83A | gas puffs and drifting motes, not sparks |
  | Frost / Rimefrost | ice cyan #8FD8E8 | shards and pixel snowflakes; saw-tooth rime on the ring |
  | Moon / Full Moon Halo | moon white #E6F4F2, teal | orbiting orbs; a double ring |
  | Dawn / Sunrise | ember orange #F28C28 | embers; rays fanning up |
  | Bramble / Thornwake | stone #8C8778 | stakes and stone chips |

## Shape language (art bible)
- **Glow:** ordered, in 2–3 hard stepped bands, with dither (4×4 Bayer, anchored to screen art-pixel coordinates) on the outermost band only. A soft, round, wobbling blob reads as Blight; never make one.
- **Rays:** 8 tapered wedges. The 4 cardinal ones are long and the 4 diagonals short: the evolution's 4-point star, scaled up. Each gets a 1 px flame-white spine.
- **Rings:** a 1–2 art-pixel line, never filled. Late frames break into dashes, then lone dots.
- **Sparks:** 1×3 px needles that die by shortening, not fading. Ramp: flame white → gold light → gold → gold dark → gone.
- **Embers:** 1–2 px squares that rise and step down the same ramp.
- **Sigil:** two concentric rings, 4 chamfered notches, and the two ingredient silhouettes at opposite points. It should feel forged, not occult.
- **Must stay crisp:** the icon, plate frames, ring lines, ray edges and text.

## Hard technical rules
1. **The pixel grid.** 1 art pixel = 4 reference units (`UIKit.Px`).
   - Textures are point-filtered and sized in art pixels; RectTransform size = pixels × 4 (or × 8 for a 2× look, integer multiples only).
   - Snap every anchoredPosition to multiples of 4 (`EvoContext.Snap`, `EvoContext.At`).
   - **Never tween localScale or rotation on pixel art.** To grow a ring or rays, regenerate or swap baked frames at the new size. One exception: the `UIKit.Punch` overshoot on a plate, which is brief.
2. **Time.**
   - Drive everything from `c.T` (the reveal's clamped clock), preferably state = f(c.T), so skipping is a jump.
   - Use `c.Crossed(beat)` for one-shots.
   - Never use `Time.time` or `Time.deltaTime` (the run is frozen at timeScale 0), and never `Time.unscaledTime` directly. `c.Dt` is available for integration.
   - Shape animation reads best stepped at 12 fps: `Mathf.Floor(c.T * 12f) / 12f`.
3. **Allocation and cleanup.**
   - Bake textures in Build or into static caches. No per-frame allocations, no per-frame `Texture2D.Apply` larger than 32×32, and at most about 12 small uploads per second.
   - Register per-play textures and sprites with `c.Own(...)`.
   - Never write into `ItemIcons.Big(id)` textures (the HUD and cards share them). Clone the pixels first.
   - Create objects only under your layer of the context.
4. **Budget for the whole reveal:** about 120 Graphics, about 60 particles, at most 3 live full-screen images, about 15 draw calls.
   - Particles are pooled Images with `sprite = null`, so they batch on the white texture. Use no MonoBehaviour per particle.
5. **Unity pitfalls.**
   - No `?.` or `??` on UnityEngine.Object (fake null).
   - Don't add `Reveal` or `Punch` to an object you also move; put them on a child or a parent wrapper.
   - Text: use `UIKit.Text` and `UIKit.InkOutline`, body ≥ 36, display ≥ 40.
6. **Flash safety.**
   - At most one bright flash per reveal, covering ≤ 25 % of the screen at full intensity, never pure full-screen white.
   - No more than 3 luminance transitions in any 1 s.
   - Rays may not flicker faster than every 0.5 s across a large area. Use slow phase stepping or crossfades.
   - Respect `c.ReduceFlashing`: when it is on, no bloom, shake, flying sparks or tremor; crossfades instead.
7. **Coordinates.** Reference units with the origin top-left and y down (`UIKit.Place`). The column is 1080 × 1920. Use `EvoContext.Center` (540, 800).
   - Text lives below the icon: name about y 1100, recipe about 1184, description about 1360, hint about 1760.
   - The header lives about y 360.
8. **Contract.**
   - A layer implements `Build`, `Tick`, `SkipToSettle` and `Close` (EvoStage.cs).
   - If a layer throws, the conductor switches it off and the reveal continues. Don't rely on that: code defensively.
   - Shake is owned by EvoImpact (plus EvoFusion's charge tremor). Call `c.Shake(amount, seconds)`; the conductor applies it to Root.

## Techniques: recipes with numbers
- **Shockwave (7 steps at 12 fps):**
  - Radius r = rMax·(1−(1−t)²) art px.
  - Thickness by step: 3, 3, 2, 2, 1, 1, 1.
  - Colour by step: white, gold light, gold, gold, accent, accent, accent dark.
  - From step 5, break into N = 12–16 dashes, shrinking each by 1 px per step.
  - Bake a texture per step.
- **Rays without rotation:**
  - Polar mask per art pixel: lit if frac(angle·N/2π + phase) < w and dist < len(ray).
  - Bake 2–4 phase frames and swap them slowly (≥ 0.5 s, or crossfade). Length changes are baked sizes.
- **Dissolve or materialise:**
  - Fix a per-pixel threshold once: 0.6·bayer/16 + 0.4·hash(x, y), plus an optional radial term.
  - A pixel is visible when progress > its threshold.
  - The edge band (progress − threshold < 0.06) is flame white; the next band (< 0.12) is gold.
  - Run it over about 14 steps at 12 fps. Use a 2×2 block for a chunkier look.
- **Sparks:**
  - Spawn 16–24 at 80–140 art px/s.
  - Sparks: gravity +150 px/s², drag 0.88 per 60 fps frame. Embers: gravity −20 px/s², drag 0.95.
  - Life 0.35–0.8 s.
  - Trail of clamp(speed/40, 1, 3) px behind; colour stepped by life fraction.
- **Hit-stop:** 6 frames (0.1 s), then normal time.
- **Shake:** integer offsets that decay: ±2, ±2, ±1, ±1, 0 art px.
- **Overshoot pop:** about 1.08 to 1.0 back-out over 0.3 s. Only on plates and text, never on rays or rings.

## Module owners (one file each, under `Assets/Hearthwitch/Scripts/UI/Evo/`)
| File | Layer | Owns |
|---|---|---|
| EvoBackdrop.cs | Under | Darkness falling, stepped darker at Charge, the ink cut at Impact (2 frames: shared with EvoImpact, see its brief), vignette, faint drifting dithered fog in the family accent, her lantern glow point. |
| EvoRays.cs | Back | The 8-wedge ray star behind the icon: snaps open at Impact, slow breathing and phase stepping on Settle, pulls in on Close. Accent tips. |
| EvoSigil.cs | Back | The forged sigil circle tracing itself under the plates from Present to Charge, flaring at Impact, then a slow idle (stepped). |
| EvoFusion.cs | Mid | The WEAPON and PASSIVE plates with their icons, the labels and "+":<br>- slide in;<br>- wind up, spiral in and tremble (it owns the tremor shake);<br>- afterimage trails;<br>- crack into molten pixels sucked into the core at HitStop. |
| EvoCharge.cs | Mid | Energy gathering: motes streaming in (gold and teal), the core growing in stepped bands, crackle arcs, brightest at HitStop. |
| EvoForge.cs | Icon | The evolved icon on its plate, made at Impact:<br>- materialises as a white-hot silhouette cooling to true colours (dissolve);<br>- teal edge left, gold edge right;<br>- an idle 1 px bob and an outline shimmer;<br>- flies to the HUD slot on Close. |
| EvoParticles.cs | Front | The burst sparks at Impact, the rising embers and motes on Settle (accent behaviour per family). Pooled. |
| EvoImpact.cs | Top and Front | Impact frames:<br>- the 2-frame ink cut with the white core and 4-point star;<br>- shockwave rings (two for the Moon family);<br>- the shake (it owns `c.Shake` at Impact). |
| EvoTitle.cs | Text | The "Evolution" header plaque; the name stamp-in with overshoot and shimmer sweep; the recipe; the description ("Evolved:" stripped); the breathing hint. |
| EvoWorld.cs | world | On resume (scaled time): the light pillar at her, the ring shockwave, PushAway, embers and a gold ground cast. |
| EvoHudFlare.cs | HUD | The slot flares once: white-hot, then gold, with a ring around the slot over 0.6 s, and a little scale punch on a child wrapper. |
