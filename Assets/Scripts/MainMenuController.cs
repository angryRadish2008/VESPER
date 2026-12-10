using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    public string newGameSceneName = "Church_Level1";
    public Button continueButton;
    public GameObject mainButtonsPanel;
    public GameObject settingsPanel;
    public GameObject controlsPanel;
    public Slider masterVolumeSlider;
    private string saveFilePath => Path.Combine(Application.persistentDataPath, "savegame.json");

    private void Start()
    {
        Time.timeScale = 1f;
        bool saveFileExists = File.Exists(saveFilePath);
        if (continueButton != null)
        {
            continueButton.interactable = saveFileExists;
        }

        if (masterVolumeSlider != null)
        {
            float savedVolume = PlayerPrefs.GetFloat("MasterVolume", 1f);
            masterVolumeSlider.value = savedVolume;
            AudioListener.volume = savedVolume;
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        ShowMainMenu();
    }

    public void OnStartNewGame()
    {
        if (File.Exists(saveFilePath))
        {
            File.Delete(saveFilePath);
        }
        
        SceneManager.LoadScene(newGameSceneName);
    }

    public void OnContinueGame()
    {
        if (!File.Exists(saveFilePath)) return;

        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.LoadGame();
        }
        else
        {
            string json = File.ReadAllText(saveFilePath);
            SceneManager.LoadScene(newGameSceneName);
        }
    }

    public void OnSettingsButton()
    {
        if (mainButtonsPanel != null) mainButtonsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(true);
    }

    public void OnControlsButton()
    {
        if (mainButtonsPanel != null) mainButtonsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (controlsPanel != null) controlsPanel.SetActive(true);
    }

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

    public void OnQuitGame()
    {
        Debug.Log("Quitting game...");
        Application.Quit();
    }
}
