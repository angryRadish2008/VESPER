using System.Collections;
using UnityEngine;

// Думка Каїна (або репліка персонажа), коли гравець заходить у зону.
// Текст залежить від шляху Каїна (StoryPath): нейтральний / культ / божевілля.
// Порожній варіант для шляху — береться нейтральний.
[RequireComponent(typeof(Collider2D))]
public class ThoughtTrigger : MonoBehaviour
{
    [Tooltip("Хто говорить. Порожньо — це думка самого Каїна (курсивом)")]
    public string speakerName = "";

    [TextArea(2, 4)] public string neutralText;
    [Tooltip("Шлях культу (Каїн майже нікого не вбиває)")]
    [TextArea(2, 4)] public string cultText;
    [Tooltip("Шлях божевілля (Каїн убиває майже всіх)")]
    [TextArea(2, 4)] public string madnessText;

    [Tooltip("Показати лише один раз за гру (запам'ятовується в збереженні)")]
    public bool onlyOnce = true;
    [Tooltip("Затримка після входу в зону, секунд")]
    public float delay = 0f;
    [Tooltip("Унікальний ID для збереження. Порожньо — створиться з назви сцени і шляху в Hierarchy")]
    public string saveID;

    private bool used;

    private string SaveKey => "thought:" + saveID;

    private void Reset()
    {
        Collider2D zone = GetComponent<Collider2D>();
        if (zone == null)
        {
            BoxCollider2D box = gameObject.AddComponent<BoxCollider2D>();
            box.size = new Vector2(3f, 3f);
            zone = box;
        }
        zone.isTrigger = true;
    }

    private void Awake()
    {
        if (string.IsNullOrEmpty(saveID))
        {
            saveID = Interactable.BuildAutoID(transform);
        }
    }

    private void Start()
    {
        if (onlyOnce && SaveManager.Instance != null && SaveManager.Instance.IsObjectActivated(SaveKey))
        {
            used = true;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (used || !other.CompareTag("Player")) return;
        if (onlyOnce) used = true;
        StartCoroutine(SayAfterDelay());
    }

    private IEnumerator SayAfterDelay()
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Say();
    }

    // Можна викликати і з UnityEvent (наприклад, коли відчинилися двері)
    public void Say()
    {
        PathLines lines = new PathLines(neutralText, cultText, madnessText);
        string text = lines.Get(StoryPath.Current);
        if (string.IsNullOrEmpty(text)) return;

        InteractionPromptUI.ShowThought(text, speakerName);

        if (onlyOnce && SaveManager.Instance != null)
        {
            SaveManager.Instance.RegisterActivatedObject(SaveKey);
        }
    }
}
