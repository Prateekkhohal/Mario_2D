using System.Collections.Generic;
using UnityEngine;

/// Tile Trek: a tile-based side-scrolling platformer in three hand-built levels.
/// The simulation runs in tile units with y pointing down (row 0 = top); world space is (x, -y).
/// The scene holds only this bootstrap component; the camera, backdrop, particles, audio and level art are built in code.
public class TileTrekGame : MonoBehaviour
{
    enum St { Title, Play, Pause, Clear, Over, Won }

    class Body { public float x, y, w, h, vx, vy; public bool ground, hitWall; }

    class Enemy : Body
    {
        public char type;            // 'e' walker, 'h' hopper, 'w' spiked walker (cannot be stomped)
        public float origin, hopT;
        public bool dead;
        public float deadT;
        public Transform rig;
        public Enemy Copy() => new Enemy
        {
            type = type, x = x, y = y, w = w, h = h, vx = vx, vy = vy, ground = ground, origin = origin, hopT = hopT,
        };
    }

    /// Full restorable state of a level, taken at level start and at every checkpoint.
    class Snap
    {
        public char[][] map;
        public List<Enemy> enemies;
        public float px, py, time, camX;
        public int score, coins;
    }

    struct Floater { public string s; public Vector2 w; public float t; public Color c; }

    class Anim { public Transform t; public int kind; public float phase; public Vector2 size; }   // 0 coin, 1 flag, 2 checkpoint glow

    const float GRAV = 50f, MAX_FALL = 22f, JUMP_V = -17.5f, CUT_V = -6.25f, COYOTE = .1f, JUMP_BUFFER = .12f;

    St st = St.Title;
    char[][] map;
    int cols, levelIdx, score, lives = 3, coins, totalCoins, levelStartScore, best, bonus;
    float time, stateT, fade = 1f, toastT, shake, hitStop, finishT, dustT, runPhase, sx = 1f, sy = 1f, inv, coyote, jumpBuf,
        viewW = 15f, camX, prevBottom;
    bool finishing, newBest;
    string toast = "";
    int face = 1, combo;
    readonly Body p = new Body { w = .7f, h = .9f };
    Snap cp;
    List<Enemy> enemies = new List<Enemy>();
    readonly Dictionary<Vector2Int, GameObject> tiles = new Dictionary<Vector2Int, GameObject>();
    readonly List<Anim> anims = new List<Anim>();
    readonly List<Floater> pops = new List<Floater>();
    Transform level, hero, legL, legR;
    Camera cam;
    readonly TileTrekFx fx = new TileTrekFx();
    readonly TileTrekAudio snd = new TileTrekAudio();
    readonly TileTrekBackdrop bg = new TileTrekBackdrop();
    readonly TouchUI ui = new TouchUI { joystick = true }
        .Button("jump", "JUMP", .87f, .76f, .11f)
        .Button("pause", "II", .95f, .09f, .05f)
        .Button("mute", "SND", .95f, .2f, .05f);

    int Rows => map.Length;
    char Tile(int x, int y) => (y >= 0 && y < map.Length && x >= 0 && x < map[y].Length) ? map[y][x] : ' ';
    static bool Solid(char c) => c == '#' || c == 'B' || c == 'C' || c == 'U';
    Vector3 Feet() => TileTrekArt.W(p.x + p.w * .5f, p.y + p.h);

    void Start()
    {
        cam = new GameObject("Camera").AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 7.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = TileTrekArt.SkyBands[0];
        cam.gameObject.AddComponent<AudioListener>();
        cam.transform.position = new Vector3(0, -7.5f, -10);
        viewW = cam.orthographicSize * 2f * cam.aspect;

        fx.Init();
        snd.Init();
        bg.Build(cam.transform, 200);
        best = PlayerPrefs.GetInt("TileTrek.best", 0);
        Load(0);
    }

    // ---------------- level construction ----------------

    /// Fresh level from the authored map. Resets lives and sets the restart score.
    void Load(int i)
    {
        levelIdx = i;
        lives = 3;
        levelStartScore = score;
        var src = TileTrekLevels.Maps[i];
        map = new char[src.Length][];
        cols = src[0].Length;
        enemies = new List<Enemy>();
        for (int y = 0; y < src.Length; y++) map[y] = src[y].ToCharArray();
        for (int y = 0; y < map.Length; y++)
            for (int x = 0; x < map[y].Length; x++)
            {
                char c = map[y][x];
                if (c == 'P') { p.x = x + .15f; p.y = y + .1f; p.vx = p.vy = 0; map[y][x] = ' '; }
                else if (c == 'e' || c == 'h' || c == 'w')
                {
                    var e = new Enemy { type = c, w = c == 'h' ? .9f : .8f, h = .8f, origin = x, hopT = 1.2f + (x % 3) * .3f };
                    e.x = x + .1f; e.y = y + 1 - e.h; e.vx = c == 'w' ? -2.2f : -1.8f;
                    if (c == 'h') e.vx = 0;
                    enemies.Add(e);
                    map[y][x] = ' ';
                }
            }
        totalCoins = 0;
        foreach (var row in map) foreach (char c in row) if (c == 'o') totalCoins++;
        coins = 0; time = 0; finishing = false; finishT = 0; combo = 0; inv = 0; hitStop = 0;
        cp = Capture();
        BuildLevel();
        camX = 0;
    }

    Snap Capture()
    {
        var s = new Snap { map = CopyMap(map), enemies = enemies.ConvertAll(e => e.Copy()), px = p.x, py = p.y, time = time, camX = camX, score = score, coins = coins };
        return s;
    }

    void Restore(Snap s)
    {
        map = CopyMap(s.map);
        enemies = s.enemies.ConvertAll(e => e.Copy());
        p.x = s.px; p.y = s.py; p.vx = 0; p.vy = 0; p.ground = false;
        time = s.time; score = s.score; coins = s.coins; camX = s.camX;
        combo = 0; finishing = false;
        BuildLevel();
    }

    static char[][] CopyMap(char[][] m)
    {
        var r = new char[m.Length][];
        for (int y = 0; y < m.Length; y++) r[y] = (char[])m[y].Clone();
        return r;
    }

    void BuildLevel()
    {
        if (level) Destroy(level.gameObject);
        level = new GameObject("Level").transform;
        tiles.Clear(); anims.Clear();
        BuildGround();
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < cols; x++)
                if (map[y][x] != '#' && map[y][x] != ' ') BuildTile(x, y);
        foreach (var e in enemies) BuildEnemyRig(e);
        BuildHero();
    }

    /// Ground is drawn as merged runs (one dirt sprite per row segment) so the level has few draw objects.
    void BuildGround()
    {
        for (int y = 0; y < Rows; y++)
        {
            int x = 0;
            while (x < cols)
            {
                if (map[y][x] != '#') { x++; continue; }
                int x0 = x;
                while (x < cols && map[y][x] == '#') x++;
                int len = x - x0;
                G.SpriteObj("dirt", G.Square(), new Vector2(x0 + len * .5f, -(y + .5f)), new Vector2(len, 1), TileTrekArt.Dirt, level, 0);
                int gs = -1;
                for (int cx = x0; cx <= x; cx++)
                {
                    bool top = cx < x && Tile(cx, y - 1) != '#';
                    if (top && gs < 0) gs = cx;
                    if (!top && gs >= 0)
                    {
                        int l = cx - gs;
                        G.SpriteObj("grass", G.Square(), new Vector2(gs + l * .5f, -(y + .11f)), new Vector2(l, .22f), TileTrekArt.Grass, level, 1);
                        G.SpriteObj("gline", G.Square(), new Vector2(gs + l * .5f, -(y + .24f)), new Vector2(l, .06f), TileTrekArt.GrassLine, level, 1);
                        gs = -1;
                    }
                }
            }
        }
    }

    void BuildTile(int x, int y)
    {
        var key = new Vector2Int(x, y);
        if (tiles.TryGetValue(key, out var old)) { Destroy(old); tiles.Remove(key); }
        char c = Tile(x, y);
        if (c == ' ' || c == '#') return;
        var go = new GameObject(c.ToString());
        go.transform.SetParent(level, false);
        go.transform.position = TileTrekArt.W(x + .5f, y + .5f);
        var t = go.transform;
        switch (c)
        {
            case 'B':
                G.SpriteObj("b", G.Square(), Vector2.zero, Vector2.one * .94f, TileTrekArt.Brick, t, 1);
                G.SpriteObj("m", G.Square(), new Vector2(0, -.3f), new Vector2(.94f, .06f), TileTrekArt.Mortar, t, 2);
                G.SpriteObj("m2", G.Square(), new Vector2(0, .3f), new Vector2(.94f, .06f), TileTrekArt.Mortar, t, 2);
                break;
            case 'C':
                G.SpriteObj("c", G.Square(), Vector2.zero, Vector2.one * .94f, TileTrekArt.CrateC, t, 1);
                G.SpriteObj("edge", G.Square(), Vector2.zero, Vector2.one * .72f, TileTrekArt.CrateDark, t, 2);
                G.SpriteObj("dot", G.Circle(), Vector2.zero, Vector2.one * .3f, TileTrekArt.Pole, t, 3);
                break;
            case 'U':
                G.SpriteObj("u", G.Square(), Vector2.zero, Vector2.one * .94f, TileTrekArt.Used, t, 1);
                break;
            case 'o':
                var coin = G.SpriteObj("coin", G.Circle(), Vector2.zero, new Vector2(.44f, .6f), TileTrekArt.Coin, t, 3);
                G.SpriteObj("shine", G.Circle(), new Vector2(-.08f, .14f), Vector2.one * .14f, Color.white, t, 4);
                anims.Add(new Anim { t = coin.transform, kind = 0, phase = Random.value * 6.28f, size = new Vector2(.44f, .6f) });
                break;
            case '^':
                for (int i = 0; i < 3; i++)
                {
                    var s = G.SpriteObj("spike", G.Square(), new Vector2(-.33f + i * .33f, -.38f), Vector2.one * .3f, TileTrekArt.Spike, t, 2);
                    s.transform.localRotation = Quaternion.Euler(0, 0, 45);
                }
                break;
            case 'F':
                G.SpriteObj("pole", G.Square(), new Vector2(0, 2.1f), new Vector2(.12f, 5.2f), TileTrekArt.Pole, t, 2);
                var cloth = G.SpriteObj("flag", G.Square(), new Vector2(.44f, 4.1f), new Vector2(.8f, .5f), TileTrekArt.Flag, t, 3);
                anims.Add(new Anim { t = cloth.transform, kind = 1, phase = 0, size = new Vector2(.8f, .5f) });
                break;
            case 'K':
            case 'k':
                G.SpriteObj("pole", G.Square(), new Vector2(0, .25f), new Vector2(.1f, 1.5f), TileTrekArt.Pole, t, 2);
                G.SpriteObj("flag", G.Square(), new Vector2(.19f, .85f), new Vector2(.36f, .26f), c == 'k' ? TileTrekArt.CheckOn : TileTrekArt.CheckOff, t, 3);
                if (c == 'k')
                {
                    var glow = G.SpriteObj("glow", G.Circle(), new Vector2(0, -.1f), Vector2.one * 1.3f, new Color(TileTrekArt.CheckOn.r, TileTrekArt.CheckOn.g, TileTrekArt.CheckOn.b, .22f), t, 1);
                    anims.Add(new Anim { t = glow.transform, kind = 2, phase = 0, size = Vector2.one * 1.3f });
                }
                break;
            case 'S':
                G.SpriteObj("post", G.Square(), new Vector2(0, -.1f), new Vector2(.08f, .8f), TileTrekArt.SignPost, t, 2);
                G.SpriteObj("board", G.Square(), new Vector2(0, .3f), new Vector2(.7f, .46f), TileTrekArt.SignWood, t, 3);
                G.SpriteObj("stem", G.Square(), new Vector2(0, .22f), new Vector2(.09f, .24f), TileTrekArt.Ink, t, 4);
                var head = G.SpriteObj("head", G.Square(), new Vector2(0, .38f), new Vector2(.2f, .2f), TileTrekArt.Ink, t, 4);
                head.transform.localRotation = Quaternion.Euler(0, 0, 45);
                break;
        }
        tiles[key] = go;
    }

    void SetTile(int x, int y, char c) { map[y][x] = c; BuildTile(x, y); }

    void BuildEnemyRig(Enemy e)
    {
        var r = new GameObject("Enemy " + e.type).transform;
        r.SetParent(level, false);
        e.rig = r;
        switch (e.type)
        {
            case 'h':
                G.SpriteObj("body", G.Circle(), new Vector2(0, .36f), new Vector2(.92f, .72f), TileTrekArt.Hopper, r, 4);
                G.SpriteObj("eyeL", G.Circle(), new Vector2(-.2f, .46f), Vector2.one * .22f, Color.white, r, 5);
                G.SpriteObj("eyeR", G.Circle(), new Vector2(.2f, .46f), Vector2.one * .22f, Color.white, r, 5);
                G.SpriteObj("pupilL", G.Square(), new Vector2(-.18f, .45f), Vector2.one * .1f, TileTrekArt.Ink, r, 6);
                G.SpriteObj("pupilR", G.Square(), new Vector2(.22f, .45f), Vector2.one * .1f, TileTrekArt.Ink, r, 6);
                G.SpriteObj("mouth", G.Square(), new Vector2(0, .2f), new Vector2(.36f, .08f), TileTrekArt.Ink, r, 5);
                break;
            case 'w':
                G.SpriteObj("body", G.Square(), new Vector2(0, .24f), new Vector2(.84f, .48f), TileTrekArt.SpikedBody, r, 4);
                foreach (float sx in new[] { -.3f, 0f, .3f })
                {
                    var s = G.SpriteObj("spike", G.Square(), new Vector2(sx, .5f), Vector2.one * .22f, TileTrekArt.SpikeRed, r, 4);
                    s.transform.localRotation = Quaternion.Euler(0, 0, 45);
                }
                G.SpriteObj("eyeL", G.Square(), new Vector2(-.18f, .26f), Vector2.one * .16f, TileTrekArt.SpikeRed, r, 5);
                G.SpriteObj("eyeR", G.Square(), new Vector2(.18f, .26f), Vector2.one * .16f, TileTrekArt.SpikeRed, r, 5);
                break;
            default:
                G.SpriteObj("body", G.Circle(), new Vector2(0, .31f), new Vector2(.84f, .62f), TileTrekArt.Walker, r, 4);
                G.SpriteObj("eyeL", G.Circle(), new Vector2(-.17f, .4f), Vector2.one * .2f, Color.white, r, 5);
                G.SpriteObj("eyeR", G.Circle(), new Vector2(.17f, .4f), Vector2.one * .2f, Color.white, r, 5);
                G.SpriteObj("pupilL", G.Square(), new Vector2(-.14f, .39f), Vector2.one * .09f, TileTrekArt.Ink, r, 6);
                G.SpriteObj("pupilR", G.Square(), new Vector2(.2f, .39f), Vector2.one * .09f, TileTrekArt.Ink, r, 6);
                break;
        }
    }

    void BuildHero()
    {
        hero = new GameObject("Hero").transform;
        hero.SetParent(level, false);
        G.SpriteObj("body", G.Circle(), new Vector2(0, .36f), new Vector2(.7f, .66f), TileTrekArt.Hero, hero, 7);
        G.SpriteObj("helmet", G.Square(), new Vector2(0, .66f), new Vector2(.52f, .26f), TileTrekArt.HeroDark, hero, 8);
        G.SpriteObj("visor", G.Square(), new Vector2(.12f, .62f), new Vector2(.22f, .1f), TileTrekArt.Visor, hero, 9);
        legL = G.SpriteObj("legL", G.Square(), new Vector2(-.14f, .08f), new Vector2(.17f, .16f), TileTrekArt.HeroDark, hero, 6).transform;
        legR = G.SpriteObj("legR", G.Square(), new Vector2(.14f, .08f), new Vector2(.17f, .16f), TileTrekArt.HeroDark, hero, 6).transform;
    }

    // ---------------- helpers ----------------

    void Toast(string s) { toast = s; toastT = 1.8f; }

    void Pop(string s, Vector2 w, Color c) { pops.Add(new Floater { s = s, w = w, t = 1f, c = c }); }

    bool Confirm() =>
        Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0) ||
        ui.AnyTap || ui.Down("jump");

    void SaveBest()
    {
        if (score <= best) return;
        best = score;
        newBest = true;
        PlayerPrefs.SetInt("TileTrek.best", best);
        PlayerPrefs.Save();
    }

    void BeginLevel(int i)
    {
        Load(i);
        st = St.Play;
        stateT = 0;
        fade = .7f;
        Toast(TileTrekLevels.Names[i]);
        snd.StartMusic();
    }

    void StartRun()
    {
        score = 0;
        newBest = false;
        BeginLevel(0);
    }

    void ToTitle()
    {
        st = St.Title;
        stateT = 0;
        score = 0;
        newBest = false;
        fade = .6f;
        Load(0);
    }

    void PauseGame()
    {
        st = St.Pause;
        stateT = 0;
        snd.Play(TTSfx.Pause, .6f);
        snd.SetMusicPaused(true);
    }

    void ResumeGame()
    {
        st = St.Play;
        stateT = 0;
        snd.SetMusicPaused(false);
    }

    void Finish()
    {
        finishing = true;
        finishT = 1.2f;
        snd.Play(TTSfx.Clear, .6f);
        foreach (var c in new[] { TileTrekArt.Coin, TileTrekArt.Flag, TileTrekArt.CheckOn, TileTrekArt.Hopper })
            fx.Burst(V2(p.x, p.y), 12, c, 5f, .24f, 1.1f, new Vector2(0, 2.5f), -7f);
    }

    static Vector2 V2(float x, float y) => new Vector2(x, -y);

    void LevelClear()
    {
        bonus = Mathf.Max(0, Mathf.RoundToInt((TileTrekLevels.ParSeconds[levelIdx] - time) * 5f));
        score += bonus;
        st = St.Clear;
        stateT = 0;
        snd.Play(TTSfx.Clear, .4f, 1.1f);
        SaveBest();
    }

    void WinGame()
    {
        st = St.Won;
        stateT = 0;
        SaveBest();
        fade = .5f;
    }

    void GameOver()
    {
        st = St.Over;
        stateT = 0;
        snd.Play(TTSfx.Death);
        SaveBest();
    }

    void Hurt()
    {
        if (inv > 0 || finishing) return;
        lives--;
        shake = .35f;
        hitStop = .1f;
        snd.Play(TTSfx.Hurt, .7f);
        fx.Burst(V2(p.x + p.w * .5f, p.y + p.h * .5f), 10, TileTrekArt.Hero, 4f, .22f, .5f, new Vector2(0, 1f), -12f);
        if (lives <= 0) { GameOver(); return; }
        Restore(cp);
        inv = 1.4f;
        Toast("Ouch!  " + lives + (lives == 1 ? " life left" : " lives left"));
    }

    void KillEnemy(Enemy e, bool stomp)
    {
        e.dead = true;
        e.deadT = .35f;
        int pts = stomp ? 200 << Mathf.Min(combo, 3) : 200;
        if (stomp) combo++;
        score += pts;
        Pop("+" + pts, V2(e.x + e.w * .5f, e.y), TileTrekArt.Coin);
        fx.Burst(V2(e.x + e.w * .5f, e.y + e.h * .5f), 8, e.type == 'h' ? TileTrekArt.Hopper : TileTrekArt.Walker, 3f, .22f, .45f, new Vector2(0, 1.5f), -9f);
        snd.Play(TTSfx.Stomp, .7f, 1f + .08f * Mathf.Min(combo, 4));
        if (stomp) hitStop = Mathf.Max(hitStop, .04f);
        shake = Mathf.Max(shake, .08f);
    }

    void Bump(int tx, int ty)
    {
        char c = Tile(tx, ty);
        if (c == 'C')
        {
            SetTile(tx, ty, 'U');
            score += 100; coins++;
            Pop("+100", V2(tx + .5f, ty), TileTrekArt.Coin);
            fx.Burst(V2(tx + .5f, ty + .2f), 5, TileTrekArt.Coin, 3f, .2f, .4f, new Vector2(0, 1f), -6f);
            snd.Play(TTSfx.Coin, .6f);
        }
        else if (c == 'B')
        {
            SetTile(tx, ty, ' ');
            score += 10;
            fx.Burst(V2(tx + .5f, ty + .5f), 9, TileTrekArt.Brick, 3.5f, .2f, .5f, new Vector2(0, .5f), -14f);
            snd.Play(TTSfx.Break, .6f);
        }
        else snd.Play(TTSfx.Bump, .35f);
        foreach (var e in enemies)
            if (!e.dead && e.type != 'w' && e.x + e.w > tx && e.x < tx + 1 && Mathf.Abs(e.y + e.h - ty) < .15f)
                KillEnemy(e, false);
    }

    // Axis-separated AABB vs tile-grid collision.
    void Collide(Body o, bool xAxis, bool isPlayer)
    {
        int x0 = Mathf.FloorToInt(o.x), x1 = Mathf.FloorToInt(o.x + o.w - .001f);
        int y0 = Mathf.FloorToInt(o.y), y1 = Mathf.FloorToInt(o.y + o.h - .001f);
        for (int ty = y0; ty <= y1; ty++)
            for (int tx = x0; tx <= x1; tx++)
            {
                if (!Solid(Tile(tx, ty))) continue;
                if (xAxis)
                {
                    if (o.vx > 0) o.x = tx - o.w; else if (o.vx < 0) o.x = tx + 1;
                    o.hitWall = true;
                    return;
                }
                if (o.vy > 0) { o.y = ty - o.h; o.ground = true; }
                else if (o.vy < 0) { o.y = ty + 1; if (isPlayer) Bump(tx, ty); }
                o.vy = 0;
                return;
            }
    }

    // ---------------- simulation ----------------

    void Simulate(float dt)
    {
        if (hitStop > 0) { hitStop -= dt; return; }
        time += dt;
        if (inv > 0) inv -= dt;

        bool left = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A);
        bool right = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D);
        bool jumpDown = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || ui.Down("jump");
        bool jumpHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) || ui.Held("jump");
        bool run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Mathf.Abs(ui.Move.x) > .85f;
        float dir = (right ? 1f : 0f) - (left ? 1f : 0f);
        if (dir == 0 && Mathf.Abs(ui.Move.x) > .15f) dir = ui.Move.x;
        if (finishing) { dir = 0; jumpDown = false; jumpHeld = false; }
        if (dir != 0) face = dir > 0 ? 1 : -1;

        // horizontal: accelerate toward target speed, skid when reversing, decelerate to rest
        float maxV = run ? 8.2f : 5.5f;
        if (dir != 0)
        {
            float target = dir * maxV;
            bool skid = Mathf.Abs(p.vx) > .5f && Mathf.Sign(p.vx) != Mathf.Sign(target);
            float acc = (p.ground ? 46f : 24f) * (skid ? 2.2f : 1f) * Mathf.Lerp(1.5f, .8f, Mathf.Abs(p.vx) / maxV);
            p.vx = Mathf.MoveTowards(p.vx, target, acc * dt);
        }
        else p.vx = Mathf.MoveTowards(p.vx, 0, (p.ground ? 56f : 9f) * dt);

        // jump: buffered press, coyote time, variable height
        if (jumpDown) jumpBuf = JUMP_BUFFER; else jumpBuf -= dt;
        if (p.ground) coyote = COYOTE; else coyote -= dt;
        if (jumpBuf > 0 && coyote > 0)
        {
            p.vy = JUMP_V; p.ground = false; jumpBuf = 0; coyote = 0;
            sx = .74f; sy = 1.3f;
            fx.Burst(Feet2(), 5, TileTrekArt.DustCol, 2.2f, .2f, .35f, new Vector2(0, .8f), -3f);
            snd.Play(TTSfx.Jump, .55f);
        }
        if (!jumpHeld && p.vy < CUT_V) p.vy = CUT_V;
        float g = (jumpHeld && Mathf.Abs(p.vy) < 2.5f) ? GRAV * .68f : GRAV;   // hang time at the apex
        p.vy = Mathf.Min(p.vy + g * dt, MAX_FALL);

        // move x, then y
        p.x += p.vx * dt; Collide(p, true, true);
        if (p.x < camX) { p.x = camX; p.vx = 0; }
        bool wasGround = p.ground;
        prevBottom = p.y + p.h;
        float landVy = p.vy;
        p.ground = false; p.y += p.vy * dt; Collide(p, false, true);
        if (p.ground && !wasGround && landVy > 4f)
        {
            sx = 1.3f; sy = .72f;
            fx.Burst(Feet2(), 7, TileTrekArt.DustCol, 2.6f, .24f, .4f, new Vector2(0, .4f), -2f);
            snd.Play(TTSfx.Land, .3f + .5f * Mathf.Clamp01(landVy / 14f));
        }
        if (p.ground)
        {
            combo = 0;
            if (Mathf.Abs(p.vx) > 4f)
            {
                dustT -= dt;
                if (dustT <= 0)
                {
                    dustT = .11f;
                    fx.Burst(Feet2(), 1, TileTrekArt.DustCol, .6f, .18f, .3f, new Vector2(-face * 1.2f, .5f), -1.5f);
                }
            }
            runPhase += Mathf.Abs(p.vx) * dt * 1.3f;
        }

        // coins, crate/brick hazards, checkpoints, goal
        int x0 = Mathf.FloorToInt(p.x), x1 = Mathf.FloorToInt(p.x + p.w - .001f);
        int y0 = Mathf.FloorToInt(p.y), y1 = Mathf.FloorToInt(p.y + p.h - .001f);
        for (int ty = y0; ty <= y1; ty++)
            for (int tx = x0; tx <= x1; tx++)
            {
                char c = Tile(tx, ty);
                if (c == 'o')
                {
                    SetTile(tx, ty, ' ');
                    coins++; score += 50;
                    fx.Burst(V2(tx + .5f, ty + .5f), 4, TileTrekArt.Coin, 2.5f, .16f, .35f, Vector2.zero, 0f);
                    snd.Play(TTSfx.Coin, .45f, 1f + .03f * Mathf.Min(coins, 10));
                }
                else if (c == '^' && !finishing && inv <= 0 && p.y + p.h > ty + .45f)
                {
                    Hurt();
                    return;
                }
                else if (c == 'K')
                {
                    SetTile(tx, ty, 'k');
                    cp = Capture();
                    Toast("Checkpoint");
                    snd.Play(TTSfx.Check, .6f);
                    fx.Burst(V2(tx + .5f, ty + .5f), 14, TileTrekArt.CheckOn, 4f, .2f, .6f, new Vector2(0, 1.5f), -3f);
                }
                else if (c == 'F' && !finishing)
                {
                    Finish();
                }
            }
        if (!finishing && p.y > Rows + 1) { Hurt(); return; }   // fell into a pit
        if (finishing)
        {
            finishT -= dt;
            if (finishT <= 0) LevelClear();
            return;
        }

        // enemies: walkers and spiked walkers turn at walls and ledges, hoppers telegraph then hop in place
        float range = viewW * 1.2f + 4f;
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            var e = enemies[i];
            if (e.dead)
            {
                e.deadT -= dt;
                if (e.deadT <= 0)
                {
                    if (e.rig) Destroy(e.rig.gameObject);
                    enemies.RemoveAt(i);
                }
                continue;
            }
            if (Mathf.Abs(e.x - p.x) > range) continue;
            if (e.type == 'h')
            {
                if (e.ground)
                {
                    e.hopT -= dt;
                    if (e.hopT <= 0) { e.vy = -13f; e.ground = false; e.hopT = 1.7f; }
                }
            }
            else
            {
                e.hitWall = false;
                e.x += e.vx * dt; Collide(e, true, false);
                if (e.hitWall) e.vx = -e.vx;
                if (e.type == 'w' && Mathf.Abs(e.x - e.origin) > 2.2f) e.vx = Mathf.Sign(e.origin - e.x) * Mathf.Abs(e.vx);
                if (e.ground)
                {
                    float ahead = e.vx > 0 ? e.x + e.w + .03f : e.x - .03f;
                    if (!Solid(Tile(Mathf.FloorToInt(ahead), Mathf.FloorToInt(e.y + e.h + .06f)))) e.vx = -e.vx;
                }
            }
            e.ground = false;
            e.vy = Mathf.Min(e.vy + GRAV * dt, MAX_FALL);
            e.y += e.vy * dt; Collide(e, false, false);
            if (e.y > Rows + 1) { e.dead = true; e.deadT = 0; continue; }

            if (p.x < e.x + e.w && p.x + p.w > e.x && p.y < e.y + e.h && p.y + p.h > e.y)
            {
                bool stomp = e.type != 'w' && p.vy > 0 && prevBottom <= e.y + .3f;
                if (stomp)
                {
                    KillEnemy(e, true);
                    p.vy = jumpHeld ? -15.5f : -11.8f;
                    fx.Burst(Feet2(), 3, TileTrekArt.DustCol, 2f, .18f, .3f, Vector2.zero, -2f);
                }
                else { Hurt(); return; }
            }
        }
    }

    Vector2 Feet2() => new Vector2(p.x + p.w * .5f, -(p.y + p.h));

    void Update()
    {
        ui.Update();
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        if (cam) viewW = cam.orthographicSize * 2f * cam.aspect;
        stateT += dt;
        fade = Mathf.MoveTowards(fade, 0f, dt * 2f);
        toastT -= dt;
        fx.Update(dt);
        UpdatePops(dt);

        if (Input.GetKeyDown(KeyCode.M) || ui.Down("mute"))
        {
            snd.ToggleMute();
            Toast(snd.Muted ? "Sound off" : "Sound on");
        }

        switch (st)
        {
            case St.Title:
                if (Confirm()) StartRun();
                break;
            case St.Play:
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P) || ui.Down("pause")) PauseGame();
                else Simulate(dt);
                break;
            case St.Pause:
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P) || ui.Down("pause") || Confirm()) ResumeGame();
                else if (Input.GetKeyDown(KeyCode.R))
                {
                    score = levelStartScore;
                    BeginLevel(levelIdx);
                }
                break;
            case St.Clear:
                if (stateT > 1f && Confirm())
                {
                    if (levelIdx + 1 < TileTrekLevels.Maps.Length) BeginLevel(levelIdx + 1);
                    else WinGame();
                }
                break;
            case St.Over:
                if (stateT > .8f && Confirm())
                {
                    score = levelStartScore;
                    newBest = false;
                    BeginLevel(levelIdx);
                }
                break;
            case St.Won:
                if (stateT > 1f && Confirm()) ToTitle();
                break;
        }

        // camera leads the hero slightly in the facing direction, clamped to the level
        float target = p.x + p.w * .5f + face * viewW * .1f - viewW * .5f;
        camX = Mathf.Lerp(camX, target, 1f - Mathf.Exp(-6f * dt));
        camX = Mathf.Clamp(camX, 0f, Mathf.Max(0f, cols - viewW));
    }

    void UpdatePops(float dt)
    {
        for (int i = pops.Count - 1; i >= 0; i--)
        {
            var q = pops[i];
            q.t -= dt;
            q.w.y += dt * 1.2f;
            pops[i] = q;
            if (q.t <= 0) pops.RemoveAt(i);
        }
    }

    void OnApplicationFocus(bool focus)
    {
        if (!focus && st == St.Play) PauseGame();
    }

    // ---------------- visuals ----------------

    void LateUpdate()
    {
        if (map == null || !cam) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        shake = Mathf.MoveTowards(shake, 0f, dt * 1.6f);
        Vector2 sh = shake > 0 ? Random.insideUnitCircle * shake * .35f : Vector2.zero;
        cam.transform.position = new Vector3(camX + viewW * .5f + sh.x, -Rows * .5f + sh.y, -10f);
        bg.Scroll(camX);

        // hero: squash and stretch springs toward an air-stretch target; impacts set the scale directly
        float airStretch = Mathf.Clamp(-p.vy * .02f, -.15f, .2f);
        float tSy = p.ground ? 1f : 1f + airStretch;
        float tSx = p.ground ? 1f : 1f - airStretch * .6f;
        float k = 1f - Mathf.Exp(-14f * dt);
        sx = Mathf.Lerp(sx, tSx, k);
        sy = Mathf.Lerp(sy, tSy, k);
        float breathe = p.ground && Mathf.Abs(p.vx) < .1f ? 1f + .025f * Mathf.Sin(Time.time * 4f) : 1f;
        hero.position = Feet();
        hero.localScale = new Vector3(sx * face, sy * breathe, 1f);
        float step = p.ground ? Mathf.Sin(runPhase) : 0f;
        legL.localPosition = new Vector3(-.14f, .08f + .06f * Mathf.Max(0f, step), 0f);
        legR.localPosition = new Vector3(.14f, .08f + .06f * Mathf.Max(0f, -step), 0f);
        hero.gameObject.SetActive(!(inv > 0 && Mathf.FloorToInt(inv * 12f) % 2 == 0) || st != St.Play);

        foreach (var e in enemies)
        {
            if (!e.rig) continue;
            e.rig.position = TileTrekArt.W(e.x + e.w * .5f, e.y + e.h);
            float ex = 1f, ey = 1f;
            if (e.dead) { ey = .25f; ex = 1.3f; }
            else if (e.type == 'h')
            {
                if (e.ground && e.hopT < .4f) { float q = 1f - e.hopT / .4f; ey = 1f - .3f * q; ex = 1f + .25f * q; }
                else if (!e.ground) ey = 1.15f;
            }
            float facing = e.vx < 0 ? -1f : 1f;
            e.rig.localScale = new Vector3(facing * ex, ey, 1f);
        }

        foreach (var a in anims)
        {
            if (!a.t) continue;
            if (a.kind == 0)
            {
                float w = .25f + .75f * Mathf.Abs(Mathf.Cos(Time.time * 3.2f + a.phase));
                a.t.localScale = new Vector3(a.size.x * w, a.size.y, 1f);
            }
            else if (a.kind == 1)
            {
                a.t.localScale = new Vector3(a.size.x * (.85f + .15f * Mathf.Sin(Time.time * 5f)), a.size.y, 1f);
            }
            else
            {
                float pulse = 1f + .08f * Mathf.Sin(Time.time * 4f);
                a.t.localScale = new Vector3(a.size.x * pulse, a.size.y * pulse, 1f);
            }
        }
    }

    // ---------------- UI ----------------

    static void Panel(Rect r, float a)
    {
        var old = GUI.color;
        GUI.color = new Color(.06f, .04f, .12f, a);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnGUI()
    {
        if (cam == null) return;
        float w = Screen.width, h = Screen.height;

        if (st == St.Title) { G.Dim(.4f); }
        else if (st == St.Pause || st == St.Clear || st == St.Over || st == St.Won) { G.Dim(st == St.Pause ? .55f : .5f); }

        ui.Draw();

        // floating score text anchored to world positions
        for (int i = 0; i < pops.Count; i++)
        {
            var q = pops[i];
            Vector3 sp = cam.WorldToScreenPoint(new Vector3(q.w.x, q.w.y, 0));
            G.Text(new Rect(sp.x - 100, h - sp.y - 20, 200, 40), q.s, .032f, TextAnchor.MiddleCenter,
                new Color(q.c.r, q.c.g, q.c.b, Mathf.Clamp01(q.t * 2f)));
        }

        switch (st)
        {
            case St.Title: DrawTitle(w, h); break;
            case St.Play:
            case St.Pause: DrawHud(w, h); break;
            case St.Clear: DrawClear(w, h); break;
            case St.Over: DrawOver(w, h); break;
            case St.Won: DrawWon(w, h); break;
        }

        if (st == St.Pause)
        {
            G.Text(new Rect(0, h * .36f, w, h * .12f), "PAUSED", .09f, TextAnchor.MiddleCenter, TileTrekArt.Coin);
            G.Text(new Rect(0, h * .5f, w, h * .05f), "Esc / P resume  ·  R restart level  ·  M sound", .03f, TextAnchor.MiddleCenter);
        }

        if (fade > 0) G.Dim(fade);
    }

    void DrawTitle(float w, float h)
    {
        G.Text(new Rect(0, h * .14f, w, h * .16f), "TILE TREK", .14f, TextAnchor.MiddleCenter, TileTrekArt.Coin);
        G.Text(new Rect(0, h * .31f, w, h * .05f), "a tile platformer in three levels", .03f, TextAnchor.MiddleCenter);
        float a = .65f + .35f * Mathf.Sin(Time.unscaledTime * 3.5f);
        G.Text(new Rect(0, h * .45f, w, h * .06f),
            TouchUI.Enabled ? "Tap to start" : "Press Enter, Space or click to start", .04f, TextAnchor.MiddleCenter, new Color(1, 1, 1, a));
        G.Text(new Rect(0, h * .56f, w, h * .04f), "BEST  " + best, .03f, TextAnchor.MiddleCenter, TileTrekArt.Coin);

        Panel(new Rect(w * .14f, h * .68f, w * .72f, h * .2f), .5f);
        string l1 = TouchUI.Enabled
            ? "Left stick move (push fully to run)  ·  JUMP button (hold higher)"
            : "A D / arrows move  ·  Shift runs  ·  Space or W jumps (hold higher)";
        G.Text(new Rect(0, h * .71f, w, h * .05f), l1, .026f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .77f, w, h * .05f), "Stomp walkers and hoppers from above. Spiked walkers cannot be stomped.", .026f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .83f, w, h * .05f), "Checkpoints keep your progress.  Collect coins.  Reach the flag.", .026f, TextAnchor.MiddleCenter);
    }

    void DrawHud(float w, float h)
    {
        Panel(new Rect(0, 0, w, h * .075f), .45f);
        G.Text(new Rect(w * .02f, h * .012f, w * .3f, h * .05f), "SCORE " + score, .034f, TextAnchor.UpperLeft, TileTrekArt.Coin);
        G.Text(new Rect(w * .3f, h * .012f, w * .4f, h * .05f), (levelIdx + 1) + "  " + TileTrekLevels.Names[levelIdx].ToUpper(),
            .034f, TextAnchor.UpperCenter);
        int secs = Mathf.FloorToInt(time);
        G.Text(new Rect(w * .6f, h * .012f, w * .38f, h * .05f),
            "COINS " + coins + "/" + totalCoins + "   " + (secs / 60) + ":" + (secs % 60).ToString("00"), .034f, TextAnchor.UpperRight);

        var old = GUI.color;
        var tex = G.Circle().texture;
        for (int i = 0; i < 3; i++)
        {
            GUI.color = i < lives ? TileTrekArt.Hero : new Color(1, 1, 1, .2f);
            float d = h * .03f;
            GUI.DrawTexture(new Rect(w * .02f + i * (d + 6f), h * .085f, d, d), tex);
        }
        GUI.color = old;

        if (time < 9f && st == St.Play)
        {
            float a = Mathf.Clamp01((9f - time) / 2f);
            G.Text(new Rect(0, h * .89f, w, h * .05f), TileTrekLevels.Tips[levelIdx], .026f, TextAnchor.MiddleCenter, new Color(1, 1, 1, a));
        }
        if (toastT > 0)
        {
            G.Text(new Rect(0, h * .2f, w, h * .1f), toast, .055f, TextAnchor.MiddleCenter, new Color(1, 1, 1, Mathf.Clamp01(toastT * 2f)));
        }
    }

    void DrawClear(float w, float h)
    {
        Panel(new Rect(w * .25f, h * .22f, w * .5f, h * .56f), .6f);
        G.Text(new Rect(0, h * .26f, w, h * .1f), "LEVEL CLEAR", .075f, TextAnchor.MiddleCenter, TileTrekArt.Coin);
        int secs = Mathf.FloorToInt(time);
        G.Text(new Rect(0, h * .4f, w, h * .05f), "Time  " + (secs / 60) + ":" + (secs % 60).ToString("00") + "      Time bonus  +" + bonus, .032f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .47f, w, h * .05f), "Coins  " + coins + " / " + totalCoins, .032f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .54f, w, h * .06f), "Score  " + score, .045f, TextAnchor.MiddleCenter, TileTrekArt.Coin);
        if (stateT > 1f)
        {
            bool last = levelIdx + 1 >= TileTrekLevels.Maps.Length;
            G.Text(new Rect(0, h * .65f, w, h * .05f), last ? "Press Enter or tap to finish the run" : "Press Enter or tap for the next level",
                .03f, TextAnchor.MiddleCenter);
        }
    }

    void DrawOver(float w, float h)
    {
        G.Text(new Rect(0, h * .3f, w, h * .12f), "OUT OF LIVES", .08f, TextAnchor.MiddleCenter, TileTrekArt.SpikeRed);
        G.Text(new Rect(0, h * .46f, w, h * .06f), "Score " + score + "   ·   Best " + best, .04f, TextAnchor.MiddleCenter);
        if (newBest) G.Text(new Rect(0, h * .53f, w, h * .05f), "NEW BEST!", .032f, TextAnchor.MiddleCenter, TileTrekArt.Coin);
        if (stateT > .8f)
            G.Text(new Rect(0, h * .62f, w, h * .05f), "Press Enter, Space or tap to retry " + TileTrekLevels.Names[levelIdx], .03f, TextAnchor.MiddleCenter);
    }

    void DrawWon(float w, float h)
    {
        G.Text(new Rect(0, h * .26f, w, h * .12f), "ALL LEVELS CLEAR", .08f, TextAnchor.MiddleCenter, TileTrekArt.Coin);
        G.Text(new Rect(0, h * .42f, w, h * .06f), "Final score  " + score, .045f, TextAnchor.MiddleCenter);
        G.Text(new Rect(0, h * .5f, w, h * .05f), "Best  " + best, .035f, TextAnchor.MiddleCenter);
        if (newBest) G.Text(new Rect(0, h * .57f, w, h * .05f), "NEW BEST!", .032f, TextAnchor.MiddleCenter, TileTrekArt.CheckOn);
        if (stateT > 1f) G.Text(new Rect(0, h * .66f, w, h * .05f), "Press Enter, Space or tap for the title", .03f, TextAnchor.MiddleCenter);
    }
}
