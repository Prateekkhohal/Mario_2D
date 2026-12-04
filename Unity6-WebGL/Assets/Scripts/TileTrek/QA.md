# Tile Trek QA

## Build
- Unity 6000.3.9f1, WebGL, `[WebGLBuilder] Succeeded`, 0 `error CS`, output 11 MB.
- Two builds in total. The first failed on a name clash (struct `Pop` vs method `Pop`), fixed by renaming the struct to `Floater`.

## Checked by reading the code (not played in a browser)
- Null safety: rig and tile references are guarded with Unity null checks; destroyed coin and enemy transforms are skipped in the animation loop.
- State flow: Title, Play, Pause, Clear, Over, Won. Restart from Over and Pause re-runs `BeginLevel`, which reloads the map and resets lives. Win returns to Title and resets score.
- Pause: Esc / P and the touch II button; pauses music; auto-pauses when the window loses focus.
- Checkpoints: snapshot copies the map, enemies, coins, score and time. Death restores the snapshot and gives 1.4 s of invulnerability.
- Frame rate: `Time.deltaTime` clamped to 1/30 s everywhere; no per-frame material creation; particles and sound clips are pooled or generated once.
- Timescale is never changed; hit-stop is a sim-level freeze.
- Keyboard and touch both feed the same input path (`TouchUI` joystick and buttons); jump, pause and mute buttons are separate from the AnyTap check.
- Audio: clips are generated at start-up; the first title input starts the music loop (WebGL requires a gesture).

## Known issues / not verified
- Not played end-to-end. Level solvability (jump gaps, stair heights, spiked corridors) was reasoned from physics constants (jump apex 3.06 tiles, air time 0.7 s, walk and run distances), not tested. Pit and corridor timing may need tuning after play.
- Per-frame OnGUI string concatenation (score, timer) allocates; acceptable for this size but not zero-GC.
- Mobile layout (joystick and button positions) was not checked on a real device.
- Ground collision uses a 1-tile grid; enemies that are stomped while standing on a crate can be knocked off by a bump. This is intended but unverified.
