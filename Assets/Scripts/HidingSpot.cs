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
        if ((playerInRange || (playerState != null && playerState.isHidden)) && Input.GetKeyDown(KeyCode.E))
        {
            ToggleHide();
        }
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
