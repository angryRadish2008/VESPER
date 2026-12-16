using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Меню паузи (P або Esc): Продовжити, Інвентар, Зберегти гру, Налаштування, Головне меню, Вихід.
// Клавіша I відкриває інвентар одразу (гра теж стає на паузу).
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
    [Tooltip("Панель інвентаря (ключі, записи, ліхтар)")]
    public InventoryUI inventoryPanel;
    [Tooltip("Текст для повідомлень (\"Гру збережено\")")]
    public TMP_Text statusText;

    public KeyCode pauseKey = KeyCode.P;
    [Tooltip("Друга клавіша паузи (також \"назад\" у налаштуваннях та інвентарі)")]
    public KeyCode secondPauseKey = KeyCode.Escape;
    public KeyCode inventoryKey = KeyCode.I;
    public string mainMenuSceneName = "MainMenu";

    [Header("Тексти")]
    public string savedMessage = "Гру збережено";
    public string saveFailedMessage = "Не вдалося зберегти гру";
    public float messageDuration = 2f;

    private PlayerDeath playerDeath;
    private Coroutine messageRoutine;
    // Інвентар відкрили клавішею I прямо з гри — закриття поверне в гру, а не в меню паузи
    private bool inventoryOpenedFromGame;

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
        if (inventoryPanel != null)
        {
            inventoryPanel.onClosed.AddListener(OnInventoryClosed);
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
        if (inventoryPanel != null) inventoryPanel.Hide();
        SetStatus("");
    }

    private void Update()
    {
        bool pausePressed = Input.GetKeyDown(pauseKey) || Input.GetKeyDown(secondPauseKey);
        bool inventoryPressed = Input.GetKeyDown(inventoryKey);
        if (!pausePressed && !inventoryPressed) return;

        if (!IsPaused)
        {
            if (!CanPause()) return;
            Pause();
            if (inventoryPressed && inventoryPanel != null)
            {
                OnInventoryButton();
                inventoryOpenedFromGame = true;
            }
            return;
        }

        // Відкритий інвентар: I, P або Esc закривають його
        if (inventoryPanel != null && inventoryPanel.IsOpen)
        {
            inventoryPanel.Close();
            return;
        }

        // I в меню паузи — відкрити інвентар
        if (inventoryPressed)
        {
            if (inventoryPanel != null && (settingsPanel == null || !settingsPanel.IsOpen)) OnInventoryButton();
            return;
        }

        // P/Esc у налаштуваннях — назад до кнопок паузи, інакше — продовжити гру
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
        inventoryOpenedFromGame = false;
        if (settingsPanel != null) settingsPanel.gameObject.SetActive(false);
        if (inventoryPanel != null) inventoryPanel.Hide();
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    public void ShowButtons()
    {
        if (buttonsGroup != null) buttonsGroup.SetActive(true);
        if (settingsPanel != null && settingsPanel.IsOpen) settingsPanel.gameObject.SetActive(false);
        if (inventoryPanel != null && inventoryPanel.IsOpen) inventoryPanel.Hide();
        SetStatus("");
    }

    // Кнопка "Інвентар"
    public void OnInventoryButton()
    {
        if (inventoryPanel == null) return;
        if (buttonsGroup != null) buttonsGroup.SetActive(false);
        SetStatus("");
        inventoryOpenedFromGame = false;
        inventoryPanel.Open();
    }

    // Інвентар закрили ("Назад", I, P або Esc)
    private void OnInventoryClosed()
    {
        if (inventoryOpenedFromGame)
        {
            Resume();
        }
        else
        {
            ShowButtons();
        }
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
