using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SlideshowEndingController : MonoBehaviour
{
    [Serializable]
    public struct EndingSlide
    {
        public Sprite illustration;
        public string storyText;
    }

    [Serializable]
    public class EndingRoute
    {
        public string endingName;
        public EndingSlide[] slides;
    }

    public GameObject endingPanel;
    public Image slideImageDisplay;
    public TMP_Text slideTextDisplay;

    public EndingRoute zeroKillsEnding;
    public EndingRoute allKillsEnding;
    public EndingRoute mixedKillsEnding;

    public float typingSpeed = 0.035f;
    public string nextSceneName = "MainMenu";

    private EndingSlide[] currentEndingSlides;
    private int currentSlideIndex = 0;
    private bool isTyping = false;
    private Coroutine typingCoroutine;

    void Update()
    {
        if (endingPanel == null || !endingPanel.activeSelf) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0))
        {
            OnAdvanceInput();
        }
    }

    public void TriggerEnding(int totalKills, int totalEnemies)
    {
        float killPercentage = totalEnemies > 0 ? (float)totalKills / totalEnemies * 100f : 0f;

        EndingRoute selectedEnding;
        if (killPercentage <= 0f)
        {
            selectedEnding = zeroKillsEnding;
        }
        else if (killPercentage >= 100f)
        {
            selectedEnding = allKillsEnding;
        }
        else
        {
            selectedEnding = mixedKillsEnding;
        }

        currentEndingSlides = (selectedEnding != null && selectedEnding.slides != null && selectedEnding.slides.Length > 0) ? selectedEnding.slides : Array.Empty<EndingSlide>();

        if (endingPanel != null)
        {
            endingPanel.SetActive(true);
        }

        currentSlideIndex = 0;
        if (currentEndingSlides.Length > 0)
        {
            ShowSlide(0);
        }
        else
        {
            FinishEnding();
        }
    }

    public void OnAdvanceInput()
    {
        if (currentEndingSlides == null || currentEndingSlides.Length == 0) return;
        if (isTyping)
        {
            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
            }
            slideTextDisplay.text = currentEndingSlides[currentSlideIndex].storyText;
            isTyping = false;
            return;
        }
        currentSlideIndex++;
        if (currentSlideIndex < currentEndingSlides.Length)
        {
            ShowSlide(currentSlideIndex);
        }
        else
        {
            FinishEnding();
        }
    }

    private void ShowSlide(int index)
    {
        EndingSlide slide = currentEndingSlides[index];
        if (slideImageDisplay != null)
        {
            slideImageDisplay.sprite = slide.illustration;
            slideImageDisplay.enabled = slide.illustration != null;
        }
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }
        typingCoroutine = StartCoroutine(TypeTextRoutine(slide.storyText));
    }

    private IEnumerator TypeTextRoutine(string fullText)
    {
        isTyping = true;
        slideTextDisplay.text = "";
        foreach (char c in fullText)
        {
            slideTextDisplay.text += c;
            yield return new WaitForSeconds(typingSpeed);
        }
        isTyping = false;
    }

    public void FinishEnding()
    {
        SceneManager.LoadScene(nextSceneName);
    }
}
