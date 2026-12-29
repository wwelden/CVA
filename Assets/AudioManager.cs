using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
   [Header("------- Audio Source -------")]
   [SerializeField] AudioSource musicSource; 
    
   [Header("------- Audio Clip -------")]
    public AudioClip background;


    private void Start(){
        if (!OriginalAudio.Enabled) return; // the new music is in MusicDirector
        musicSource.clip = background;
        musicSource.loop = true;
        musicSource.Play();
    }
}
