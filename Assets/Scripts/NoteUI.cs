using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Вікно для читання записок (NotePickup). Один такий об'єкт на ігрову сцену
// (створює Vesper → UI → 3. Setup level scene).
// Закривається клавішами E, Esc, Пробіл, Enter або кнопкою "Закрити".
public class NoteUI : MonoBehaviour
{
    public static NoteUI Instance { get; private set; }
    public static bool IsOpen { get; private set; }

    public GameObject panel;
    public TMP_Text titleText;
    public TMP_Text bodyText;
    [Tooltip("Картинка записки. Ховається, якщо в записці її немає")]
    public Image image;
    [Tooltip("Зупиняти гру, поки записка відкрита")]
    public bool pauseGame = true;

    private int openedFrame = -1;
    private bool pausedByMe;

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        IsOpen = false;
    }

    private void Awake()
    {
        Instance = this;
        if (panel != null) panel.SetActive(false);
    }

    public static void Show(string title, string text, Sprite picture)
    {
        if (Instance == null || Instance.panel == null)
        {
            // Вікна в сцені немає — показуємо хоча б у Console
            Debug.Log(title + "\n" + text);
            return;
        }
        Instance.Open(title, text, picture);
    }

    private void Open(string title, string text, Sprite picture)
    {
        if (titleText != null) titleText.text = title;
        if (bodyText != null) bodyText.text = text;
        if (image != null)
        {
            image.sprite = picture;
            image.gameObject.SetActive(picture != null);
        }

        panel.SetActive(true);
        IsOpen = true;
        openedFrame = Time.frameCount;

        if (pauseGame && Time.timeScale > 0f)
        {
            Time.timeScale = 0f;
            pausedByMe = true;
        }
    }

    private void Update()
    {
        // У кадрі відкриття не закриваємо (та сама клавіша E)
        if (!IsOpen || Time.frameCount == openedFrame) return;

        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape)
            || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            Close();
        }
    }

    // Кнопка "Закрити"
    public void Close()
    {
        if (!IsOpen) return;

        if (panel != null) panel.SetActive(false);
        IsOpen = false;
        GameplayInput.MarkClosedThisFrame();

        if (pausedByMe)
        {
            Time.timeScale = 1f;
            pausedByMe = false;
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        if (IsOpen && pausedByMe) Time.timeScale = 1f;
        IsOpen = false;
        Instance = null;
    }
}
