using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Затемнення екрана при переході між сценами.
// Нічого додавати в сцену не треба: об'єкт створюється сам при першому виклику
// ScreenFader.LoadScene(...) і живе між сценами (DontDestroyOnLoad).
// Екран плавно темніє → завантажується сцена → екран плавно світлішає.
public class ScreenFader : MonoBehaviour
{
    public static bool IsFading { get; private set; }

    // Тривалість одного затемнення / прояснення (секунди)
    public static float FadeDuration = 0.5f;

    private static ScreenFader instance;
    private Image overlay;
    private bool fadeInAfterLoad;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsFading = false;
        FadeDuration = 0.5f;
        instance = null;
    }

    // Затемнити екран і завантажити сцену з даними прогресу (data може бути null)
    public static void LoadScene(string sceneName, GameSaveData data)
    {
        ScreenFader fader = GetOrCreate();
        if (IsFading) return;
        fader.StartCoroutine(fader.FadeOutAndLoad(sceneName, data));
    }

    private static ScreenFader GetOrCreate()
    {
        if (instance != null) return instance;

        GameObject go = new GameObject("ScreenFader");
        DontDestroyOnLoad(go);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // поверх усього інтерфейсу

        GameObject imageGo = new GameObject("Overlay");
        imageGo.transform.SetParent(go.transform, false);
        Image image = imageGo.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;

        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        instance = go.AddComponent<ScreenFader>();
        instance.overlay = image;
        return instance;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private IEnumerator FadeOutAndLoad(string sceneName, GameSaveData data)
    {
        IsFading = true;
        // Гра стоїть, поки темніє екран (ворог не вдарить у цей момент)
        Time.timeScale = 0f;
        overlay.raycastTarget = true;

        yield return Fade(0f, 1f);

        fadeInAfterLoad = true;
        // LoadSceneWithData повертає Time.timeScale = 1
        SaveSystem.LoadSceneWithData(sceneName, data);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!fadeInAfterLoad) return;
        fadeInAfterLoad = false;
        StartCoroutine(FadeInRoutine());
    }

    private IEnumerator FadeInRoutine()
    {
        yield return Fade(1f, 0f);
        overlay.raycastTarget = false;
        IsFading = false;
    }

    private IEnumerator Fade(float from, float to)
    {
        float time = 0f;
        while (time < FadeDuration)
        {
            time += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(from, to, time / FadeDuration));
            yield return null;
        }
        SetAlpha(to);
    }

    private void SetAlpha(float alpha)
    {
        Color color = overlay.color;
        color.a = alpha;
        overlay.color = color;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            IsFading = false;
        }
    }
}
