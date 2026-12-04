using UnityEngine;

public enum TTSfx { Jump, Land, Coin, Stomp, Hurt, Bump, Break, Check, Clear, Click, Pause, Death, Pop }

/// Procedural sound: every effect and the music loop are synthesised into AudioClips at start-up (no asset files).
/// Effects play through a small round-robin pool so overlapping sounds never cut each other off.
public class TileTrekAudio
{
    const int RATE = 22050;
    readonly AudioClip[] clips = new AudioClip[13];
    AudioSource[] pool;
    AudioSource music;
    int next;

    public bool Muted { get; private set; }

    public void Init()
    {
        var go = new GameObject("TileTrekAudio");
        pool = new AudioSource[6];
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i] = go.AddComponent<AudioSource>();
            pool[i].playOnAwake = false;
            pool[i].spatialBlend = 0f;
        }
        music = go.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.loop = true;
        music.volume = .3f;
        music.clip = MakeMusic();

        clips[(int)TTSfx.Jump] = Gen("jump", .16f, t => Wv(1, Ph(t, 260, 640, .16f)) * (1f - t / .16f), .22f);
        clips[(int)TTSfx.Land] = Gen("land", .12f, t => (Wv(0, Ph(t, 140, 60, .12f)) * .9f + Wv(4, 0) * .25f * Mathf.Exp(-t * 60f)) * Mathf.Exp(-t * 30f), .6f);
        clips[(int)TTSfx.Coin] = Gen("coin", .24f, t => (t < .07f ? Wv(1, 988f * t) : Wv(1, 988f * .07f + 1319f * (t - .07f))) * Mathf.Exp(-t * 10f), .16f);
        clips[(int)TTSfx.Stomp] = Gen("stomp", .18f, t => (Wv(0, Ph(t, 520, 140, .18f)) * .8f + Wv(4, 0) * .4f * Mathf.Exp(-t * 50f)) * Mathf.Exp(-t * 12f), .6f);
        clips[(int)TTSfx.Hurt] = Gen("hurt", .42f, t => Wv(3, Ph(t, 420, 80, .42f)) * (1f - t / .42f) * .8f, .32f);
        clips[(int)TTSfx.Bump] = Gen("bump", .08f, t => Wv(2, Ph(t, 300, 220, .08f)) * Mathf.Exp(-t * 30f), .4f);
        clips[(int)TTSfx.Break] = Gen("break", .22f, t => Wv(4, 0) * Mathf.Exp(-t * 18f) * .6f, .45f);
        clips[(int)TTSfx.Check] = Notes(new float[] { 523, 659, 784, 1046 }, .075f, 1, .28f);
        clips[(int)TTSfx.Clear] = Notes(new float[] { 523, 659, 784, 1046, 1319, 1568 }, .11f, 1, .3f);
        clips[(int)TTSfx.Click] = Gen("click", .04f, t => Wv(0, 660f * t) * Mathf.Exp(-t * 60f), .35f);
        clips[(int)TTSfx.Pause] = Gen("pause", .12f, t => Wv(2, Ph(t, 440, 330, .12f)) * (1f - t / .12f), .3f);
        clips[(int)TTSfx.Death] = Gen("death", .7f, t => Wv(3, Ph(t, 330, 55, .7f)) * Mathf.Exp(-t * 3f) * .7f, .28f);
        clips[(int)TTSfx.Pop] = Gen("pop", .05f, t => Wv(0, Ph(t, 900, 1500, .05f)) * Mathf.Exp(-t * 60f), .2f);

        Muted = PlayerPrefs.GetInt("TileTrek.mute", 0) == 1;
        AudioListener.volume = Muted ? 0f : 1f;
    }

    public void ToggleMute()
    {
        Muted = !Muted;
        AudioListener.volume = Muted ? 0f : 1f;
        PlayerPrefs.SetInt("TileTrek.mute", Muted ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void Play(TTSfx s, float vol = 1f, float pitch = 1f)
    {
        var c = clips[(int)s];
        if (!c) return;
        var a = pool[next];
        next = (next + 1) % pool.Length;
        a.clip = c;
        a.volume = vol;
        a.pitch = pitch * Random.Range(.97f, 1.03f);
        a.Play();
    }

    public void StartMusic()
    {
        if (!music.isPlaying) music.Play();
    }

    public void SetMusicPaused(bool paused)
    {
        if (paused) music.Pause(); else music.UnPause();
    }

    // ---- synthesis helpers ----

    /// Phase (in cycles) of a linear frequency sweep from f0 to f1 over duration d, evaluated at time t.
    static float Ph(float t, float f0, float f1, float d) => f0 * t + (f1 - f0) * t * t / (2f * d);

    /// Oscillator: 0 sine, 1 square, 2 triangle, 3 saw, 4 noise.
    static float Wv(int kind, float ph)
    {
        float f = ph - Mathf.Floor(ph);
        switch (kind)
        {
            case 0: return Mathf.Sin(ph * Mathf.PI * 2f);
            case 1: return f < .5f ? .5f : -.5f;
            case 2: return 4f * Mathf.Abs(f - .5f) - 1f;
            case 3: return 2f * f - 1f;
            default: return Random.value * 2f - 1f;
        }
    }

    static AudioClip Gen(string name, float dur, System.Func<float, float> s, float amp)
    {
        int n = Mathf.Max(1, (int)(dur * RATE));
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(s(i / (float)RATE) * amp, -1f, 1f);
        var c = AudioClip.Create(name, n, 1, RATE, false);
        c.SetData(d, 0);
        return c;
    }

    static AudioClip Notes(float[] freqs, float step, int kind, float amp)
    {
        float dur = freqs.Length * step + .05f;
        return Gen("notes", dur, t =>
        {
            int i = Mathf.Min((int)(t / step), freqs.Length - 1);
            float tt = t - i * step;
            return Wv(kind, freqs[i] * tt) * Mathf.Exp(-tt * 7f) * .8f;
        }, amp);
    }

    /// 8-second loop: four 2-second chords (C, Am, F, G), an eighth-note arpeggio and a bass on each half-bar.
    static AudioClip MakeMusic()
    {
        float[][] chords = {
            new float[] { 262, 330, 392, 523 }, new float[] { 220, 262, 330, 440 },
            new float[] { 175, 220, 262, 349 }, new float[] { 196, 247, 294, 392 },
        };
        float[] bass = { 131, 110, 87, 98 };
        return Gen("music", 8f, t =>
        {
            int ci = (int)(t / 2f) % 4;
            int step = (int)(t / .25f) % 8;
            float note = chords[ci][step % 4] * (step < 4 ? 1f : 2f);
            float st = t % .25f;
            float arp = Wv(2, note * st) * Mathf.Exp(-st * 9f) * .55f;
            float bt = t % .5f;
            float b = Wv(0, bass[ci] * bt) * Mathf.Exp(-bt * 3f) * .8f;
            return arp + b;
        }, .42f);
    }
}
