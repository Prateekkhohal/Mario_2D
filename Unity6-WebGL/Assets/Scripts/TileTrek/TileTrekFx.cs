using System.Collections.Generic;
using UnityEngine;

/// Shared palette and coordinate helpers for Tile Trek. One sunset palette: warm sky, cool purple silhouettes,
/// saturated accents (hero orange, coin yellow, checkpoint cyan) that stand out against the dark hills.
public static class TileTrekArt
{
    public static readonly Color[] SkyBands = {
        G.Hex("241a3f"), G.Hex("34205a"), G.Hex("552c74"), G.Hex("8a3b7e"), G.Hex("d15f7a"), G.Hex("ff9e73"),
    };
    public static readonly Color Sun = G.Hex("ffe7a3"), FarHill = G.Hex("4a2a62"), MidHill = G.Hex("3a2355"),
        Bush = G.Hex("2a1d45"), Cloud = new Color(1f, .92f, .98f, .16f);

    public static readonly Color Hero = G.Hex("ff9f1c"), HeroDark = G.Hex("2b2d42"), Visor = G.Hex("9ff7ff");
    public static readonly Color Grass = G.Hex("7bd34f"), GrassLine = G.Hex("3f8f3a"), Dirt = G.Hex("8a5a3c");
    public static readonly Color Brick = G.Hex("c0603a"), Mortar = G.Hex("6b2e17"), CrateC = G.Hex("ffc23d"),
        CrateDark = G.Hex("b06b00"), Used = G.Hex("6d5a6e");
    public static readonly Color Coin = G.Hex("ffe066"), CoinDark = G.Hex("d4a017");
    public static readonly Color Spike = G.Hex("e8e8f0");
    public static readonly Color Walker = G.Hex("9b5de5"), Hopper = G.Hex("3ddbc0"), SpikedBody = G.Hex("1f1d2e"),
        SpikeRed = G.Hex("ff7a59");
    public static readonly Color Flag = G.Hex("ff5d8f"), Pole = G.Hex("f4f1de"), CheckOff = G.Hex("8d99ae"),
        CheckOn = G.Hex("5cf2ff");
    public static readonly Color SignWood = G.Hex("c9a16b"), SignPost = G.Hex("6b4a2b"), Ink = G.Hex("2b2d42");
    public static readonly Color DustCol = G.Hex("f3e3d3");

    /// Tile units (x right, y down) to world space (y up).
    public static Vector3 W(float x, float y) => new Vector3(x, -y, 0);
    public static Vector2 V(float x, float y) => new Vector2(x, -y);
}

/// Pooled sprite particles: dust, sparks, puffs and confetti. No allocations after Init.
public class TileTrekFx
{
    struct Part { public Vector2 p, v; public float life, max, size, g; public Color c; }

    const int N = 110;
    readonly Part[] parts = new Part[N];
    readonly SpriteRenderer[] srs = new SpriteRenderer[N];
    int next;

    public void Init()
    {
        var root = new GameObject("Particles").transform;
        for (int i = 0; i < N; i++)
        {
            srs[i] = G.SpriteObj("p", G.Circle(), Vector2.zero, Vector2.one, Color.clear, root, 9);
            srs[i].enabled = false;
        }
    }

    /// Spawns n particles at world position w. speed is the random burst speed, bias adds a fixed velocity,
    /// g is the gravity applied each second (world units).
    public void Burst(Vector2 w, int n, Color c, float speed, float size, float life, Vector2 bias, float g = -6f)
    {
        for (int i = 0; i < n; i++)
        {
            int k = next; next = (next + 1) % N;
            parts[k].p = w;
            parts[k].v = Random.insideUnitCircle * speed + bias;
            parts[k].life = parts[k].max = life * Random.Range(.7f, 1.2f);
            parts[k].size = size;
            parts[k].g = g;
            parts[k].c = c;
        }
    }

    public void Update(float dt)
    {
        for (int i = 0; i < N; i++)
        {
            if (parts[i].life <= 0)
            {
                if (srs[i].enabled) srs[i].enabled = false;
                continue;
            }
            parts[i].life -= dt;
            parts[i].v.y += parts[i].g * dt;
            parts[i].v *= 1f - Mathf.Min(1f, dt * 2.5f);
            parts[i].p += parts[i].v * dt;
            float k = Mathf.Clamp01(parts[i].life / parts[i].max);
            var tr = srs[i].transform;
            tr.position = new Vector3(parts[i].p.x, parts[i].p.y, 0);
            float s = parts[i].size * (.4f + .6f * k);
            tr.localScale = new Vector3(s, s, 1);
            var c = parts[i].c; c.a *= k;
            srs[i].color = c;
            srs[i].enabled = true;
        }
    }
}

/// Sunset sky bands (parented to the camera) plus three parallax silhouette layers, a sun and drifting clouds.
/// Each layer's root moves at camX * (1 - factor), so a layer at factor f appears to scroll at f times the camera.
public class TileTrekBackdrop
{
    class Layer { public Transform root; public float f; }
    readonly List<Layer> layers = new List<Layer>();

    public void Build(Transform camT, int width)
    {
        Random.InitState(7);
        for (int k = 0; k < TileTrekArt.SkyBands.Length; k++)
        {
            float top = 7.5f - k * 2.5f;
            var band = G.SpriteObj("sky", G.Square(), new Vector2(0, top - 1.25f), new Vector2(160, 2.6f),
                TileTrekArt.SkyBands[k], camT, -60);
            band.transform.localPosition = new Vector3(0, top - 1.25f, 10);   // camera-local: world depth 0
        }

        var sun = NewLayer("sun", .04f);
        G.SpriteObj("sun", G.Circle(), new Vector2(38, -4.6f), new Vector2(3.6f, 3.6f), TileTrekArt.Sun, sun.root, -55);

        var clouds = NewLayer("clouds", .25f);
        for (float x = 0; x < width + 30; x += Random.Range(13f, 19f))
        {
            float y = -2.5f - Random.Range(0f, 2.5f);
            G.SpriteObj("cloud", G.Circle(), new Vector2(x, y), new Vector2(3.4f, 1.2f), TileTrekArt.Cloud, clouds.root, -50);
            G.SpriteObj("cloud", G.Circle(), new Vector2(x + 1.6f, y + .35f), new Vector2(2.3f, .95f), TileTrekArt.Cloud, clouds.root, -50);
        }

        var far = NewLayer("far", .14f);
        for (float x = -10; x < width + 30; x += Random.Range(7f, 11f))
        {
            float ht = Random.Range(5f, 8.5f);
            G.SpriteObj("hill", G.Circle(), new Vector2(x, -13 + ht * .8f), new Vector2(Random.Range(9f, 14f), ht * 1.6f),
                TileTrekArt.FarHill, far.root, -45);
        }

        var mid = NewLayer("mid", .38f);
        for (float x = -10; x < width + 30; x += Random.Range(5f, 8f))
        {
            float ht = Random.Range(2.5f, 4.2f);
            G.SpriteObj("hill", G.Circle(), new Vector2(x, -12.6f + ht * .8f), new Vector2(Random.Range(5f, 8f), ht * 1.6f),
                TileTrekArt.MidHill, mid.root, -40);
        }

        var near = NewLayer("near", .72f);
        for (float x = -5; x < width + 30; x += Random.Range(2.2f, 3.6f))
        {
            float d = Random.Range(1.4f, 2.2f);
            G.SpriteObj("bush", G.Circle(), new Vector2(x, -12f + d * .2f), Vector2.one * d, TileTrekArt.Bush, near.root, -20);
        }
    }

    Layer NewLayer(string name, float f)
    {
        var l = new Layer { root = new GameObject(name).transform, f = f };
        layers.Add(l);
        return l;
    }

    public void Scroll(float camX)
    {
        for (int i = 0; i < layers.Count; i++)
            layers[i].root.position = new Vector3(camX * (1f - layers[i].f), 0, 0);
    }
}
