using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Меню паузи (Esc): Продовжити, Зберегти гру, Налаштування, Головне меню, Вихід.
// На паузі час зупинено (Time.timeScale = 0), а керування гравцем вимкнено
// (PlayerController, PlayerStealthCombat, HidingSpot перевіряють PauseMenu.IsPaused).
public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    [Tooltip("Уся панель паузи (затемнення + кнопки)")]
    public GameObject pausePanel;
    [Tooltip("Група з кнопками паузи (ховається, коли відкриті налаштування)")]
    public GameObject buttonsGroup;
    public SettingsPanelUI settingsPanel;
    [Tooltip("Текст для повідомлень (\"Гру збережено\")")]
    public TMP_Text statusText;

    public KeyCode pauseKey = KeyCode.Escape;
    public string mainMenuSceneName = "MainMenu";

    [Header("Тексти")]
    public string savedMessage = "Гру збережено";
    public string saveFailedMessage = "Не вдалося зберегти гру";
    public float messageDuration = 2f;

    private PlayerDeath playerDeath;
    private Coroutine messageRoutine;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsPaused = false;
    }

    private void Awake()
    {
        if (settingsPanel != null)
        {
            settingsPanel.onClosed.AddListener(ShowButtons);
        }
    }

    private void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerDeath = player.GetComponent<PlayerDeath>();
        }

        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.gameObject.SetActive(false);
        SetStatus("");
    }

    private void Update()
    {
        if (!Input.GetKeyDown(pauseKey)) return;

        if (!IsPaused)
        {
            if (CanPause()) Pause();
            return;
        }

        // Esc у налаштуваннях — назад до кнопок паузи, інакше — продовжити гру
        if (settingsPanel != null && settingsPanel.IsOpen)
        {
            settingsPanel.Close();
        }
        else
        {
            Resume();
        }
    }

    private bool CanPause()
    {
        // Відкрита записка, затемнення або щойно закрили записку тією ж клавішею Esc
        if (GameplayInput.Blocked) return false;
        // Під час смерті гравця і на екрані Game Over пауза не потрібна
        if (playerDeath != null && playerDeath.IsDead) return false;
        // Гру вже зупинило щось інше (наприклад, Game Over без PlayerDeath)
        if (Time.timeScale == 0f) return false;
        return true;
    }

    public void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        if (pausePanel != null) pausePanel.SetActive(true);
        ShowButtons();
    }

    // Кнопка "Продовжити"
    public void Resume()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        if (settingsPanel != null) settingsPanel.gameObject.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    public void ShowButtons()
    {
        if (buttonsGroup != null) buttonsGroup.SetActive(true);
        if (settingsPanel != null && settingsPanel.IsOpen) settingsPanel.gameObject.SetActive(false);
        SetStatus("");
    }

    // Кнопка "Зберегти гру"
    public void OnSaveButton()
    {
        bool saved = SaveManager.Instance != null && SaveManager.Instance.TrySaveGame();
        ShowMessage(saved ? savedMessage : saveFailedMessage);
    }

    // Кнопка "Налаштування"
    public void OnSettingsButton()
    {
        if (settingsPanel == null) return;
        if (buttonsGroup != null) buttonsGroup.SetActive(false);
        settingsPanel.Open();
    }

    // Кнопка "Головне меню"
    public void OnMainMenuButton()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        SaveSystem.Pending = null;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    // Кнопка "Вихід"
    public void OnQuitButton()
    {
#if UNITY_EDITOR
        // У редакторі просто зупиняємо Play Mode
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void ShowMessage(string message)
    {
        if (messageRoutine != null) StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(MessageRoutine(message));
    }

    private IEnumerator MessageRoutine(string message)
    {
        SetStatus(message);
        // Realtime — бо на паузі звичайний час зупинено
        yield return new WaitForSecondsRealtime(messageDuration);
        SetStatus("");
        messageRoutine = null;
    }

    private void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }

    private void OnDestroy()
    {
        // Якщо сцену вивантажили під час паузи — відновлюємо час
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
        }
    }
}
