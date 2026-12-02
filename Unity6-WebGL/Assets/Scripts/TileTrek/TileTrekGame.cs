using System.Collections.Generic;
using UnityEngine;

/// Tile Trek: tile-based side-scrolling platformer. Run, jump, stomp walkers, bump $ crates, reach the flag.
/// Simulation runs in tile units with y pointing down (row 0 = top); rendering flips y.
public class TileTrekGame : MonoBehaviour
{
    // Legend: # ground  B brick  C coin crate  o coin  e walker  P player start  F goal flag  ^ spikes
    static readonly string[][] LEVELS = {
        new[] {
            "                                                                                                          ",
            "                                                                                                          ",
            "                                                                                                          ",
            "                                                                                                          ",
            "                                                                                                          ",
            "                    o o o                                    o o o                                        ",
            "                                                                                                          ",
            "               BCBCB                  BBBB          BBB     BBBBBBB                                       ",
            "                                                                                     ##                   ",
            "                                                                                    ###                   ",
            "                                  e                    e                  e        ####                   ",
            "   P         C           ##            ##       e          ##      o  o  o        #####   e    o     F    ",
            "##########################   ###############   ##############    ##########   #########################   ",
            "##########################^^^###############^^^##############^^^^##########^^^##########################  ",
            "##########################################################################################################"
        },
        new[] {
            "                                                                                                                  ",
            "                                                                                                                  ",
            "                                                     o o o                                                        ",
            "                                                    BBBBBBB                                                       ",
            "                         o                                                                                        ",
            "                        BCB          o o                          o o o                                           ",
            "                                    BBBBB                        BBBBBBB          C B C                   #       ",
            "               BB                                                                                         #       ",
            "                                                                         e                     ##         #       ",
            "            BB          e                    e           BBB          BBBBBB                  ###         #       ",
            "                     ####                  #####                                     e       ####         #       ",
            "   P     ##       e  ####       e    o  o  #####     e          o o           ###   ###     #####    e    #F      ",
            "################  ########   ########   ########   #######    ######   ##########  #####  ######################  ",
            "################^^########^^^########^^^########^^^#######^^^^######^^^##########^^#####^^######################  ",
            "##################################################################################################################"
        },
    };

    class Body { public float x, y, w, h, vx, vy; public bool ground, hitWall; public Transform t; }
    class Enemy : Body { public float dead; }

    enum State { Play, Over, Won }
    State state;
    char[][] map;
    int levelIdx, score, lives = 3;
    Body player; int face = 1; float inv;
    readonly List<Enemy> enemies = new List<Enemy>();
    readonly Dictionary<Vector2Int, GameObject> tiles = new Dictionary<Vector2Int, GameObject>();
    Transform level, hills;
    Camera cam;
    readonly TouchUI ui = new TouchUI { joystick = true }.Button("jump", "JUMP", .87f, .76f, .11f);
    float camX, msgT; string msg = "";
    int Rows => map.Length;
    int Cols { get { int m = 0; foreach (var r in map) m = Mathf.Max(m, r.Length); return m; } }

    static readonly Color GROUND = G.Hex("7a4b2a"), GRASS = G.Hex("4caf50"), BRICK = G.Hex("c0603a"), CRATE = G.Hex("2b9bd6"),
        USED = G.Hex("555566"), COIN = G.Hex("ffd23f"), SPIKE = G.Hex("ccccdd"), ENEMY = G.Hex("8b2fc9"), HERO = G.Hex("ffb000");

    void Start()
    {
        cam = new GameObject("Camera").AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 7.5f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = G.Hex("6b4f8a");
        hills = new GameObject("Hills").transform;
        for (int i = 0; i < 40; i++)
            G.SpriteObj("hill", G.Circle(), new Vector2(i * 7f, -14f), Vector2.one * 9f, G.Hex("5b3f7a"), hills, -10);
        // sky gradient strip, drawn behind everything and parented to the camera
        var sky = G.SpriteObj("sky", G.Square(), new Vector2(0, 3), new Vector2(200, 12), G.Hex("3a2f6b"), cam.transform, -20);
        sky.transform.localPosition = new Vector3(0, 4, 10);
        Load(0);
    }

    void Load(int i)
    {
        if (level) Destroy(level.gameObject);
        level = new GameObject("Level").transform;
        tiles.Clear(); enemies.Clear();
        map = new char[LEVELS[i].Length][];
        for (int y = 0; y < map.Length; y++) map[y] = LEVELS[i][y].ToCharArray();
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < map[y].Length; x++)
            {
                char c = map[y][x];
                if (c == 'P') { player = MakeBody(x + .15f, y + .1f, .69f, .875f); map[y][x] = ' '; }
                else if (c == 'e') { var e = new Enemy { x = x, y = y + .19f, w = .81f, h = .81f, vx = -1.9f }; enemies.Add(e); map[y][x] = ' '; }
            }
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < map[y].Length; x++) BuildTile(x, y);
        // player visuals: body, helmet, visor
        player.t = new GameObject("Player").transform; player.t.SetParent(level);
        G.SpriteObj("body", G.Square(), new Vector2(0, -.1f), new Vector2(.69f, .68f), HERO, player.t, 5);
        G.SpriteObj("helmet", G.Square(), new Vector2(0, .3f), new Vector2(.56f, .3f), G.Hex("2a2a40"), player.t, 6);
        G.SpriteObj("visor", G.Square(), new Vector2(.12f, .08f), new Vector2(.25f, .18f), G.Hex("77eeff"), player.t, 7);
        foreach (var e in enemies)
        {
            e.t = new GameObject("Walker").transform; e.t.SetParent(level);
            G.SpriteObj("body", G.Circle(), Vector2.zero, new Vector2(.85f, .85f), ENEMY, e.t, 4);
            G.SpriteObj("eyeL", G.Square(), new Vector2(-.15f, .15f), Vector2.one * .17f, Color.white, e.t, 5);
            G.SpriteObj("eyeR", G.Square(), new Vector2(.15f, .15f), Vector2.one * .17f, Color.white, e.t, 5);
        }
        camX = 0; state = State.Play;
        msg = "Level " + (i + 1); msgT = 1.5f;
    }

    Body MakeBody(float x, float y, float w, float h) => new Body { x = x, y = y, w = w, h = h };

    char Tile(int x, int y) => (y >= 0 && y < Rows && x >= 0 && x < map[y].Length) ? map[y][x] : ' ';
    static bool Solid(char c) => c == '#' || c == 'B' || c == 'C' || c == 'U';
    static Vector3 W(float x, float y) => new Vector3(x, -y, 0);

    void BuildTile(int x, int y)
    {
        var key = new Vector2Int(x, y);
        if (tiles.TryGetValue(key, out var old)) { Destroy(old); tiles.Remove(key); }
        char c = Tile(x, y);
        if (c == ' ') return;
        var go = new GameObject(c.ToString());
        go.transform.SetParent(level); go.transform.position = W(x + .5f, y + .5f);
        var t = go.transform;
        switch (c)
        {
            case '#':
                G.SpriteObj("g", G.Square(), Vector2.zero, Vector2.one, GROUND, t);
                if (Tile(x, y - 1) != '#') G.SpriteObj("grass", G.Square(), new Vector2(0, .39f), new Vector2(1, .22f), GRASS, t, 1);
                break;
            case 'B':
                G.SpriteObj("b", G.Square(), Vector2.zero, Vector2.one * .94f, BRICK, t);
                G.SpriteObj("m", G.Square(), Vector2.zero, new Vector2(.94f, .06f), G.Hex("6b2e17"), t, 1);
                break;
            case 'C':
                G.SpriteObj("c", G.Square(), Vector2.zero, Vector2.one * .94f, CRATE, t);
                G.SpriteObj("s", G.Circle(), Vector2.zero, Vector2.one * .4f, Color.white, t, 1);
                break;
            case 'U': G.SpriteObj("u", G.Square(), Vector2.zero, Vector2.one * .94f, USED, t); break;
            case 'o': G.SpriteObj("coin", G.Circle(), Vector2.zero, new Vector2(.45f, .62f), COIN, t, 2); break;
            case '^':
                for (int i = 0; i < 3; i++)
                {
                    var s = G.SpriteObj("spike", G.Square(), new Vector2(-.33f + i * .33f, -.4f), Vector2.one * .3f, SPIKE, t, 1);
                    s.transform.localRotation = Quaternion.Euler(0, 0, 45);
                }
                break;
            case 'F':
                G.SpriteObj("pole", G.Square(), new Vector2(0, 2f), new Vector2(.12f, 5f), new Color(.93f, .93f, .93f), t, 1);
                G.SpriteObj("flag", G.Square(), new Vector2(.45f, 4f), new Vector2(.8f, .55f), G.Hex("e83f6f"), t, 2);
                break;
        }
        tiles[key] = go;
    }

    void SetTile(int x, int y, char c) { map[y][x] = c; BuildTile(x, y); }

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
                    o.hitWall = true; return;
                }
                if (o.vy > 0) { o.y = ty - o.h; o.ground = true; }
                else if (o.vy < 0) { o.y = ty + 1; if (isPlayer) Bump(tx, ty); }
                o.vy = 0; return;
            }
    }

    void Bump(int tx, int ty)
    {
        char c = Tile(tx, ty);
        if (c == 'C') { SetTile(tx, ty, 'U'); score += 100; }
        else if (c == 'B') { SetTile(tx, ty, ' '); score += 10; }
        foreach (var e in enemies)
            if (e.dead == 0 && Mathf.Abs(e.x + e.w / 2 - (tx + .5f)) < .9f && Mathf.Abs(e.y + e.h - ty) < .15f) Kill(e);
    }

    void Kill(Enemy e) { e.dead = .4f; score += 200; e.t.localScale = new Vector3(1, .3f, 1); }

    void Hurt()
    {
        if (inv > 0) return;
        lives--;
        if (lives <= 0) { state = State.Over; return; }
        Load(levelIdx);
        msg = "Ouch!"; msgT = 1; inv = 1.5f;
    }

    void Update()
    {
        ui.Update();
        float dt = Mathf.Min(Time.deltaTime, 1 / 30f);
        float viewW = cam.orthographicSize * 2 * cam.aspect;
        if (msgT > 0) msgT -= dt;

        if (state != State.Play)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0) || ui.AnyTap || ui.Down("jump"))
            { score = 0; lives = 3; levelIdx = 0; Load(0); }
            return;
        }

        bool left = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) || ui.Move.x < -.3f;
        bool right = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) || ui.Move.x > .3f;
        bool jump = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W) || ui.Held("jump");
        bool run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Mathf.Abs(ui.Move.x) > .85f;
        var p = player;
        float maxV = run ? 8.1f : 5.6f, acc = p.ground ? 44f : 25f;
        if (left) { p.vx = Mathf.Max(p.vx - acc * dt, -maxV); face = -1; }
        else if (right) { p.vx = Mathf.Min(p.vx + acc * dt, maxV); face = 1; }
        else { float f = (p.ground ? 50f : 9.4f) * dt; p.vx = Mathf.Abs(p.vx) < f ? 0 : p.vx - Mathf.Sign(p.vx) * f; }
        if (jump && p.ground) { p.vy = -17.5f; p.ground = false; }
        if (!jump && p.vy < -6.25f) p.vy = -6.25f;           // variable jump height
        p.vy = Mathf.Min(p.vy + 50f * dt, 22f);
        p.x += p.vx * dt; Collide(p, true, true);
        if (p.x < camX) { p.x = camX; p.vx = 0; }
        p.ground = false; p.y += p.vy * dt; Collide(p, false, true);
        if (inv > 0) inv -= dt;

        // coins, spikes, goal
        for (int ty = Mathf.FloorToInt(p.y); ty <= Mathf.FloorToInt(p.y + p.h); ty++)
            for (int tx = Mathf.FloorToInt(p.x); tx <= Mathf.FloorToInt(p.x + p.w); tx++)
            {
                char c = Tile(tx, ty);
                if (c == 'o') { SetTile(tx, ty, ' '); score += 50; }
                if (c == '^' && p.y + p.h > ty + .45f) { Hurt(); return; }
                if (c == 'F')
                {
                    levelIdx++;
                    if (levelIdx >= LEVELS.Length) { state = State.Won; levelIdx = 0; }
                    else { score += 1000; Load(levelIdx); }
                    return;
                }
            }
        if (p.y > Rows) { Hurt(); return; }

        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            var e = enemies[i];
            if (e.dead != 0)
            {
                e.dead -= dt;
                if (e.dead <= 0) { Destroy(e.t.gameObject); enemies.RemoveAt(i); }
                continue;
            }
            if (e.x - camX > viewW + 2) continue;              // sleep until on screen
            e.hitWall = false; e.x += e.vx * dt; Collide(e, true, false); if (e.hitWall) e.vx *= -1;
            float ahead = e.vx > 0 ? e.x + e.w + .03f : e.x - .03f;
            if (e.ground && !Solid(Tile(Mathf.FloorToInt(ahead), Mathf.FloorToInt(e.y + e.h + .06f)))) e.vx *= -1;   // turn at ledges
            e.ground = false; e.vy = Mathf.Min(e.vy + 50f * dt, 22f); e.y += e.vy * dt; Collide(e, false, false);
            if (e.y > Rows) { e.dead = .01f; continue; }
            if (p.x < e.x + e.w && p.x + p.w > e.x && p.y < e.y + e.h && p.y + p.h > e.y)
            {
                if (p.vy > 0 && p.y + p.h - e.y < .5f) { Kill(e); p.vy = -11.9f; }
                else { Hurt(); return; }
            }
        }

        camX = Mathf.Max(camX, Mathf.Min(p.x - viewW * .4f, Cols - viewW));
        camX = Mathf.Max(camX, 0);
    }

    void LateUpdate()
    {
        if (map == null) return;
        float viewW = cam.orthographicSize * 2 * cam.aspect;
        cam.transform.position = new Vector3(camX + viewW / 2, -Rows / 2f, -10);
        hills.position = new Vector3(camX * .7f, 0, 1);
        if (player?.t)
        {
            player.t.position = W(player.x + player.w / 2, player.y + player.h / 2);
            player.t.localScale = new Vector3(face, 1, 1);
            bool blink = inv > 0 && Mathf.FloorToInt(inv * 10) % 2 == 1;
            player.t.gameObject.SetActive(!blink);
        }
        foreach (var e in enemies)
            if (e.t) e.t.position = W(e.x + e.w / 2, e.y + e.h / 2 + (e.dead != 0 ? .3f : 0));
    }

    void OnGUI()
    {
        if (state == State.Play) ui.Draw();
        float h = Screen.height, w = Screen.width;
        G.Text(new Rect(16, 10, 300, 40), "SCORE " + score, .035f);
        G.Text(new Rect(w * .3f, 10, 300, 40), "LIVES " + lives, .035f);
        G.Text(new Rect(w * .5f, 10, 300, 40), "LEVEL " + (levelIdx + 1), .035f);
        if (msgT > 0) G.Text(new Rect(0, h * .3f, w, h * .1f), msg, .07f, TextAnchor.MiddleCenter);
        if (state == State.Play && levelIdx == 0 && camX < 1 && msgT <= 0)
            G.Text(new Rect(0, h * .1f, w, 40), (TouchUI.Enabled ? "Stick move (push fully to run) · JUMP" : "A D / Left Right move · Space / W jump · Shift run") + " · stomp walkers · bump $ crates · reach the flag", .028f, TextAnchor.UpperCenter);
        if (state != State.Play)
        {
            G.Dim();
            G.Text(new Rect(0, h * .38f, w, h * .1f), state == State.Won ? "YOU WIN!" : "GAME OVER", .08f, TextAnchor.MiddleCenter);
            G.Text(new Rect(0, h * .5f, w, h * .06f), "Score " + score + (TouchUI.Enabled ? " · tap to play again" : " · press Enter / Space to play again"), .035f, TextAnchor.MiddleCenter);
        }
    }
}
