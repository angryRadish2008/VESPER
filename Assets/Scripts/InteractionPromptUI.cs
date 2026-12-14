using System.Collections;
using TMPro;
using UnityEngine;

// Підказка внизу екрана: "[E] Потягнути важіль" біля предмета,
// короткі повідомлення: "Знайдено: ключ", "Зачинено. Потрібен ключ."
// і думки Каїна / репліки персонажів (ThoughtTrigger, StoryDirector).
// Один такий об'єкт на ігрову сцену (створює Vesper → UI → 3. Setup level scene).
public class InteractionPromptUI : MonoBehaviour
{
    public static InteractionPromptUI Instance { get; private set; }

    [Tooltip("Об'єкт підказки (вмикається/вимикається)")]
    public GameObject promptRoot;
    public TMP_Text promptText;
    [Tooltip("{0} — клавіша, {1} — дія")]
    public string promptFormat = "[{0}] {1}";

    [Header("Повідомлення")]
    public TMP_Text messageText;
    public float messageDuration = 2.5f;

    [Header("Думки й репліки")]
    [Tooltip("Текст для думок Каїна. Порожньо — думки показуються в полі повідомлень")]
    public TMP_Text thoughtText;
    [Tooltip("Мінімум секунд на екрані")]
    public float thoughtDuration = 3.5f;
    [Tooltip("Додаткові секунди на кожну літеру (довгі фрази висять довше)")]
    public float thoughtSecondsPerChar = 0.05f;
    [Tooltip("Як виглядає думка Каїна. {0} — текст")]
    public string thoughtFormat = "<i>{0}</i>";
    [Tooltip("Як виглядає репліка персонажа. {0} — хто говорить, {1} — текст")]
    public string speakerFormat = "<b>{0}:</b> {1}";

    private object promptOwner;
    private Coroutine messageRoutine;
    private Coroutine thoughtRoutine;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        if (promptRoot != null) promptRoot.SetActive(false);
        if (messageText != null) messageText.text = "";
        if (thoughtText != null) thoughtText.text = "";
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // owner — хто показує підказку (щоб чужий предмет випадково її не сховав)
    public static void ShowPrompt(object owner, KeyCode key, string action)
    {
        if (Instance == null) return;
        Instance.promptOwner = owner;
        if (Instance.promptText != null)
        {
            string text = string.Format(Instance.promptFormat, key, action);
            if (Instance.promptText.text != text) Instance.promptText.text = text;
        }
        if (Instance.promptRoot != null && !Instance.promptRoot.activeSelf) Instance.promptRoot.SetActive(true);
    }

    public static void HidePrompt(object owner)
    {
        if (Instance == null || Instance.promptOwner != owner) return;
        Instance.promptOwner = null;
        if (Instance.promptRoot != null) Instance.promptRoot.SetActive(false);
    }

    public static void ShowMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        if (Instance == null || Instance.messageText == null)
        {
            Debug.Log(message);
            return;
        }

        if (Instance.messageRoutine != null) Instance.StopCoroutine(Instance.messageRoutine);
        Instance.messageRoutine = Instance.StartCoroutine(Instance.MessageRoutine(message));
    }

    // Думка Каїна (speaker порожній) або репліка персонажа
    public static void ShowThought(string text, string speaker = "")
    {
        if (string.IsNullOrEmpty(text)) return;

        if (Instance == null)
        {
            Debug.Log(string.IsNullOrEmpty(speaker) ? text : speaker + ": " + text);
            return;
        }

        string formatted = string.IsNullOrEmpty(speaker)
            ? string.Format(Instance.thoughtFormat, text)
            : string.Format(Instance.speakerFormat, speaker, text);

        if (Instance.thoughtText == null)
        {
            ShowMessage(formatted);
            return;
        }

        if (Instance.thoughtRoutine != null) Instance.StopCoroutine(Instance.thoughtRoutine);
        float duration = Instance.thoughtDuration + text.Length * Instance.thoughtSecondsPerChar;
        Instance.thoughtRoutine = Instance.StartCoroutine(Instance.ThoughtRoutine(formatted, duration));
    }

    private IEnumerator ThoughtRoutine(string text, float duration)
    {
        const float fade = 0.4f;
        thoughtText.text = text;

        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            thoughtText.alpha = t / fade;
            yield return null;
        }
        thoughtText.alpha = 1f;

        yield return new WaitForSecondsRealtime(duration);

        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            thoughtText.alpha = 1f - t / fade;
            yield return null;
        }
        thoughtText.text = "";
        thoughtText.alpha = 1f;
        thoughtRoutine = null;
    }

    private IEnumerator MessageRoutine(string message)
    {
        messageText.text = message;
        yield return new WaitForSecondsRealtime(messageDuration);
        messageText.text = "";
        messageRoutine = null;
    }
}
