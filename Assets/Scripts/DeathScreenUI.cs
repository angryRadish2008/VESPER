using UnityEngine;
using UnityEngine.SceneManagement;

// Кнопки панелі Game Over.
// Висить на об'єкті DeathScreenManager у сцені Church_Level1.
public class DeathScreenUI : MonoBehaviour
{
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    // Кнопка "Відродитися": завантажує останнє збереження (сцена перезапускається).
    // Якщо збереження немає — поточна сцена починається з початку.
    public void Respawn()
    {
        Time.timeScale = 1f;

        if (SaveSystem.ContinueFromSave())
        {
            return;
        }

        Debug.LogWarning("DeathScreenUI: збереження немає, перезапускаю сцену з початку.");
        SaveSystem.LoadSceneWithData(SceneManager.GetActiveScene().name, null);
    }

    // Кнопка "Головне меню"
    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        SaveSystem.Pending = null;
        SceneManager.LoadScene(mainMenuSceneName);
    }
}
