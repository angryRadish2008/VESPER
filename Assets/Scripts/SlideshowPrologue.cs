using UnityEngine;

// Пролог перед новою грою (сцена MainMenu).
// Слайди заповнюються в Inspector: ілюстрація (порожньо — чорний екран,
// наприклад для діалогу поліції), текст, звук, кадри анімації.
// Уся логіка показу — у SlideshowBase.
public class SlideshowPrologue : SlideshowBase
{
    public GameObject prologuePanel;
    public CutsceneSlide[] slides;
    public string nextSceneName = "Church_Level1";

    private void Awake()
    {
        GetPanel().SetActive(false);
    }

    // Кнопка "Нова гра" (через MainMenuController)
    public void StartPrologue()
    {
        GetPanel().SetActive(true);
        PlaySlides(slides);
    }

    // Кнопка "Пропустити"
    public void SkipPrologue()
    {
        SkipSlideshow();
    }

    // Залишено для старих посилань на кнопках
    public void FinishPrologue()
    {
        SkipSlideshow();
    }

    protected override void OnSlideshowFinished()
    {
        // Нова гра: без даних збереження
        SaveSystem.LoadSceneWithData(nextSceneName, null);
    }

    private GameObject GetPanel()
    {
        return prologuePanel != null ? prologuePanel : gameObject;
    }
}
