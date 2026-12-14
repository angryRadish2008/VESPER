using System;
using UnityEngine;

// Канал гучності: музика або звуки (див. VolumeChannel)
public enum AudioChannel
{
    Music,
    Sfx
}

// Налаштування гри: гучність і повноекранний режим.
// Зберігаються в PlayerPrefs і застосовуються під час запуску гри.
public static class GameSettings
{
    private const string MasterKey = "MasterVolume";
    private const string MusicKey = "MusicVolume";
    private const string SfxKey = "SfxVolume";
    private const string FullscreenKey = "Fullscreen";

    // Спрацьовує, коли змінилося будь-яке налаштування (VolumeChannel оновлює гучність)
    public static event Action OnChanged;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnChanged = null;
    }

    // Застосувати збережені налаштування ще до завантаження першої сцени
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyOnStartup()
    {
        AudioListener.volume = MasterVolume;
        if (PlayerPrefs.HasKey(FullscreenKey))
        {
            ApplyFullscreen(Fullscreen);
        }
    }

    // Загальна гучність (0–1). Діє на всі звуки через AudioListener.volume.
    public static float MasterVolume
    {
        get => PlayerPrefs.GetFloat(MasterKey, 1f);
        set
        {
            float volume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterKey, volume);
            AudioListener.volume = volume;
            OnChanged?.Invoke();
        }
    }

    // Гучність музики (0–1)
    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, 0.8f);
        set
        {
            PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
            OnChanged?.Invoke();
        }
    }

    // Гучність звуків: кроки, удари, двері тощо (0–1)
    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxKey, 1f);
        set
        {
            PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value));
            OnChanged?.Invoke();
        }
    }

    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
        set
        {
            PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
            ApplyFullscreen(value);
            OnChanged?.Invoke();
        }
    }

    public static float GetChannelVolume(AudioChannel channel)
    {
        return channel == AudioChannel.Music ? MusicVolume : SfxVolume;
    }

    // Записати налаштування на диск (викликається, коли закривається панель налаштувань)
    public static void Save()
    {
        PlayerPrefs.Save();
    }

    private static void ApplyFullscreen(bool fullscreen)
    {
        // У редакторі Unity це нічого не змінює — працює тільки у зібраній грі
        Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
    }
}
