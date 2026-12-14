using System.Collections;
using TMPro;
using UnityEngine;

// Підказка внизу екрана: "[E] Потягнути важіль" біля предмета,
// і короткі повідомлення: "Знайдено: ключ", "Зачинено. Потрібен ключ."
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

    private object promptOwner;
    private Coroutine messageRoutine;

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

    private IEnumerator MessageRoutine(string message)
    {
        messageText.text = message;
        yield return new WaitForSecondsRealtime(messageDuration);
        messageText.text = "";
        messageRoutine = null;
    }
}
