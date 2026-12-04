# Tile Trek: design notes

## Pillars
1. Tight control. Movement should feel responsive and forgiving: accelerate, skid, stop; jump is buffered and forgiving; jump height is player-controlled.
2. Readable hazards. Every enemy announces what it does: walkers turn at walls and ledges, hoppers squash before a hop, spiked walkers look different and cannot be stomped.
3. Teach by level, not text. Level 1 introduces movement, gaps, step-ups, a stompable walker, a crate, floor spikes and a checkpoint in the first screen-and-a-half. Text is limited to one tip line that fades.
4. Juice on every action. Squash and stretch, dust, hit-stop on stomps, screen shake on hurt, floating score numbers, pitched SFX, combo stomps.

## Core loop
Run, jump, stomp, collect coins, bump crates, pass a checkpoint, reach the flag. Each level has a par time; finishing under par adds a time bonus (5 points per second saved). Lives are per level (3). Death returns to the last checkpoint (or the level start) and restores the map state, coins and enemies at that point. Running out of lives restarts the current level with its starting score. Best score is kept in PlayerPrefs.

## Prototype weaknesses (before this pass)
- One level, no feedback on lives or progress, no checkpoints, no title or pause, no level-complete moment.
- Sky was one flat strip; background hills were single circles with no depth.
- No audio, no particles, no squash and stretch; the hero was static.
- Physics had no coyote time, no jump buffer, and a single acceleration value.
- Enemies had only one behaviour, and stomping was a simple overlap test.
- Scene building created a sprite per ground cell.

## Changes made
- Physics: coyote time 0.10 s, jump buffer 0.12 s, variable jump height (release cuts the rise), apex hang time, skid on reversal, acceleration that eases in at low speed, separate walk (5.5) and run (8.2) speeds.
- Levels: three hand-authored maps (150, 170 and 190 columns) in `TileTrekLevels.cs`, each with a checkpoint or two, coin trails that show the jump arc, and an introductory first section.
- Enemies: walker (stompable, turns at walls and ledges), hopper (stompable, squash telegraph then a hop), spiked walker (patrols a short range, not stompable).
- Checkpoints: state snapshot (map, enemies, coins, score, time) taken at level start and each checkpoint.
- Level flow: title, play, pause (Esc / P, touch button), level-clear card with time bonus, game over with retry, final win screen, best score.
- Visuals: sunset palette (listed below), six-band sky gradient, sun, drifting clouds, three parallax silhouette layers (far, mid, near bushes) moving at different rates, merged ground runs, animated coins and flags, squash and stretch on the hero and hoppers, pooled dust and sparks, a blinking hero during invulnerability.
- Audio: procedural SFX for jump, land, coin, stomp, hurt, crate bump, brick break, checkpoint, flag, pause, death and pop, plus an 8-second chord loop. Mute with M or the SND touch button, saved to PlayerPrefs.

## Palette (hex)
Sky bands (top to bottom): 241a3f, 34205a, 552c74, 8a3b7e, d15f7a, ff9e73. Sun ffe7a3.
Silhouettes: far 4a2a62, mid 3a2355, bush 2a1d45, cloud white at 16% alpha.
Ground: grass 7bd34f, grass line 3f8f3a, dirt 8a5a3c.
Hero ff9f1c with helmet 2b2d42 and visor 9ff7ff. Coin ffe066 (rim d4a017). Crate ffc23d, brick c0603a, mortar 6b2e17.
Walker 9b5de5, hopper 3ddbc0, spiked walker 1f1d2e with spikes ff7a59. Flag ff5d8f, pole f4f1de, checkpoint off 8d99ae, on 5cf2ff.

## Level tips (one line each, shown on entry)
1. Move and jump; stomp walkers from above.
2. Shift runs; long gaps need a running jump; hoppers telegraph.
3. Spiked walkers cannot be stomped; use their patrol timing.
