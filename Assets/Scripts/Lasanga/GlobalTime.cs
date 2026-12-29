using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using Unity.VisualScripting;
using UnityEngine.SceneManagement;


public class GlobalTime : MonoBehaviour
{    
    public TMP_Text clock;
    public float timer;
    public int inMinigame;
  
    public void Start(){

      if (!PlayerPrefs.HasKey("Timer")){
       int waveNumber = GameData.waveNumber;
       float prepTime =  Mathf.Max(100 - 5 * (waveNumber - 1), 30);
       PlayerPrefs.SetFloat("Timer", prepTime);
       PlayerPrefs.Save();
      }
    }
   public void Update(){
        inMinigame = PlayerPrefs.GetInt("inMinigame");
        timer = PlayerPrefs.GetFloat("Timer");
        clock.text = timer.ToString().Split('.')[0];
          if (timer > 0){
            float before = timer;
            timer -= Time.deltaTime;
               if (timer < 0) {
               timer = 0;
              } 
            // Minigames have a countdown of their own.
            if (inMinigame == 0) GameAudio.CountdownTick(before, timer);
            PlayerPrefs.SetFloat("Timer", timer);
        }

        else if (timer == 0){
          inMinigame = PlayerPrefs.GetInt("inMinigame");
          if (inMinigame == 0){
            Invoke("EndPrep", 2f);
          }
        
        }
    }

    // Persist the timer once on scene exit instead of writing storage every frame.
    void OnDisable(){
       PlayerPrefs.Save();
    }

    public void EndPrep(){
       SceneFader.Load("EndPrepTime");
    }

}