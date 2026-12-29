using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

using TMPro;

public class VeggieTimer : MonoBehaviour
{
    public float countdown = 60f;

    public GameObject knife;

    public TMP_Text timerText;

    void Start(){
     PlayerPrefs.SetInt("inMinigame", 1);
    }

    void Update()
    {
         if (countdown > 0){
            float before = countdown;
            countdown -= Time.deltaTime;
            GameAudio.CountdownTick(before, countdown);
            timerText.text = countdown.ToString().Split('.')[0];
        }

        if (countdown < 0 && !SceneFader.IsTransitioning){
           GameAudio.Play(Sfx.Success, 0.7f, 0f);
           PlayerPrefs.SetInt("inMinigame", 0);
           int totalSalad = PlayerPrefs.GetInt("Veggie");
           int saladMade = knife.GetComponent<knifeBehavior>().foodCollected + totalSalad;
           PlayerPrefs.SetInt("Veggie", saladMade);
           SceneFader.Load("KitchenPrep");
    }
}
}
