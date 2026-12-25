using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioManager2 : MonoBehaviour
{
   [Header("------- Audio Source -------")]
   [SerializeField] AudioSource musicSource; 
   [SerializeField] AudioSource laserSource; 
    
   [Header("------- Audio Clip -------")]
    public AudioClip background;
    public AudioClip laser; 

    public bool playLaser;

    public AudioSource LaserSource => laserSource;
    private float laserBaseVolume = -1f;


    private void Start(){
        if (!OriginalAudio.Enabled) return; // the new music is in MusicDirector
        musicSource.clip = background;
        musicSource.loop = true;
        musicSource.Play();
    }

    void Update(){
        if(playLaser && !OriginalAudio.Enabled){
            GameAudio.Play(Sfx.AlienShoot, 0.5f);
            playLaser = false;
        }
        if(playLaser){
            if (laserBaseVolume < 0f) laserBaseVolume = laserSource.volume;
            laserSource.volume = laserBaseVolume * GameAudio.SfxVolume;
            laserSource.clip = laser;
            laserSource.Play();
            playLaser = false;
        }
    }
}
