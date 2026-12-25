using System.Collections.Generic;
using UnityEngine;

// ORIGINAL AUDIO: the game's first music and sound effects, kept but switched off.
//
// The music and laser recordings are in Assets/Audio/Original Audio. The original sound effects
// were synthesized in code, and that code is below, unchanged. To hear the original game again,
// set Switch to true: the new music, ambience and effects then stay silent.
public static class OriginalAudio
{
    private const bool Switch = false;

    public static bool Enabled => Switch;

    // Changes with the switch, so a build never reuses scenes that were processed for the other setting.
    public const int BuildVersion = Switch ? 2 : 1;

    // Names of the recordings in Assets/Audio/Original Audio.
    private static readonly HashSet<string> Recordings = new HashSet<string>
    {
        "alien lazer sound effect for battle scene Edit 1 Export 1",
        "game project alien title screen music Edit 1 Export 2",
        "game project battle scene correct version Edit 1 Export 1",
        "game project main kitchen screen music Edit 1 Export 1",
        "game project main menu Edit 1 Export 1"
    };

    public static bool IsRecording(AudioClip clip) => clip != null && Recordings.Contains(clip.name);

    // Some scenes start an original recording by themselves (Play On Awake), without a script to switch off.
    public static void SilenceRecordings()
    {
        if (Enabled) return;
        foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
        {
            if (!IsRecording(source.clip)) continue;
            source.Stop();
            source.mute = true;
        }
    }

    // ---------- original synthesized sound effects ----------

    private const int SampleRate = 22050;
    private static readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
    private static readonly System.Random noise = new System.Random(7);

    // Null for sounds the original game did not have.
    public static AudioClip Clip(Sfx sfx)
    {
        // The original game used one sound for each of these pairs.
        if (sfx == Sfx.BruteDie) sfx = Sfx.AlienDie;
        if (sfx == Sfx.OvenDing) sfx = Sfx.Catch;

        if (clips.TryGetValue(sfx, out AudioClip clip)) return clip;
        float[] data = Synthesize(sfx);
        if (data != null)
        {
            clip = AudioClip.Create("original_sfx_" + sfx, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
        }
        clips[sfx] = clip;
        return clip;
    }

    private static float[] Synthesize(Sfx sfx)
    {
        switch (sfx)
        {
            case Sfx.Click: return Tone(0.045f, 1100f, 900f, Wave.Sine, 0.5f);
            case Sfx.Place: return Mix(Tone(0.12f, 190f, 90f, Wave.Sine, 0.9f), Noise(0.05f, 0.25f, 0.4f));
            case Sfx.Throw: return Noise(0.14f, 0.35f, 0.12f, rising: true);
            case Sfx.Splat: return Mix(Noise(0.13f, 0.6f, 0.08f), Tone(0.08f, 260f, 120f, Wave.Sine, 0.4f));
            case Sfx.Syrup: return Tone(0.22f, 420f, 160f, Wave.Sine, 0.6f, wobble: 18f);
            case Sfx.AlienHit: return Tone(0.06f, 420f, 260f, Wave.Square, 0.25f);
            case Sfx.AlienDie: return Mix(Tone(0.26f, 760f, 140f, Wave.Square, 0.25f), Noise(0.12f, 0.3f, 0.2f));
            case Sfx.Error: return Concat(Tone(0.07f, 150f, 150f, Wave.Square, 0.3f), Silence(0.03f), Tone(0.07f, 130f, 130f, Wave.Square, 0.3f));
            case Sfx.Freeze: return Mix(Tone(0.45f, 1560f, 1760f, Wave.Sine, 0.25f, wobble: 9f), Tone(0.45f, 2340f, 2640f, Wave.Sine, 0.15f, wobble: 11f));
            case Sfx.Burn: return Mix(Noise(0.45f, 0.45f, 0.5f), Tone(0.45f, 90f, 60f, Wave.Sine, 0.4f));
            case Sfx.WaveStart: return Concat(Tone(0.09f, 523f, 523f, Wave.Square, 0.22f), Tone(0.09f, 659f, 659f, Wave.Square, 0.22f), Tone(0.09f, 784f, 784f, Wave.Square, 0.22f), Tone(0.2f, 1046f, 1046f, Wave.Square, 0.22f));
            case Sfx.GameOver: return Concat(Tone(0.2f, 392f, 392f, Wave.Square, 0.22f), Tone(0.2f, 330f, 330f, Wave.Square, 0.22f), Tone(0.45f, 262f, 240f, Wave.Square, 0.22f));
            case Sfx.Chop: return Mix(Noise(0.05f, 0.5f, 0.02f), Tone(0.04f, 1800f, 1200f, Wave.Sine, 0.25f));
            case Sfx.Catch: return Tone(0.09f, 660f, 990f, Wave.Sine, 0.45f);
            case Sfx.Pause: return Concat(Tone(0.06f, 620f, 620f, Wave.Sine, 0.4f), Tone(0.08f, 420f, 420f, Wave.Sine, 0.4f));
            case Sfx.Unpause: return Concat(Tone(0.06f, 420f, 420f, Wave.Sine, 0.4f), Tone(0.08f, 620f, 620f, Wave.Sine, 0.4f));
            default: return null;
        }
    }

    private enum Wave { Sine, Square }

    private static float[] Tone(float seconds, float startHz, float endHz, Wave wave, float gain, float wobble = 0f)
    {
        int n = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float hz = Mathf.Lerp(startHz, endHz, t);
            if (wobble > 0f) hz *= 1f + 0.04f * Mathf.Sin(2f * Mathf.PI * wobble * i / SampleRate);
            phase += 2 * Mathf.PI * hz / SampleRate;
            float s = Mathf.Sin((float)phase);
            if (wave == Wave.Square) s = s >= 0 ? 0.6f : -0.6f;
            data[i] = s * gain * Envelope(t, 0.02f);
        }
        return data;
    }

    private static float[] Noise(float seconds, float gain, float smoothing, bool rising = false)
    {
        int n = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[n];
        float prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float raw = (float)(noise.NextDouble() * 2 - 1);
            // One-pole low-pass: higher smoothing = duller, thuddier noise.
            prev = Mathf.Lerp(raw, prev, smoothing);
            float env = rising ? Mathf.Sin(t * Mathf.PI) : Envelope(t, 0.01f);
            data[i] = prev * gain * env;
        }
        return data;
    }

    private static float Envelope(float t, float attack)
    {
        float a = Mathf.Clamp01(t / attack);
        return a * (1f - t) * (1f - t);
    }

    private static float[] Silence(float seconds) => new float[Mathf.CeilToInt(seconds * SampleRate)];

    private static float[] Mix(float[] a, float[] b)
    {
        var data = new float[Mathf.Max(a.Length, b.Length)];
        for (int i = 0; i < data.Length; i++)
            data[i] = Mathf.Clamp((i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] : 0f), -1f, 1f);
        return data;
    }

    private static float[] Concat(params float[][] parts)
    {
        int length = 0;
        foreach (var p in parts) length += p.Length;
        var data = new float[length];
        int offset = 0;
        foreach (var p in parts) { p.CopyTo(data, offset); offset += p.Length; }
        return data;
    }
}
