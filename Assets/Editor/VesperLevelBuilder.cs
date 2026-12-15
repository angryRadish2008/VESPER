using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Будує три акти гри зі схем (ASCII-карт) у сценах.
// Шаблон — оригінальна пісочниця (Church_Level1_Sandbox.unity): з неї копіюються Гравець, камери, UI тощо.
// Меню: Vesper → Build Levels.
//
// Легенда карти:
//   '#' стіна (колона/лавка)     ' ' порожньо (стіна, якщо поруч підлога)   '.' підлога
//   'P' старт гравця             '1'-'9' культисти                           'a'-'i' їхні точки патруля
//   'C' глава культу             'L' важіль                                  'D' зачинені двері
//   'K' ключ                     'N' записка                                 'T' зона думки
//   'H' схованка                 'B' батарейка                               'X' вихід у наступну сцену
//   'A' вівтар (кінцівка)        '*' світло свічки                           '^' холодне світло вікна
public static class VesperLevelBuilder
{
    // ------------------------------------------------------------------
    // Шляхи
    // ------------------------------------------------------------------
    private const string ScenesFolder = "Assets/Scenes";
    private const string OriginalScene = "Assets/Scenes/Church_Level1.unity";
    private const string TemplateScene = "Assets/Scenes/Church_Level1_Sandbox.unity";
    private const string Level2Scene = "Assets/Scenes/Level2.unity";
    private const string Level3Scene = "Assets/Scenes/Level3.unity";
    private const string MainMenuScene = "Assets/Scenes/MainMenu.unity";
    private const string FinalScene = "Assets/Scenes/Final.unity";

    private const string PrefabsRoot = "Assets/Prefabs";
    private const string PrefabsFolder = "Assets/Prefabs/Level";
    private const string EnemyPrefabPath = "Assets/Prefabs/Level/Enemy_Cultist.prefab";
    private const string HidingPrefabPath = "Assets/Prefabs/Level/HidingSpot.prefab";

    // GUID тайлів підлоги і стін
    private const string FloorTileGuid = "ed03a7e54beccb54c987a930aa3d36cc";
    private const string WallTileGuid = "9cdfa6cf3859d0a46b96be1748cea60c";

    // ------------------------------------------------------------------
    // Налаштування, які легко міняти
    // ------------------------------------------------------------------
    // У скільки разів збільшити конус зору ворога
    private const float VisionScale = 2f;
    // Скільки секунд ворог стоїть на точці патруля, якщо не вказано інакше
    private const float DefaultWaitTime = 1f;
    // Світло свічки
    private static readonly Color CandleColor = new Color(1f, 0.7f, 0.4f, 1f);
    private const float CandleRadius = 3.5f;
    private const float CandleIntensity = 0.9f;
    // Холодне світло вікна
    private static readonly Color WindowColor = new Color(0.55f, 0.65f, 1f, 1f);
    private const float WindowRadius = 4.5f;
    private const float WindowIntensity = 0.6f;
    // Розмір зони думки (у клітинках)
    private const float ThoughtZoneSize = 3f;
    // Розмір схованки у світі
    private const float HidingSpotSize = 1.6f;
    // Порядок відображення простих об'єктів
    private const int VisualSortingOrder = 5;

    private const string GeneratedRootName = "Generated_Level";

    // ------------------------------------------------------------------
    // Дані актів
    // ------------------------------------------------------------------
    private enum DoorRule { None, Switches, Key }

    private class ActSpec
    {
        public int number;
        public string scenePath;
        public string nextScene;
        public string actTitle;
        public string objective;
        public float distortion;
        public DoorRule doorRule;
        public string[] noteIds;
        public string[] thoughtIds;
        public Dictionary<char, float> waitTimes;
        public string[] map;
    }

    private static readonly string[] Act1Map =
    {
        "                   ..XXXX..",
        "  .........L.      ........      ..........B",
        "  .*.........      ........      ...........",
        "  .......3...        DDDD        ...........",
        "  ...........   ...*......*...   ...........",
        "  N..........   ......4.......   N....*.....",
        "  ...........   ...T..........   ...........",
        "  .......c...   ..............   ...........",
        "  .....T.....   ...###..###...   ...........",
        "  ...........   H.............   ...........",
        "      ...       ..............       ...",
        "      ...       ...###..###...       ...",
        "      ...       ^............^       ...",
        "  .....*.....   ..............   H....*.....",
        "  ..1.....a..   ...###..###...   ..b.....b..",
        "  ...........   ..............   ...........",
        "  ..........................................",
        "  L...........T....###..###................L",
        "  ...........................H..............",
        "  ...........   ..............   ...........",
        "  ..a.....a..   ...###..###...   ..2.....b..",
        "  ..........H   ..............   ...........",
        "                ......d.......",
        "                ..............",
        "                    ......",
        "                    ......",
        "                 ............",
        "                 N....^.....N",
        "                 .....T......",
        "                 ............",
        "                 .....P......",
        "                 ............",
    };

    private static readonly string[] Act2Map =
    {
        "  XXX.......      *N...K.....*",
        "  .......*..      ............",
        "  ..........      ...4....d...",
        "  ..........      ............",
        "  ..........      ............",
        "  ..........      ..3......c..",
        "     ...          ............",
        "     DDD              ....",
        "     ...              .T..",
        "  ..........  ....................  ..........",
        "  N.........  ^..................^  .........N",
        "  ..........  ..1..............a..  ..5.......",
        "  ............................................",
        "  ................##........##................",
        "  ................##........##................",
        "  ........N.  ....................  .......e..",
        "  H.........  H...................  ..........",
        "              .........*.........N",
        "              ....##........##....",
        "  ....*.....  ....##........##....  B.........",
        "  ..........  ....................  ..........",
        "  ..........  .2................b.  ..........",
        "  ......................................T.....",
        "  N........T..................................",
        "  ................##........##................",
        "  ..........  ....##........##...H  ..........",
        "  ..........  ....................  .........N",
        "  ....B.....  ^.a..............a..  ....*.....",
        "              ............H.......",
        "                     ......",
        "                     ......",
        "                     ..T...",
        "                     ......",
        "                     ..P...",
        "                     ......",
    };

    private static readonly string[] Act3Map =
    {
        "                     ......",
        "                     ..P...",
        "                     ......",
        "                     ..T...",
        "                     N.....",
        "                     ......",
        "                      ....",
        "                      ....",
        "        *..............................H",
        "        ..1.....a......3.......b.....b..",
        "  B.... ................................ ....N",
        "  ..... ....##....##........##....##.... .....",
        "  ..... ....##....##........##....##.... .....",
        "  ..*......................................*..",
        "  ......H..............*......................",
        "  ..... ................................ .....",
        "  ..... ....##....##........##....##.... .....",
        "  N.... ....##....##........##....##.... ....B",
        "        ..a.....a......c.......b.....2..",
        "        ...............................*",
        "                      ....",
        "                      ....",
        "                      .T..",
        "            *......................H",
        "            ........................",
        "            ..4..................d..",
        "            ...........T............",
        "            ........................",
        "            ........................",
        "            ...........C............",
        "            ........................",
        "            .......##......##.......",
        "            .......##.*A*..##.......",
        "            H......##......##......*",
    };

    private static ActSpec GetAct(int number)
    {
        switch (number)
        {
            case 1:
                return new ActSpec
                {
                    number = 1, scenePath = OriginalScene, nextScene = "Level2",
                    actTitle = "Акт I. Покинута церква",
                    objective = "Вихід замкнено. Знайди три механізми, які стережуть культисти.",
                    distortion = 0.4f, doorRule = DoorRule.Switches,
                    noteIds = new[] { "journal_1", "wanted_1", "flyer", "memory_fridge" },
                    thoughtIds = new[] { "act1_door", "act1_smell", "act1_guard", "act1_start" },
                    waitTimes = new Dictionary<char, float> { { '1', 1f }, { '2', 1f }, { '3', 2.5f }, { '4', 2f } },
                    map = Act1Map
                };
            case 2:
                return new ActSpec
                {
                    number = 2, scenePath = Level2Scene, nextScene = "Level3",
                    actTitle = "Акт II. Головна зала",
                    objective = "Знайди ключ від сходів униз. Його стережуть.",
                    distortion = 0.7f, doorRule = DoorRule.Key,
                    noteIds = new[] { "journal_3", "drawing", "journal_2", "diary", "wanted_2", "newspaper", "herbs" },
                    thoughtIds = new[] { "act2_key", "act2_voice", "act2_family", "act2_start" },
                    waitTimes = new Dictionary<char, float> { { '1', 0f }, { '2', 1.5f }, { '3', 2f }, { '4', 2.5f }, { '5', 1.5f } },
                    map = Act2Map
                };
            default:
                return new ActSpec
                {
                    number = 3, scenePath = Level3Scene, nextScene = "",
                    actTitle = "Акт III. Підземелля обрядів",
                    objective = "Спустися до вівтаря. Там на тебе чекають.",
                    distortion = 1f, doorRule = DoorRule.None,
                    noteIds = new[] { "police_report", "leader_letter", "rite" },
                    thoughtIds = new[] { "act3_start", "act3_altar", "leader" },
                    waitTimes = new Dictionary<char, float> { { '1', 0f }, { '2', 0f }, { '3', 2f }, { '4', 2f } },
                    map = Act3Map
                };
        }
    }

    // ------------------------------------------------------------------
    // Меню
    // ------------------------------------------------------------------
    [MenuItem("Vesper/Build Levels/Build all three acts")]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Confirm("усі три сцени (Church_Level1, Level2, Level3)")) return;
        string summary = BuildAllWithoutQuestions();
        if (summary == null) return;

        if (System.IO.File.Exists(OriginalScene))
            EditorSceneManager.OpenScene(OriginalScene, OpenSceneMode.Single);

        VesperDialogs.Show("Vesper — рівні зібрано",
            summary + "\n\nBuild Settings оновлено. Відкрито Church_Level1.", "Добре");
    }

    // Збирає три акти без питань і вікон (для "Vesper → ★ Setup whole project").
    // Повертає короткий звіт або null, якщо немає шаблону.
    public static string BuildAllWithoutQuestions()
    {
        if (!EnsureTemplate()) return null;

        EnsurePrefabs();
        string s1 = BuildAct(GetAct(1));
        string s2 = BuildAct(GetAct(2));
        string s3 = BuildAct(GetAct(3));
        UpdateBuildSettings();
        return s1 + "\n" + s2 + "\n" + s3;
    }

    [MenuItem("Vesper/Build Levels/Act 1 — Church_Level1")]
    public static void BuildAct1() { BuildSingle(1, "Church_Level1"); }

    [MenuItem("Vesper/Build Levels/Act 2 — Level2")]
    public static void BuildAct2() { BuildSingle(2, "Level2"); }

    [MenuItem("Vesper/Build Levels/Act 3 — Level3")]
    public static void BuildAct3() { BuildSingle(3, "Level3"); }

    [MenuItem("Vesper/Build Levels/Update Build Settings")]
    public static void UpdateBuildSettingsMenu()
    {
        UpdateBuildSettings();
        VesperDialogs.Show("Vesper", "Build Settings оновлено.", "Добре");
    }

    private static void BuildSingle(int act, string sceneName)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!Confirm("сцену " + sceneName)) return;
        if (!EnsureTemplate()) return;

        EnsurePrefabs();
        string summary = BuildAct(GetAct(act));
        UpdateBuildSettings();
        VesperDialogs.Show("Vesper — рівень зібрано", summary, "Добре");
    }

    private static bool Confirm(string what)
    {
        return VesperDialogs.Show("Vesper — збірка рівнів",
            "Буде ПЕРЕЗІБРАНО " + what + ". Старий вміст цих сцен буде втрачено.\n\n" +
            "Оригінальна пісочниця зберігається як Church_Level1_Sandbox.unity.\n\nПродовжити?",
            "Так, зібрати", "Скасувати");
    }

    // ------------------------------------------------------------------
    // Крок A — шаблон
    // ------------------------------------------------------------------
    private static bool EnsureTemplate()
    {
        if (System.IO.File.Exists(TemplateScene)) return true;

        if (!System.IO.File.Exists(OriginalScene))
        {
            VesperDialogs.Show("Vesper — помилка",
                "Не знайдено ні Church_Level1.unity, ні Church_Level1_Sandbox.unity. Збірку скасовано.", "Добре");
            return false;
        }

        // Перший раз: зберігаємо чисту пісочницю як шаблон
        AssetDatabase.CopyAsset(OriginalScene, TemplateScene);
        AssetDatabase.Refresh();
        Debug.Log("Vesper: створено шаблон " + TemplateScene);
        return true;
    }

    // ------------------------------------------------------------------
    // Крок B — префаби ворога і схованки
    // ------------------------------------------------------------------
    private static void EnsurePrefabs()
    {
        bool hasEnemy = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath) != null;
        bool hasHiding = AssetDatabase.LoadAssetAtPath<GameObject>(HidingPrefabPath) != null;
        if (hasEnemy && hasHiding) return;

        EnsureFolder(PrefabsRoot);
        EnsureFolder(PrefabsFolder);

        Scene scene = EditorSceneManager.OpenScene(TemplateScene, OpenSceneMode.Single);

        if (!hasEnemy) CreateEnemyPrefab(scene);
        if (!hasHiding) CreateHidingPrefab(scene);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        string name = path.Substring(slash + 1);
        AssetDatabase.CreateFolder(parent, name);
    }

    private static T FindFirstInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }

    private static void CreateEnemyPrefab(Scene scene)
    {
        EnemyAi enemy = FindFirstInScene<EnemyAi>(scene);
        if (enemy == null)
        {
            Debug.LogError("Vesper: у шаблоні немає ворога (EnemyAi) — префаб ворога не створено.");
            return;
        }

        GameObject copy = Object.Instantiate(enemy.gameObject);
        copy.name = "Enemy_Cultist";

        // Чистимо посилання на сцену
        EnemyAi ai = copy.GetComponent<EnemyAi>();
        ai.waypoints = new Transform[0];
        ai.enemyID = "";
        ai.isCultLeader = false;
        ai.passive = false;
        ai.GameOverPanel = null;
        ai.playerController = null;
        ai.extraReactionAtFullFaith = 0.5f;
        ai.currentState = EnemyAi.AIState.Patrolling;

        if (copy.GetComponentInChildren<SpumEnemyVisuals>(true) == null)
            copy.AddComponent<SpumEnemyVisuals>();

        // Збільшуємо конус зору
        FieldOfView fov = copy.GetComponentInChildren<FieldOfView>(true);
        if (fov != null)
        {
            Transform t = fov.transform;
            t.localScale = new Vector3(t.localScale.x * VisionScale, t.localScale.y * VisionScale, t.localScale.z);
            Vector3 p = t.localPosition;
            t.localPosition = new Vector3(p.x * VisionScale, p.y * VisionScale, p.z);
        }

        PrefabUtility.SaveAsPrefabAsset(copy, EnemyPrefabPath);
        Object.DestroyImmediate(copy);
        Debug.Log("Vesper: створено префаб ворога " + EnemyPrefabPath);
    }

    private static void CreateHidingPrefab(Scene scene)
    {
        HidingSpot spot = FindFirstInScene<HidingSpot>(scene);
        GameObject copy;

        if (spot != null)
        {
            copy = Object.Instantiate(spot.gameObject);
            copy.name = "HidingSpot";
            SetLayerRecursively(copy, 0);

            foreach (Collider2D col in copy.GetComponents<Collider2D>())
                Object.DestroyImmediate(col);

            BoxCollider2D box = copy.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            Vector3 s = copy.transform.lossyScale;
            box.size = new Vector2(HidingSpotSize / SafeScale(s.x), HidingSpotSize / SafeScale(s.y));

            HidingSpot hs = copy.GetComponent<HidingSpot>();
            hs.hidePosition = null;
            hs.exitPosition = null;
            hs.promptUI = null;
        }
        else
        {
            // У шаблоні схованки немає — робимо просту
            copy = new GameObject("HidingSpot");
            SpriteRenderer sr = copy.AddComponent<SpriteRenderer>();
            sr.sprite = UiSprite();
            sr.color = new Color(0.3f, 0.22f, 0.15f, 1f);
            copy.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
            copy.AddComponent<HidingSpot>();
            BoxCollider2D box = copy.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
        }

        PrefabUtility.SaveAsPrefabAsset(copy, HidingPrefabPath);
        Object.DestroyImmediate(copy);
        Debug.Log("Vesper: створено префаб схованки " + HidingPrefabPath);
    }

    private static float SafeScale(float v)
    {
        return Mathf.Abs(v) < 0.0001f ? 1f : Mathf.Abs(v);
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    private static Sprite UiSprite()
    {
        return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
    }

    // ------------------------------------------------------------------
    // Крок C — збірка одного акту
    // ------------------------------------------------------------------
    private class BuildContext
    {
        public ActSpec spec;
        public string sceneName;
        public Tilemap floor;
        public Tilemap walls;
        public int W, H;
        public char[][] grid;
        public int levers, batteries, notes, thoughts, hidings, candles, windows, doors, exits, enemies;
        public List<LeverSwitch> leverList = new List<LeverSwitch>();
        public EnemyAi leader;
        public GameObject gameOverPanel;
        public PlayerController playerController;
        public Transform enemiesGroup, waypointsGroup, interactablesGroup, notesGroup, thoughtsGroup,
                         hidingGroup, lightsGroup, exitsGroup;
    }

    private static string BuildAct(ActSpec spec)
    {
        string sceneName = System.IO.Path.GetFileNameWithoutExtension(spec.scenePath);

        // 1. Копіюємо шаблон у цільову сцену.
        // Відкриту сцену перезаписувати не можна — спершу відкриваємо порожню
        if (spec.scenePath == TemplateScene)
        {
            Debug.LogError("Vesper: акт не може будуватися в самому шаблоні " + TemplateScene + ".");
            return "Акт " + spec.number + ": помилка — сцена акту збігається з шаблоном.";
        }
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        if (System.IO.File.Exists(spec.scenePath))
        {
            // Сцена вже є: замінюємо лише вміст файлу .unity, а .meta лишається.
            // Так у сцени зберігається GUID (посилання на неї не ламаються, у git менше змін).
            System.IO.File.Copy(TemplateScene, spec.scenePath, true);
            AssetDatabase.ImportAsset(spec.scenePath, ImportAssetOptions.ForceUpdate);
        }
        else
        {
            AssetDatabase.CopyAsset(TemplateScene, spec.scenePath);
            AssetDatabase.Refresh();
        }
        Scene scene = EditorSceneManager.OpenScene(spec.scenePath, OpenSceneMode.Single);

        BuildContext ctx = new BuildContext { spec = spec, sceneName = sceneName };

        // 2. Беремо посилання зі старого ворога перед видаленням
        EnemyAi sandboxEnemy = FindFirstInScene<EnemyAi>(scene);
        if (sandboxEnemy != null)
        {
            ctx.gameOverPanel = sandboxEnemy.GameOverPanel;
            ctx.playerController = sandboxEnemy.playerController;
        }
        else
        {
            GameObject playerObj = FindPlayer();
            if (playerObj != null) ctx.playerController = playerObj.GetComponent<PlayerController>();
        }

        // 3. Видаляємо вміст пісочниці
        ClearSandboxContent(scene);

        // 4. Тайлмапи
        if (!PrepareTilemaps(ctx))
        {
            string err = "Акт " + spec.number + ": не знайдено Tilemap-и в шаблоні — збірку пропущено.";
            Debug.LogError("Vesper: " + err);
            return err;
        }

        // 5. Розбір карти
        ParseMap(ctx);
        PaintTiles(ctx);

        // 6. Кореневий об'єкт і групи
        GameObject root = new GameObject(GeneratedRootName);
        Undo.RegisterCreatedObjectUndo(root, "Vesper: " + GeneratedRootName);
        ctx.enemiesGroup = MakeGroup(root.transform, "Enemies");
        ctx.waypointsGroup = MakeGroup(root.transform, "Waypoints");
        ctx.interactablesGroup = MakeGroup(root.transform, "Interactables");
        ctx.notesGroup = MakeGroup(root.transform, "Notes");
        ctx.thoughtsGroup = MakeGroup(root.transform, "Thoughts");
        ctx.hidingGroup = MakeGroup(root.transform, "HidingSpots");
        ctx.lightsGroup = MakeGroup(root.transform, "Lights");
        ctx.exitsGroup = MakeGroup(root.transform, "Exits");

        // 7. Гравець, камери, точка входу
        PlacePlayer(ctx, root.transform);

        // 8-9. Вороги
        BuildEnemies(ctx);

        // 10-14. Прості об'єкти
        BuildSimpleObjects(ctx);
        BuildDoors(ctx);
        BuildExits(ctx);
        BuildAltar(ctx, root.transform);

        // 15. Інтерфейс, світло, звук, режисер історії
        try { VesperUIBuilder.SetupLevelScene(); } catch (System.Exception e) { Debug.LogException(e); }
        try { VesperAtmosphereTools.SetupLighting(); } catch (System.Exception e) { Debug.LogException(e); }
        try { VesperAtmosphereTools.AddAudioManager(); } catch (System.Exception e) { Debug.LogException(e); }
        try { VesperStoryTools.AddStoryDirector(root.transform, spec.actTitle, spec.objective, spec.distortion); }
        catch (System.Exception e) { Debug.LogException(e); }
        try { VesperContentTools.ApplyToOpenScene(); } catch (System.Exception e) { Debug.LogException(e); }

        // 16. Зберігаємо
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string summary = "Акт " + spec.number + " зібрано: ворогів " + ctx.enemies + ", важелів " + ctx.levers +
                         ", записок " + ctx.notes + ", думок " + ctx.thoughts + ", схованок " + ctx.hidings +
                         ", батарейок " + ctx.batteries + ", дверей " + ctx.doors + ", виходів " + ctx.exits +
                         ", свічок " + ctx.candles + ", вікон " + ctx.windows + ".";
        Debug.Log("Vesper: " + summary);
        return summary;
    }

    private static Transform MakeGroup(Transform parent, string name)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        return g.transform;
    }

    private static GameObject FindPlayer()
    {
        try { return GameObject.FindGameObjectWithTag("Player"); }
        catch (UnityException) { return null; }
    }

    // --- Крок 3: очищення ---
    private static void ClearSandboxContent(Scene scene)
    {
        DestroyAllWith<EnemyAi>(scene);
        DestroyAllWith<HidingSpot>(scene);
        DestroyAllWith<SpumEnemyVisuals>(scene);

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == null) continue;
            if (root.name.StartsWith("Waypoints") || root.name == GeneratedRootName)
                Object.DestroyImmediate(root);
        }
    }

    private static void DestroyAllWith<T>(Scene scene) where T : Component
    {
        List<T> found = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            found.AddRange(root.GetComponentsInChildren<T>(true));

        foreach (T c in found)
        {
            if (c == null) continue;
            GameObject go = c.gameObject;
            if (go != null) Object.DestroyImmediate(go);
        }
    }

    // --- Крок 4: тайлмапи ---
    private static bool PrepareTilemaps(BuildContext ctx)
    {
        Tilemap[] maps = Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Tilemap walls = null;
        Tilemap floor = null;

        foreach (Tilemap m in maps)
        {
            if (m.GetComponent<TilemapCollider2D>() != null) { walls = m; break; }
        }
        if (walls == null)
        {
            foreach (Tilemap m in maps)
                if (m.name.Contains("Wall")) { walls = m; break; }
        }
        foreach (Tilemap m in maps)
        {
            if (m != walls && m.name.Contains("Floor")) { floor = m; break; }
        }
        if (floor == null)
        {
            foreach (Tilemap m in maps)
                if (m != walls) { floor = m; break; }
        }
        if (walls == null || floor == null) return false;

        ctx.walls = walls;
        ctx.floor = floor;

        // Беремо тайли за GUID, інакше — найчастіший тайл у тайлмапі
        floorTile = LoadTile(FloorTileGuid) ?? MostFrequentTile(floor);
        wallTile = LoadTile(WallTileGuid) ?? MostFrequentTile(walls);
        if (floorTile == null) Debug.LogWarning("Vesper: не знайдено тайл підлоги.");
        if (wallTile == null) Debug.LogWarning("Vesper: не знайдено тайл стіни.");

        floor.ClearAllTiles();
        walls.ClearAllTiles();
        return true;
    }

    private static TileBase floorTile;
    private static TileBase wallTile;

    private static TileBase LoadTile(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path)) return null;
        return AssetDatabase.LoadAssetAtPath<TileBase>(path);
    }

    private static TileBase MostFrequentTile(Tilemap map)
    {
        Dictionary<TileBase, int> counts = new Dictionary<TileBase, int>();
        BoundsInt b = map.cellBounds;
        for (int x = b.xMin; x < b.xMax; x++)
        {
            for (int y = b.yMin; y < b.yMax; y++)
            {
                TileBase t = map.GetTile(new Vector3Int(x, y, 0));
                if (t == null) continue;
                int n;
                counts.TryGetValue(t, out n);
                counts[t] = n + 1;
            }
        }
        TileBase best = null;
        int bestCount = 0;
        foreach (KeyValuePair<TileBase, int> kv in counts)
        {
            if (kv.Value > bestCount) { best = kv.Key; bestCount = kv.Value; }
        }
        return best;
    }

    // --- Крок 5: карта ---
    private static void ParseMap(BuildContext ctx)
    {
        // Довкола карти додаємо рамку з порожніх клітинок, щоб біля крайніх
        // клітинок підлоги теж з'явилися стіни (інакше можна вийти за межі рівня)
        string[] rows = ctx.spec.map;
        int width = 0;
        foreach (string r in rows) width = Mathf.Max(width, r.Length);

        ctx.W = width + 2;
        ctx.H = rows.Length + 2;
        ctx.grid = new char[ctx.H][];
        for (int y = 0; y < ctx.H; y++)
        {
            string line = (y == 0 || y == ctx.H - 1) ? "" : " " + rows[y - 1];
            ctx.grid[y] = line.PadRight(ctx.W, ' ').ToCharArray();
        }
    }

    private static Vector3Int CellOf(BuildContext ctx, int col, int row)
    {
        return new Vector3Int(col - ctx.W / 2, ctx.H / 2 - row, 0);
    }

    private static Vector3 WorldOf(BuildContext ctx, int col, int row)
    {
        return ctx.floor.GetCellCenterWorld(CellOf(ctx, col, row));
    }

    private static bool IsWalkable(BuildContext ctx, int col, int row)
    {
        if (col < 0 || row < 0 || col >= ctx.W || row >= ctx.H) return false;
        char c = ctx.grid[row][col];
        return c != '#' && c != ' ';
    }

    private static void PaintTiles(BuildContext ctx)
    {
        for (int row = 0; row < ctx.H; row++)
        {
            for (int col = 0; col < ctx.W; col++)
            {
                char c = ctx.grid[row][col];
                Vector3Int cell = CellOf(ctx, col, row);

                if (c == '#')
                {
                    ctx.walls.SetTile(cell, wallTile);
                }
                else if (c == ' ')
                {
                    // Порожнє місце біля підлоги — стіна
                    bool near = false;
                    for (int dy = -1; dy <= 1 && !near; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if ((dx != 0 || dy != 0) && IsWalkable(ctx, col + dx, row + dy)) { near = true; break; }
                    if (near) ctx.walls.SetTile(cell, wallTile);
                }
                else
                {
                    ctx.floor.SetTile(cell, floorTile);
                }
            }
        }
        ctx.floor.CompressBounds();
        ctx.walls.CompressBounds();
    }

    // Усі клітинки із символом у порядку читання
    private static List<Vector2Int> FindChars(BuildContext ctx, char ch)
    {
        List<Vector2Int> list = new List<Vector2Int>();
        for (int row = 0; row < ctx.H; row++)
            for (int col = 0; col < ctx.W; col++)
                if (ctx.grid[row][col] == ch) list.Add(new Vector2Int(col, row));
        return list;
    }

    // --- Крок 7: гравець і камери ---
    private static void PlacePlayer(BuildContext ctx, Transform root)
    {
        List<Vector2Int> starts = FindChars(ctx, 'P');
        if (starts.Count == 0)
        {
            Debug.LogWarning("Vesper: на карті немає старту гравця 'P'.");
            return;
        }
        Vector3 p = WorldOf(ctx, starts[0].x, starts[0].y);

        GameObject player = FindPlayer();
        if (player != null)
        {
            player.transform.position = new Vector3(p.x, p.y, player.transform.position.z);
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = new Vector2(p.x, p.y);
        }
        else
        {
            Debug.LogWarning("Vesper: у сцені немає об'єкта з тегом Player.");
        }

        GameObject entry = new GameObject("EntryPoint");
        entry.transform.SetParent(root, false);
        entry.transform.position = p;

        RoomInitializer init = Object.FindFirstObjectByType<RoomInitializer>(FindObjectsInactive.Include);
        if (init == null)
        {
            GameObject go = new GameObject("RoomInitializer");
            init = go.AddComponent<RoomInitializer>();
        }
        init.entrySpawnPoint = entry.transform;
        init.autoSaveOnStart = true;
        EditorUtility.SetDirty(init);

        // Камера і Cinemachine (без посилання на збірку Cinemachine)
        Camera cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
        if (cam != null) MoveXY(cam.transform, p);

        foreach (GameObject sceneRoot in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Component c in sceneRoot.GetComponentsInChildren<Component>(true))
            {
                if (c != null && c.GetType().Name == "CinemachineCamera") MoveXY(c.transform, p);
            }
        }
    }

    private static void MoveXY(Transform t, Vector3 p)
    {
        t.position = new Vector3(p.x, p.y, t.position.z);
    }

    // --- Кроки 8-9: вороги ---
    private static void BuildEnemies(BuildContext ctx)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        if (prefab == null)
        {
            Debug.LogError("Vesper: немає префаба ворога " + EnemyPrefabPath);
            return;
        }

        for (int d = 1; d <= 9; d++)
        {
            char digit = (char)('0' + d);
            char letter = (char)('a' + d - 1);
            List<Vector2Int> starts = FindChars(ctx, digit);
            if (starts.Count == 0) continue;

            Vector3 start = WorldOf(ctx, starts[0].x, starts[0].y);
            List<Vector3> route = new List<Vector3> { start };
            foreach (Vector2Int c in FindChars(ctx, letter))
                route.Add(WorldOf(ctx, c.x, c.y));

            if (route.Count >= 3) route = SortIntoLoop(route);

            GameObject go = SpawnEnemy(prefab, ctx, "Cultist_" + digit, start);
            EnemyAi ai = go.GetComponent<EnemyAi>();

            Transform[] points = new Transform[0];
            if (route.Count > 1)
            {
                GameObject wpGroup = new GameObject("Cultist_" + digit);
                wpGroup.transform.SetParent(ctx.waypointsGroup, false);
                points = new Transform[route.Count];
                for (int i = 0; i < route.Count; i++)
                {
                    GameObject pt = new GameObject("Point_" + i);
                    pt.transform.SetParent(wpGroup.transform, false);
                    pt.transform.position = route[i];
                    points[i] = pt.transform;
                }
            }

            float wait = DefaultWaitTime;
            if (ctx.spec.waitTimes != null && ctx.spec.waitTimes.ContainsKey(digit)) wait = ctx.spec.waitTimes[digit];

            ai.waypoints = points;
            ai.enemyID = ctx.sceneName + "_cultist_" + digit;
            ai.waypointWaitTime = wait;
            ai.extraReactionAtFullFaith = 0.5f;
            ai.GameOverPanel = ctx.gameOverPanel;
            ai.playerController = ctx.playerController;
            ai.startFacing = route.Count > 1
                ? ((Vector2)(route[1] - route[0])).normalized
                : Vector2.down;
            EditorUtility.SetDirty(ai);
            ctx.enemies++;
        }

        // Глава культу
        List<Vector2Int> leaders = FindChars(ctx, 'C');
        if (leaders.Count > 0)
        {
            Vector3 pos = WorldOf(ctx, leaders[0].x, leaders[0].y);
            GameObject go = SpawnEnemy(prefab, ctx, "CultLeader", pos);
            go.transform.localScale = go.transform.localScale * 1.15f;

            EnemyAi ai = go.GetComponent<EnemyAi>();
            ai.isCultLeader = true;
            ai.passive = true;
            ai.enemyID = ctx.sceneName + "_leader";
            ai.waypoints = new Transform[0];
            ai.startFacing = Vector2.down;
            ai.waypointWaitTime = 0f;
            ai.GameOverPanel = ctx.gameOverPanel;
            ai.playerController = ctx.playerController;
            ai.extraReactionAtFullFaith = 0.5f;
            EditorUtility.SetDirty(ai);

            foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Color c = sr.color;
                sr.color = new Color(c.r, c.g * 0.85f, c.b * 0.85f, c.a);
            }
            ctx.leader = ai;
            ctx.enemies++;
        }
    }

    private static GameObject SpawnEnemy(GameObject prefab, BuildContext ctx, string name, Vector3 pos)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(go, "Vesper: " + name);
        go.transform.SetParent(ctx.enemiesGroup, true);
        go.transform.position = new Vector3(pos.x, pos.y, go.transform.position.z);
        go.name = name;
        return go;
    }

    // Сортуємо точки за кутом навколо центру — з кутів виходить замкнений маршрут
    private static List<Vector3> SortIntoLoop(List<Vector3> pts)
    {
        Vector3 start = pts[0];
        Vector3 centroid = Vector3.zero;
        foreach (Vector3 v in pts) centroid += v;
        centroid /= pts.Count;

        List<Vector3> sorted = new List<Vector3>(pts);
        sorted.Sort((a, b) =>
        {
            float aa = Mathf.Atan2(a.y - centroid.y, a.x - centroid.x);
            float ab = Mathf.Atan2(b.y - centroid.y, b.x - centroid.x);
            return aa.CompareTo(ab);
        });

        int startIndex = 0;
        for (int i = 0; i < sorted.Count; i++)
            if (sorted[i] == start) { startIndex = i; break; }

        List<Vector3> result = new List<Vector3>();
        for (int i = 0; i < sorted.Count; i++)
            result.Add(sorted[(startIndex + i) % sorted.Count]);
        return result;
    }

    // --- Крок 10: прості об'єкти ---
    // Корінь у клітинці з тригером і дочірній "Visual" зі спрайтом
    private static GameObject MakeSimple(string name, Transform parent, Vector3 pos, Vector2 triggerSize,
                                         bool withVisual, Color color, Vector2 visualScale, Sprite sprite = null)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Vesper: " + name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = triggerSize;

        if (withVisual) MakeVisual(go.transform, color, visualScale, sprite);
        return go;
    }

    // Спрайт об'єкта. Є згенерований спрайт (Assets/Art/Generated/Sprites) — ставимо його
    // у справжньому розмірі; немає — кольоровий прямокутник, як раніше
    private static SpriteRenderer MakeVisual(Transform parent, Color color, Vector2 scale, Sprite sprite = null)
    {
        GameObject visual = new GameObject("Visual");
        visual.transform.SetParent(parent, false);
        SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
        if (sprite != null)
        {
            sr.sprite = sprite;
            sr.color = Color.white;
        }
        else
        {
            visual.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            sr.sprite = UiSprite();
            sr.color = color;
        }
        sr.sortingOrder = VisualSortingOrder;
        return sr;
    }

    private static Sprite NoteSprite(string id)
    {
        string file = "note";
        if (!string.IsNullOrEmpty(id))
        {
            if (id.StartsWith("wanted") || id == "flyer" || id == "newspaper") file = "poster";
            else if (id.StartsWith("journal") || id == "diary" || id == "rite") file = "journal";
        }
        return VesperContentTools.LoadSprite(file);
    }

    private static void BuildSimpleObjects(BuildContext ctx)
    {
        GameObject hidingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HidingPrefabPath);

        int leverN = 0, batteryN = 0, noteN = 0, thoughtN = 0, hideN = 0, candleN = 0, windowN = 0;

        for (int row = 0; row < ctx.H; row++)
        {
            for (int col = 0; col < ctx.W; col++)
            {
                char c = ctx.grid[row][col];
                Vector3 pos = WorldOf(ctx, col, row);

                switch (c)
                {
                    case 'L':
                    {
                        leverN++;
                        GameObject go = MakeSimple("Lever_" + leverN, ctx.interactablesGroup, pos,
                            new Vector2(1.6f, 1.6f), true, new Color(0.8f, 0.6f, 0.2f, 1f), new Vector2(0.4f, 0.7f),
                            VesperContentTools.LoadSprite("lever_off"));
                        LeverSwitch lever = go.AddComponent<LeverSwitch>();
                        lever.spriteRenderer = go.GetComponentInChildren<SpriteRenderer>();
                        lever.offSprite = VesperContentTools.LoadSprite("lever_off");
                        lever.onSprite = VesperContentTools.LoadSprite("lever_on");
                        lever.promptText = "Потягнути важіль";
                        lever.saveGameOnUse = true;
                        lever.saveID = ctx.sceneName + "/lever_" + leverN;
                        EditorUtility.SetDirty(lever);
                        ctx.leverList.Add(lever);
                        ctx.levers++;
                        break;
                    }
                    case 'K':
                    {
                        GameObject go = MakeSimple("Key_hall", ctx.interactablesGroup, pos,
                            new Vector2(1.4f, 1.4f), true, new Color(1f, 0.85f, 0.2f, 1f), new Vector2(0.35f, 0.2f),
                            VesperContentTools.LoadSprite("key"));
                        KeyPickup key = go.AddComponent<KeyPickup>();
                        key.keyID = "hall_key";
                        key.pickupMessage = "Знайдено: ключ від сходів униз";
                        key.saveGameOnUse = true;
                        key.promptText = "Підібрати ключ";
                        key.saveID = ctx.sceneName + "/key";
                        EditorUtility.SetDirty(key);
                        break;
                    }
                    case 'B':
                    {
                        batteryN++;
                        GameObject go = MakeSimple("Battery_" + batteryN, ctx.interactablesGroup, pos,
                            new Vector2(1.4f, 1.4f), true, new Color(0.4f, 0.9f, 0.5f, 1f), new Vector2(0.25f, 0.35f),
                            VesperContentTools.LoadSprite("battery"));
                        BatteryPickup bat = go.AddComponent<BatteryPickup>();
                        bat.chargeAmount = 50f;
                        bat.promptText = "Підібрати батарейку";
                        bat.saveID = ctx.sceneName + "/battery_" + batteryN;
                        EditorUtility.SetDirty(bat);
                        ctx.batteries++;
                        break;
                    }
                    case 'N':
                    {
                        string id = noteN < ctx.spec.noteIds.Length ? ctx.spec.noteIds[noteN] : "";
                        noteN++;
                        GameObject go = MakeSimple("Note_" + (string.IsNullOrEmpty(id) ? noteN.ToString() : id),
                            ctx.notesGroup, pos, new Vector2(1.4f, 1.4f), true,
                            new Color(0.95f, 0.95f, 0.85f, 1f), new Vector2(0.35f, 0.45f), NoteSprite(id));
                        NotePickup note = go.AddComponent<NotePickup>();
                        StoryNote data;
                        if (!string.IsNullOrEmpty(id) && StoryTexts.TryGetNote(id, out data))
                        {
                            note.noteTitle = data.title;
                            note.noteText = data.text;
                        }
                        else
                        {
                            Debug.LogWarning("Vesper: для записки №" + noteN + " не знайдено текст (id: '" + id + "').");
                            note.noteTitle = "Записка";
                            note.noteText = "...";
                        }
                        note.promptText = "Прочитати";
                        note.saveID = ctx.sceneName + "/note_" + (string.IsNullOrEmpty(id) ? noteN.ToString() : id);
                        EditorUtility.SetDirty(note);
                        ctx.notes++;
                        break;
                    }
                    case 'T':
                    {
                        string id = thoughtN < ctx.spec.thoughtIds.Length ? ctx.spec.thoughtIds[thoughtN] : "";
                        thoughtN++;
                        string label = string.IsNullOrEmpty(id) ? thoughtN.ToString() : id;
                        GameObject go = new GameObject("Thought_" + label);
                        Undo.RegisterCreatedObjectUndo(go, "Vesper: Thought_" + label);
                        go.transform.SetParent(ctx.thoughtsGroup, false);
                        go.transform.position = pos;
                        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
                        box.isTrigger = true;
                        box.size = new Vector2(ThoughtZoneSize, ThoughtZoneSize);

                        ThoughtTrigger th = go.AddComponent<ThoughtTrigger>();
                        StoryThought data;
                        if (!string.IsNullOrEmpty(id) && StoryTexts.TryGetThought(id, out data))
                        {
                            th.speakerName = data.speaker;
                            th.neutralText = data.lines.neutral;
                            th.cultText = data.lines.cult;
                            th.madnessText = data.lines.madness;
                        }
                        else
                        {
                            Debug.LogWarning("Vesper: для думки №" + thoughtN + " не знайдено текст (id: '" + id + "').");
                        }
                        th.onlyOnce = true;
                        th.saveID = ctx.sceneName + "/thought_" + label;
                        EditorUtility.SetDirty(th);
                        ctx.thoughts++;
                        break;
                    }
                    case 'H':
                    {
                        hideN++;
                        if (hidingPrefab == null) break;
                        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(hidingPrefab);
                        Undo.RegisterCreatedObjectUndo(go, "Vesper: HidingSpot");
                        go.transform.SetParent(ctx.hidingGroup, true);
                        go.transform.position = new Vector3(pos.x, pos.y, go.transform.position.z);
                        go.name = "HidingSpot_" + hideN;
                        ctx.hidings++;
                        break;
                    }
                    case '*':
                    {
                        candleN++;
                        var candleLight = VesperAtmosphereTools.CreatePointLight(ctx.lightsGroup, "Candle_" + candleN, pos,
                            CandleColor, CandleRadius, CandleIntensity, true);
                        Sprite candleSprite = VesperContentTools.LoadSprite("candle");
                        if (candleSprite != null && candleLight != null)
                            MakeVisual(candleLight.transform, Color.white, Vector2.one, candleSprite);
                        ctx.candles++;
                        break;
                    }
                    case '^':
                    {
                        windowN++;
                        VesperAtmosphereTools.CreatePointLight(ctx.lightsGroup, "WindowLight_" + windowN, pos,
                            WindowColor, WindowRadius, WindowIntensity, false);
                        ctx.windows++;
                        break;
                    }
                }
            }
        }
    }

    // Горизонтальні серії однакових символів: (початкова колонка, рядок, довжина)
    private static List<Vector3Int> FindRuns(BuildContext ctx, char ch)
    {
        List<Vector3Int> runs = new List<Vector3Int>();
        for (int row = 0; row < ctx.H; row++)
        {
            int col = 0;
            while (col < ctx.W)
            {
                if (ctx.grid[row][col] != ch) { col++; continue; }
                int start = col;
                while (col < ctx.W && ctx.grid[row][col] == ch) col++;
                runs.Add(new Vector3Int(start, row, col - start));
            }
        }
        return runs;
    }

    private static Vector3 RunCenter(BuildContext ctx, Vector3Int run)
    {
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < run.z; i++) sum += WorldOf(ctx, run.x + i, run.y);
        return sum / run.z;
    }

    // --- Крок 11: двері ---
    private static void BuildDoors(BuildContext ctx)
    {
        int obstacles = LayerMask.NameToLayer("Obstacles");
        if (obstacles < 0)
        {
            Debug.LogWarning("Vesper: шар 'Obstacles' не знайдено — використовую Default.");
            obstacles = 0;
        }

        int doorN = 0;
        foreach (Vector3Int run in FindRuns(ctx, 'D'))
        {
            doorN++;
            GameObject door = new GameObject("Door");
            Undo.RegisterCreatedObjectUndo(door, "Vesper: Door");
            door.layer = 0;
            door.transform.SetParent(ctx.interactablesGroup, false);
            door.transform.position = RunCenter(ctx, run);

            BoxCollider2D trigger = door.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(run.z + 2f, 3f);

            GameObject blocker = new GameObject("Blocker");
            blocker.layer = obstacles;
            blocker.transform.SetParent(door.transform, false);
            BoxCollider2D solid = blocker.AddComponent<BoxCollider2D>();
            solid.isTrigger = false;
            SpriteRenderer sr = blocker.AddComponent<SpriteRenderer>();
            sr.sortingOrder = VisualSortingOrder;

            Sprite doorSprite = VesperContentTools.LoadSprite("door");
            if (doorSprite != null)
            {
                // Згенерована текстура дверей повторюється на всю ширину проходу
                solid.size = new Vector2(run.z, 1f);
                sr.sprite = doorSprite;
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(run.z, 1f);
            }
            else
            {
                blocker.transform.localScale = new Vector3(run.z, 1f, 1f);
                solid.size = new Vector2(1f, 1f);
                sr.sprite = UiSprite();
                sr.color = new Color(0.45f, 0.3f, 0.2f, 1f);
            }

            LockedDoor ld = door.AddComponent<LockedDoor>();
            ld.blockingCollider = solid;
            ld.spriteRenderer = sr;
            ld.openSprite = null;
            ld.saveID = doorN == 1 ? ctx.sceneName + "/door" : ctx.sceneName + "/door_" + doorN;
            ld.promptText = "Відчинити двері";

            switch (ctx.spec.doorRule)
            {
                case DoorRule.Switches:
                    ld.requiredSwitches = ctx.leverList.ToArray();
                    ld.requiredKeyID = "";
                    ld.openAutomatically = true;
                    break;
                case DoorRule.Key:
                    ld.requiredKeyID = "hall_key";
                    ld.requiredSwitches = new LeverSwitch[0];
                    break;
                default:
                    ld.requiredKeyID = "";
                    ld.requiredSwitches = new LeverSwitch[0];
                    break;
            }
            EditorUtility.SetDirty(ld);
            ctx.doors++;
        }
    }

    // --- Крок 12: виходи ---
    private static void BuildExits(BuildContext ctx)
    {
        foreach (Vector3Int run in FindRuns(ctx, 'X'))
        {
            GameObject go = new GameObject("Exit");
            Undo.RegisterCreatedObjectUndo(go, "Vesper: Exit");
            go.transform.SetParent(ctx.exitsGroup, false);
            go.transform.position = RunCenter(ctx, run);

            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(run.z, 1f);

            RoomTransitionTrigger rt = go.AddComponent<RoomTransitionTrigger>();
            rt.nextSceneName = ctx.spec.nextScene;
            rt.saveOnEnter = true;
            rt.requireInteract = false;
            EditorUtility.SetDirty(rt);
            ctx.exits++;
        }
    }

    // --- Крок 13: вівтар ---
    private static void BuildAltar(BuildContext ctx, Transform root)
    {
        List<Vector2Int> altars = FindChars(ctx, 'A');
        if (altars.Count == 0) return;

        int obstacles = LayerMask.NameToLayer("Obstacles");
        if (obstacles < 0) obstacles = 0;

        Vector3 pos = WorldOf(ctx, altars[0].x, altars[0].y);
        GameObject go = new GameObject("Altar");
        Undo.RegisterCreatedObjectUndo(go, "Vesper: Altar");
        go.transform.SetParent(ctx.interactablesGroup, false);
        go.transform.position = pos;

        BoxCollider2D trigger = go.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(4f, 3f);

        EndingTrigger et = go.AddComponent<EndingTrigger>();
        et.endingSceneName = "Final";
        et.cultLeader = ctx.leader;
        et.triggerOnEnter = true;
        et.requireInteract = true;
        et.promptText = "Покласти свій тягар на вівтар";
        EditorUtility.SetDirty(et);

        MakeVisual(go.transform, new Color(0.55f, 0.08f, 0.08f, 1f), new Vector2(2f, 0.8f),
                   VesperContentTools.LoadSprite("altar"));

        // Камінь вівтаря, щоб гравець не проходив крізь нього
        GameObject stone = new GameObject("AltarStone");
        stone.layer = obstacles;
        stone.transform.SetParent(go.transform, false);
        BoxCollider2D solid = stone.AddComponent<BoxCollider2D>();
        solid.isTrigger = false;
        solid.size = new Vector2(2.8f, 1f);
        solid.offset = new Vector2(0f, -0.2f);
    }

    // ------------------------------------------------------------------
    // Крок D — Build Settings
    // ------------------------------------------------------------------
    private static void UpdateBuildSettings()
    {
        string[] order = { MainMenuScene, OriginalScene, Level2Scene, Level3Scene, FinalScene };
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        foreach (string path in order)
        {
            if (System.IO.File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));
        }
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("Vesper: Build Settings оновлено, сцен: " + list.Count);
    }
}
