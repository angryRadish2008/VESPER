using UnityEngine;
using UnityEngine.UI;

// Панель "Налаштування": гучність (загальна, музика, звуки) і повноекранний режим.
// Однакова для головного меню і для паузи.
public class SettingsPanelUI : MenuPanel
{
    public Slider masterSlider;
    public Slider musicSlider;
    public Slider sfxSlider;
    public Toggle fullscreenToggle;

    private void Awake()
    {
        if (masterSlider != null) masterSlider.onValueChanged.AddListener(value => GameSettings.MasterVolume = value);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(value => GameSettings.MusicVolume = value);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(value => GameSettings.SfxVolume = value);
        if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(value => GameSettings.Fullscreen = value);
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void OnDisable()
    {
        // Записуємо налаштування на диск, коли панель закривається
        GameSettings.Save();
    }

    // Показати поточні значення (без виклику обробників)
    public void Refresh()
    {
        if (masterSlider != null) masterSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
        if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
    }
}
