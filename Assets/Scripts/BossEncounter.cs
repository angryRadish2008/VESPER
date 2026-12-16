using System.Collections;
using UnityEngine;

// Фінал гри (акт III). Каїн іде проходом між братами до Наставника.
// Коли він підходить ближче за triggerDistance:
//  1. керування блокується, камера плавно переїжджає до центру між Каїном і Наставником;
//  2. розмова — своя на кожному шляху (StoryPath: культ / нейтральний / божевілля);
//  3. бій (CultLeaderBoss): ухилятися від атак, бити E. Каїн витримує 5 влучань, Наставник — 15 ударів;
//  4. вибір: убити чи пощадити → кінцівка.
//
// Шлях культу: можна прийняти звільнення без бою (кінцівка «Прийняв культ») або відмовитися — тоді бій.
// Шлях божевілля: убити → «Каратель», пощадити → «Психлікарня».
// Нейтральний шлях і відмова від культу: «Психлікарня» за будь-якого вибору (за документом).
public class BossEncounter : MonoBehaviour
{
    public enum Stage { Waiting, Talking, Fighting, Ending, Lost }

    [Header("Учасники")]
    public EnemyAi leader;
    public CultLeaderBoss boss;
    [Tooltip("Запускає сцену кінцівки (на ньому не вказуйте Cult Leader і вимкніть Trigger On Enter)")]
    public EndingTrigger endingTrigger;
    public DialogueUI dialogue;
    public BossFightHUD hud;
    public CameraFocus cameraFocus;

    [Header("Початок розмови")]
    [Tooltip("На якій відстані від Наставника починається розмова")]
    public float triggerDistance = 6f;
    [Tooltip("Куди Каїн іде, якщо прийме звільнення (перед вівтарем)")]
    public Transform altarPoint;

    [Header("Зала бою (у світових координатах)")]
    public Vector2 arenaCenter;
    public Vector2 arenaSize = new Vector2(16f, 9f);

    [Header("Камера")]
    [Tooltip("Наближення під час розмови (розмір камери; 0 — не змінювати)")]
    public float talkZoom = 4.2f;
    [Tooltip("Наближення під час бою (0 — не змінювати)")]
    public float fightZoom = 6.5f;
    [Tooltip("Куди дивиться камера в бою: 0 — на Каїна, 1 — на центр зали")]
    [Range(0f, 1f)] public float fightCenterBias = 0.45f;

    [Header("Складність бою на кожному шляху (1 — звичайна)")]
    public float neutralDifficulty = 0.85f;
    public float madnessDifficulty = 1.1f;
    public float cultDifficulty = 0.7f;

    [Header("Перевірка кінцівок")]
    [Tooltip("Примусово обрати шлях, а не рахувати його за вбивствами")]
    public bool overridePath = false;
    public StoryPathType testPath = StoryPathType.Neutral;

    [Header("Тексти: загальні")]
    public string bossDisplayName = StoryTexts.LeaderName;
    public string fightHint = "E — удар, Shift або Пробіл — ривок";
    public string choiceAccept = "Прийняти звільнення";
    public string choiceRefuse = "Відмовитися";
    public string choiceKill = "Убити його";
    public string choiceSpare = "Пощадити";
    public DialogueLine finalQuestion = new DialogueLine("", "Він стоїть на колінах. Що мені з ним зробити?");
    public DialogueLine retryLine = new DialogueLine(L, "Знову ти, сосуде. Плоть уперта, правда? Що ж, почнімо спочатку.");

    [Header("Тексти: шлях культу (убито < 20%)")]
    public DialogueLine[] cultIntro =
    {
        new DialogueLine(L, "Ти прийшов сам. Без крові на руках — майже без. Я знав, що ти чистий, мій хлопчику."),
        new DialogueLine(L, "Брати співають для тебе. Чуєш? Так звучить тиша, якої ти шукав."),
        new DialogueLine(K, "Мама теж співала. Колись. Поки ви не сказали мені, що вона страждає."),
        new DialogueLine(L, "Вона страждала. Ти звільнив її. Тепер твоя черга відпочити: ляж на камінь — і більше ніколи не буде боляче."),
    };
    public DialogueLine cultQuestion = new DialogueLine(L, "Ти готовий прийняти звільнення?");
    public DialogueLine[] cultAccept =
    {
        new DialogueLine(K, "Я втомився. Я так втомився."),
        new DialogueLine(L, "Знаю. Ходімо. Я буду поруч до кінця."),
    };
    public DialogueLine[] cultRefuse =
    {
        new DialogueLine(K, "Ні. Це ви дали мені той збір. Це ваш голос був у моїй голові."),
        new DialogueLine(L, "Плоть тримає тебе міцніше, ніж я думав. Нічого. Я допоможу тобі її скинути — навіть силою."),
    };
    public DialogueLine[] cultDefeated =
    {
        new DialogueLine(L, "Ти... сильніший, ніж я вірив. Може, сліпим був я, а не ти."),
        new DialogueLine(L, "Зроби, що мусиш. Будь-яке твоє рішення буде звільненням."),
    };
    public DialogueLine[] cultKill =
    {
        new DialogueLine(K, "Ви казали, що смерть — це свобода. Перевірте самі."),
    };
    public DialogueLine[] cultSpare =
    {
        new DialogueLine(K, "Ні. Я більше нікого не «звільню». Навіть вас."),
        new DialogueLine(L, "Тоді вони прийдуть за тобою, хлопчику. Чуєш? Сирени вже близько."),
    };

    [Header("Тексти: шлях божевілля (убито > 80%)")]
    public DialogueLine[] madnessIntro =
    {
        new DialogueLine(L, "Скільки братів лежить за тобою, Каїне? Я чув, як замовкали їхні молитви. Одна за одною."),
        new DialogueLine(K, "Вони стояли між мною і вами."),
        new DialogueLine(L, "Я обрав тебе, бо ти відчував чужий біль сильніше за всіх. А ти навчився лише завдавати його."),
        new DialogueLine(L, "Я помилився. Сосуд тріснув. Тож я сам розіб'ю те, що від нього лишилося."),
    };
    public DialogueLine[] madnessDefeated =
    {
        new DialogueLine(L, "Ось воно... Ти навіть зараз не плачеш."),
        new DialogueLine(L, "Давай. Зроби мене ще одним «звільненим». Ти ж уже не вмієш інакше."),
    };
    public DialogueLine[] madnessKill =
    {
        new DialogueLine(K, "Ви навчили мене, що це милосердя. Я просто добрий учень."),
    };
    public DialogueLine[] madnessSpare =
    {
        new DialogueLine(K, "Ні. Якщо я вб'ю вас — ви матимете рацію щодо мене."),
        new DialogueLine(L, "Я вже маю рацію, хлопчику. Послухай — це сирени."),
    };

    [Header("Тексти: нейтральний шлях")]
    public DialogueLine[] neutralIntro =
    {
        new DialogueLine(L, "Ти вагаєшся, сосуде. Половина тебе молиться, а половина — вбиває."),
        new DialogueLine("", "Його голос. Той самий, що шепотів у моїй голові всі ці тижні."),
        new DialogueLine(K, "Я не пам'ятаю, як повернувся додому тієї ночі."),
        new DialogueLine(L, "Пам'ятаєш. Просто не хочеш. Плоть не відпустить тебе сама — доведеться її зламати."),
    };
    public DialogueLine[] neutralDefeated =
    {
        new DialogueLine(L, "Усе ще стоїш... Отже, щось у тобі досі тримається за цей світ."),
    };
    public DialogueLine[] neutralKill =
    {
        new DialogueLine(K, "Це не звільнення. Це просто кінець."),
    };
    public DialogueLine[] neutralSpare =
    {
        new DialogueLine(K, "Живіть. Хай хоч хтось із нас відповість за те, що сталося."),
    };

    private const string L = StoryTexts.LeaderName;
    private const string K = "Каїн";

    // Скільки разів Каїн уже програв бій (після смерті розмова коротша)
    public static int Attempts { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Attempts = 0;
    }

    public Stage CurrentStage { get; private set; } = Stage.Waiting;
    public StoryPathType Path { get; private set; }
    public bool HasChosenEnding { get; private set; }
    public EndingType ChosenEnding { get; private set; }

    private Transform player;
    private PlayerController controller;
    private PlayerHealth health;
    private PlayerStealthCombat combat;
    private bool fightWon;

    private void Start()
    {
        GameObject go = GameObject.FindGameObjectWithTag("Player");
        if (go != null)
        {
            player = go.transform;
            controller = go.GetComponent<PlayerController>();
            combat = go.GetComponent<PlayerStealthCombat>();
            health = go.GetComponent<PlayerHealth>();
            if (health == null) health = go.AddComponent<PlayerHealth>();
        }
        if (boss == null && leader != null) boss = leader.GetComponent<CultLeaderBoss>();
        if (cameraFocus == null) cameraFocus = GetComponent<CameraFocus>();
        if (cameraFocus == null) cameraFocus = gameObject.AddComponent<CameraFocus>();

        if (leader == null || boss == null || dialogue == null)
            Debug.LogError("BossEncounter: не вказано Leader, Boss або Dialogue — фінал не спрацює.", this);
    }

    private void Update()
    {
        if (CurrentStage != Stage.Waiting || leader == null || player == null || GameplayInput.Blocked) return;
        if (Vector2.Distance(player.position, leader.transform.position) <= triggerDistance) StartEncounter();
    }

    // Почати розмову (можна викликати й вручну)
    public void StartEncounter()
    {
        if (CurrentStage != Stage.Waiting || leader == null || boss == null || dialogue == null) return;
        StartCoroutine(Run());
    }

    private Rect ArenaRect => new Rect(arenaCenter - arenaSize * 0.5f, arenaSize);

    // ───────────── Сценарій ─────────────

    private IEnumerator Run()
    {
        CurrentStage = Stage.Talking;
        Path = overridePath ? testPath : StoryPath.Current;
        bool retry = Attempts > 0;
        Debug.Log("Фінал: шлях " + Path + (retry ? " (повторна спроба)" : "") + ".");

        LockPlayer(true);
        if (controller != null) controller.FaceDirection(leader.transform.position - player.position);
        leader.FaceTowards(player.position);
        cameraFocus.Begin(player.position);
        cameraFocus.SetTarget(Vector2.Lerp(player.position, leader.transform.position, 0.5f));
        cameraFocus.SetZoom(talkZoom);
        yield return new WaitForSeconds(1f);

        switch (Path)
        {
            case StoryPathType.Cult: yield return CultRoute(retry); break;
            case StoryPathType.Madness: yield return FightRoute(retry, madnessIntro, madnessDifficulty, madnessDefeated,
                                                                 madnessKill, madnessSpare, EndingType.Punisher, EndingType.Asylum); break;
            default: yield return FightRoute(retry, neutralIntro, neutralDifficulty, neutralDefeated,
                                             neutralKill, neutralSpare, EndingType.Asylum, EndingType.Asylum); break;
        }
    }

    private IEnumerator CultRoute(bool retry)
    {
        yield return dialogue.Play(retry ? new[] { retryLine } : cultIntro);

        int answer = 0;
        yield return dialogue.Ask(cultQuestion, new[] { choiceAccept, choiceRefuse }, i => answer = i);
        if (answer == 0)
        {
            // Наставник відступає вбік, Каїн сам іде до вівтаря
            yield return dialogue.Play(cultAccept);
            dialogue.Hide();
            StartCoroutine(StepAside(new Vector2(1.6f, 0f), 0.8f));
            yield return new WaitForSeconds(0.4f);
            if (altarPoint != null) yield return WalkTo(altarPoint.position, 0.3f, 5f);
            yield return new WaitForSeconds(1f);
            Finish(EndingType.AcceptedCult);
            yield break;
        }

        yield return dialogue.Play(cultRefuse);
        yield return Fight(cultDifficulty);
        if (!fightWon) yield break;
        yield return dialogue.Play(cultDefeated);
        yield return Decide(cultKill, cultSpare, EndingType.Asylum, EndingType.Asylum);
    }

    private IEnumerator FightRoute(bool retry, DialogueLine[] intro, float difficulty, DialogueLine[] defeated,
                                   DialogueLine[] kill, DialogueLine[] spare, EndingType killEnding, EndingType spareEnding)
    {
        yield return dialogue.Play(retry ? new[] { retryLine } : intro);
        yield return Fight(difficulty);
        if (!fightWon) yield break;
        yield return dialogue.Play(defeated);
        yield return Decide(kill, spare, killEnding, spareEnding);
    }

    private IEnumerator Decide(DialogueLine[] kill, DialogueLine[] spare, EndingType killEnding, EndingType spareEnding)
    {
        int answer = 0;
        yield return dialogue.Ask(finalQuestion, new[] { choiceKill, choiceSpare }, i => answer = i);

        if (answer == 0)
        {
            yield return dialogue.Play(kill);
            dialogue.Hide();
            // Каїн підходить і б'є (як скритне вбивство); глава культу рахується вбитим
            yield return WalkTo(leader.transform.position, 1f, 3f);
            if (combat != null) combat.PerformExecution(leader);
            else leader.ReceiveTakedown(0.2f);
            yield return new WaitForSeconds(1.8f);
            Finish(killEnding);
        }
        else
        {
            yield return dialogue.Play(spare);
            dialogue.Hide();
            yield return new WaitForSeconds(1f);
            Finish(spareEnding);
        }
    }

    private IEnumerator Fight(float difficulty)
    {
        CurrentStage = Stage.Fighting;
        Attempts++;
        fightWon = false;
        dialogue.Hide();

        if (hud != null) hud.Show(boss, health, bossDisplayName);
        health.BeginFight();
        if (controller != null) controller.SetDashEnabled(true);
        LockPlayer(false);
        if (!string.IsNullOrEmpty(fightHint)) InteractionPromptUI.ShowMessage(fightHint);
        cameraFocus.SetZoom(fightZoom);
        boss.BeginFight(health, ArenaRect, difficulty);

        while (true)
        {
            if (boss.IsDefeated) { fightWon = true; break; }
            if (health.IsDead)
            {
                boss.StopFight();
                break;
            }
            cameraFocus.SetTarget(Vector2.Lerp(player.position, arenaCenter, fightCenterBias));
            yield return null;
        }

        health.EndFight();
        if (controller != null) controller.SetDashEnabled(false);
        if (hud != null) hud.Hide();

        if (!fightWon)
        {
            // Game Over показує PlayerDeath; після "Спробувати ще" розмова буде короткою
            CurrentStage = Stage.Lost;
            yield break;
        }

        // Наставник на колінах — знову розмова
        yield return new WaitForSeconds(0.3f);
        LockPlayer(true);
        if (controller != null) controller.FaceDirection(leader.transform.position - player.position);
        cameraFocus.SetTarget(Vector2.Lerp(player.position, leader.transform.position, 0.5f));
        cameraFocus.SetZoom(talkZoom);
        yield return new WaitForSeconds(1.2f);
        CurrentStage = Stage.Talking;
    }

    private IEnumerator WalkTo(Vector2 target, float stopDistance, float timeout)
    {
        if (controller == null) yield break;
        float time = 0f;
        while (time < timeout)
        {
            Vector2 toTarget = target - (Vector2)player.position;
            if (toTarget.magnitude <= stopDistance) break;
            controller.SetScriptedMove(toTarget);
            time += Time.deltaTime;
            yield return null;
        }
        controller.SetScriptedMove(Vector2.zero);
    }

    private IEnumerator StepAside(Vector2 offset, float duration)
    {
        Vector3 start = leader.transform.position;
        Vector3 end = start + (Vector3)offset;
        float time = 0f;
        while (time < duration)
        {
            time += Time.deltaTime;
            leader.transform.position = Vector3.Lerp(start, end, time / duration);
            leader.FaceTowards(player.position);
            yield return null;
        }
    }

    private void Finish(EndingType ending)
    {
        CurrentStage = Stage.Ending;
        HasChosenEnding = true;
        ChosenEnding = ending;
        Attempts = 0;
        dialogue.Hide();

        if (endingTrigger != null) endingTrigger.StartEnding(ending);
        else Debug.LogError("BossEncounter: не вказано Ending Trigger — кінцівка не запуститься.", this);
    }

    private void LockPlayer(bool locked)
    {
        if (controller != null) controller.SetControlLocked(locked);
    }

    private void OnDrawGizmosSelected()
    {
        if (leader != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(leader.transform.position, triggerDistance);
        }
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(arenaCenter, arenaSize);
    }
}
