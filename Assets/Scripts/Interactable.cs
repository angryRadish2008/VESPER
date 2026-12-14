using System.Collections.Generic;
using UnityEngine;

// Основа для предметів, з якими гравець взаємодіє клавішею E:
// важіль (LeverSwitch), ключ (KeyPickup), двері (LockedDoor), записка (NotePickup).
//
// Потрібен Collider2D з галочкою Is Trigger — зона, у якій з'являється підказка
// "[E] ...". Додається сам, коли компонент додають в Inspector.
// Якщо поруч кілька предметів, E діє на найближчий.
// Стан ("важіль потягнуто", "ключ підібрано") зберігається через SaveManager за saveID.
public abstract class Interactable : MonoBehaviour
{
    [Tooltip("Текст підказки після [E]")]
    public string promptText = "Взаємодіяти";
    public KeyCode interactKey = KeyCode.E;

    [Header("Збереження")]
    [Tooltip("Унікальний ID. Порожньо — створиться з назви сцени і шляху в Hierarchy")]
    public string saveID;
    [Tooltip("Зберегти гру одразу після використання (наприклад, для ключа)")]
    public bool saveGameOnUse = false;

    private static readonly List<Interactable> inRange = new List<Interactable>();

    protected Transform player;

    public bool PlayerInRange { get; private set; }
    public string SaveID => saveID;

    // Чи стоїть гравець біля предмета, з яким можна взаємодіяти (тоді E не ховає в схованку)
    public static bool AnyAvailableInRange
    {
        get
        {
            foreach (Interactable item in inRange)
            {
                if (item != null && item.isActiveAndEnabled && item.CanInteract()) return true;
            }
            return false;
        }
    }

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        inRange.Clear();
    }

    // Викликається, коли предмет використали раніше (дані збереження) — без звуків і повідомлень
    protected virtual void RestoreState() { }

    // Чи можна зараз взаємодіяти (наприклад, важіль уже потягнуто — ні)
    protected virtual bool CanInteract() => true;

    protected virtual string GetPromptText() => promptText;

    protected abstract void Interact();

    // Додає тригер-коллайдер, коли компонент додають в Inspector
    protected virtual void Reset()
    {
        if (GetComponent<Collider2D>() == null)
        {
            BoxCollider2D zone = gameObject.AddComponent<BoxCollider2D>();
            zone.isTrigger = true;
        }
    }

    protected virtual void Awake()
    {
        if (string.IsNullOrEmpty(saveID))
        {
            saveID = BuildAutoID();
        }
    }

    protected virtual void Start()
    {
        if (IsUsed())
        {
            RestoreState();
        }
    }

    protected virtual void OnDisable()
    {
        SetInRange(false);
    }

    protected void Update()
    {
        if (!PlayerInRange) return;

        bool canUse = CanInteract() && IsClosestToPlayer();
        if (canUse)
        {
            InteractionPromptUI.ShowPrompt(this, interactKey, GetPromptText());
        }
        else
        {
            InteractionPromptUI.HidePrompt(this);
        }

        if (!canUse || GameplayInput.Blocked || !Input.GetKeyDown(interactKey)) return;
        if (!PlayerCanAct()) return;

        Interact();
    }

    // Позначити предмет як використаний (і зберегти, якщо треба)
    protected void MarkUsed()
    {
        if (SaveManager.Instance == null) return;

        SaveManager.Instance.RegisterActivatedObject(saveID);
        if (saveGameOnUse)
        {
            SaveManager.Instance.SaveGame();
        }
    }

    protected bool IsUsed()
    {
        return SaveManager.Instance != null && SaveManager.Instance.IsObjectActivated(saveID);
    }

    // Гравець не б'ється, не схований, не мертвий і може рухатися.
    // Якщо поруч ворог, якого можна вбити, E — це удар, а не взаємодія.
    private bool PlayerCanAct()
    {
        if (player == null) return false;

        PlayerController controller = player.GetComponent<PlayerController>();
        if (controller != null && controller.IsControlLocked) return false;

        PlayerStealthState stealth = player.GetComponent<PlayerStealthState>();
        if (stealth != null && (stealth.isHidden || stealth.LastToggleFrame == Time.frameCount)) return false;

        PlayerStealthCombat combat = player.GetComponent<PlayerStealthCombat>();
        if (combat != null && (combat.IsBusy || combat.HasTakedownTarget())) return false;

        return true;
    }

    private bool IsClosestToPlayer()
    {
        if (player == null) return false;

        float myDistance = (transform.position - player.position).sqrMagnitude;
        foreach (Interactable other in inRange)
        {
            if (other == this || other == null || !other.CanInteract()) continue;
            if ((other.transform.position - player.position).sqrMagnitude < myDistance) return false;
        }
        return true;
    }

    protected void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        player = other.transform;
        SetInRange(true);
    }

    protected void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        SetInRange(false);
    }

    private void SetInRange(bool value)
    {
        PlayerInRange = value;
        if (value)
        {
            if (!inRange.Contains(this)) inRange.Add(this);
        }
        else
        {
            inRange.Remove(this);
            InteractionPromptUI.HidePrompt(this);
        }
    }

    // ID = назва сцени + шлях в Hierarchy, наприклад "Church_Level1/Levers/Lever (1)".
    // Тому у предметів мають бути різні імена (Ctrl+D у Unity сам додає (1), (2)...).
    private string BuildAutoID()
    {
        return BuildAutoID(transform);
    }

    // Те саме для будь-якого об'єкта (використовує й ThoughtTrigger)
    public static string BuildAutoID(Transform target)
    {
        string path = target.name;
        Transform parent = target.parent;
        while (parent != null)
        {
            path = parent.name + "/" + path;
            parent = parent.parent;
        }
        return target.gameObject.scene.name + "/" + path;
    }
}
