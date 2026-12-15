using UnityEngine;

// Перехід в іншу сцену, коли гравець заходить у тригер (або натискає E, якщо requireInteract).
// Прогрес (вбивства, віра, активовані об'єкти) переноситься в наступну сцену.
public class RoomTransitionTrigger : MonoBehaviour
{
    public string nextSceneName;
    public bool saveOnEnter = true;
    public bool requireInteract = false;

    private bool playerInRange = false;
    private bool isTransitioning = false;

    void Update()
    {
        if (GameplayInput.Blocked) return;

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
            Debug.LogError("RoomTransitionTrigger: не вказано nextSceneName.");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError("RoomTransitionTrigger: сцени \"" + nextSceneName + "\" немає в File → Build Profiles (Scene List).");
            return;
        }

        isTransitioning = true;
        Debug.Log("Перехід у сцену: " + nextSceneName);

        // Прогрес переносимо в нову сцену. Позицію не беремо:
        // у новій сцені гравець з'явиться в точці входу (RoomInitializer).
        GameSaveData progress = null;
        if (SaveManager.Instance != null)
        {
            progress = SaveManager.Instance.CreateSnapshot();
            progress.sceneName = nextSceneName;
            progress.hasPlayerPosition = false;

            if (saveOnEnter)
            {
                SaveSystem.SaveGame(progress);
            }
        }

        // Екран плавно темніє, потім завантажується сцена
        ScreenFader.LoadScene(nextSceneName, progress);
    }
}
