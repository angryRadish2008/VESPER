using UnityEngine;

// Схованка: E — сховатися / вийти. Поки гравець схований, вороги його не бачать.
public class HidingSpot : MonoBehaviour
{
    public Transform hidePosition;
    public Transform exitPosition;
    [Tooltip("Свій об'єкт підказки. Порожньо — підказка показується внизу екрана (InteractionPromptUI)")]
    public GameObject promptUI;
    public string hidePromptText = "Сховатися";
    public string exitPromptText = "Вийти зі схованки";

    private bool playerInRange = false;
    private PlayerStealthState playerState;

    void Start()
    {
        if (promptUI != null)
        {
            promptUI.SetActive(false);
        }
    }

    void Update()
    {
        UpdateSharedPrompt();
        if (GameplayInput.Blocked) return;

        if ((playerInRange || (playerState != null && playerState.isHidden)) && Input.GetKeyDown(KeyCode.E))
        {
            if (playerState != null && !playerState.isHidden && !CanHideNow())
            {
                return;
            }
            ToggleHide();
        }
    }

    // Підказка "[E] Сховатися" внизу екрана (якщо не задано свій promptUI)
    void UpdateSharedPrompt()
    {
        if (promptUI != null) return;

        bool hidden = playerState != null && playerState.isHidden;
        bool show = !GameplayInput.Blocked && playerState != null && (playerInRange || hidden)
                    && (hidden || CanHideNow());

        if (show)
        {
            InteractionPromptUI.ShowPrompt(this, KeyCode.E, hidden ? exitPromptText : hidePromptText);
        }
        else
        {
            InteractionPromptUI.HidePrompt(this);
        }
    }

    void OnDisable()
    {
        InteractionPromptUI.HidePrompt(this);
    }

    // Не ховаємо гравця, якщо він зараз б'є ворога / мертвий,
    // або поруч є ворог, якого можна вбити (тоді E — це удар).
    bool CanHideNow()
    {
        PlayerController controller = playerState.GetComponent<PlayerController>();
        if (controller != null && controller.IsControlLocked) return false;

        PlayerStealthCombat combat = playerState.GetComponent<PlayerStealthCombat>();
        if (combat != null && (combat.IsBusy || combat.HasTakedownTarget())) return false;

        // Поруч записка / важіль / двері — E діє на них
        if (Interactable.AnyAvailableInRange) return false;

        return true;
    }

    void ToggleHide()
    {
        if (playerState == null) return;

        if (!playerState.isHidden)
        {
            Vector3 targetHidePos = hidePosition != null ? hidePosition.position : transform.position;
            playerState.EnterHidingSpot(targetHidePos);

            if (promptUI != null)
            {
                promptUI.SetActive(false);
            }
        }
        else
        {
            Vector3 targetExitPos = exitPosition != null ? exitPosition.position : transform.position;
            playerState.ExitHidingSpot(targetExitPos);

            if (playerInRange && promptUI != null)
            {
                promptUI.SetActive(true);
            }
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = true;
            playerState = other.GetComponent<PlayerStealthState>();
            if (promptUI != null && playerState != null && !playerState.isHidden)
            {
                promptUI.SetActive(true);
            }
        }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            if (playerState != null && !playerState.isHidden)
            {
                playerInRange = false;
                playerState = null;
                if (promptUI != null)
                {
                    promptUI.SetActive(false);
                }
            }
        }
    }
}
