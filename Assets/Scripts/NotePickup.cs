using UnityEngine;

// Записка, оголошення про розшук, запис культиста... Натиснув E — відкривається
// вікно з текстом (NoteUI), гра на цей час зупиняється.
public class NotePickup : Interactable
{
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
            AudioSource.PlayClipAtPoint(readSound, transform.position, GameSettings.SfxVolume);
        }

        NoteUI.Show(noteTitle, noteText, noteImage);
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
