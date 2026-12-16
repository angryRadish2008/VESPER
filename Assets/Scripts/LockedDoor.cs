using UnityEngine;
using UnityEngine.Events;

// Зачинені двері. Відчиняються, коли виконано всі умови:
//  - у гравця є ключ requiredKeyID (якщо поле не порожнє);
//  - потягнуто всі важелі requiredSwitches (якщо список не порожній).
// Наприклад, вихід з церкви (акт 1): 3 важелі, ключ не потрібен, відчиняється сам.
//
// На об'єкті дверей зазвичай два Collider2D: звичайний (стіна, не пускає гравця —
// поле Blocking Collider) і більший з Is Trigger (зона, де з'являється підказка "[E]").
public class LockedDoor : Interactable
{
    [Header("Умови")]
    [Tooltip("Потрібний ключ (KeyPickup.keyID). Порожньо — ключ не потрібен")]
    public string requiredKeyID;
    [Tooltip("Важелі, які треба потягнути. Порожньо — не потрібні")]
    public LeverSwitch[] requiredSwitches;
    [Tooltip("Відчинитися самим, щойно потягнуто всі важелі (якщо ключ не потрібен)")]
    public bool openAutomatically = true;

    [Header("Що відбувається при відкритті")]
    [Tooltip("Коллайдер, що не пускає гравця. Вимикається, коли двері відчинено")]
    public Collider2D blockingCollider;
    public SpriteRenderer spriteRenderer;
    [Tooltip("Спрайт відчинених дверей (рама лишається видно). Порожньо — двері просто зникають")]
    public Sprite openSprite;
    public AudioClip openSound;
    [Tooltip("Що ввімкнути, коли двері відчинено (наприклад, світло над проходом, щоб було видно, куди йти)")]
    public GameObject[] showWhenOpen;
    public UnityEvent onOpened;

    [Header("Повідомлення")]
    public string needKeyMessage = "Зачинено. Потрібен ключ.";
    public string needSwitchesMessage = "Зачинено. Десь має бути механізм...";
    public string openedMessage = "";

    public bool IsOpen { get; private set; }

    protected override void Reset()
    {
        base.Reset();
        promptText = "Відчинити двері";
        spriteRenderer = GetComponent<SpriteRenderer>();
        foreach (Collider2D col in GetComponents<Collider2D>())
        {
            if (!col.isTrigger)
            {
                blockingCollider = col;
                break;
            }
        }
    }

    protected override void Start()
    {
        base.Start();
        if (IsOpen) return;

        if (requiredSwitches != null)
        {
            foreach (LeverSwitch lever in requiredSwitches)
            {
                if (lever != null) lever.OnSwitched += OnLeverSwitched;
            }
        }
        // Важелі могли бути потягнуті ще до збереження
        OnLeverSwitched();
    }

    private void OnDestroy()
    {
        if (requiredSwitches == null) return;
        foreach (LeverSwitch lever in requiredSwitches)
        {
            if (lever != null) lever.OnSwitched -= OnLeverSwitched;
        }
    }

    protected override bool CanInteract() => !IsOpen;

    protected override void Interact()
    {
        if (!AllSwitchesOn())
        {
            InteractionPromptUI.ShowMessage(needSwitchesMessage);
            return;
        }
        if (!HasKey())
        {
            InteractionPromptUI.ShowMessage(needKeyMessage);
            return;
        }
        OpenWithEffects();
    }

    private void OnLeverSwitched()
    {
        if (IsOpen || !openAutomatically || !string.IsNullOrEmpty(requiredKeyID)) return;
        if (requiredSwitches == null || requiredSwitches.Length == 0) return;
        if (AllSwitchesOn()) OpenWithEffects();
    }

    private void OpenWithEffects()
    {
        Open();
        MarkUsed();
        if (openSound != null)
        {
            AudioManager.PlayClip(openSound); // 2D-звук з урахуванням гучності "Звуки"
        }
        InteractionPromptUI.ShowMessage(openedMessage);
        onOpened.Invoke();
    }

    protected override void RestoreState()
    {
        Open();
        onOpened.Invoke();
    }

    private void Open()
    {
        if (IsOpen) return;
        IsOpen = true;

        if (blockingCollider != null) blockingCollider.enabled = false;
        if (showWhenOpen != null)
        {
            foreach (GameObject go in showWhenOpen)
            {
                if (go != null) go.SetActive(true);
            }
        }

        if (spriteRenderer != null)
        {
            if (openSprite != null) spriteRenderer.sprite = openSprite;
            else spriteRenderer.enabled = false;
        }
    }

    private bool HasKey()
    {
        return string.IsNullOrEmpty(requiredKeyID) || PlayerKeys.Has(requiredKeyID);
    }

    private bool AllSwitchesOn()
    {
        if (requiredSwitches == null) return true;
        foreach (LeverSwitch lever in requiredSwitches)
        {
            if (lever != null && !lever.IsOn) return false;
        }
        return true;
    }
}
