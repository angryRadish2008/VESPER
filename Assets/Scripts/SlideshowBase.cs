using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Один слайд заставки (пролог або кінцівка)
[Serializable]
public struct CutsceneSlide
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

// Спільна логіка заставок: слайди з ілюстраціями, текст друкується по літері,
// між слайдами екран плавно темніє. Пробіл / Enter / E / клік — далі,
// Esc (skipKey) — пропустити все.
// Працює і коли Time.timeScale = 0 (використовує реальний час).
public abstract class SlideshowBase : MonoBehaviour
{
    public Image slideImageDisplay;
    [FormerlySerializedAs("slideTextDisplay")]
    public TMP_Text storyTextDisplay;
    public float typingSpeed = 0.035f;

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

    [Header("Підказка \"Натисніть будь-де\"")]
    [Tooltip("Текст угорі екрана, який слабо мерехтить. Порожньо — без підказки")]
    public TMP_Text continueHint;
    public string continueHintText = "Натисніть будь-де, щоб продовжити";
    [Tooltip("Сховати підказку після першого натискання (інакше вона з'являється на кожному слайді)")]
    public bool hideHintAfterFirstClick = true;
    [Tooltip("Швидкість мерехтіння")]
    public float hintBlinkSpeed = 2.5f;
    [Range(0f, 1f)]
    [Tooltip("Найменша прозорість підказки під час мерехтіння")]
    public float hintMinAlpha = 0.25f;

    public bool IsPlaying { get; private set; }

    private CutsceneSlide[] activeSlides;
    private int currentSlideIndex;
    private bool isTyping;
    private bool isTransitioning;
    private Coroutine typingCoroutine;
    private Coroutine slideCoroutine;
    private Coroutine framesCoroutine;
    private bool hintDismissed;

    // Викликається, коли заставка закінчилась (або її пропустили) і екран уже чорний
    protected abstract void OnSlideshowFinished();

    protected virtual void Update()
    {
        UpdateHint();
        if (!IsPlaying) return;

        if (Input.GetKeyDown(skipKey))
        {
            SkipSlideshow();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0))
        {
            OnAdvanceInput();
        }
    }

    protected void PlaySlides(CutsceneSlide[] slides)
    {
        activeSlides = slides ?? Array.Empty<CutsceneSlide>();
        currentSlideIndex = 0;
        IsPlaying = true;
        hintDismissed = false;
        if (continueHint != null) continueHint.text = continueHintText;

        SetOverlayAlpha(1f);
        ClearSlide();

        if (activeSlides.Length > 0)
        {
            slideCoroutine = StartCoroutine(ShowSlideRoutine(0, startDelay));
        }
        else
        {
            FinishSlideshow();
        }
    }

    public void OnAdvanceInput()
    {
        if (!IsPlaying || isTransitioning || activeSlides == null || activeSlides.Length == 0) return;

        // Гравець зрозумів, як гортати — підказка більше не потрібна
        hintDismissed = true;

        if (isTyping)
        {
            // Перше натискання — одразу показати весь текст
            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            if (storyTextDisplay != null) storyTextDisplay.maxVisibleCharacters = int.MaxValue;
            isTyping = false;
            return;
        }

        NextSlide();
    }

    // Пропустити всю заставку
    public void SkipSlideshow()
    {
        FinishSlideshow();
    }

    protected void FinishSlideshow()
    {
        if (!IsPlaying) return;
        IsPlaying = false;
        StopAllCoroutines();
        StartCoroutine(FinishRoutine());
    }

    private void NextSlide()
    {
        currentSlideIndex++;
        if (currentSlideIndex < activeSlides.Length)
        {
            if (slideCoroutine != null) StopCoroutine(slideCoroutine);
            slideCoroutine = StartCoroutine(ShowSlideRoutine(currentSlideIndex, 0f));
        }
        else
        {
            FinishSlideshow();
        }
    }

    private IEnumerator ShowSlideRoutine(int index, float blackPause)
    {
        isTransitioning = true;
        CutsceneSlide slide = activeSlides[index];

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
        if (!hideHintAfterFirstClick) hintDismissed = false;

        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        typingCoroutine = StartCoroutine(TypeTextRoutine(slide.storyText));

        if (slide.autoAdvanceDelay > 0f)
        {
            while (isTyping) yield return null;
            yield return new WaitForSecondsRealtime(slide.autoAdvanceDelay);
            if (IsPlaying && currentSlideIndex == index)
            {
                NextSlide();
            }
        }
    }

    private void ShowImage(CutsceneSlide slide)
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

    private IEnumerator FinishRoutine()
    {
        yield return Fade(1f);
        OnSlideshowFinished();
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
        // Затемнення не повинно перехоплювати кліки по кнопці "Пропустити"
        fadeOverlay.raycastTarget = false;
    }

    // Мерехтіння підказки (реальний час, щоб працювало і на паузі)
    private void UpdateHint()
    {
        if (continueHint == null) return;
        bool visible = IsPlaying && !hintDismissed;
        if (continueHint.gameObject.activeSelf != visible) continueHint.gameObject.SetActive(visible);
        if (!visible) return;

        float wave = (Mathf.Sin(Time.unscaledTime * hintBlinkSpeed) + 1f) * 0.5f;
        float alpha = Mathf.Lerp(hintMinAlpha, 1f, wave);
        // Поки екран чорний між слайдами, підказка теж темніє
        if (fadeOverlay != null) alpha *= 1f - fadeOverlay.color.a;
        Color color = continueHint.color;
        color.a = alpha;
        continueHint.color = color;
    }

    private void ClearSlide()
    {
        if (slideImageDisplay != null) slideImageDisplay.enabled = false;
        if (storyTextDisplay != null) storyTextDisplay.text = "";
    }
}
