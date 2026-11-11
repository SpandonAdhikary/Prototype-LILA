# Hearthwitch: your design changes and a review of your process

Nov 11, 2026 · covers the build from Nov 9 to Nov 11

This lists every change you asked for while building the prototype, in the order you asked, with my reading of **why** you made it. Those reasons are my inferences from what you said and what was on screen; you didn't always state them. The last section is my honest assessment of your design process.

---

## Part 1: The changes you asked for

### Scope (before building)

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 1 | Drop the match-3 brew for a one-click brew. | Protect the Wednesday deadline. The match-3 was the biggest single block of work, and it isn't what makes the core loop or the day-1 hook work. |
| 2 | Pick the Wednesday scope from a costed list: pause, Frostdew, Wisps, Dawn Nova, the Cat, 2 evolutions, rerolls in; Spitter, Bloater, audio and the pre-run weapon pick out. | Trade breadth for a complete loop. You chose variety in the *build* (weapons, evolutions) over variety in *enemies* and polish, because builds are what players feel in the first session. |
| 3 | Pause after each milestone for review; no "M0/M1" in commit names. | Keep control of direction and catch problems early. The commit names were for whoever reads the repo later. |

### Run feel (first playtests)

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 4 | Shamblers and Sporelings die in one hit, Rotbrutes in two and spawn rarely; faster fire rate. | Make the first minute feel powerful. Readable "one hit, one kill" feedback, with one tougher enemy to break the rhythm. |
| 5 | The witch fired at empty screens, so: an overwhelming crowd at all times, and enemy HP growth (+20%/min) back on. | The genre fantasy is being swarmed. An empty screen breaks it, and wasted shots look broken. |
| 6 | Ease the early swarm; enemy cap 150 → 500; slow start, then ramp after 2:00; Thorn Bolt one-shots early enemies. | Give the run a shape: learn first, then get overwhelmed. Your earlier request had made the start too crowded. |
| 7 | Ember the Cat available from the start (later reversed, see #27). | You wanted the cat in your playtests. It's the most characterful weapon. |
| 8 | Dawn Nova as a constant aura with knockback; base fire rate +30%; 6 weapon and 6 passive slots; Frostdew and Spore Flask offered more; Wisps rest 1.5 s. | Bigger builds and more defence in a run that now had 500 enemies. More slots means more of the fun "build" decisions per run. |
| 9 | Frostdew and Spore Flask offered even more often. | They weren't showing up in your runs, so you never got to judge them. |
| 10 | No new-weapon cards once the slots are full; bigger, stronger Wisps. | Stop dead cards. Wisps felt too weak to justify a slot. |
| 11 | Thorn Bolt upgrades that raise fire rate (levels 6 to 8). | The starter weapon stopped growing too early, while it was still your main damage. |

### Weapon reworks

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 12 | Wisps: one more per level, active time grows and rest shrinks; the evolution never rests. | Each level should feel visibly different, not just bigger numbers. |
| 13 | Spore Flask as an explosive in escalating patterns (1 to 5, pentagon at 5); evolution leaves damage clouds. | Give it a recognisable silhouette and screen-clearing payoff, separate from Frostdew. |
| 14 | Frostdew uses the same patterns, only slows, grows in radius and slow; evolution freezes for 3 s (not bosses). | Give each potion a clear job: Spore is damage, Frost is control. No freezing the boss keeps that fight intact. |
| 15 | Level cap 40; drop Frost's 45° offset; Frost does escalating damage; card hints for evolution pairs; Cat out of the weapon slots. | Players couldn't see how to evolve, Frost felt useless without damage, and a cap of 20 ended progression mid-run. |
| 16 | New weapon Bramble Ball (a bouncing spiked ball), with an evolution that leaves a damaging trail. | A hands-off area weapon that rewards moving through the swarm, and a use for Vitality, the one passive that evolved nothing. |

### XP, enemies and pacing

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 17 | Levelling past 20 felt too fast; target level 30 to 35 at the boss. | Levels stopped feeling like rewards. You wanted a target, not just "slower". |
| 18 | More enemies; ranged enemies and Rotbrutes drop more XP. | Make the XP come from interesting enemies, rewarding the player for dealing with threats. |
| 19 | Levels 20 to 40 should cost about 10,000 XP, spread smoothly; more ranged packs. | The first fix (a ×2 jump at 20) felt like a wall. A smooth curve feels fair. |
| 20 | Smaller enemies and a bigger world. | The swarm had become a blob with no lanes. Movement is the only skill, so you need space to use it. |
| 21 | Early game too hard without Dawn Nova; enemies 30% smaller (not 50%); ranged damage too high. | You'd overcorrected the size, and ranged chip damage was killing runs you couldn't see coming. |
| 22 | Dawn Nova not from the start but offered often early; its evolution is a steady burn. | Keep the safety net, but make it a choice, not a given. |

### Boss

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 23 | The boss should be more complex; it dies too easily. | The climax of the run was a damage sponge with one attack. |
| 24 | A "Something is approaching" warning, then lock the witch and boss in an arena with no other enemies. | Turn the boss into an event with its own space and rules, not just another enemy in the crowd. |
| 25 | XP no longer flies to you on its own. | Keep the magnet and positioning meaningful. Auto-collect removed a decision. |
| 26 | Frostdew lands further out than the Spore Flask. | Stop the two potions overlapping. |
| 27 | Faster boss with 15,000 HP. | A slow boss was easy to kite forever. |

### Village (meta)

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 28 | Start with the village. | Get the meta into a playable state early. It is the day-1 hook. |
| 29 | Ember the Cat only from the Cat Shelter, with three levels of behaviour. | Turn the cat into a *reason to build*: a visible, permanent ally earned in the village. |
| 30 | Buildings cost villagers, not ingredients; upgrades felt too cheap. | Ingredients had two jobs and were too plentiful. Tying buildings to people makes rescues matter. |
| 31 | Remove the test button under the Cauldron. | Clean the screen for real playtests. |
| 32 | A save system; remove the Unity AI packages. | A village hook means nothing if it resets. The packages were bloat (and turned out to break the web build). |

### After the first full build

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 33 | Thorn Bolt almost never evolves: weight partner cards ×3 and guarantee the missing passive. | Evolutions are the genre's peak moment. Missing them run after run reads as bad luck, not skill. |
| 34 | A walkable village where you walk up to buildings; staff them, and unstaffed buildings stop working. | Make the meta *a place*, not a menu, and turn staffing into a real, reversible choice. |
| 35 | Choose the number of doses so none are wasted. | Wasting doses felt like the game punishing you for a rule you didn't understand. |
| 36 | Throwables go where you aim. | Give the one input (movement) more meaning: positioning now aims your potions. |
| 37 | The game opens on the village with a logo and one Play button, and intro popups lead to the gate. | Remove menus between the player and the world, and teach the loop in context. |
| 38 | An editor-only "Clear Data" tool. | Fast first-session testing without shipping a reset button. |
| 39 | Spore Flask becomes Spore Missile: homing, detonates, bursts into fragments; range grows with levels. | The fixed patterns felt random and often missed. A homing missile is satisfying and readable. |
| 40 | The evolution's cluster blasts leave a 2 s damage puddle; then lower it to 5 damage. | Give the evolution a lingering signature, then pull it back once it was clearly too strong. |

### Run length and balance swings

| # | Your change | Why I think you made it |
| --- | --- | --- |
| 41 | 10-minute run, boss at 10:00; non-basic enemies spawn +20% more often. | More time for builds to come together, and more variety than the basic swarm. |
| 42 | 10 minutes too long: 7 minutes, non-basic +50%, more variety early to mid run. | 10 minutes broke the short-session pillar. Variety still felt late. |
| 43 | The boss arrived at level 26 and felt underwhelming: more aggressive, faster attack changes, a rectangular arena, and walls that hurt. | With a longer run the player outgrew the boss. Walls that hurt add pressure. |
| 44 | Smaller Dawn Nova, matched to the Wisps' orbit, then to their outer edge (2.1 u). | The aura was clearing the screen by itself. Tying it to an existing visual landmark makes the size feel deliberate. |
| 45 | More enemy HP after level 10 (+8% per level, boss included). | You felt overpowered. Scaling with the player's level guarantees enemies keep up. |
| 46 | Far too many ingredients for the villagers you rescue: rebalance. | The brew had stopped being a decision once you had 400+ herbs. |
| 47 | Early game too hard: roll back the spawn boost, 4:30 run (warning at 4:20), gentler ramp. | The stacked difficulty changes had piled up on the first minutes. Shorter is closer to the original pillar. |
| 48 | Walls do no damage, and the arena is bigger than the screen. | The tight arena with hurting walls felt punishing, not tense. |
| 49 | Fix the XP curve (your run reached the boss at level 25). | Real playtest data showed the curve's assumptions were wrong. |
| 50 | Every level-up heals 20%. | A softer early game, and levelling up feels good in the moment, not just on the card. |

---

## Part 2: What I think of your design process

### What you do well

- **Playtest-led.** Almost every change came from playing, not from theory. You played between nearly every step and reported specific problems ("the witch fires at empty screens", "Thorn Bolt never evolves", "level 26 at the boss"). That is the right instinct for a prototype.
- **Ruthless scope control.** You cut the match-3 on day one, picked from a costed list, and moved things like audio out. The prototype shipped a full loop and a meta in about four days because of that.
- **Holding the pillars.** One thumb, short sessions and the cozy tone survived every change. Aimed throws (#36) use the only input instead of adding a new one, and the 10-minute run was reverted partly because it broke "short sessions".
- **Ask first, then build.** You repeatedly asked me to clarify before building (#12 to #15, the village, the missile). That forced decisions into the open: rest times, evolution passives, what "understaffed" means. It also produced fewer wasted builds.
- **Turning systems into decisions.** The best changes turn a passive rule into a choice: staffing as a reversible loadout (#34), choosing doses (#35), the cat as a building reward (#29), no free XP magnet (#25).
- **Good taste in feel.** Your instincts on readability were consistently right: one-hit kills early (#4), visible lanes (#20), a boss with a warning and its own space (#24), and an aura sized to a visible landmark (#44).

### Patterns to watch

- **Oscillation on the big dials.**
  - **Run length:** 4:00 → 10:00 → 7:00 → 4:30 in under a day.
  - **XP from level 20 to 40:** 10,000 → 45,000 → 30,000 → 8,000 → 9,000 → 5,300.
  - **Kills per rescued villager:** 60 → 500 → 250.

  Each change was a reasonable reaction to the last playtest. But no target was written down, so each one overshot. Most of these swings would have been one change if the target had been fixed first (for example "level 30 at the boss, 25 rescues per win").
- **Several variables at once.** Change #42 changed run length, spawn rate and enemy start times together. When #47 felt too hard, it wasn't clear which part caused it, so you rolled back two at once. One change per playtest (or a written guess at the effect of each) makes cause and effect readable.
- **Buffs and nerfs stacking.** Power went up (fire rate +30%, 6 + 6 slots, 40 levels, evolution help, Thorn Bolt levels 6 to 8). Then difficulty went up to match (500 enemies, HP per minute, HP per level, a faster boss). Then the early game was too hard. Both sides of the scale grew instead of one coming down. The level-scaled enemy HP (#45) is the clearest case: it quietly takes back the feeling of levelling up, which is the genre's main reward.
- **Judging balance from one or two runs.** Several big changes came from a single run, often played with a lot of village progress or debug state. That's fine for feel ("too slow", "too samey"), but not for numbers like XP curves and the economy. Two or three runs, or the bot balance runs we had, give a steadier read.
- **Unclear success criteria for the hook.** The day-1 hook was built and reworked (#28 to #35) but never given a target. For example: "after the first run a new player brews and staffs one building without help". Without that, it's hard to know when the village is done.

### Suggestions for the next phase

1. **Write a one-line target before each tuning change.** For example: "a new player reaches the boss on their 2nd or 3rd run", "level 28 to 32 at the boss", "a run covers 1.2 to 1.5× its cure cost". Then tune toward it and stop.
2. **Change one dial per playtest,** or note your expected effect for each so you can tell what worked.
3. **Prefer removing power to adding difficulty.** If you feel overpowered, look first at what added the power (slot count, fire rate) before stacking enemy HP.
4. **Test the first session with fresh players.** Clear the save, hand over the build with no explanation, and watch the first 10 minutes. That's the D1 hook's real test, and the Question 1 writeup leans on it.
5. **Keep the change log.** Your stream of reasoned changes in `BUILD_PLAN.md` is the strongest evidence of design thinking you have. Most applicants won't have one.

### Overall

You design like a strong prototyper: fast, playtest-driven, protective of the pillars, and good at turning rules into player choices. The main gap is discipline around numbers. Set the target first, change one thing at a time, and measure over more than one run. That would have saved most of the back-and-forth on run length, XP and rewards, and would make your tuning decisions easier to defend in an interview.
