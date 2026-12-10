using UnityEngine;
using UnityEngine.SceneManagement;

public class DeathScreenUI : MonoBehaviour
{
    [SerializeField] private string MainMenu = "MainMenu";
    [SerializeField] private GameObject deathScreenObject;
    [SerializeField] private PlayerController playerController;

    public void Respawn()
    {
        Time.timeScale = 1f;

        if (SaveSystem.SaveFileExists() && SaveManager.Instance != null)
        {
            Debug.Log("Loading game from save file.");
            SaveManager.Instance.LoadGame();

            if (playerController != null)
            {
                playerController.enabled = true;
            }
            else
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    PlayerController pc = player.GetComponent<PlayerController>();
                    if (pc != null)
                    {
                        pc.enabled = true;
                    }
                }
            }

            if (deathScreenObject != null)
            {
                deathScreenObject.SetActive(false);
            }
        }
        else
        {
            Debug.LogWarning("No save file found. Respawning at the default position.");
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;

        SceneManager.LoadScene(MainMenu);
    }
}
