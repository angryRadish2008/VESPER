using UnityEngine;

public class HidingSpot : MonoBehaviour
{
    public Transform hidePosition;
    public Transform exitPosition;
    public GameObject promptUI;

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
