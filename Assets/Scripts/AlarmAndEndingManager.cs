using UnityEngine;
using UnityEngine.SceneManagement;

public class AlarmAndEndingManager : MonoBehaviour
{
    public float alarmDuration = 10f;
    public bool isAlarmActive = false;
    public GameObject gameOverPanel;
    public Transform currentCheckpoint;
    public int totalEnemiesInRun = 5;
    public int killedEnemies = 0;
    private float alarmTimer;
    private GameObject playerObj;

    void Start()
    {
        playerObj = GameObject.FindGameObjectWithTag("Player");
        alarmTimer = alarmDuration;
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
    }

    void Update()
    {
        if (!isAlarmActive) return;

        alarmTimer -= Time.deltaTime;
        if (alarmTimer <= 0f)
        {
            alarmTimer = 0f;
            isAlarmActive = false;
            TriggerGameOver();
        }
    }

    public void StartAlarm()
    {
        isAlarmActive = true;
        alarmTimer = alarmDuration;
        Debug.Log("Alarm started! You have " + alarmDuration + " seconds to escape.");
    }

    public void TriggerGameOver()
    {
        isAlarmActive = false;
        Debug.Log("Game Over! You failed to escape in time.");
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }
        Time.timeScale = 0f;
    }

    public void RespawnAtCheckpoint()
    {
        Time.timeScale = 1f;
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
        isAlarmActive = false;
        alarmTimer = alarmDuration;

        if (playerObj != null && currentCheckpoint != null)
        {
            playerObj.transform.position = currentCheckpoint.position;
            Debug.Log("Player respawned at checkpoint.");
        }
    }

    public void RegisterEnemyKill()
    {
        killedEnemies++;
    }

    public string EvaluateEndingByKillPercentage()
    {
        float killPercentage = totalEnemiesInRun > 0 ? (float)killedEnemies / totalEnemiesInRun * 100f : 0f;

        string ending;
        if (killPercentage <= 0f)
        {
            ending = "Pacifist Ending";
        }
        else if (killPercentage >= 100f)
        {
            ending = "Massacre Ending";
        }
        else
        {
            ending = "Neutral Ending";
        }
        Debug.Log("Kill Percentage: " + killPercentage + "% - Ending: " + ending);
        return ending;
    }
}
