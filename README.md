# Mario 2D Replica

## ▶ Play in your browser
**[prateekkhohal.github.io/Mario_2D](https://prateekkhohal.github.io/Mario_2D/)** (no install, desktop browser)

**Tile Trek**: a side-scrolling platformer built in **Unity 6** and exported to **WebGL**, with its own original character, art and levels.

**Controls**
- **Keyboard:** ←/→ or A/D move, Shift run, Space / ↑ / W jump (hold for higher), Enter or Space to start, R restarts the level from pause, P / Esc pause, M mute
- **Mouse:** click to start
- **Touch:** on-screen joystick, JUMP button, II (pause) and SND (mute) buttons

**Features**
- Responsive movement: coyote time, jump buffer, variable jump height and skid on turns
- Three hand-built levels with checkpoints, a par-time bonus and three lives per level
- Readable enemies: stompable walkers and hoppers, and spiked walkers that must be avoided
- Sunset art direction: six-band sky, sun, three parallax hill layers, squash and stretch
- Procedural sound effects and a looping chord bed; title, level-clear, game-over and best-score screens

How it is built: axis-separated tile-grid collision, enemies that turn at walls and ledges, checkpoint state snapshots, pooled dust and sparks, and sound generated at start-up.

The web project is in [`Unity6-WebGL/`](Unity6-WebGL/), and the WebGL build is served from [`docs/`](docs/). Rebuild with **Build → WebGL** in the editor, or headless:
```
Unity -batchmode -quit -projectPath Unity6-WebGL -buildTarget WebGL -executeMethod WebGLBuilder.Build -outDir ../docs
```

## Summary:
This project is a replica of the original Mario 2D game, aiming to recreate the nostalgic gaming experience while incorporating modern enhancements and optimizations. It features classic gameplay mechanics, iconic characters, and familiar level designs, offering both a trip down memory lane for long-time fans and an introduction to the timeless charm of Mario for newcomers.

---

## Screenshots:
<img width="1144" alt="Screenshot 2024-02-19 at 8 15 26 PM" src="https://github.com/Prateekkhohal/Mario_2D/assets/111964887/a51556b9-e173-4610-a35b-a3ffdd71fc90">
<img width="1144" alt="Screenshot 2024-02-19 at 8 15 07 PM" src="https://github.com/Prateekkhohal/Mario_2D/assets/111964887/ffa4409d-fb98-4fd1-a563-e101ca93177b">
<img width="1144" alt="Screenshot 2024-02-19 at 8 15 54 PM" src="https://github.com/Prateekkhohal/Mario_2D/assets/111964887/2950c0ee-75fa-409f-812b-09d3bb231ef1">

---

## Video:


https://github.com/Prateekkhohal/Mario_2D/assets/111964887/93bbf2ef-b725-406d-9005-41459b682a83


---

## Key Features:
- Faithful recreation of classic Mario gameplay.
- Retro-inspired graphics and sound effects for an authentic experience.
- Smooth controls and responsive mechanics.
- Hidden secrets and power-ups scattered throughout the game.

---

## How to Play:
1. **Download:** Obtain the game files from the provided link or repository.
2. **Installation:** Follow the installation instructions specific to your platform.
3. **Launch:** Open the game application.
4. **Controls:** Familiarize yourself with the control scheme for movement, jumping, and "B" for Ball Throw.
5. **Enjoy:** Immerse yourself in the nostalgic world of Mario and enjoy the journey!

---

## Contributors:
- Prateek Kumar - Lead Developer
- Web Assets - Graphic Designer,Sound Engineer,Level Designer

---

## Feedback and Support:
Your feedback is valuable in improving the game and providing a better experience for all players. If you encounter any issues, have suggestions for enhancements, or simply want to share your thoughts, please feel free to reach out to us.

We appreciate your support and hope you enjoy playing Mario 2D Replica!
