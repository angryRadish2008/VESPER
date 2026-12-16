using UnityEngine;
using UnityEngine.UI;

// Головне меню. Від SaveManager не залежить (його в сцені меню немає) —
// працює тільки через SaveSystem.
public class MainMenuController : MonoBehaviour
{
    public string newGameSceneName = "Church_Level1";
    public Button continueButton;
    public GameObject mainButtonsPanel;
    [Tooltip("Панель налаштувань (краще з компонентом SettingsPanelUI)")]
    public GameObject settingsPanel;
    [Tooltip("Панель з описом керування (краще з компонентом MenuPanel)")]
    public GameObject controlsPanel;
    [Tooltip("Старий повзунок гучності. Не потрібен, якщо панель налаштувань має SettingsPanelUI.")]
    public Slider masterVolumeSlider;

    [Tooltip("Пролог перед новою грою. Якщо порожньо — одразу завантажиться newGameSceneName.")]
    public SlideshowPrologue prologue;

    private void Start()
    {
        Time.timeScale = 1f;
        SaveSystem.Pending = null;

        RefreshContinueButton();

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        // Кнопка "Назад" у панелі (MenuPanel.Close) повертає до кнопок меню
        SubscribeBack(settingsPanel);
        SubscribeBack(controlsPanel);

        ShowMainMenu();
    }

    private void Update()
    {
        // Esc закриває "Налаштування" / "Керування" і повертає до кнопок меню
        if (Input.GetKeyDown(KeyCode.Escape) && IsSubPanelOpen())
        {
            ShowMainMenu();
            GameSettings.Save();
        }
    }

    // Кнопка "Продовжити" видно, тільки якщо є файл збереження
    // (без збереження вона прихована, щоб у меню не було сірої неактивної кнопки)
    public void RefreshContinueButton()
    {
        if (continueButton != null)
        {
            bool hasSave = SaveSystem.SaveFileExists();
            continueButton.interactable = hasSave;
            continueButton.gameObject.SetActive(hasSave);
        }
    }

    // Кнопка "Нова гра"
    public void OnStartNewGame()
    {
        SaveSystem.DeleteSave();
        SaveSystem.Pending = null;

        if (prologue != null)
        {
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(false);
            prologue.StartPrologue();
        }
        else
        {
            SaveSystem.LoadSceneWithData(newGameSceneName, null);
        }
    }

    // Кнопка "Продовжити"
    public void OnContinueGame()
    {
        if (!SaveSystem.ContinueFromSave())
        {
            // Файл пошкоджений або сцени немає в Build Settings — вимикаємо кнопку
            if (continueButton != null) continueButton.interactable = false;
        }
    }

    // Кнопка "Налаштування"
    public void OnSettingsButton()
    {
        if (mainButtonsPanel != null) mainButtonsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(true);
        if (controlsPanel != null) controlsPanel.SetActive(false);
    }

    // Кнопка "Керування"
    public void OnControlsButton()
    {
        if (mainButtonsPanel != null) mainButtonsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(true);
    }

    // Кнопки "Назад" у панелях
    public void ShowMainMenu()
    {
        if (mainButtonsPanel != null) mainButtonsPanel.SetActive(true);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(false);
    }

    public void SetMasterVolume(float volume)
    {
        GameSettings.MasterVolume = volume;
    }

    // Кнопка "Вихід"
    public void OnQuitGame()
    {
        Debug.Log("Вихід з гри...");
#if UNITY_EDITOR
        // У редакторі просто зупиняємо Play Mode
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SubscribeBack(GameObject panel)
    {
        if (panel == null) return;
        MenuPanel menuPanel = panel.GetComponent<MenuPanel>();
        if (menuPanel != null)
        {
            menuPanel.onClosed.AddListener(ShowMainMenu);
        }
    }

    private bool IsSubPanelOpen()
    {
        return (settingsPanel != null && settingsPanel.activeSelf)
            || (controlsPanel != null && controlsPanel.activeSelf);
    }
}
