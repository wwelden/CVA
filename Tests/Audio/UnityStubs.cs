// Just enough of Unity's audio API to run MusicDirector against a simulated clock.
public static class Sim
{
    public static double Now;               // real time, which also drives the sound card
    public static bool AudioClockRuns = true; // false: a platform where AudioSettings.dspTime never moves
    public static bool QueuedCountsAsPlaying = true; // false: isPlaying stays false until a scheduled clip starts
    public static HashSet<string> Missing = new();
    public static HashSet<string> Broken = new();
    public static Dictionary<string, double> LoadSeconds = new();
    public static List<UnityEngine.AudioSource> Sources = new();
    public static Dictionary<string, double> Lengths = new();
}

public static class GameAudio { public static float MusicVolume = 1f; }

namespace UnityEngine
{
    public class Object
    {
        public bool Destroyed;
        public static void Destroy(Object target)
        {
            target.Destroyed = true;
            if (target is AudioSource source) Sim.Sources.Remove(source);
        }
    }

    public class Component : Object { public GameObject gameObject; }
    public class MonoBehaviour : Component { }

    public class GameObject : Object
    {
        public T AddComponent<T>() where T : Component, new()
        {
            var component = new T { gameObject = this };
            if (component is AudioSource source) Sim.Sources.Add(source);
            return component;
        }
    }

    public enum AudioDataLoadState { Unloaded, Loading, Loaded, Failed }

    public class AudioClip : Object
    {
        public string Path;
        private double readyAt = double.PositiveInfinity;
        public double length => Sim.Lengths[Path];
        public AudioDataLoadState loadState => double.IsPositiveInfinity(readyAt) ? AudioDataLoadState.Unloaded :
            Sim.Now < readyAt ? AudioDataLoadState.Loading :
            Sim.Broken.Contains(Path) ? AudioDataLoadState.Failed : AudioDataLoadState.Loaded;
        public bool LoadAudioData()
        {
            if (double.IsPositiveInfinity(readyAt)) readyAt = Sim.Now + Sim.LoadSeconds.GetValueOrDefault(Path);
            return true;
        }
        public bool UnloadAudioData() { readyAt = double.PositiveInfinity; return true; }
    }

    public static class Resources
    {
        private static readonly Dictionary<string, AudioClip> loaded = new();
        public static T Load<T>(string path) where T : AudioClip
        {
            if (Sim.Missing.Contains(path)) return null;
            if (!loaded.TryGetValue(path, out var clip)) loaded[path] = clip = new AudioClip { Path = path };
            return (T)clip;
        }
    }

    public class AudioSource : Component
    {
        public bool playOnAwake, loop, mute;
        public float spatialBlend, volume;
        public int priority;
        public AudioClip clip;
        public double StartedAt = double.PositiveInfinity;
        public int Plays;
        private double End => StartedAt + clip.length;
        public bool Audible => Sim.Now >= StartedAt && Sim.Now < End;
        public bool isPlaying => !double.IsPositiveInfinity(StartedAt) && Sim.Now < End && (Sim.QueuedCountsAsPlaying || Sim.Now >= StartedAt);
        public float time => Audible ? (float)(Sim.Now - StartedAt) : 0f;
        public int timeSamples => (int)(time * 44100);
        public void PlayScheduled(double at) => Begin(at + (Sim.Now - AudioSettings.dspTime));
        public void PlayDelayed(float delay) => Begin(Sim.Now + delay);
        public void Stop() => StartedAt = double.PositiveInfinity;
        private void Begin(double at) { StartedAt = Math.Max(at, Sim.Now); Plays++; }
    }

    public static class AudioSettings { public static double dspTime => Sim.AudioClockRuns ? Sim.Now : 0; }

    public static class Time
    {
        public static float timeScale = 1f, unscaledDeltaTime;
        public static float unscaledTime => (float)Sim.Now;
    }

    public static class Mathf
    {
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float MoveTowards(float from, float to, float step) =>
            Math.Abs(to - from) <= step ? to : from + Math.Sign(to - from) * step;
    }

    public static class Debug { public static int Warnings; public static void LogWarning(object message) => Warnings++; }
}

namespace UnityEngine.SceneManagement
{
    public enum LoadSceneMode { Single, Additive }
    public struct Scene { public string name; }
    public static class SceneManager
    {
        public static event Action<Scene, LoadSceneMode> sceneLoaded;
        public static void Load(string name, LoadSceneMode mode = LoadSceneMode.Single) =>
            sceneLoaded?.Invoke(new Scene { name = name }, mode);
    }
}
