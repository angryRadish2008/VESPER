using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SlideshowPrologue : MonoBehaviour
{
    [Serializable]
    public struct PrologueSlide
    {
        public Sprite illustration;
        public string storyText;
    }

    public GameObject prologuePanel;
    public Image slideImageDisplay;
    public TMP_Text storyTextDisplay;
    public PrologueSlide[] slides;
    public float typingSpeed = 0.035f;
    public string nextSceneName = "Church_Level1";
    private int currentSlideIndex = 0;
    private bool isTyping = false;
    private bool isPrologueRunning = false;
    private Coroutine typingCoroutine;

    void Awake()
    {
        GameObject panel = prologuePanel != null ? prologuePanel : gameObject;
        panel.SetActive(false);
    }

    void Update()
    {
        if (!isPrologueRunning) return;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0))
        {
            OnAdvanceInput();
        }
    }

    public void StartPrologue()
    {
        GameObject panel = prologuePanel != null ? prologuePanel : gameObject;
        panel.SetActive(true);

        currentSlideIndex = 0;
        isPrologueRunning = true;

        if (slides != null && slides.Length > 0)
        {
            ShowSlide(0);
        }
        else
        {
            FinishPrologue();
        }
    }

    public void OnAdvanceInput()
    {
        if (!isPrologueRunning || slides == null || slides.Length == 0) return;

        if (isTyping)
        {
            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
            }
            storyTextDisplay.text = slides[currentSlideIndex].storyText;
            isTyping = false;
            return;
        }

        currentSlideIndex++;
        if (currentSlideIndex < slides.Length)
        {
            ShowSlide(currentSlideIndex);
        }
        else
        {
            FinishPrologue();
        }
    }

    private void ShowSlide(int index)
    {
        PrologueSlide slide = slides[index];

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
        storyTextDisplay.text = "";

        foreach (char c in fullText)
        {
            storyTextDisplay.text += c;
            yield return new WaitForSeconds(typingSpeed);
        }
        isTyping = false;
    }

    public void FinishPrologue()
    {
        isPrologueRunning = false;
        SceneManager.LoadScene(nextSceneName);
    }
}
