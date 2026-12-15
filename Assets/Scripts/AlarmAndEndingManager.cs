using UnityEngine;

// Тривога: після StartAlarm() у гравця є alarmDuration секунд, щоб утекти,
// інакше — Game Over. Зараз у сценах не використовується.
// Кінцівки рахує SlideshowEndingController (за документом: 3 кінцівки за часткою
// вбитих і вбивством лідера), вбивства — SaveManager. Тут свого лічильника більше немає.
public class AlarmAndEndingManager : MonoBehaviour
{
    public float alarmDuration = 10f;
    public bool isAlarmActive = false;
    public GameObject gameOverPanel;
    public Transform currentCheckpoint;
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
        Debug.Log("Тривога! Є " + alarmDuration + " с, щоб утекти.");
    }

    public void TriggerGameOver()
    {
        isAlarmActive = false;
        Debug.Log("Кінець гри: не встиг утекти.");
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
            Debug.Log("Гравця повернуто на контрольну точку.");
        }
    }

    // Яка кінцівка буде зараз (для перевірки в Console)
    public EndingType EvaluateCurrentEnding()
    {
        SaveManager save = SaveManager.Instance;
        int kills = save != null ? save.killedEnemies : 0;
        int total = save != null ? save.totalEnemies : 0;
        bool leader = save != null && save.cultLeaderKilled;

        EndingType ending = SlideshowEndingController.EvaluateEnding(kills, total, leader);
        Debug.Log("Вбито " + SlideshowEndingController.KillPercent(kills, total).ToString("0") + "%, лідер "
            + (leader ? "убитий" : "живий") + " → кінцівка " + ending);
        return ending;
    }
}
