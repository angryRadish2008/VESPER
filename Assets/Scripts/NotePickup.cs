using UnityEngine;

// Записка, оголошення про розшук, запис культиста... Натиснув E — відкривається
// вікно з текстом (NoteUI), гра на цей час зупиняється.
public class NotePickup : Interactable
{
    [Tooltip("ID запису для інвентаря (наприклад, journal_1 зі StoryTexts). Порожньо — береться Save ID")]
    public string noteID;
    public string noteTitle = "Записка";
    [TextArea(4, 12)]
    public string noteText;
    [Tooltip("Картинка в записці (наприклад, оголошення про розшук). Необов'язково")]
    public Sprite noteImage;
    [Tooltip("Прибрати предмет після прочитання")]
    public bool disappearAfterReading = false;
    public AudioClip readSound;

    protected override void Reset()
    {
        base.Reset();
        promptText = "Прочитати";
    }

    protected override void Interact()
    {
        if (readSound != null)
        {
            AudioManager.PlayClip(readSound); // 2D-звук з урахуванням гучності "Звуки"
        }

        NoteUI.Show(noteTitle, noteText, noteImage);
        PlayerNotes.Add(string.IsNullOrEmpty(noteID) ? SaveID : noteID, noteTitle, noteText); // для інвентаря
        MarkUsed();

        if (disappearAfterReading)
        {
            gameObject.SetActive(false);
        }
    }

    protected override void RestoreState()
    {
        if (disappearAfterReading)
        {
            gameObject.SetActive(false);
        }
    }
}
