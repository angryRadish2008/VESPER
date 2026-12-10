using UnityEngine;
using UnityEngine.SceneManagement;

public class RoomTransitionTrigger : MonoBehaviour
{
    public string nextSceneName;
    public bool saveOnEnter = true;
    public bool requireInteract = false;

    private bool playerInRange = false;
    private bool isTransitioning = false;

    void Update()
    {
        if (requireInteract && playerInRange && !isTransitioning && Input.GetKeyDown(KeyCode.E))
        {
            TransitionToNextScene();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!requireInteract && other.CompareTag("Player") && !isTransitioning)
        {
            TransitionToNextScene();
        }
        else if (requireInteract && other.CompareTag("Player"))
        {
            playerInRange = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = false;
        }
    }

    private void TransitionToNextScene()
    {
        if (string.IsNullOrEmpty(nextSceneName))
        {
            Debug.LogError("Next scene name is not set.");
            return;
        }

        isTransitioning = true;
        Debug.Log("Transitioning to scene: " + nextSceneName);

        SceneManager.LoadScene(nextSceneName);
    }
}
