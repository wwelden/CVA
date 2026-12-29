using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// While the original audio is switched off, builds leave its recordings out, so players don't
// download music they can't hear. Only the built copy of each scene changes, never the scene files.
[BuildCallbackVersion(OriginalAudio.BuildVersion)]
public sealed class OriginalAudioStripper : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        // The report is null when entering Play mode, where there is nothing to download.
        if (report == null || OriginalAudio.Enabled) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
                if (OriginalAudio.IsRecording(source.clip)) source.clip = null;
            foreach (var manager in root.GetComponentsInChildren<AudioManager>(true))
                if (OriginalAudio.IsRecording(manager.background)) manager.background = null;
            foreach (var manager in root.GetComponentsInChildren<AudionManagerScene1>(true))
                if (OriginalAudio.IsRecording(manager.background1)) manager.background1 = null;
            foreach (var manager in root.GetComponentsInChildren<AudioManager2>(true))
            {
                if (OriginalAudio.IsRecording(manager.background)) manager.background = null;
                if (OriginalAudio.IsRecording(manager.laser)) manager.laser = null;
            }
        }
    }
}
