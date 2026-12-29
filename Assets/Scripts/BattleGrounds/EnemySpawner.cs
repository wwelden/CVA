using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;


public class EnemySpawner : MonoBehaviour
{
    public Enemy enemyPrefab;
    public Shooter shooterPrefab;
    public Brute brutePrefab;
    public float spawnRate = 2f;
    public int spawnAmount = 1;
    public int enemyCount = 0;
    public float waveTime = 120f;
    public int WaveCount = 1;
    private const float RushSeconds = 40f;
    private bool rushing;

    public List<Enemy> enemies = new List<Enemy>();
    public List<Shooter> shooters = new List<Shooter>();
    public List<Brute> brutes = new List<Brute>();

    public void SetWaveTime(float time)
    {
        waveTime = time;
        GameData.globalWaveTime = waveTime;
    }
    public void SetSpawnRate(float rate)
    {
        spawnRate = rate;
    }
    public void SetSpawnAmount(int amount)
    {
        spawnAmount = amount;
    }

    private void Start()
    {
        StartSpawning();
    }

    public void StartSpawning()
    {
        InvokeRepeating(nameof(Spawn), spawnRate, spawnRate);
        InvokeRepeating(nameof(SpawnShooter), spawnRate * 10, spawnRate * 5);
        InvokeRepeating(nameof(SpawnBrute), spawnRate * 5, spawnRate * 5);
    }
    public void endSpawning()
    {
        CancelInvoke(nameof(Spawn));
        CancelInvoke(nameof(SpawnShooter));
        CancelInvoke(nameof(SpawnBrute));
    }

    public void Spawn()
    {
        for (int i = 0; i < spawnAmount; i++)
        {
            Enemy enemy = Instantiate(enemyPrefab, GridSpawning(), Quaternion.identity);
            GameData.enemies.Add(enemy);
            // enemies.Add(enemy);
        }
        if (Random.value < 0.35f) GameAudio.Play(Sfx.AlienChatter, 0.35f, 0.15f);
    }
    public Vector2 GridSpawning()
    {
        float rand = Random.Range(-4.8f, 4.2f);
        Vector2 position = new Vector2(4.95f, 0f);
        position.y = GameData.LockYPosition(rand);
        return position;
    }



    public void SpawnShooter()
    {
        Shooter shooter = Instantiate(shooterPrefab, GridSpawning(), Quaternion.identity);
        GameData.shooters.Add(shooter);
        // shooters.Add(shooter);
        GameAudio.Play(Sfx.AlienChatter, 0.35f, 0.15f);
    }
    public void SpawnBrute()
    {
        Brute brute = Instantiate(brutePrefab, GridSpawning(), Quaternion.identity);
        GameData.brutes.Add(brute);
        // brutes.Add(brute);
        GameAudio.Play(Sfx.BruteRoar, 0.6f);
    }
    public bool AllEnemiesDead()
    {
        return enemyCount <= 0;
    }

    public int updateEnemyCount()
    {
        GameObject[] enemies = GameObject.FindGameObjectsWithTag("Enemy");
        return enemies.Length;
    }

    private void Update()
    {
        enemyCount = updateEnemyCount();
        waveTime -= Time.deltaTime;
        GameData.globalWaveTime = waveTime;
        // Tutorials share this spawner; only a real battle builds to a final rush.
        if (!rushing && waveTime <= RushSeconds && gameObject.scene.name == "Kitchen")
        {
            rushing = true;
            GameAudio.Play(Sfx.FinalRush, 0.8f, 0f);
            MusicDirector.StartRush();
        }
        if (waveTime <= 0)
        {
            endSpawning();
            // The fade keeps this scene running for a moment; only advance the wave once.
            if (AllEnemiesDead() && !SceneFader.IsTransitioning)
            {
                GameData.waveNumber++;
                GameData.playerScore += 1000;
                GameData.isFast = false;
                GameAudio.Play(Sfx.WaveClear, 0.8f, 0f);
                SceneFader.Load("WaveTransition");
            }
        }

    }


}
