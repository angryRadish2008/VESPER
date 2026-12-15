using System.Collections;
using UnityEngine;

// Ігрові звуки, які грає AudioManager (кліпи задаються в Inspector)
public enum GameSound
{
    Spotted,        // ворог помітив гравця
    Alarm,          // ворог підняв тривогу
    PlayerPunch,    // удар гравця
    EnemyAttack,    // удар ворога
    EnemyDeath,     // смерть ворога
    PlayerDeath     // смерть гравця
}

// Звук гри: музика, фоновий звук (дощ, вітер, хор) і ігрові звуки.
// Один на всю гру: живе між сценами (DontDestroyOnLoad).
// Можна покласти в кожну сцену (префаб) — зайві копії видаляються самі.
// Музику і фон для сцени задає компонент SceneMusic у цій сцені.
// Гучність береться з налаштувань (GameSettings): музика — "Музика", фон і звуки — "Звуки".
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [System.Serializable]
    public struct SoundEntry
    {
        public GameSound sound;
        public AudioClip[] clips;   // якщо кілька — грається випадковий
        [Range(0f, 1f)] public float volume;
    }

    [Header("Ігрові звуки")]
    public SoundEntry[] sounds = new SoundEntry[0];

    [Header("Музика і фон")]
    [Tooltip("Скільки секунд плавно змінюється музика між сценами")]
    public float crossfadeDuration = 1.5f;

    private AudioSource musicA;
    private AudioSource musicB;
    private AudioSource ambientSource;
    private AudioSource sfxSource;
    private AudioSource activeMusic;
    private float musicBaseVolume = 1f;
    private float ambientBaseVolume = 1f;
    private Coroutine musicRoutine;
    private Coroutine ambientRoutine;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Уже є менеджер з попередньої сцени
            Destroy(gameObject);
            return;
        }
        Instance = this;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        musicA = CreateSource("Music A", true);
        musicB = CreateSource("Music B", true);
        ambientSource = CreateSource("Ambient", true);
        sfxSource = CreateSource("SFX", false);
        activeMusic = musicA;
    }

    private void OnEnable()
    {
        GameSettings.OnChanged += ApplyVolumes;
    }

    private void OnDisable()
    {
        GameSettings.OnChanged -= ApplyVolumes;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        GameObject child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D-звук
        // Музика й фон грають і на паузі (Time.timeScale = 0) — це нормально
        return source;
    }

    // ───────────── Ігрові звуки ─────────────

    // Зіграти ігровий звук. Якщо менеджера немає або кліп не задано — нічого не станеться.
    public static void Play(GameSound sound)
    {
        if (Instance == null) return;
        Instance.PlayInternal(sound);
    }

    // Зіграти довільний кліп як звук (з урахуванням гучності "Звуки")
    public static void PlayClip(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        if (Instance == null || Instance.sfxSource == null)
        {
            // Менеджера немає (сцену запущено без нього) — граємо біля камери
            Vector3 position = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            AudioSource.PlayClipAtPoint(clip, position, volume * GameSettings.SfxVolume);
            return;
        }
        Instance.sfxSource.PlayOneShot(clip, volume * GameSettings.SfxVolume);
    }

    private void PlayInternal(GameSound sound)
    {
        foreach (SoundEntry entry in sounds)
        {
            if (entry.sound != sound || entry.clips == null || entry.clips.Length == 0) continue;

            AudioClip clip = entry.clips[Random.Range(0, entry.clips.Length)];
            float volume = entry.volume > 0f ? entry.volume : 1f;
            PlayClip(clip, volume);
            return;
        }
    }

    // ───────────── Музика і фон ─────────────

    public static void PlayMusic(AudioClip clip, float volume = 1f)
    {
        if (Instance == null) return;
        Instance.ChangeMusic(clip, volume);
    }

    public static void PlayAmbient(AudioClip clip, float volume = 1f)
    {
        if (Instance == null) return;
        Instance.ChangeAmbient(clip, volume);
    }

    private void ChangeMusic(AudioClip clip, float volume)
    {
        // Та сама музика вже грає — не перезапускаємо
        if (activeMusic.clip == clip && (clip == null || activeMusic.isPlaying))
        {
            musicBaseVolume = volume;
            ApplyVolumes();
            return;
        }

        AudioSource from = activeMusic;
        AudioSource to = activeMusic == musicA ? musicB : musicA;
        activeMusic = to;
        musicBaseVolume = volume;

        if (musicRoutine != null) StopCoroutine(musicRoutine);
        musicRoutine = StartCoroutine(Crossfade(from, to, clip, MusicVolume));
    }

    private void ChangeAmbient(AudioClip clip, float volume)
    {
        if (ambientSource.clip == clip && (clip == null || ambientSource.isPlaying))
        {
            ambientBaseVolume = volume;
            ApplyVolumes();
            return;
        }

        ambientBaseVolume = volume;
        if (ambientRoutine != null) StopCoroutine(ambientRoutine);
        ambientRoutine = StartCoroutine(SwapAmbient(clip));
    }

    private IEnumerator Crossfade(AudioSource from, AudioSource to, AudioClip clip, float targetVolume)
    {
        to.clip = clip;
        to.volume = 0f;
        if (clip != null) to.Play();

        float startFrom = from.volume;
        float time = 0f;
        while (time < crossfadeDuration)
        {
            time += Time.unscaledDeltaTime;
            float t = time / crossfadeDuration;
            from.volume = Mathf.Lerp(startFrom, 0f, t);
            to.volume = Mathf.Lerp(0f, MusicVolume, t);
            yield return null;
        }

        from.Stop();
        from.clip = null;
        to.volume = MusicVolume;
        musicRoutine = null;
    }

    private IEnumerator SwapAmbient(AudioClip clip)
    {
        float half = crossfadeDuration * 0.5f;
        yield return FadeSource(ambientSource, 0f, half);

        ambientSource.Stop();
        ambientSource.clip = clip;
        if (clip != null)
        {
            ambientSource.Play();
            yield return FadeSource(ambientSource, AmbientVolume, half);
        }
        ambientRoutine = null;
    }

    private IEnumerator FadeSource(AudioSource source, float target, float duration)
    {
        float start = source.volume;
        float time = 0f;
        while (time < duration)
        {
            time += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(start, target, time / duration);
            yield return null;
        }
        source.volume = target;
    }

    private float MusicVolume => musicBaseVolume * GameSettings.MusicVolume;
    private float AmbientVolume => ambientBaseVolume * GameSettings.SfxVolume;

    // Гравець рухає повзунки в налаштуваннях
    private void ApplyVolumes()
    {
        if (musicRoutine == null && activeMusic != null) activeMusic.volume = MusicVolume;
        if (ambientRoutine == null && ambientSource != null) ambientSource.volume = AmbientVolume;
    }
}
