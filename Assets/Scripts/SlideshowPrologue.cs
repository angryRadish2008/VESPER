using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Пролог: слайди з ілюстраціями і текстом, що друкується по літері.
// Між слайдами екран плавно темніє. Слайд без ілюстрації — чорний екран
// (наприклад, для діалогу поліції). Пробіл / Enter / E / клік — далі,
// Esc (skipKey) або кнопка "Пропустити" — пропустити весь пролог.
public class SlideshowPrologue : MonoBehaviour
{
    [Serializable]
    public struct PrologueSlide
    {
        [Tooltip("Ілюстрація. Порожньо — чорний екран")]
        public Sprite illustration;
        [Tooltip("Кадри анімації (наприклад, дощ за вікном). Якщо задано — показуються замість ілюстрації")]
        public Sprite[] animationFrames;
        [Tooltip("Швидкість анімації, кадрів за секунду (0 = 10)")]
        public float framesPerSecond;
        [TextArea(2, 6)]
        public string storyText;
        [Tooltip("Звук на початку слайда (голос, грім, сирена...)")]
        public AudioClip sound;
        [Tooltip("Через скільки секунд після тексту перейти далі самому. 0 — чекати натискання")]
        public float autoAdvanceDelay;
    }

    public GameObject prologuePanel;
    public Image slideImageDisplay;
    public TMP_Text storyTextDisplay;
    public PrologueSlide[] slides;
    public float typingSpeed = 0.035f;
    public string nextSceneName = "Church_Level1";

    [Header("Затемнення")]
    [Tooltip("Чорне Image на весь екран поверх слайдів. Порожньо — без затемнення")]
    public Image fadeOverlay;
    public float fadeDuration = 0.6f;
    [Tooltip("Скільки секунд тримати чорний екран перед першим слайдом")]
    public float startDelay = 0.5f;

    [Header("Звук і керування")]
    [Tooltip("Джерело для звуків слайдів. Порожньо — звуки не грають")]
    public AudioSource audioSource;
    public KeyCode skipKey = KeyCode.Escape;

    private int currentSlideIndex = 0;
    private bool isTyping = false;
    private bool isTransitioning = false;
    private bool isPrologueRunning = false;
    private Coroutine typingCoroutine;
    private Coroutine slideCoroutine;
    private Coroutine framesCoroutine;

    void Awake()
    {
        GameObject panel = prologuePanel != null ? prologuePanel : gameObject;
        panel.SetActive(false);
    }

    void Update()
    {
        if (!isPrologueRunning) return;

        if (Input.GetKeyDown(skipKey))
        {
            SkipPrologue();
            return;
        }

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
            SetOverlayAlpha(1f);
            ClearSlide();
            slideCoroutine = StartCoroutine(ShowSlideRoutine(0, startDelay));
        }
        else
        {
            FinishPrologue();
        }
    }

    public void OnAdvanceInput()
    {
        if (!isPrologueRunning || isTransitioning || slides == null || slides.Length == 0) return;

        if (isTyping)
        {
            // Перше натискання — одразу показати весь текст
            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
            }
            if (storyTextDisplay != null) storyTextDisplay.maxVisibleCharacters = int.MaxValue;
            isTyping = false;
            return;
        }

        NextSlide();
    }

    // Кнопка "Пропустити"
    public void SkipPrologue()
    {
        if (!isPrologueRunning) return;
        FinishPrologue();
    }

    private void NextSlide()
    {
        currentSlideIndex++;
        if (currentSlideIndex < slides.Length)
        {
            if (slideCoroutine != null) StopCoroutine(slideCoroutine);
            slideCoroutine = StartCoroutine(ShowSlideRoutine(currentSlideIndex, 0f));
        }
        else
        {
            FinishPrologue();
        }
    }

    private IEnumerator ShowSlideRoutine(int index, float blackPause)
    {
        isTransitioning = true;
        PrologueSlide slide = slides[index];

        // Затемнити попередній слайд, підмінити картинку, проявити новий
        yield return Fade(1f);
        if (blackPause > 0f) yield return new WaitForSecondsRealtime(blackPause);

        ShowImage(slide);
        if (storyTextDisplay != null)
        {
            storyTextDisplay.text = slide.storyText;
            storyTextDisplay.maxVisibleCharacters = 0;
        }
        if (audioSource != null && slide.sound != null)
        {
            audioSource.PlayOneShot(slide.sound);
        }

        yield return Fade(0f);
        isTransitioning = false;

        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        typingCoroutine = StartCoroutine(TypeTextRoutine(slide.storyText));

        if (slide.autoAdvanceDelay > 0f)
        {
            while (isTyping) yield return null;
            yield return new WaitForSecondsRealtime(slide.autoAdvanceDelay);
            if (isPrologueRunning && currentSlideIndex == index)
            {
                NextSlide();
            }
        }
    }

    private void ShowImage(PrologueSlide slide)
    {
        if (framesCoroutine != null)
        {
            StopCoroutine(framesCoroutine);
            framesCoroutine = null;
        }
        if (slideImageDisplay == null) return;

        bool hasFrames = slide.animationFrames != null && slide.animationFrames.Length > 0;
        Sprite first = hasFrames ? slide.animationFrames[0] : slide.illustration;
        slideImageDisplay.sprite = first;
        slideImageDisplay.enabled = first != null;

        if (hasFrames && slide.animationFrames.Length > 1)
        {
            float fps = slide.framesPerSecond > 0f ? slide.framesPerSecond : 10f;
            framesCoroutine = StartCoroutine(PlayFramesRoutine(slide.animationFrames, fps));
        }
    }

    // Покадрова анімація ілюстрації (по колу, поки слайд на екрані)
    private IEnumerator PlayFramesRoutine(Sprite[] frames, float fps)
    {
        int frame = 0;
        var wait = new WaitForSecondsRealtime(1f / fps);
        while (true)
        {
            yield return wait;
            frame = (frame + 1) % frames.Length;
            slideImageDisplay.sprite = frames[frame];
        }
    }

    private IEnumerator TypeTextRoutine(string fullText)
    {
        isTyping = true;
        if (storyTextDisplay != null && !string.IsNullOrEmpty(fullText))
        {
            var wait = new WaitForSecondsRealtime(typingSpeed);
            for (int i = 1; i <= fullText.Length; i++)
            {
                storyTextDisplay.maxVisibleCharacters = i;
                yield return wait;
            }
            storyTextDisplay.maxVisibleCharacters = int.MaxValue;
        }
        isTyping = false;
    }

    private IEnumerator Fade(float targetAlpha)
    {
        if (fadeOverlay == null || fadeDuration <= 0f)
        {
            SetOverlayAlpha(targetAlpha);
            yield break;
        }

        float startAlpha = fadeOverlay.color.a;
        float time = 0f;
        while (time < fadeDuration)
        {
            time += Time.unscaledDeltaTime;
            SetOverlayAlpha(Mathf.Lerp(startAlpha, targetAlpha, time / fadeDuration));
            yield return null;
        }
        SetOverlayAlpha(targetAlpha);
    }

    private void SetOverlayAlpha(float alpha)
    {
        if (fadeOverlay == null) return;
        Color color = fadeOverlay.color;
        color.a = alpha;
        fadeOverlay.color = color;
        // Прозоре затемнення не повинно перехоплювати кліки по кнопці "Пропустити"
        fadeOverlay.raycastTarget = false;
    }

    private void ClearSlide()
    {
        if (slideImageDisplay != null) slideImageDisplay.enabled = false;
        if (storyTextDisplay != null) storyTextDisplay.text = "";
    }

    public void FinishPrologue()
    {
        if (!isPrologueRunning) return;
        isPrologueRunning = false;
        StopAllCoroutines();
        StartCoroutine(FinishRoutine());
    }

    private IEnumerator FinishRoutine()
    {
        yield return Fade(1f);
        // Нова гра: без даних збереження
        SaveSystem.LoadSceneWithData(nextSceneName, null);
    }
}
