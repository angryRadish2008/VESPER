using UnityEngine;

// Вішається на будь-який AudioSource (музика, дощ, кроки...) і підлаштовує його гучність
// під налаштування гравця: Music — повзунок "Музика", Sfx — повзунок "Звуки".
// Загальна гучність діє на все автоматично (через AudioListener).
[RequireComponent(typeof(AudioSource))]
public class VolumeChannel : MonoBehaviour
{
    public AudioChannel channel = AudioChannel.Sfx;

    private AudioSource source;
    private float baseVolume = 1f;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        // Гучність, виставлена в Inspector, — це 100% для цього звуку
        baseVolume = source.volume;
    }

    private void OnEnable()
    {
        GameSettings.OnChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        GameSettings.OnChanged -= Apply;
    }

    private void Apply()
    {
        if (source != null)
        {
            source.volume = baseVolume * GameSettings.GetChannelVolume(channel);
        }
    }
}
