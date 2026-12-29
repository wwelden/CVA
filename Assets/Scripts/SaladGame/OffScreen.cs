using UnityEngine;
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
public class OffScreen : MonoBehaviour
{

    public void Start(){
        livesText.text = $"LIVES: {lives}";
    }

    public int lives = 5;
    public TextMeshProUGUI livesText;
    public GameObject knife;
    public void GameOver(){
        PlayerPrefs.SetInt("inMinigame", 0);
        int totalSalad = PlayerPrefs.GetInt("Veggie");
        int saladMade = knife.GetComponent<knifeBehavior>().foodCollected + totalSalad;
        PlayerPrefs.SetInt("Veggie", saladMade);
        SceneFader.Load("KitchenPrep");
    }

    void OnCollisionEnter2D(Collision2D collision){
        // Vegetables keep falling while the finished game fades out.
        if (lives <= 0 || SceneFader.IsTransitioning) return;
        if(collision.gameObject.tag == "Cabbage" || collision.gameObject.tag == "Brussel Sprout"|| collision.gameObject.tag == "Bok Choy"|| collision.gameObject.tag == "Tomato"){
            lives--;
            GameAudio.PlayAdded(lives == 0 ? Sfx.Fail : Sfx.Error, 0.7f, 0f);
            livesText.text = $"LIVES: {lives}";
            Destroy(collision.gameObject);
            if(lives == 0){
                GameOver();
            }
        }

    }

}
