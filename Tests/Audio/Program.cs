using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

// Runs the real MusicDirector against a simulated audio clock, then checks that every sound, track
// and scene the code names exists. This is not a Unity playtest: it can't tell how anything sounds.
static class Program
{
    static int checks;
    static void Check(bool condition, string label) { if (!condition) throw new Exception(label); checks++; }

    static readonly string Root = FindRoot();
    static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));
    static readonly string DirectorSource = Read("Assets/Scripts/Polish/MusicDirector.cs");
    static readonly Dictionary<string, double> Loops = Regex.Matches(DirectorSource, @"new Track\(""([^""]+)"", ([0-9.]+),")
        .ToDictionary(m => m.Groups[1].Value, m => double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));

    static MusicDirector director;
    static readonly Random frames = new(1);

    static void Main()
    {
        AssetsMatchTheCode();

        foreach (var pair in Loops) Sim.Lengths["Audio/" + pair.Key] = OggSeconds(pair.Key);
        LoopsStayOnTheBeat(true);
        LoopsStayOnTheBeat(false);
        Sim.QueuedCountsAsPlaying = false;
        LoopsStayOnTheBeat(true);
        HiddenTab();
        Sim.QueuedCountsAsPlaying = true;
        SceneChanges();
        SlowLoading();
        HiddenTab();
        VolumeAndDucking();
        SkipAroundPlaybackStart();
        Console.WriteLine($"Passed {checks} audio checks using lightweight Unity API stubs. Not a Unity engine playtest.");
    }

    // ---------- music director ----------

    static void Restart(string scene)
    {
        if (director != null) Call("OnDestroy");
        Sim.Sources.Clear(); Sim.LoadSeconds.Clear(); Sim.Broken.Clear(); Sim.Missing.Clear();
        Sim.Now += 1000; Time.timeScale = 1f; GameAudio.MusicVolume = 1f;
        foreach (var path in Sim.Lengths.Keys) Resources.Load<AudioClip>(path).UnloadAudioData();
        director = new GameObject().AddComponent<MusicDirector>();
        Call("Awake");
        SceneManager.Load(scene);
    }

    static void Call(string method) =>
        typeof(MusicDirector).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(director, null);

    static void Run(double seconds, Action eachFrame = null, double slowest = 0.05)
    {
        for (double end = Sim.Now + seconds; Sim.Now < end;)
        {
            double step = 0.004 + frames.NextDouble() * slowest;
            Sim.Now += step; Time.unscaledDeltaTime = (float)step;
            Call("Update");
            eachFrame?.Invoke();
        }
    }

    static List<AudioSource> Of(string track) => Sim.Sources.Where(s => s.clip.Path == "Audio/" + track).ToList();
    static bool Audible(string track) => Of(track).Any(s => s.Audible && s.volume > 0f);
    static bool AnyMusic() => Sim.Sources.Any(s => s.clip.Path.StartsWith("Audio/Music/") && s.Audible && s.volume > 0f);

    static void LoopsStayOnTheBeat(bool clockRuns)
    {
        Sim.AudioClockRuns = clockRuns;
        foreach (var (track, scene) in new[] { ("Music/Battle", "Kitchen"), ("Music/GameOver", "GameOver"), ("Ambience/Space", "CutScene") })
        {
            Restart(scene);
            var starts = new SortedSet<double>();
            double loop = Loops[track], overlap = Sim.Lengths["Audio/" + track] - loop;
            // Half-second hitches happen while a level loads; the beat must survive them.
            Run(loop * 5.5, () =>
            {
                foreach (var source in Of(track)) if (source.Audible) starts.Add(Math.Round(source.StartedAt, 4));
            }, slowest: 0.5);
            Check(starts.Count == 6, $"{track} plays six passes in five and a half loops, not {starts.Count}");
            foreach (var (a, b) in starts.Zip(starts.Skip(1)))
                Check(Math.Abs(b - a - loop) < 0.002, $"{track} passes are {b - a:F4}s apart instead of {loop:F4}s");
            Check(overlap > 0.05, $"{track} has faded ends to overlap");
        }
        Sim.AudioClockRuns = true;
    }

    static void SceneChanges()
    {
        Restart("KitchenPrep");
        Run(3);
        var first = Of("Music/KitchenPrep").Single(s => s.Audible);
        double started = first.StartedAt;
        foreach (var scene in new[] { "OvenStart", "KitchenPrep", "EndPrepTime" }) { SceneManager.Load(scene); Run(1); }
        Check(first.StartedAt == started && first.Audible, "Scenes that share a track don't restart it");

        SceneManager.Load("Kitchen");
        Run(0.4);
        Check(Audible("Music/KitchenPrep") && Audible("Music/Battle"), "Tracks crossfade");
        Run(2);
        Check(Of("Music/KitchenPrep").Count == 0 && Audible("Music/Battle"), "The old track is released after the fade");
        Check(Audible("Ambience/Battle") && Of("Ambience/Kitchen").Count == 0, "Ambience follows the scene");

        SceneManager.Load("GameOver", LoadSceneMode.Additive);
        Run(2);
        Check(Audible("Music/Battle") && Of("Music/GameOver").Count == 0, "A scene loaded on top doesn't change the music");
        MusicDirector.StartRush();
        Run(2);
        Check(Audible("Music/Rush") && Of("Music/Battle").Count == 0, "The final rush takes over from the battle music");
        SceneManager.Load("Kitchen");
        Run(2);
        Check(Audible("Music/Battle") && Of("Music/Rush").Count == 0, "Restarting a wave goes back to the battle music");

        double battle = Of("Music/Battle").Single(s => s.Audible).StartedAt;
        SceneManager.Load("GameOver"); Run(0.3); SceneManager.Load("Kitchen"); Run(2);
        Check(Of("Music/Battle").Single(s => s.Audible).StartedAt == battle, "Returning mid-fade resumes the same pass");
        Check(Of("Music/GameOver").Count == 0, "The interrupted track is released");

        SceneManager.Load("GameOver"); Run(2);
        Check(!Sim.Sources.Any(s => s.clip.Path.StartsWith("Audio/Ambience/")), "Scenes without ambience silence it");
    }

    static void SlowLoading()
    {
        Restart("MainMenu");
        Sim.LoadSeconds["Audio/Music/KitchenPrep"] = 4;
        Sim.LoadSeconds["Audio/Music/Battle"] = 2;
        Run(2);
        SceneManager.Load("KitchenPrep");
        Run(1, () => Check(AnyMusic(), "Music plays on while the next track loads"));
        SceneManager.Load("Kitchen");
        Run(6, () => Check(AnyMusic(), "Skipping a track that never finished loading leaves no gap"));
        Check(Sim.Sources.Where(s => s.clip.Path.StartsWith("Audio/Music/")).All(s => s.clip.Path == "Audio/Music/Battle"),
            "Only the last requested track is left playing");

        Restart("MainMenu");
        Sim.LoadSeconds["Audio/Music/Space"] = 1;
        Sim.LoadSeconds["Audio/Music/KitchenPrep"] = 5;
        Run(2);
        SceneManager.Load("CutScene"); Run(0.5);
        SceneManager.Load("KitchenPrep");
        Run(4, () => Check(!Audible("Music/Space") && Audible("Music/MainMenu"), "A skipped scene's music never starts"));
        Run(4);
        Check(Audible("Music/KitchenPrep") && Of("Music/MainMenu").Count == 0, "The scene the player reached gets its music");

        Restart("MainMenu");
        Sim.LoadSeconds["Audio/Music/Space"] = 1;
        Sim.LoadSeconds["Audio/Music/KitchenPrep"] = 5;
        Run(2);
        SceneManager.Load("CutScene"); Run(0.5);
        Sim.Now += 1; // the skipped track finishes loading while the next scene loads, between two updates
        SceneManager.Load("KitchenPrep");
        Run(4, () => Check(!Audible("Music/Space") && Audible("Music/MainMenu"), "A skipped track that is ready just too late never starts"));
        Run(4);
        Check(Audible("Music/KitchenPrep") && Of("Music/MainMenu").Count == 0, "The newest track still takes over");

        Sim.Broken.Add("Audio/Music/GameOver");
        SceneManager.Load("GameOver"); Run(3);
        Check(!AnyMusic(), "A track that fails to load still ends the old one");
        Sim.Missing.Add("Audio/Music/Minigame");
        int warnings = Debug.Warnings;
        SceneManager.Load("SaladGame"); Run(1);
        Check(Debug.Warnings == warnings + 1, "A missing file is reported once and doesn't stop the game");
        SceneManager.Load("MainMenu"); Run(1);
        Check(Audible("Music/MainMenu"), "Music recovers after a missing file");
    }

    static void SkipAroundPlaybackStart()
    {
        foreach (bool clockRuns in new[] { true, false })
        foreach (bool queuedPlays in new[] { true, false })
        {
            Sim.AudioClockRuns = clockRuns;
            Sim.QueuedCountsAsPlaying = queuedPlays;
            Restart("MainMenu");
            Run(2);
            Sim.LoadSeconds["Audio/Music/KitchenPrep"] = 3;
            SceneManager.Load("CutScene");
            Run(0.04, slowest: 0.005);
            var space = Of("Music/Space").Single(source => source.Plays == 1);
            Check(space.StartedAt > Sim.Now, "Space is scheduled but has not started");
            SceneManager.Load("KitchenPrep");
            Run(2, () => Check(Audible("Music/MainMenu") && !Audible("Music/Space") && !Audible("Ambience/Space"),
                "Skipping during the start delay keeps the previous music and cancels both pending tracks"));
            Run(3);
            Check(Audible("Music/KitchenPrep") && Of("Music/MainMenu").Count == 0, "The replacement eventually takes over");

            // Switch on the first frame Space is audible, before another Update can retire MainMenu.
            Restart("MainMenu");
            Run(2);
            Sim.LoadSeconds["Audio/Music/KitchenPrep"] = 3;
            SceneManager.Load("CutScene");
            Run(0.04, slowest: 0.005);
            space = Of("Music/Space").Single(source => source.Plays == 1);
            double firstFrame = space.StartedAt + 0.001;
            Check(firstFrame > Sim.Now && !Audible("Music/Space"), "Space is still waiting to play");
            Time.unscaledDeltaTime = (float)(firstFrame - Sim.Now);
            Sim.Now = firstFrame;
            Call("Update");
            Check(Audible("Music/Space") && Audible("Music/MainMenu"), "The crossfade has just started");
            SceneManager.Load("KitchenPrep");
            Run(2);
            Check(Audible("Music/Space") && Of("Music/MainMenu").Count == 0,
                "Only Space continues while KitchenPrep loads after the first audible frame");
            Run(3);
            Check(Audible("Music/KitchenPrep") && Of("Music/Space").Count == 0, "KitchenPrep replaces Space");
        }
        Sim.AudioClockRuns = Sim.QueuedCountsAsPlaying = true;
    }

    static void HiddenTab()
    {
        Restart("Kitchen");
        Run(5);
        Sim.Now += 600; // browsers stop running the game while its tab is hidden
        Run(0.6);
        Check(Of("Music/Battle").Count(s => s.Audible) == 1, "Music restarts when a hidden tab comes back");
        Run(Loops["Music/Battle"] * 1.5);
        Check(Of("Music/Battle").Count(s => s.Audible) == 1, "It keeps looping afterwards");
    }

    static void VolumeAndDucking()
    {
        Restart("Kitchen");
        Run(3);
        float full = Of("Music/Battle").Max(s => s.volume);
        Time.timeScale = 0f; Run(1);
        float paused = Of("Music/Battle").Max(s => s.volume);
        Check(paused < full * 0.5f && paused > 0f, "Pausing lowers the music without stopping it");
        Time.timeScale = 1f; Run(1);
        Check(Math.Abs(Of("Music/Battle").Max(s => s.volume) - full) < 0.001f, "Resuming brings it back");
        SceneManager.Load("Tutorial"); Time.timeScale = 0f; Run(1);
        Check(Math.Abs(Of("Music/Battle").Max(s => s.volume) - full) < 0.001f, "Tutorial text doesn't lower the music");
        MusicDirector.EndTutorialText(); Run(1);
        Check(Of("Music/Battle").Max(s => s.volume) < full * 0.5f, "Pausing after the tutorial text lowers the music");
        SceneManager.Load("Kitchen"); Time.timeScale = 1f; Run(1);
        MusicDirector.Duck(2f); Run(0.5);
        Check(Of("Music/Battle").Max(s => s.volume) < full * 0.5f, "A fanfare lowers the music");
        Run(3);
        Check(Math.Abs(Of("Music/Battle").Max(s => s.volume) - full) < 0.001f, "The music returns after a fanfare");
        GameAudio.MusicVolume = 0f; Run(0.1);
        Check(Sim.Sources.All(s => s.volume == 0f), "The music slider silences music and ambience");
    }

    // ---------- files ----------

    static void AssetsMatchTheCode()
    {
        const string audio = "Assets/Resources/Audio/";
        string enumBody = Regex.Match(Read("Assets/Scripts/Polish/GameAudio.cs"), @"enum Sfx\s*\{([^}]*)\}").Groups[1].Value;
        var effects = Regex.Matches(enumBody, @"\w+").Select(m => m.Value).ToList();
        Check(effects.Count > 30, "Found the sound effect list");
        var files = Directory.GetFiles(Path.Combine(Root, audio + "Sfx"), "*.wav").Select(Path.GetFileNameWithoutExtension).ToHashSet();
        int used = 0;
        foreach (var effect in effects)
        {
            int count = 0;
            while (files.Contains($"{effect}_{count + 1}")) count++;
            // Syrup has no new sound yet, on purpose.
            Check(count > 0 || effect == "Syrup", $"{effect} has a recording");
            used += count;
        }
        Check(used == files.Count, "Every effect file belongs to a sound effect, numbered without gaps");

        Check(Loops.Count == 10, "Found every track");
        foreach (var (track, loop) in Loops)
        {
            double extra = OggSeconds(track) - loop;
            Check(extra > 0.05 && extra < 2.1, $"{track} is {extra:F3}s longer than its loop");
        }
        int tracks = Directory.GetFiles(Path.Combine(Root, audio), "*.ogg", SearchOption.AllDirectories).Length;
        Check(tracks == Loops.Count, "Every track file is used");

        var builds = Regex.Matches(Read("ProjectSettings/EditorBuildSettings.asset"), @"path: .*/(.+)\.unity").Select(m => m.Groups[1].Value);
        foreach (var scene in builds.Except(new[] { "MainMenu", "GameSelector" }))
            Check(DirectorSource.Contains($"case \"{scene}\":"), $"Scene {scene} has its own music");

        string original = Read("Assets/Scripts/Polish/OriginalAudio.cs");
        var recordings = Directory.GetFiles(Path.Combine(Root, "Assets/Audio/Original Audio"), "*.wav").Select(Path.GetFileNameWithoutExtension).ToList();
        Check(recordings.Count == 5, "All five original recordings are kept");
        foreach (var name in recordings) Check(original.Contains($"\"{name}\""), $"{name} is marked as original audio");

        var guids = new HashSet<string>();
        foreach (var meta in Directory.GetFiles(Path.Combine(Root, "Assets"), "*.meta", SearchOption.AllDirectories))
            Check(guids.Add(Regex.Match(File.ReadAllText(meta), @"guid: (\w{32})").Groups[1].Value), $"{meta} has its own GUID");
        foreach (var file in Directory.GetFileSystemEntries(Path.Combine(Root, "Assets/Resources/Audio"), "*", SearchOption.AllDirectories))
            Check(file.EndsWith(".meta") || File.Exists(file + ".meta"), $"{file} has a .meta file");
    }

    // Length of an Ogg Vorbis file: its last page counts the samples, its first gives the rate.
    static double OggSeconds(string track)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(Root, "Assets/Resources/Audio", track + ".ogg"));
        int last = bytes.AsSpan().LastIndexOf("OggS"u8), id = bytes.AsSpan().IndexOf("\u0001vorbis"u8);
        return BitConverter.ToInt64(bytes, last + 6) / (double)BitConverter.ToInt32(bytes, id + 12);
    }

    static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "ProjectSettings"))) folder = folder.Parent;
        return folder?.FullName ?? throw new Exception("Run this inside the repository");
    }
}
