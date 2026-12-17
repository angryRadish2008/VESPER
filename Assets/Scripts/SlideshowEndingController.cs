using System;
using UnityEngine;
using UnityEngine.Serialization;

// Три кінцівки гри
public enum EndingType
{
    AcceptedCult,   // "Прийняв культ": убито менше 20% і лідер живий
    Punisher,       // "Збожеволів / каратель": убито більше 80% і лідер убитий
    Asylum          // "Психлікарня": усі інші випадки
}

// Кінцівка (сцена Final). Вибирає одну з трьох кінцівок за часткою вбитих ворогів
// і тим, чи вбито главу культу, і показує її слайди (логіка показу — у SlideshowBase).
//
// Частка вбитих = вбито / усього ворогів × 100.  FaithLevel = 100 − частка вбитих.
//   менше lowKillPercent (20%) і лідер живий  → AcceptedCult
//   більше highKillPercent (80%) і лідер убитий → Punisher
//   інакше                                      → Asylum
public class SlideshowEndingController : SlideshowBase
{
    [Serializable]
    public class EndingRoute
    {
        public string endingName;
        public CutsceneSlide[] slides;
    }

    public GameObject endingPanel;

    [Header("Кінцівки")]
    [Tooltip("Убито менше 20% ворогів, лідер культу живий")]
    [FormerlySerializedAs("zeroKillsEnding")]
    public EndingRoute acceptedCultEnding = new EndingRoute { endingName = "Прийняв культ" };
    [Tooltip("Убито більше 80% ворогів і лідера культу")]
    [FormerlySerializedAs("allKillsEnding")]
    public EndingRoute punisherEnding = new EndingRoute { endingName = "Каратель" };
    [Tooltip("Усі інші випадки")]
    [FormerlySerializedAs("mixedKillsEnding")]
    public EndingRoute asylumEnding = new EndingRoute { endingName = "Психлікарня" };

    [Header("Пороги (відсоток убитих ворогів)")]
    [Range(0f, 100f)] public float lowKillPercent = 20f;
    [Range(0f, 100f)] public float highKillPercent = 80f;

    [Header("Після кінцівки")]
    [Tooltip("Почати кінцівку автоматично, коли відкривається сцена")]
    public bool playOnStart = true;
    [Tooltip("Видалити збереження: гру пройдено, \"Продовжити\" стане неактивною")]
    public bool deleteSaveAfterEnding = true;
    public string nextSceneName = "MainMenu";

    public EndingType LastEnding { get; private set; }

    private void Start()
    {
        if (playOnStart)
        {
            TriggerEnding();
        }
        else if (endingPanel != null)
        {
            endingPanel.SetActive(false);
        }
    }

    // Почати кінцівку за поточним прогресом гравця
    public void TriggerEnding()
    {
        GetProgress(out int kills, out int total, out bool leaderKilled, out int forced);
        if (forced >= 0 && Enum.IsDefined(typeof(EndingType), forced))
        {
            // Кінцівку вже обрано в розмові з Наставником (BossEncounter)
            Debug.Log("Кінцівка: " + (EndingType)forced + " (обрано у фіналі; вбито " + kills + " з " + total + ").");
            PlayEnding((EndingType)forced);
            return;
        }
        TriggerEnding(kills, total, leaderKilled);
    }

    public void TriggerEnding(int kills, int total, bool leaderKilled)
    {
        EndingType ending = EvaluateEnding(kills, total, leaderKilled, lowKillPercent, highKillPercent);
        Debug.Log("Кінцівка: " + ending + " (вбито " + kills + " з " + total
            + ", " + KillPercent(kills, total).ToString("0") + "%, лідер " + (leaderKilled ? "убитий" : "живий") + ").");
        PlayEnding(ending);
    }

    // Показати конкретну кінцівку
    public void PlayEnding(EndingType ending)
    {
        LastEnding = ending;
        EndingRoute route = GetRoute(LastEnding);

        // Під час кінцівки гра стоїть (заставка працює в реальному часі)
        Time.timeScale = 0f;
        if (endingPanel != null) endingPanel.SetActive(true);
        PlaySlides(route != null ? route.slides : null);
    }

    // Кнопка "Пропустити"
    public void FinishEnding()
    {
        if (IsPlaying)
        {
            SkipSlideshow();
        }
        else
        {
            OnSlideshowFinished();
        }
    }

    protected override void OnSlideshowFinished()
    {
        if (deleteSaveAfterEnding)
        {
            SaveSystem.DeleteSave();
        }
        // LoadSceneWithData також повертає Time.timeScale = 1
        SaveSystem.LoadSceneWithData(nextSceneName, null);
    }

    public static float KillPercent(int kills, int total)
    {
        return total > 0 ? 100f * kills / total : 0f;
    }

    public static float FaithLevel(int kills, int total)
    {
        return 100f - KillPercent(kills, total);
    }

    public static EndingType EvaluateEnding(int kills, int total, bool leaderKilled, float lowPercent = 20f, float highPercent = 80f)
    {
        float percent = KillPercent(kills, total);

        if (percent < lowPercent && !leaderKilled) return EndingType.AcceptedCult;
        if (percent > highPercent && leaderKilled) return EndingType.Punisher;
        return EndingType.Asylum;
    }

    private EndingRoute GetRoute(EndingType ending)
    {
        switch (ending)
        {
            case EndingType.AcceptedCult: return acceptedCultEnding;
            case EndingType.Punisher: return punisherEnding;
            default: return asylumEnding;
        }
    }

    // Прогрес береться (по черзі): із SaveManager у цій сцені → з даних переходу
    // (EndingTrigger / RoomTransitionTrigger) → з файлу збереження.
    private static void GetProgress(out int kills, out int total, out bool leaderKilled, out int forced)
    {
        forced = -1;
        if (SaveManager.Instance != null)
        {
            kills = SaveManager.Instance.killedEnemies;
            total = SaveManager.Instance.totalEnemies;
            leaderKilled = SaveManager.Instance.cultLeaderKilled;
            return;
        }

        GameSaveData data = SaveSystem.Pending;
        SaveSystem.Pending = null;
        if (data == null && SaveSystem.SaveFileExists())
        {
            data = SaveSystem.LoadGame();
        }

        if (data != null)
        {
            kills = Mathf.Max(data.killCount, data.killedEnemyIDs != null ? data.killedEnemyIDs.Count : 0);
            total = Mathf.Max(data.totalEnemiesCount, data.knownEnemyIDs != null ? data.knownEnemyIDs.Count : 0);
            leaderKilled = data.cultLeaderKilled;
            forced = data.forcedEnding;
            return;
        }

        Debug.LogWarning("Кінцівка: прогрес гравця не знайдено (сцену запущено напряму?). Рахую 0 убитих.");
        kills = 0;
        total = 0;
        leaderKilled = false;
    }
}
