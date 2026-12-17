using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// ======================================================================
// Автоматична перевірка гри (меню Vesper → Test → Run smoke test).
// Сама запускає Play Mode кілька разів і грає замість гравця:
//   1. Головне меню → "Нова гра" → пролог → пропуск → Акт I
//   2. Акт I: вороги ходять, вбивство зі спини, три важелі → двері, вихід → Акт II
//   3. Акт I: ворог помічає гравця → удар → смерть гравця
//   4. Акт II: вбивство, ключ → двері, вихід → Акт III
//   5. Акт III: вбивство, вівтар → сцена Final → кінцівка
// Під час перевірки рахуються всі червоні помилки в Console.
// Звіт: вікно в кінці + файл Logs/VesperSmokeTest.txt.
// Ваше збереження на час тесту відкладається і потім повертається на місце.
//
// Без вікна Unity (для автоматичної перевірки):
//   Unity.exe -batchmode -projectPath <папка проєкту> -executeMethod VesperSmokeTest.RunBatch -logFile smoke.log
// (без -quit: тест сам закриє Unity; код виходу 0 — усе добре, 1 — є проблеми)
// ======================================================================
public static class VesperSmokeTest
{
    private const string ReportPath = "Logs/VesperSmokeTest.txt";
    private const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
    private const string Act1Scene = "Assets/Scenes/Church_Level1.unity";
    private const string Act2Scene = "Assets/Scenes/Level2.unity";
    private const string Act3Scene = "Assets/Scenes/Level3.unity";
    private const string PlayerTag = "Player";

    private static readonly MethodInfo InteractMethod =
        typeof(Interactable).GetMethod("Interact", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    private static double waitUntil;
    private static bool running;
    private static bool batchMode;
    private static StringBuilder report;
    private static int failures;
    private static string section = "";
    private static readonly List<string> errors = new List<string>();
    private static readonly HashSet<string> warnings = new HashSet<string>();

    private static bool hadSave;
    private static byte[] saveBackup;
    private static bool restorePlayModeOptions;
    private static bool oldOptionsEnabled;
    private static EnterPlayModeOptions oldOptions;
    private static string sceneBeforeTest;

    // ==================================================================
    // Запуск
    // ==================================================================
    [MenuItem("Vesper/Test/Run smoke test (Play Mode, about 1 minute)")]
    public static void RunFromMenu()
    {
        if (running) { Debug.LogWarning("Vesper Smoke: перевірка вже йде."); return; }
        if (EditorApplication.isPlaying) { VesperDialogs.Show("Vesper Test", "Спочатку вийдіть з Play Mode.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Begin(false);
    }

    // Для запуску без вікна: -executeMethod VesperSmokeTest.RunBatch
    public static void RunBatch()
    {
        Begin(true);
    }

    private static void Begin(bool batch)
    {
        running = true;
        batchMode = batch;
        report = new StringBuilder();
        failures = 0;
        errors.Clear();
        warnings.Clear();
        stack.Clear();
        sceneBeforeTest = SceneManager.GetActiveScene().path;

        // Тест працює, коли між запусками Play Mode не перезавантажується код (так налаштовано в проєкті)
        oldOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        oldOptions = EditorSettings.enterPlayModeOptions;
        restorePlayModeOptions = !oldOptionsEnabled || (oldOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
        if (restorePlayModeOptions)
        {
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = oldOptions | EnterPlayModeOptions.DisableDomainReload;
        }

        // Відкладаємо збереження гравця
        hadSave = File.Exists(SaveSystem.SaveFilePath);
        saveBackup = hadSave ? File.ReadAllBytes(SaveSystem.SaveFilePath) : null;
        SaveSystem.DeleteSave();

        Line("VESPER — автоматична перевірка, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        Application.logMessageReceived += OnLog;
        stack.Push(RunAll());
        waitUntil = 0;
        EditorApplication.update += Pump;
    }

    // Крутить кроки перевірки: yield число — почекати стільки секунд, yield IEnumerator — виконати вкладений крок
    private static void Pump()
    {
        if (!running || EditorApplication.timeSinceStartup < waitUntil) return;

        while (stack.Count > 0)
        {
            IEnumerator top = stack.Peek();
            bool more;
            try
            {
                more = top.MoveNext();
            }
            catch (Exception e)
            {
                Fail("тест зламався: " + e.GetType().Name + ": " + e.Message);
                Debug.LogException(e);
                stack.Pop();
                continue;
            }

            if (!more) { stack.Pop(); continue; }

            object current = top.Current;
            if (current is IEnumerator nested) { stack.Push(nested); continue; }
            if (current is float seconds) waitUntil = EditorApplication.timeSinceStartup + seconds;
            return;
        }

        Finish();
    }

    // ==================================================================
    // Сценарій перевірки
    // ==================================================================
    private static IEnumerator RunAll()
    {
        if (File.Exists(MainMenuScene)) yield return MainMenuCase(); else Fail("немає сцени " + MainMenuScene);
        if (File.Exists(Act1Scene)) { yield return LevelCase(Act1Scene, "Level2"); yield return DeathCase(Act1Scene); }
        else Fail("немає сцени " + Act1Scene);
        if (File.Exists(Act2Scene)) yield return LevelCase(Act2Scene, "Level3"); else Fail("немає сцени " + Act2Scene);
        if (File.Exists(Act3Scene))
        {
            // Три різні фінали: бій і вбивство, прийняти культ без бою, бій і пощадити
            yield return BossCase(Act3Scene, StoryPathType.Madness, 0, EndingType.Punisher);
            yield return BossCase(Act3Scene, StoryPathType.Cult, 0, EndingType.AcceptedCult);
            yield return BossCase(Act3Scene, StoryPathType.Neutral, 1, EndingType.Asylum);
        }
        else Fail("немає сцени " + Act3Scene);
        yield return ExitPlay();
    }

    private static IEnumerator MainMenuCase()
    {
        Section("Головне меню → Нова гра → пролог");
        yield return EnterPlay(MainMenuScene);

        MainMenuController menu = Object.FindFirstObjectByType<MainMenuController>();
        if (!Check(menu != null, "є MainMenuController")) yield break;

        menu.OnStartNewGame();
        yield return 2f;

        SlideshowPrologue prologue = Object.FindFirstObjectByType<SlideshowPrologue>();
        if (prologue != null)
        {
            Check(prologue.IsPlaying, "пролог почався");
            prologue.SkipPrologue();
        }
        else
        {
            Info("у меню немає SlideshowPrologue — гра починається одразу");
        }

        yield return WaitForScene("Church_Level1", 10f);
        if (Check(SceneManager.GetActiveScene().name == "Church_Level1", "після прологу завантажився Акт I"))
        {
            yield return 1.5f;
            Check(GameObject.FindGameObjectWithTag(PlayerTag) != null, "в Акті I є гравець");
        }
    }

    // Рівень: патруль, вбивство, важелі/ключ → двері, (вівтар), вихід у наступну сцену
    private static IEnumerator LevelCase(string scenePath, string nextScene)
    {
        Section(Path.GetFileNameWithoutExtension(scenePath) + ": патруль, вбивство, двері, перехід");
        yield return EnterPlay(scenePath);
        yield return 2.5f; // назва акту, затемнення

        GameObject player = GameObject.FindGameObjectWithTag(PlayerTag);
        if (!Check(player != null, "є гравець (тег Player)")) yield break;
        PlayerStealthCombat combat = player.GetComponent<PlayerStealthCombat>();
        Check(combat != null, "на гравці є PlayerStealthCombat");

        EnemyAi[] enemies = Object.FindObjectsByType<EnemyAi>(FindObjectsSortMode.None);
        Check(enemies.Length > 0, "є вороги (" + enemies.Length + ")");

        // 1. Вороги ходять
        Dictionary<EnemyAi, Vector3> start = new Dictionary<EnemyAi, Vector3>();
        foreach (EnemyAi e in enemies) if (!e.passive) start[e] = e.transform.position;
        yield return 2.5f;
        int moved = 0;
        foreach (KeyValuePair<EnemyAi, Vector3> pair in start)
            if (pair.Key != null && Vector3.Distance(pair.Key.transform.position, pair.Value) > 0.3f) moved++;
        Check(start.Count == 0 || moved > 0, "вороги патрулюють (рухалися " + moved + " з " + start.Count + ")");

        // 2. Вбивство зі спини
        if (combat != null) yield return TakedownStep(player, combat, enemies);

        // 3. Важелі → двері
        LeverSwitch[] levers = Object.FindObjectsByType<LeverSwitch>(FindObjectsSortMode.None);
        if (levers.Length > 0)
        {
            foreach (LeverSwitch lever in levers) Use(lever);
            yield return 1.5f;
            int on = 0;
            foreach (LeverSwitch lever in levers) if (lever.IsOn) on++;
            Check(on == levers.Length, "важелі потягнуто (" + on + " з " + levers.Length + ")");
        }

        // 4. Ключ
        KeyPickup[] keys = Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None);
        foreach (KeyPickup key in keys) Use(key);
        if (keys.Length > 0) yield return 1f;

        // 5. Двері: на важелях відчиняються самі, з ключем — натиснути E
        LockedDoor[] doors = Object.FindObjectsByType<LockedDoor>(FindObjectsSortMode.None);
        foreach (LockedDoor door in doors) if (!door.IsOpen) Use(door);
        if (doors.Length > 0)
        {
            yield return 1f;
            foreach (LockedDoor door in doors) Check(door.IsOpen, "двері " + door.name + " відчинено");
        }

        // 6. Перехід
        if (nextScene == "Final")
        {
            EndingTrigger altar = Object.FindFirstObjectByType<EndingTrigger>();
            if (!Check(altar != null, "є вівтар (EndingTrigger)")) yield break;
            altar.StartEnding();
            yield return WaitForScene("Final", 10f);
            if (!Check(SceneManager.GetActiveScene().name == "Final", "вівтар → сцена Final")) yield break;
            yield return 2f;
            SlideshowEndingController ending = Object.FindFirstObjectByType<SlideshowEndingController>();
            if (Check(ending != null, "у Final є SlideshowEndingController"))
            {
                Check(ending.IsPlaying, "кінцівка показується");
                Info("обрана кінцівка: " + ending.LastEnding);
            }
            yield break;
        }

        RoomTransitionTrigger exit = Object.FindFirstObjectByType<RoomTransitionTrigger>();
        if (!Check(exit != null, "є вихід (RoomTransitionTrigger)")) yield break;
        Collider2D exitZone = exit.GetComponent<Collider2D>();
        Teleport(player, exitZone != null ? (Vector2)exitZone.bounds.center : (Vector2)exit.transform.position);
        yield return WaitForScene(nextScene, 10f);
        if (Check(SceneManager.GetActiveScene().name == nextScene, "вихід → сцена " + nextScene))
        {
            yield return 1.5f;
            Check(GameObject.FindGameObjectWithTag(PlayerTag) != null, "у сцені " + nextScene + " є гравець");
            Check(SaveSystem.SaveFileExists(), "під час переходу гру збережено");
        }
    }

    private static IEnumerator TakedownStep(GameObject player, PlayerStealthCombat combat, EnemyAi[] enemies)
    {
        int obstacles = LayerMask.GetMask("Obstacles");
        foreach (EnemyAi enemy in enemies)
        {
            if (enemy == null || enemy.IsDead || enemy.passive || enemy.isCultLeader) continue;
            if (enemy.currentState != EnemyAi.AIState.Patrolling) continue;

            Vector2 enemyPos = enemy.transform.position;
            Vector2 behind = enemyPos - enemy.FacingDirection.normalized * 0.8f;
            if (Physics2D.OverlapCircle(behind, 0.25f, obstacles) != null) continue;
            if (Physics2D.Linecast(behind, enemyPos, obstacles).collider != null) continue;

            Teleport(player, behind);
            bool started = combat.TryStealthTakedown();
            if (!Check(started, "вбивство зі спини почалося (E)")) yield break;

            yield return 3f;
            Check(enemy == null || enemy.IsDead, "ворог мертвий після удару");
            if (SaveManager.Instance != null)
                Check(SaveManager.Instance.killedEnemyIDs.Count > 0, "вбивство пораховано (SaveManager)");
            PlayerDeath death = player.GetComponent<PlayerDeath>();
            if (death != null && death.IsDead) Info("УВАГА: гравця вбив інший ворог під час перевірки — далі можливі хибні помилки");
            yield break;
        }
        Info("не знайдено ворога, до якого можна підійти зі спини (пропущено)");
    }

    // Акт III: церемонія → розмова з Наставником → бій → вибір → кінцівка
    private static IEnumerator BossCase(string scenePath, StoryPathType path, int choice, EndingType expected)
    {
        Section("Level3: фінал, шлях " + path + ", відповідь " + (choice + 1) + " → " + expected);
        yield return EnterPlay(scenePath);
        yield return 2.5f;

        GameObject player = GameObject.FindGameObjectWithTag(PlayerTag);
        if (!Check(player != null, "є гравець")) yield break;
        BossEncounter encounter = Object.FindFirstObjectByType<BossEncounter>();
        if (!Check(encounter != null, "є BossEncounter (розмова і бій з Наставником)")) yield break;
        if (!Check(encounter.leader != null && encounter.boss != null, "BossEncounter знає Наставника")) yield break;
        if (!Check(encounter.dialogue != null, "є вікно діалогу (DialogueUI)")) yield break;
        Check(encounter.hud != null, "є смуга здоров'я (BossFightHUD)");
        Check(encounter.endingTrigger != null, "є EndingTrigger для кінцівки");

        // Церемонія: брати стоять і їх не можна вбити
        EnemyAi brother = null;
        int brothers = 0;
        foreach (EnemyAi e in Object.FindObjectsByType<EnemyAi>(FindObjectsSortMode.None))
        {
            if (!e.ceremonial) continue;
            brothers++;
            if (brother == null) brother = e;
        }
        Check(brothers > 0, "брати стоять уздовж доріжки (" + brothers + ")");
        PlayerStealthCombat combat = player.GetComponent<PlayerStealthCombat>();
        if (brother != null && combat != null)
        {
            Teleport(player, (Vector2)brother.transform.position - brother.FacingDirection.normalized * 0.8f);
            yield return 0.3f;
            Check(!combat.TryStealthTakedown(), "брата на церемонії вбити не можна");
        }

        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (!Check(health != null, "на гравці є PlayerHealth")) yield break;
        health.maxHits = 99;   // щоб атаки Наставника не завадили перевірці

        encounter.overridePath = true;
        encounter.testPath = path;
        encounter.dialogue.autoPlay = true;
        encounter.dialogue.autoChoice = choice;

        // Каїн підходить до Наставника
        Teleport(player, (Vector2)encounter.leader.transform.position + Vector2.down * (encounter.triggerDistance - 1f));
        yield return 1.5f;
        if (!Check(encounter.CurrentStage != BossEncounter.Stage.Waiting, "розмова почалася, коли Каїн підійшов")) yield break;

        bool fight = !(path == StoryPathType.Cult && choice == 0);
        if (fight)
        {
            float waited = 0f;
            while (encounter.CurrentStage != BossEncounter.Stage.Fighting && waited < 15f)
            {
                yield return 0.25f;
                waited += 0.25f;
            }
            if (!Check(encounter.CurrentStage == BossEncounter.Stage.Fighting, "після розмови почався бій")) yield break;
            PlayerController pc = player.GetComponent<PlayerController>();
            Check(pc == null || !pc.IsControlLocked, "у бою гравець керує Каїном");
            Check(CultLeaderBoss.Active == encounter.boss, "Наставник у бою");

            int before = health.HitsLeft;
            health.TakeHit(encounter.leader.transform.position);
            Check(health.HitsLeft == before - 1, "влучання по Каїну рахується (" + before + " → " + health.HitsLeft + ")");

            int hits = 0;
            for (int i = 0; i < 80 && !encounter.boss.IsDefeated; i++)
            {
                int hp = encounter.boss.Health;
                encounter.boss.TakeHit(player.transform.position);
                if (encounter.boss.Health < hp) hits++;
                yield return 0.05f;
            }
            Check(encounter.boss.IsDefeated, "Наставник упав після " + hits + " ударів (треба " + encounter.boss.maxHealth + ")");
        }
        else
        {
            Info("шлях культу: Каїн приймає звільнення без бою");
        }

        yield return WaitForScene("Final", 25f);
        if (!Check(SceneManager.GetActiveScene().name == "Final", "фінал → сцена Final")) yield break;
        yield return 2f;
        SlideshowEndingController ending = Object.FindFirstObjectByType<SlideshowEndingController>();
        if (Check(ending != null, "у Final є SlideshowEndingController"))
        {
            Check(ending.IsPlaying, "кінцівка показується");
            Check(ending.LastEnding == expected, "кінцівка " + expected + " (показано " + ending.LastEnding + ")");
        }
    }

    // Ворог помічає гравця → через reactionTime б'є → смерть гравця
    private static IEnumerator DeathCase(string scenePath)
    {
        Section(Path.GetFileNameWithoutExtension(scenePath) + ": ворог помітив → смерть гравця");
        yield return EnterPlay(scenePath);
        yield return 2.5f;

        GameObject player = GameObject.FindGameObjectWithTag(PlayerTag);
        if (!Check(player != null, "є гравець")) yield break;
        PlayerDeath death = player.GetComponent<PlayerDeath>();
        if (!Check(death != null, "на гравці є PlayerDeath")) yield break;

        int obstacles = LayerMask.GetMask("Obstacles");
        foreach (EnemyAi enemy in Object.FindObjectsByType<EnemyAi>(FindObjectsSortMode.None))
        {
            if (enemy.passive || enemy.IsDead) continue;
            Vector2 enemyPos = enemy.transform.position;
            Vector2 front = enemyPos + enemy.FacingDirection.normalized * 1.2f;
            if (Physics2D.OverlapCircle(front, 0.25f, obstacles) != null) continue;
            if (Physics2D.Linecast(front, enemyPos, obstacles).collider != null) continue;

            Teleport(player, front);
            float limit = enemy.GetReactionTime() + 5f;
            float waited = 0f;
            while (!death.IsDead && waited < limit)
            {
                yield return 0.25f;
                waited += 0.25f;
            }
            Check(death.IsDead, "гравець загинув (через " + waited.ToString("0.0") + " с)");
            yield return 3f; // анімація смерті і екран Game Over
            Check(Time.timeScale == 0f, "після смерті гра на паузі (екран Game Over)");
            Time.timeScale = 1f;
            yield break;
        }
        Info("не знайдено ворога з вільним місцем перед ним (пропущено)");
    }

    // ==================================================================
    // Допоміжні кроки
    // ==================================================================
    private static IEnumerator EnterPlay(string scenePath)
    {
        yield return ExitPlay();
        Time.timeScale = 1f;
        SaveSystem.Pending = null;
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
        float waited = 0f;
        while (!Application.isPlaying && waited < 30f)
        {
            yield return 0.1f;
            waited += 0.1f;
        }
        if (!Application.isPlaying) Fail("не вдалося увійти в Play Mode");
        yield return 1f;
    }

    private static IEnumerator ExitPlay()
    {
        if (!Application.isPlaying && !EditorApplication.isPlaying) yield break;
        Time.timeScale = 1f;
        EditorApplication.isPlaying = false;
        float waited = 0f;
        while (Application.isPlaying && waited < 30f)
        {
            yield return 0.1f;
            waited += 0.1f;
        }
        yield return 0.3f;
    }

    private static IEnumerator WaitForScene(string sceneName, float timeout)
    {
        float waited = 0f;
        while (SceneManager.GetActiveScene().name != sceneName && waited < timeout)
        {
            yield return 0.25f;
            waited += 0.25f;
        }
    }

    private static void Teleport(GameObject player, Vector2 position)
    {
        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = position;
            rb.linearVelocity = Vector2.zero;
        }
        player.transform.position = new Vector3(position.x, position.y, player.transform.position.z);
        Physics2D.SyncTransforms();
    }

    // Натиснути E біля предмета (без перевірки відстані)
    private static void Use(Interactable item)
    {
        if (item == null || InteractMethod == null) return;
        InteractMethod.Invoke(item, null);
    }

    // ==================================================================
    // Звіт
    // ==================================================================
    private static void Section(string name)
    {
        section = name;
        Line("");
        Line("== " + name + " ==");
    }

    private static bool Check(bool ok, string what)
    {
        Line((ok ? "  [OK]   " : "  [FAIL] ") + what);
        if (!ok) failures++;
        return ok;
    }

    private static void Fail(string what)
    {
        Check(false, what);
    }

    private static void Info(string what)
    {
        Line("  [i]    " + what);
    }

    private static void Line(string text)
    {
        report.AppendLine(text);
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            string first = stackTrace != null ? stackTrace.Split('\n')[0] : "";
            errors.Add("[" + section + "] " + condition + (string.IsNullOrEmpty(first) ? "" : "  (" + first.Trim() + ")"));
        }
        else if (type == LogType.Warning && warnings.Count < 30)
        {
            warnings.Add(condition.Split('\n')[0]);
        }
    }

    private static void Finish()
    {
        EditorApplication.update -= Pump;
        running = false;

        if (Application.isPlaying) EditorApplication.isPlaying = false;
        EditorApplication.delayCall += FinishAfterPlayMode;
    }

    private static void FinishAfterPlayMode()
    {
        if (EditorApplication.isPlaying)
        {
            EditorApplication.delayCall += FinishAfterPlayMode;
            return;
        }

        Application.logMessageReceived -= OnLog;
        Time.timeScale = 1f;

        // Повертаємо збереження гравця і налаштування
        SaveSystem.DeleteSave();
        if (hadSave && saveBackup != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SaveSystem.SaveFilePath));
            File.WriteAllBytes(SaveSystem.SaveFilePath, saveBackup);
        }
        if (restorePlayModeOptions)
        {
            EditorSettings.enterPlayModeOptionsEnabled = oldOptionsEnabled;
            EditorSettings.enterPlayModeOptions = oldOptions;
        }

        Line("");
        Line("== Помилки в Console під час гри: " + errors.Count + " ==");
        for (int i = 0; i < errors.Count && i < 40; i++) Line("  " + errors[i]);
        if (warnings.Count > 0)
        {
            Line("");
            Line("== Попередження (перші " + warnings.Count + ") ==");
            foreach (string w in warnings) Line("  " + w);
        }

        bool ok = failures == 0 && errors.Count == 0;
        Line("");
        Line(ok ? "ПІДСУМОК: усе працює." : "ПІДСУМОК: перевірок не пройдено — " + failures + ", помилок у Console — " + errors.Count + ".");

        string text = report.ToString();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ReportPath)));
            File.WriteAllText(ReportPath, text, new UTF8Encoding(false));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Vesper Smoke: не вдалося записати звіт: " + e.Message);
        }
        Debug.Log("Vesper Smoke Test\n" + text);

        if (batchMode)
        {
            EditorApplication.Exit(ok ? 0 : 1);
            return;
        }

        if (!string.IsNullOrEmpty(sceneBeforeTest) && File.Exists(sceneBeforeTest))
            EditorSceneManager.OpenScene(sceneBeforeTest, OpenSceneMode.Single);

        VesperDialogs.Show("Vesper — перевірка",
            (ok ? "Усе працює!" : "Є проблеми: не пройдено " + failures + ", помилок " + errors.Count + ".") +
            "\n\nПовний звіт: " + ReportPath + " (і в Console).", "OK");
    }
}
