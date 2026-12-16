using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Одна репліка діалогу
[Serializable]
public class DialogueLine
{
    [Tooltip("Хто говорить (порожньо — думка Каїна)")]
    public string speaker;
    [TextArea(2, 5)]
    public string text;

    public DialogueLine() { }

    public DialogueLine(string speaker, string text)
    {
        this.speaker = speaker;
        this.text = text;
    }
}

// Вікно діалогу внизу екрана: ім'я, текст по літері, до двох варіантів відповіді.
// E / Пробіл / Enter / клік — далі. Варіанти — кнопками мишею або клавішами 1 і 2.
// Використовує BossEncounter (розмова з Наставником).
public class DialogueUI : MonoBehaviour
{
    [Header("Об'єкти вікна")]
    public GameObject panel;
    public TMP_Text speakerText;
    public TMP_Text bodyText;
    [Tooltip("Підказка \"E — далі\" у кутку вікна")]
    public TMP_Text continueHint;
    [Tooltip("Кнопки варіантів відповіді (дві)")]
    public Button[] choiceButtons = new Button[0];

    [Header("Налаштування")]
    public float typingSpeed = 0.03f;
    public string continueHintText = "E — далі";
    [Tooltip("Колір імені Наставника")]
    public Color leaderNameColor = new Color(0.85f, 0.25f, 0.25f, 1f);
    [Tooltip("Колір імені Каїна і думок")]
    public Color kainNameColor = new Color(0.8f, 0.78f, 0.7f, 1f);
    [Tooltip("Ім'я, яке фарбується кольором Каїна")]
    public string kainName = "Каїн";

    // Для автотесту (Vesper → Test): репліки гортаються самі, обирається варіант autoChoice
    [HideInInspector] public bool autoPlay;
    [HideInInspector] public int autoChoice;

    public bool IsOpen => panel != null && panel.activeSelf;

    private int chosen = -1;
    private int advanceFrame = -1;

    private void Awake()
    {
        if (panel != null) panel.SetActive(false);
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            int index = i;
            if (choiceButtons[i] != null) choiceButtons[i].onClick.AddListener(() => Choose(index));
        }
    }

    // Показати репліки по черзі (чекає, поки гравець прогорне всі)
    public IEnumerator Play(DialogueLine[] lines)
    {
        if (lines == null) yield break;
        foreach (DialogueLine line in lines)
        {
            if (line == null || string.IsNullOrEmpty(line.text)) continue;
            yield return ShowLine(line, true);
        }
    }

    // Питання з варіантами. Номер обраного варіанта передається в onChosen
    public IEnumerator Ask(DialogueLine question, string[] options, Action<int> onChosen)
    {
        if (question != null && !string.IsNullOrEmpty(question.text))
            yield return ShowLine(question, false);
        else
            Open();

        chosen = -1;
        SetHint("");
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            Button b = choiceButtons[i];
            if (b == null) continue;
            bool used = options != null && i < options.Length && !string.IsNullOrEmpty(options[i]);
            b.gameObject.SetActive(used);
            if (!used) continue;
            TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = (i + 1) + ". " + options[i];
        }

        if (autoPlay) Choose(autoChoice);
        while (chosen < 0)
        {
            if (!GameplayInput.Blocked)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) Choose(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) Choose(1);
            }
            yield return null;
        }

        HideChoices();
        int result = chosen;
        advanceFrame = Time.frameCount;   // той самий клік не має гортати наступну репліку
        onChosen?.Invoke(result);
    }

    public void Hide()
    {
        HideChoices();
        if (panel != null) panel.SetActive(false);
    }

    private void Choose(int index)
    {
        if (chosen < 0) chosen = index;
    }

    private IEnumerator ShowLine(DialogueLine line, bool waitForAdvance)
    {
        Open();
        HideChoices();

        bool isKain = string.IsNullOrEmpty(line.speaker) || line.speaker == kainName;
        if (speakerText != null)
        {
            speakerText.text = line.speaker ?? "";
            speakerText.color = isKain ? kainNameColor : leaderNameColor;
        }
        if (bodyText != null)
        {
            bodyText.text = line.text;
            bodyText.fontStyle = string.IsNullOrEmpty(line.speaker) ? FontStyles.Italic : FontStyles.Normal;
            bodyText.maxVisibleCharacters = 0;
        }
        SetHint("");

        if (autoPlay)
        {
            if (bodyText != null) bodyText.maxVisibleCharacters = int.MaxValue;
            yield return null;
            yield break;
        }

        // Текст друкується по літері; натискання — показати одразу весь
        int length = line.text.Length;
        float timer = 0f;
        int visible = 0;
        while (visible < length)
        {
            if (AdvancePressed())
            {
                visible = length;
                break;
            }
            timer += Time.deltaTime;
            while (timer >= typingSpeed && visible < length)
            {
                timer -= typingSpeed;
                visible++;
            }
            if (bodyText != null) bodyText.maxVisibleCharacters = visible;
            yield return null;
        }
        if (bodyText != null) bodyText.maxVisibleCharacters = int.MaxValue;

        if (!waitForAdvance) yield break;

        SetHint(continueHintText);
        yield return null;
        while (!AdvancePressed()) yield return null;
        SetHint("");
    }

    private bool AdvancePressed()
    {
        if (GameplayInput.Blocked || Time.frameCount == advanceFrame) return false;
        bool pressed = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)
                    || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
        if (pressed) advanceFrame = Time.frameCount;
        return pressed;
    }

    private void Open()
    {
        if (panel != null && !panel.activeSelf) panel.SetActive(true);
    }

    private void HideChoices()
    {
        foreach (Button b in choiceButtons)
            if (b != null) b.gameObject.SetActive(false);
    }

    private void SetHint(string text)
    {
        if (continueHint != null) continueHint.text = text;
    }
}
