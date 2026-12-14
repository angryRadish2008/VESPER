using System;
using UnityEngine;
using UnityEngine.Events;

// Важіль / перемикач. Тягнеться один раз (назад не повертається).
// Двері (LockedDoor) можуть чекати, поки буде потягнуто всі потрібні важелі.
public class LeverSwitch : Interactable
{
    [Header("Вигляд")]
    public SpriteRenderer spriteRenderer;
    public Sprite offSprite;
    public Sprite onSprite;

    [Header("Звук і повідомлення")]
    public AudioClip useSound;
    [Tooltip("Повідомлення внизу екрана після використання (порожньо — без повідомлення)")]
    public string usedMessage = "Десь клацнув механізм...";

    [Header("Подія")]
    [Tooltip("Що ще зробити (увімкнути світло, відкрити прохід...)")]
    public UnityEvent onActivated;
    [Tooltip("Викликати подію і після завантаження збереження, щоб відновити стан")]
    public bool invokeEventOnRestore = true;

    public bool IsOn { get; private set; }

    // Для LockedDoor
    public event Action OnSwitched;

    protected override void Reset()
    {
        base.Reset();
        promptText = "Потягнути важіль";
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    protected override void Awake()
    {
        base.Awake();
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        UpdateSprite();
    }

    protected override bool CanInteract() => !IsOn;

    protected override void Interact()
    {
        SetOn();
        MarkUsed();

        if (useSound != null)
        {
            AudioSource.PlayClipAtPoint(useSound, transform.position, GameSettings.SfxVolume);
        }
        InteractionPromptUI.ShowMessage(usedMessage);
        onActivated.Invoke();
    }

    protected override void RestoreState()
    {
        SetOn();
        if (invokeEventOnRestore) onActivated.Invoke();
    }

    private void SetOn()
    {
        if (IsOn) return;
        IsOn = true;
        UpdateSprite();
        OnSwitched?.Invoke();
    }

    private void UpdateSprite()
    {
        if (spriteRenderer == null) return;
        Sprite sprite = IsOn ? onSprite : offSprite;
        if (sprite != null) spriteRenderer.sprite = sprite;
    }
}
