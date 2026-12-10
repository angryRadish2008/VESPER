using UnityEngine;
using UnityEngine.SceneManagement;

public class IntroFlowController : MonoBehaviour
{
    public GameObject contentWarningPanel;
    public GameObject prologuePanel;

    public string gameSceneName = "Church_Level1";

    public void StartNewGameFlow()
    {
        if (contentWarningPanel != null)
        {
            contentWarningPanel.SetActive(true);
        }
        if (prologuePanel != null)
        {
            prologuePanel.SetActive(false);
        }
    }

    public void AcceptContentWarning()
    {
        if (contentWarningPanel != null)
        {
            contentWarningPanel.SetActive(false);
        }
        if (prologuePanel != null)
        {
            prologuePanel.SetActive(true);
        }
    }

    public void FinishPrologue()
    {
        SceneManager.LoadScene(gameSceneName);
    }
}
