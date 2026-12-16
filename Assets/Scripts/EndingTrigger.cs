using System.Collections;
using UnityEngine;

// Запуск фіналу гри (акт 3, зала з вівтарем).
// Два способи (можна обидва одночасно):
//  1) гравець убив главу культу (поле cultLeader) — через delayAfterLeaderDeath секунд;
//  2) гравець заходить у тригер цього об'єкта (вівтар / вихід) — для шляху "не вбивати лідера".
// Прогрес (вбивства, лідер) передається в сцену кінцівки (Final), де
// SlideshowEndingController вибирає одну з трьох кінцівок.
// Для способу 2 потрібен Collider2D з галочкою Is Trigger на цьому об'єкті.
public class EndingTrigger : MonoBehaviour
{
    public string endingSceneName = "Final";

    [Header("Спосіб 1: убивство глави культу")]
    [Tooltip("Ворог-лідер. Порожньо — спосіб вимкнено")]
    public EnemyAi cultLeader;
    public float delayAfterLeaderDeath = 2f;

    [Header("Спосіб 2: тригер")]
    public bool triggerOnEnter = true;
    [Tooltip("Чекати натискання клавіші в тригері, а не запускати одразу")]
    public bool requireInteract = false;
    public KeyCode interactKey = KeyCode.E;
    [Tooltip("Свій об'єкт підказки (необов'язково). Порожньо — підказка внизу екрана (InteractionPromptUI)")]
    public GameObject promptUI;
    [Tooltip("Текст підказки внизу екрана")]
    public string promptText = "Підійти до вівтаря";

    private bool playerInRange;
    private bool isEnding;

    private void Awake()
    {
        if (cultLeader != null && !cultLeader.isCultLeader)
        {
            // Без цієї позначки вбивство лідера не запам'ятається
            cultLeader.isCultLeader = true;
            Debug.Log("EndingTrigger: ворога " + cultLeader.name + " позначено як главу культу.");
        }
        if (promptUI != null) promptUI.SetActive(false);
    }

    private void OnEnable()
    {
        if (cultLeader != null) cultLeader.OnDeath += OnLeaderDied;
    }

    private void OnDisable()
    {
        if (cultLeader != null) cultLeader.OnDeath -= OnLeaderDied;
    }

    private void Update()
    {
        if (GameplayInput.Blocked || isEnding) return;

        if (triggerOnEnter && requireInteract && playerInRange)
        {
            if (promptUI == null) InteractionPromptUI.ShowPrompt(this, interactKey, promptText);
            if (Input.GetKeyDown(interactKey)) StartEnding();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!triggerOnEnter || isEnding || !other.CompareTag("Player")) return;

        if (requireInteract)
        {
            playerInRange = true;
            if (promptUI != null) promptUI.SetActive(true);
        }
        else
        {
            StartEnding();
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = false;
        if (promptUI != null) promptUI.SetActive(false);
        InteractionPromptUI.HidePrompt(this);
    }

    private void OnLeaderDied()
    {
        if (isEnding) return;
        StartCoroutine(EndingAfterDelay());
    }

    private IEnumerator EndingAfterDelay()
    {
        yield return new WaitForSeconds(delayAfterLeaderDeath);
        StartEnding();
    }

    // Можна викликати з інших скриптів або подій (UnityEvent).
    // Кінцівку вибере SlideshowEndingController за відсотком убивств.
    public void StartEnding()
    {
        StartEndingInternal(-1);
    }

    // Кінцівку вже обрано (розмова з Наставником у BossEncounter)
    public void StartEnding(EndingType ending)
    {
        StartEndingInternal((int)ending);
    }

    private void StartEndingInternal(int forcedEnding)
    {
        if (isEnding) return;

        if (!Application.CanStreamedLevelBeLoaded(endingSceneName))
        {
            Debug.LogError("EndingTrigger: сцени \"" + endingSceneName + "\" немає в File → Build Profiles (Scene List).");
            return;
        }

        isEnding = true;
        if (promptUI != null) promptUI.SetActive(false);
        InteractionPromptUI.HidePrompt(this);

        GameSaveData progress = null;
        if (SaveManager.Instance != null)
        {
            progress = SaveManager.Instance.CreateSnapshot();
            progress.sceneName = endingSceneName;
            progress.hasPlayerPosition = false;
        }
        else if (forcedEnding >= 0)
        {
            progress = new GameSaveData { sceneName = endingSceneName };
        }
        else
        {
            Debug.LogWarning("EndingTrigger: у сцені немає SaveManager — кінцівка візьме прогрес із файлу збереження.");
        }
        if (progress != null) progress.forcedEnding = forcedEnding;

        Debug.Log("Фінал: перехід у сцену " + endingSceneName);
        ScreenFader.LoadScene(endingSceneName, progress);
    }
}
