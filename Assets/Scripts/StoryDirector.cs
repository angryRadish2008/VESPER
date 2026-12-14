using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// "Режисер" ігрової сцени (один на сцену):
//  • на початку показує назву акту і мету ("Акт I. Покинута церква");
//  • після вбивств — думки Каїна залежно від його шляху (ненадійний оповідач);
//  • поступово спотворює картинку залежно від шляху (два Volume: культ і божевілля).
// Створює Vesper → Story → Add Story Director to scene (або Vesper → Build Levels).
public class StoryDirector : MonoBehaviour
{
    [Header("Початок сцени")]
    [Tooltip("Наприклад: Акт I. Покинута церква")]
    public string actTitle;
    [Tooltip("Мета акту, показується під назвою")]
    [TextArea(1, 3)] public string objectiveText;
    public float titleDelay = 1f;
    [Tooltip("Показувати назву, навіть якщо гру завантажено зі збереження")]
    public bool showTitleAfterLoad = false;

    [Header("Думки після вбивств")]
    [Range(0f, 1f)] public float killThoughtChance = 0.7f;
    [Tooltip("Через скільки секунд після удару з'являється думка")]
    public float killThoughtDelay = 1.2f;
    [Tooltip("Окрема думка, коли шлях Каїна змінюється (культ / нейтральний / божевілля)")]
    public bool announcePathChange = true;

    [Header("Спотворення сприйняття")]
    [Tooltip("Volume з ефектами шляху культу (бліде, «святе» світло). Weight керується кодом")]
    public Volume cultVolume;
    [Tooltip("Volume з ефектами шляху божевілля (червоне, розмите по краях). Weight керується кодом")]
    public Volume madnessVolume;
    [Tooltip("Наскільки сильне спотворення в цій сцені: у кожному акті більше (наприклад 0.4 / 0.7 / 1)")]
    [Range(0f, 1f)] public float distortionStrength = 0.5f;
    [Tooltip("Як швидко картинка змінюється (одиниць ваги за секунду)")]
    public float distortionChangeSpeed = 0.3f;

    private StoryPathType lastPath;
    private Coroutine killRoutine;

    private void OnEnable()
    {
        SaveManager.OnEnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable()
    {
        SaveManager.OnEnemyKilled -= HandleEnemyKilled;
    }

    private void Start()
    {
        lastPath = StoryPath.Current;

        // Одразу виставляємо спотворення, без плавного переходу
        UpdateDistortion(true);

        bool restored = SaveManager.Instance != null && SaveManager.Instance.RestoredFromSave;
        if (!string.IsNullOrEmpty(actTitle) && (!restored || showTitleAfterLoad))
        {
            StartCoroutine(ShowTitle());
        }
    }

    private void Update()
    {
        UpdateDistortion(false);
    }

    private IEnumerator ShowTitle()
    {
        yield return new WaitForSeconds(titleDelay);
        string text = string.IsNullOrEmpty(objectiveText) ? actTitle : actTitle + "\n<size=70%>" + objectiveText + "</size>";
        InteractionPromptUI.ShowMessage(text);
    }

    private void HandleEnemyKilled(bool isCultLeader)
    {
        if (killRoutine != null) StopCoroutine(killRoutine);
        killRoutine = StartCoroutine(KillThought(isCultLeader));
    }

    private IEnumerator KillThought(bool isCultLeader)
    {
        yield return new WaitForSeconds(killThoughtDelay);
        killRoutine = null;

        if (isCultLeader)
        {
            InteractionPromptUI.ShowThought(StoryTexts.LeaderKilledThought);
            yield break;
        }

        StoryPathType path = StoryPath.Current;
        if (announcePathChange && path != lastPath)
        {
            lastPath = path;
            InteractionPromptUI.ShowThought(StoryTexts.PathChangedThoughts.Get(path));
            yield break;
        }

        if (Random.value > killThoughtChance) yield break;

        string[] pool = StoryTexts.GetKillThoughts(path);
        if (pool.Length > 0)
        {
            InteractionPromptUI.ShowThought(pool[Random.Range(0, pool.Length)]);
        }
    }

    private void UpdateDistortion(bool instant)
    {
        if (cultVolume == null && madnessVolume == null) return;

        StoryPathType path = StoryPath.Current;
        float amount = StoryPath.Depth * distortionStrength;
        float cultTarget = path == StoryPathType.Cult ? amount : 0f;
        float madnessTarget = path == StoryPathType.Madness ? amount : 0f;

        float step = instant ? 1f : distortionChangeSpeed * Time.deltaTime;
        if (cultVolume != null) cultVolume.weight = Mathf.MoveTowards(cultVolume.weight, cultTarget, step);
        if (madnessVolume != null) madnessVolume.weight = Mathf.MoveTowards(madnessVolume.weight, madnessTarget, step);
    }
}
