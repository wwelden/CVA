using UnityEngine;

public class Music : MonoBehaviour
{
    // public AudioClip audioClip;
    public AudioSource audioSource;
    private void Awake()
    {
        DontDestroyOnLoad(transform.gameObject);
        // audioSource = GetComponent<AudioSource>();
        // audioSource.clip = audioClip;
        // audioSource.loop = true;
        PlayMusic();
    }

    public void PlayMusic()
    {
        if (!OriginalAudio.Enabled) return; // the new music is in MusicDirector
        if (audioSource.isPlaying) return;
        audioSource.Play();
    }

    public void StopMusic()
    {
        audioSource.Stop();
    }
}