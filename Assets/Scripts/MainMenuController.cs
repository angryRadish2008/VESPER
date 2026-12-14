using UnityEngine;
using UnityEngine.UI;

// Головне меню. Від SaveManager не залежить (його в сцені меню немає) —
// працює тільки через SaveSystem.
public class MainMenuController : MonoBehaviour
{
    public string newGameSceneName = "Church_Level1";
    public Button continueButton;
    public GameObject mainButtonsPanel;
    public GameObject settingsPanel;
    public GameObject controlsPanel;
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
            float savedVolume = PlayerPrefs.GetFloat("MasterVolume", 1f);
            masterVolumeSlider.value = savedVolume;
            AudioListener.volume = savedVolume;
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        ShowMainMenu();
    }

    private void Update()
    {
        // Esc закриває "Налаштування" / "Керування" і повертає до кнопок меню
        if (Input.GetKeyDown(KeyCode.Escape) && IsSubPanelOpen())
        {
            ShowMainMenu();
        }
    }

    // Кнопка "Продовжити" активна, тільки якщо є файл збереження
    public void RefreshContinueButton()
    {
        if (continueButton != null)
        {
            continueButton.interactable = SaveSystem.SaveFileExists();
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
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat("MasterVolume", volume);
        PlayerPrefs.Save();
    }

    // Кнопка "Вихід"
    public void OnQuitGame()
    {
        Debug.Log("Вихід з гри...");
        Application.Quit();
    }

    private bool IsSubPanelOpen()
    {
        return (settingsPanel != null && settingsPanel.activeSelf)
            || (controlsPanel != null && controlsPanel.activeSelf);
    }
}
