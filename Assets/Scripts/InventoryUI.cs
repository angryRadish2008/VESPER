using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Прочитані записи (записки, вирізки, журнали). Зберігаються разом з грою через SaveManager,
// тому їх можна перечитати в інвентарі навіть після переходу в іншу сцену або "Продовжити".
public static class PlayerNotes
{
    private const string Prefix = "note:";

    // Тексти записів, прочитаних у цій сесії (на випадок, якщо текст змінили в Inspector)
    private static readonly Dictionary<string, StoryNote> readThisSession = new Dictionary<string, StoryNote>();

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        readThisSession.Clear();
    }

    public static void Add(string noteID, string title, string text)
    {
        if (string.IsNullOrEmpty(noteID)) return;
        readThisSession[noteID] = new StoryNote(noteID, title, text);
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.RegisterActivatedObject(Prefix + noteID);
        }
    }

    // Усі прочитані записи: спочатку в порядку сюжету (StoryTexts), потім решта
    public static List<StoryNote> GetReadNotes()
    {
        HashSet<string> ids = new HashSet<string>(readThisSession.Keys);
        if (SaveManager.Instance != null)
        {
            foreach (string id in SaveManager.Instance.activatedIDs)
            {
                if (id.StartsWith(Prefix)) ids.Add(id.Substring(Prefix.Length));
            }
        }

        List<StoryNote> result = new List<StoryNote>();
        foreach (StoryNote story in StoryTexts.Notes)
        {
            if (!ids.Contains(story.id)) continue;
            result.Add(readThisSession.TryGetValue(story.id, out StoryNote read) ? read : story);
            ids.Remove(story.id);
        }
        foreach (string id in ids)
        {
            if (readThisSession.TryGetValue(id, out StoryNote read)) result.Add(read);
        }
        return result;
    }
}

// Інвентар: ключі, заряд ліхтаря і прочитані записи (їх можна перечитати).
// Лежить у меню паузи; відкривається кнопкою "Інвентар" або клавішею I (див. PauseMenu).
// Панель створює Vesper → UI → 1. Create menu prefabs.
public class InventoryUI : MonoBehaviour
{
    [Tooltip("Текст зі списком ключів і зарядом ліхтаря")]
    public TMP_Text summaryText;
    [Tooltip("Куди складати кнопки записів (Content усередині Scroll View)")]
    public Transform notesList;
    [Tooltip("Шаблон кнопки запису (вимкнений об'єкт з Button і TMP-текстом)")]
    public Button noteButtonTemplate;
    [Tooltip("Заголовок вибраного запису")]
    public TMP_Text noteTitleText;
    [Tooltip("Текст вибраного запису")]
    public TMP_Text noteBodyText;

    [Header("Тексти")]
    public string keysLabel = "Ключі";
    public string noKeysText = "немає";
    public string flashlightLabel = "Заряд ліхтаря";
    public string noNotesText = "Записів поки немає.";
    [TextArea] public string pickNoteText = "Обери запис ліворуч, щоб перечитати його.";

    [Tooltip("Викликається, коли інвентар закривають кнопкою \"Назад\"")]
    public UnityEvent onClosed = new UnityEvent();

    public bool IsOpen => gameObject.activeSelf;

    private readonly List<GameObject> spawnedButtons = new List<GameObject>();

    public void Open()
    {
        gameObject.SetActive(true);
        Refresh();
    }

    // Кнопка "Назад"
    public void Close()
    {
        gameObject.SetActive(false);
        onClosed.Invoke();
    }

    // Сховати без події (наприклад, коли гру продовжили)
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    public void Refresh()
    {
        if (summaryText != null) summaryText.text = BuildSummary();
        RebuildNoteButtons();
    }

    private string BuildSummary()
    {
        List<string> keys = PlayerKeys.GetNames();
        string keysLine = keysLabel + ": " + (keys.Count > 0 ? string.Join(", ", keys) : noKeysText);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        PlayerFlashlight flashlight = player != null ? player.GetComponentInChildren<PlayerFlashlight>() : null;
        if (flashlight == null || !flashlight.useBattery) return keysLine;
        return keysLine + "\n" + flashlightLabel + ": " + Mathf.RoundToInt(flashlight.ChargePercent) + "%";
    }

    private void RebuildNoteButtons()
    {
        foreach (GameObject old in spawnedButtons)
        {
            if (old != null) Destroy(old);
        }
        spawnedButtons.Clear();

        List<StoryNote> notes = PlayerNotes.GetReadNotes();
        ShowNote(notes.Count > 0 ? "" : noNotesText, notes.Count > 0 ? pickNoteText : "");

        if (notesList == null || noteButtonTemplate == null) return;
        foreach (StoryNote note in notes)
        {
            Button button = Instantiate(noteButtonTemplate, notesList);
            button.gameObject.SetActive(true);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = note.title;
            StoryNote captured = note;
            button.onClick.AddListener(() => ShowNote(captured.title, captured.text));
            spawnedButtons.Add(button.gameObject);
        }
    }

    private void ShowNote(string title, string text)
    {
        if (noteTitleText != null) noteTitleText.text = title;
        if (noteBodyText != null) noteBodyText.text = text;
    }
}
