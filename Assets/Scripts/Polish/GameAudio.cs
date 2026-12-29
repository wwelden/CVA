using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;

// Each name matches its recordings in Assets/Resources/Audio/Sfx: Click_1, Click_2 and so on.
public enum Sfx
{
    Click, Place, Throw, Splat, Syrup, AlienHit, AlienDie, Error,
    Freeze, Burn, WaveStart, GameOver, Chop, Catch, Pause, Unpause,
    TomatoLaunch, BruteDie, AlienChatter, BruteRoar, Munch, AlienShoot, OrbHit, DishBreak,
    FinalRush, WaveClear, OvenDing, OrderUp, Footstep, Tick, Explosion, Flyby, Success, Fail, Fork
}

// Saved volume settings, a pool of sources for sound effects, and click sounds on every button.
// Music and ambience are in MusicDirector. The game's first audio is in OriginalAudio, switched off.
public sealed class GameAudio : MonoBehaviour
{
    private const string MusicKey = "cva.musicVolume";
    private const string SfxKey = "cva.sfxVolume";
    private const int PoolSize = 16;

    private static GameAudio instance;
    private static readonly Dictionary<Sfx, AudioClip[]> recordings = new Dictionary<Sfx, AudioClip[]>();
    private static readonly Dictionary<Sfx, int> lastVariation = new Dictionary<Sfx, int>();
    private static readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
    private readonly Dictionary<AudioSource, float> sceneSourceVolume = new Dictionary<AudioSource, float>();
    private readonly List<AudioSource> pool = new List<AudioSource>();
    private int next;

    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, 0.8f);
        set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxKey, 0.8f);
        set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("Game Audio");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameAudio>();
        for (int i = 0; i < PoolSize; i++)
        {
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            instance.pool.Add(source);
        }
        if (!OriginalAudio.Enabled)
        {
            // Load every effect now, so the first splat of a battle isn't late.
            foreach (Sfx sfx in Enum.GetValues(typeof(Sfx))) Recordings(sfx);
            go.AddComponent<MusicDirector>();
        }
        SceneManager.sceneLoaded += (_, __) => instance.OnSceneLoaded();
    }

    public static void Play(Sfx sfx, float volume = 1f, float pitchJitter = 0.06f)
    {
        if (instance == null) return;
        // Many identical hits in the same instant sound like one loud click; space them out.
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(sfx, out float last) && now - last < MinimumGap(sfx)) return;

        AudioClip clip = OriginalAudio.Enabled ? OriginalAudio.Clip(sfx) : PickRecording(sfx);
        if (clip == null) return;
        lastPlayed[sfx] = now;

        AudioSource source = instance.FreeSource();
        source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        source.PlayOneShot(clip, volume * SfxVolume);

        // Fanfares and big moments get the room to themselves.
        if (IsFanfare(sfx) && volume * SfxVolume > 0f) MusicDirector.Duck(clip.length);
    }

    // For moments that were silent in the original game but share a sound it did have.
    public static void PlayAdded(Sfx sfx, float volume = 1f, float pitchJitter = 0.06f)
    {
        if (!OriginalAudio.Enabled) Play(sfx, volume, pitchJitter);
    }

    // A source with nothing playing, because setting its pitch would bend a sound already on it.
    // With every source busy, it's the one used longest ago.
    private AudioSource FreeSource()
    {
        int pick = next;
        for (int i = 0; i < pool.Count; i++)
        {
            int candidate = (next + i) % pool.Count;
            if (pool[candidate].isPlaying) continue;
            pick = candidate;
            break;
        }
        next = (pick + 1) % pool.Count;
        return pool[pick];
    }

    // Ticks once per second over the last seconds of a countdown.
    public static void CountdownTick(float before, float after)
    {
        if (after > 0f && after < 6f && Mathf.FloorToInt(after) < Mathf.FloorToInt(before))
            Play(Sfx.Tick, 0.6f, 0f);
    }

    private static float MinimumGap(Sfx sfx)
    {
        if (OriginalAudio.Enabled) return 0.035f;
        switch (sfx)
        {
            // Background chatter: a crowd of aliens or salads must not drown out the player's own actions.
            case Sfx.AlienChatter: return 1.5f;
            case Sfx.BruteRoar: return 1f;
            case Sfx.Munch: return 0.16f;
            case Sfx.TomatoLaunch: return 0.08f;
            default: return 0.035f;
        }
    }

    private static bool IsFanfare(Sfx sfx) =>
        sfx == Sfx.WaveStart || sfx == Sfx.WaveClear || sfx == Sfx.FinalRush ||
        sfx == Sfx.GameOver || sfx == Sfx.Success || sfx == Sfx.Fail;

    private static AudioClip[] Recordings(Sfx sfx)
    {
        if (recordings.TryGetValue(sfx, out AudioClip[] found)) return found;
        var list = new List<AudioClip>();
        while (true)
        {
            var clip = Resources.Load<AudioClip>("Audio/Sfx/" + sfx + "_" + (list.Count + 1));
            if (clip == null) break;
            list.Add(clip);
        }
        // Syrup is silent for now. Adding Syrup_1.wav is all it takes to give it a sound.
        if (list.Count == 0 && sfx != Sfx.Syrup) Debug.LogWarning("No recording for sound effect " + sfx);
        recordings[sfx] = list.ToArray();
        return recordings[sfx];
    }

    // A random recording, never the same one twice in a row.
    private static AudioClip PickRecording(Sfx sfx)
    {
        AudioClip[] options = Recordings(sfx);
        if (options.Length == 0) return null;
        int pick = Random.Range(0, options.Length);
        if (options.Length > 1 && lastVariation.TryGetValue(sfx, out int last) && pick == last)
            pick = (pick + Random.Range(1, options.Length)) % options.Length;
        lastVariation[sfx] = pick;
        return options[pick];
    }

    private void OnSceneLoaded()
    {
        OriginalAudio.SilenceRecordings();
        RefreshSceneSources();
        AddButtonClicks();
    }

    private void LateUpdate()
    {
        // Sources in a scene configure themselves in Start, so keep re-applying the multiplier.
        float music = MusicVolume;
        foreach (var pair in sceneSourceVolume)
            if (pair.Key != null) pair.Key.volume = pair.Value * music;
    }

    // Audio sources placed in a scene follow the music slider, except the laser, which is an effect.
    private void RefreshSceneSources()
    {
        var stale = new List<AudioSource>();
        foreach (var key in sceneSourceVolume.Keys) if (key == null) stale.Add(key);
        foreach (var key in stale) sceneSourceVolume.Remove(key);

        var laserSources = new HashSet<AudioSource>();
        foreach (var manager in FindObjectsByType<AudioManager2>(FindObjectsInactive.Include))
            if (manager.LaserSource != null) laserSources.Add(manager.LaserSource);

        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
        {
            // Sources on this object are the effect pool and MusicDirector's, which set their own volume.
            if (source.gameObject == gameObject || laserSources.Contains(source)) continue;
            if (!sceneSourceVolume.ContainsKey(source)) sceneSourceVolume[source] = source.volume;
        }
    }

    public static void AddButtonClicks()
    {
        foreach (var button in FindObjectsByType<Button>(FindObjectsInactive.Include))
            AddClick(button);
    }

    public static void AddClick(Button button)
    {
        if (button == null || button.GetComponent<ClickSoundTag>() != null) return;
        button.gameObject.AddComponent<ClickSoundTag>();
        button.onClick.AddListener(() => Play(Sfx.Click, 0.6f));
    }

    private sealed class ClickSoundTag : MonoBehaviour { }
}
