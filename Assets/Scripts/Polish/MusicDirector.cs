using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Picks the music and background ambience for each scene, crossfades between them, and lowers
// both while the game is paused or a fanfare plays. Lives on the "Game Audio" object.
public sealed class MusicDirector : MonoBehaviour
{
    // A looping recording in Assets/Resources/Audio. Loop is the seconds from one pass to the next.
    // Files run slightly longer than that: their ends are faded to overlap (see LoopPlayer).
    private sealed class Track
    {
        public readonly string Path;
        public readonly double Loop;
        public readonly float Volume;
        public bool IsMusic => Path.StartsWith("Music/");

        public Track(string path, double loop, float volume)
        {
            Path = path;
            Loop = loop;
            Volume = volume;
        }
    }

    // Loop lengths are measured when the files are made. Changing a file means updating its length here.
    private static readonly Track MainMenu = new Track("Music/MainMenu", 69.230771, 0.55f);
    private static readonly Track KitchenPrep = new Track("Music/KitchenPrep", 40, 0.5f);
    private static readonly Track Minigame = new Track("Music/Minigame", 36.666667, 0.5f);
    private static readonly Track Battle = new Track("Music/Battle", 77.142857, 0.5f);
    private static readonly Track Rush = new Track("Music/Rush", 38.394989, 0.55f);
    private static readonly Track Space = new Track("Music/Space", 32.727279, 0.55f);
    private static readonly Track GameOver = new Track("Music/GameOver", 18.721066, 0.5f);

    private static readonly Track KitchenSounds = new Track("Ambience/Kitchen", 20, 0.6f);
    private static readonly Track BattleSounds = new Track("Ambience/Battle", 20, 0.4f);
    private static readonly Track SpaceSounds = new Track("Ambience/Space", 16, 0.6f);

    private const float FadeInSeconds = 0.5f;
    private const float FadeOutSeconds = 0.9f;
    private const float PausedLevel = 0.35f;
    private const float FanfareLevel = 0.3f;

    private static MusicDirector instance;
    private readonly List<LoopPlayer> players = new List<LoopPlayer>();
    private LoopPlayer music;
    private LoopPlayer ambience;
    private float level = 1f;
    private float fanfareUntil;
    private bool textStopsTime;

    private void Awake()
    {
        instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    // Lowers the music while a fanfare plays, then brings it back.
    public static void Duck(float seconds)
    {
        if (instance == null) return;
        instance.fanfareUntil = Mathf.Max(instance.fanfareUntil, Time.unscaledTime + seconds * 0.8f);
    }

    // From here on, stopped time in the tutorial means the player paused.
    public static void EndTutorialText()
    {
        if (instance != null) instance.textStopsTime = false;
    }

    // The last stretch of a wave: the band goes double-time until the wave ends.
    public static void StartRush()
    {
        if (instance != null) instance.Change(ref instance.music, Rush);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        // The first tutorial stops time for every line of text, which isn't a pause.
        textStopsTime = scene.name == "Tutorial";
        Track nextMusic;
        Track nextAmbience = null;
        switch (scene.name)
        {
            case "KitchenPrep":
            case "EndPrepTime":
            case "LasagnaStartGame":
            case "VeggieStart":
            case "OvenStart":
                nextMusic = KitchenPrep;
                nextAmbience = KitchenSounds;
                break;
            case "LasagnaMiniGame":
            case "SaladGame":
            case "OvenMinigame":
                nextMusic = Minigame;
                nextAmbience = KitchenSounds;
                break;
            case "Kitchen":
            case "Tutorial":
            case "PancakeTutorial":
            case "SalsaTutorial":
            case "IceCreamTutorial":
                nextMusic = Battle;
                nextAmbience = BattleSounds;
                break;
            case "CutScene":
            case "CutScene1":
            case "CutScene2":
            case "CutScene3":
            case "SourceInput1":
            case "WaveTransition":
            case "WaveScreen":
                nextMusic = Space;
                nextAmbience = SpaceSounds;
                break;
            case "GameOver":
                nextMusic = GameOver;
                break;
            default:
                nextMusic = MainMenu;
                break;
        }
        // Scenes that share a track keep playing it without a restart.
        Change(ref music, nextMusic);
        Change(ref ambience, nextAmbience);
    }

    private void Change(ref LoopPlayer current, Track track)
    {
        // A track that is already playing, or still fading out, carries on from where it is.
        current = track == null ? null : players.Find(p => p.Path == track.Path);
        if (current == null && track != null)
        {
            current = LoopPlayer.Create(gameObject, track);
            if (current != null) players.Add(current);
        }
        if (current != null) current.Wanted = true;
    }

    // Anything that isn't the current music or ambience fades out, once its replacement can be heard:
    // slow decoding must never leave a gap. A skipped track that hasn't been heard yet is dropped at once,
    // even if it has just loaded, so it can't start on top of the old one.
    private void RetireOldTracks()
    {
        foreach (var player in players)
        {
            LoopPlayer current = player.IsMusic ? music : ambience;
            if (player != current && (current == null || current.CanReplace || !player.Heard)) player.Wanted = false;
        }
    }

    private void Update()
    {
        RetireOldTracks();

        float target = Time.timeScale == 0f && !textStopsTime ? PausedLevel : 1f;
        if (Time.unscaledTime < fanfareUntil) target = Mathf.Min(target, FanfareLevel);
        level = Mathf.MoveTowards(level, target, Time.unscaledDeltaTime * (target < level ? 6f : 1.5f));

        float volume = level * GameAudio.MusicVolume;
        for (int i = players.Count - 1; i >= 0; i--)
        {
            LoopPlayer player = players[i];
            player.Tick(volume);
            if (!player.Finished) continue;
            player.Release();
            players.RemoveAt(i);
        }
    }

    // Loops one recording by starting each pass on a second source just before the last one ends.
    // AudioSource.loop isn't used because web builds re-encode clips and can click at the loop point.
    private sealed class LoopPlayer
    {
        private const double StartDelay = 0.1;

        public string Path { get; private set; }
        public bool Wanted;
        public bool IsMusic { get; private set; }
        // A failed load still ends the old track. Otherwise wait until the new fade actually starts.
        public bool CanReplace => Heard || clip.loadState == AudioDataLoadState.Failed;
        private bool Started => playing && sources[active].isPlaying &&
            (AudioSettings.dspTime >= passStart || sources[active].timeSamples > 0);
        public bool Heard => fade > 0f;
        public bool Finished => !Wanted && fade <= 0f;

        private readonly AudioSource[] sources = new AudioSource[2];
        private AudioClip clip;
        private double loop;
        private float baseVolume;
        private float fade;
        private bool playing;
        private bool queued;
        private bool clockRuns;
        private int active;
        private double passStart;
        private float retryAt;

        public static LoopPlayer Create(GameObject owner, Track track)
        {
            var clip = Resources.Load<AudioClip>("Audio/" + track.Path);
            if (clip == null)
            {
                Debug.LogWarning("No recording for music " + track.Path);
                return null;
            }
            clip.LoadAudioData();
            var player = new LoopPlayer
            {
                Path = track.Path, IsMusic = track.IsMusic, clip = clip, loop = track.Loop, baseVolume = track.Volume
            };
            for (int i = 0; i < 2; i++)
            {
                var source = owner.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.priority = 0;
                source.volume = 0f;
                source.clip = clip;
                player.sources[i] = source;
            }
            return player;
        }

        public void Tick(float volume)
        {
            // PlayScheduled can report isPlaying during StartDelay. Keep both sources muted
            // until the scheduled start, using sample progress when the DSP clock is frozen.
            if (Heard || (Wanted && Started))
                fade = Mathf.MoveTowards(fade, Wanted ? 1f : 0f,
                    Time.unscaledDeltaTime / (Wanted ? FadeInSeconds : FadeOutSeconds));

            foreach (var source in sources) source.volume = baseVolume * fade * volume;
            if (clip.loadState == AudioDataLoadState.Loaded) KeepLooping();
        }

        private void KeepLooping()
        {
            // Not started yet, or both passes ran out while a hidden browser tab was asleep.
            if (!playing || (!sources[0].isPlaying && !sources[1].isPlaying))
            {
                // Give a pass time to begin: some browsers may not call a queued clip "playing" until it does.
                if (!Wanted || Time.unscaledTime < retryAt) return;
                retryAt = Time.unscaledTime + 1f;
                playing = true;
                queued = false;
                active = 0;
                passStart = AudioSettings.dspTime + StartDelay;
                sources[0].PlayScheduled(passStart);
                return;
            }

            AudioSource current = sources[active];
            AudioSource other = sources[1 - active];
            if (!queued)
            {
                // Queue the next pass a whole loop early, so a slow frame can't make it late.
                // The other source may still be playing the faded end of the previous pass.
                if (current.timeSamples <= 0 || other.isPlaying) return;
                // If the audio clock isn't moving on this platform, time from the playing clip instead.
                clockRuns = AudioSettings.dspTime > passStart;
                if (clockRuns) other.PlayScheduled(passStart + loop);
                else other.PlayDelayed(Mathf.Max(0f, (float)loop - current.time));
                queued = true;
                return;
            }

            bool nextStarted = clockRuns ? AudioSettings.dspTime >= passStart + loop : !current.isPlaying;
            if (!nextStarted) return;
            passStart += loop;
            active = 1 - active;
            queued = false;
        }

        public void Release()
        {
            foreach (var source in sources)
            {
                source.Stop();
                Destroy(source);
            }
            clip.UnloadAudioData();
        }
    }
}
