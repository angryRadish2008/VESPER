using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Будує три акти гри з готових карт (Tools/ContentGen/gen_levels.py → Assets/Art/Generated/Levels).
// Для кожного акту є три файли:
//   actN_back.png  — підлога і стіни (під персонажами)
//   actN_front.png — верх стін (над персонажами, щоб стіна закривала ноги)
//   actN.json      — колізії стін, предмети, світло і клітинки з ігровими об'єктами
// Шаблон — оригінальна пісочниця (Church_Level1_Sandbox.unity): з неї копіюються Гравець, камери, UI тощо.
// Меню: Vesper → Build Levels.
//
// Ігрові символи в полі "logic" файлу actN.json (одна літера = одна клітинка 16×16 пікселів):
//   '#' стіна                    '.' підлога
//   'P' старт гравця             '1'-'9' культисти                           'a'-'i' їхні точки патруля
//   'C' глава культу             'L' важіль                                  'D' зачинені двері
//   'K' ключ                     'N' записка                                 'T' зона думки
//   'H' схованка                 'B' батарейка                               'X' вихід у наступну сцену
//   'A' вівтар (кінцівка)
// Щоб змінити карту: правте Tools/ContentGen/levels_vesper.py, запустіть
//   python3 Tools/ContentGen/gen_levels.py
// і знову Vesper → Build Levels.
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

    // Матеріал, з яким спрайт гравця освітлюється 2D-світлом (у темряві гравця не видно без ліхтаря)
    private const string SpriteLitMaterialPath =
        "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Lit-Default.mat";

    // ------------------------------------------------------------------
    // Налаштування, які легко міняти
    // ------------------------------------------------------------------
    // У скільки разів збільшити конус зору ворога
    private const float VisionScale = 2f;
    // Скільки секунд ворог стоїть на точці патруля, якщо не вказано інакше
    private const float DefaultWaitTime = 1f;
    // Розмір зони думки (у клітинках)
    private const float ThoughtZoneSize = 3f;
    // Розмір зони, з якої можна взаємодіяти з важелем, ключем, запискою
    private const float PickupZoneSize = 2f;
    // Розмір зони схованки
    private const float HidingSpotSize = 1.6f;
    // Найтемніше загальне світло рівня (менше — у кутках зовсім нічого не видно навіть з ліхтарем)
    private const float MinimumAmbient = 0.06f;
    // Слабке світло навколо гравця, щоб він бачив себе в темряві
    private static readonly Color PlayerAuraColor = new Color(0.85f, 0.8f, 0.75f, 1f);
    private const float PlayerAuraRadius = 1.8f;
    private const float PlayerAuraIntensity = 0.35f;
    private const string PlayerAuraName = "PlayerAura";
    // Світло над відчиненими дверима — щоб було видно, куди йти далі
    private static readonly Color DoorLightColor = new Color(1f, 0.78f, 0.5f, 1f);
    private const float DoorLightRadius = 4.5f;
    private const float DoorLightIntensity = 1.1f;

    // Порядок відображення (більше — ближче до камери)
    private const int BackSortingOrder = -100;      // підлога і стіни
    private const int WallPropSortingOrder = -90;   // вікна, банери, хрести на стінах
    private const int FloorPropSortingOrder = -80;  // плями, кола, книжки на підлозі
    private const int VisionConeSortingOrder = -70; // конус зору ворога лежить на підлозі
    private const int VisualSortingOrder = 5;       // важелі, записки, ключі — завжди видно
    private const int OverheadSortingOrder = 60;    // колони "над головою": Каїн проходить під ними
    private const int FrontSortingOrder = 100;      // верх стін над усім

    private const string GeneratedRootName = "Generated_Level";

    // ------------------------------------------------------------------
    // Дані актів
    // ------------------------------------------------------------------
    private enum DoorRule { None, Switches, Key }

    private class ActSpec
    {
        public int number;
        public string scenePath;
        public string layout;          // назва файлів карти: act1 → act1.json, act1_back.png, act1_front.png
        public string nextScene;
        public string actTitle;
        public string objective;
        public float distortion;
        public DoorRule doorRule;
        public string doorLockedMessage;
        public string doorOpenedMessage;
        public Dictionary<char, float> waitTimes;
    }

    private static ActSpec GetAct(int number)
    {
        switch (number)
        {
            case 1:
                return new ActSpec
                {
                    number = 1, scenePath = OriginalScene, layout = "act1", nextScene = "Level2",
                    actTitle = "Акт I. Склеп під церквою",
                    objective = "Ґрати на сходах опущено. Знайди три механізми — їх стережуть культисти.",
                    distortion = 0.4f, doorRule = DoorRule.Switches,
                    doorLockedMessage = "Ґрати опущено. Десь у склепі мають бути механізми...",
                    doorOpenedMessage = "Десь нагорі брязнули ґрати. Вихід на сходах відкрито!",
                    waitTimes = new Dictionary<char, float> { { '1', 1f }, { '2', 1f }, { '3', 2.5f }, { '4', 2f } }
                };
            case 2:
                return new ActSpec
                {
                    number = 2, scenePath = Level2Scene, layout = "act2", nextScene = "Level3",
                    actTitle = "Акт II. Головний коридор",
                    objective = "Знайди ключ від великої зали. Його стережуть.",
                    distortion = 0.7f, doorRule = DoorRule.Key,
                    doorLockedMessage = "Двері до великої зали зачинено. Потрібен ключ.",
                    doorOpenedMessage = "Двері до великої зали відчинено.",
                    waitTimes = new Dictionary<char, float>
                        { { '1', 0f }, { '2', 1.5f }, { '3', 2f }, { '4', 2.5f }, { '5', 1.5f }, { '6', 1f } }
                };
            default:
                return new ActSpec
                {
                    number = 3, scenePath = Level3Scene, layout = "act3", nextScene = "",
                    actTitle = "Акт III. Велика зала",
                    objective = "Підійди до вівтаря. Там на тебе чекають.",
                    distortion = 1f, doorRule = DoorRule.None,
                    waitTimes = new Dictionary<char, float> { { '1', 0f }, { '2', 0f }, { '3', 2f }, { '4', 2f } }
                };
        }
    }

    // ------------------------------------------------------------------
    // Дані з actN.json (назви полів — як у файлі)
    // ------------------------------------------------------------------
    [System.Serializable]
    private class LevelData
    {
        public string name;
        public int width;
        public int height;
        public float[] ambient;        // колір r, g, b і яскравість загального світла
        public string hidingSprite;
        public FacingData[] facings;
        public IdCell[] notes;
        public IdCell[] thoughts;
        public string[] logic;
        public RectData[] colliders;
        public PropData[] props;
        public LightData[] lights;
    }

    [System.Serializable] private class FacingData { public string enemy; public float x; public float y; }
    [System.Serializable] private class IdCell { public int x; public int y; public string id; }
    [System.Serializable] private class RectData { public int x; public int y; public int w; public int h; }

    [System.Serializable]
    private class PropData
    {
        public string sprite;
        public string folder;          // Props або Sprites
        public float x;                // низ спрайта по центру, у клітинках від лівого верхнього кута
        public float y;
        public bool flip;
        public string layer;           // wall, floor або object
        public float width;
        public float height;
        public float solidWidth;       // 0 — крізь предмет можна пройти
        public float solidHeight;
    }

    [System.Serializable]
    private class LightData
    {
        public float x;
        public float y;
        public float radius;
        public float intensity;
        public float[] color;
        public bool flicker;
        public string kind;            // room, prop або window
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
        EnableYSorting();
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
        EnableYSorting();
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
    // Крок B — префаб ворога
    // ------------------------------------------------------------------
    private static void EnsurePrefabs()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath) != null) return;

        EnsureFolder(PrefabsRoot);
        EnsureFolder(PrefabsFolder);

        Scene scene = EditorSceneManager.OpenScene(TemplateScene, OpenSceneMode.Single);
        CreateEnemyPrefab(scene);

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

    private static Sprite UiSprite()
    {
        return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
    }

    private static int ObstaclesLayer()
    {
        int layer = LayerMask.NameToLayer("Obstacles");
        if (layer < 0)
        {
            Debug.LogWarning("Vesper: шар 'Obstacles' не знайдено — використовую Default.");
            layer = 0;
        }
        return layer;
    }

    // ------------------------------------------------------------------
    // Крок C — збірка одного акту
    // ------------------------------------------------------------------
    private class BuildContext
    {
        public ActSpec spec;
        public string sceneName;
        public LevelData data;
        public int W, H;
        public char[][] grid;
        public int playerSortingOrder = 1;
        public int levers, batteries, notes, thoughts, hidings, lights, props, doors, exits, enemies;
        public List<LeverSwitch> leverList = new List<LeverSwitch>();
        public List<SpriteRenderer> doorRenderers = new List<SpriteRenderer>();
        public bool hasAltarProp;
        public EnemyAi leader;
        public GameObject gameOverPanel;
        public PlayerController playerController;
        public Transform environmentGroup, propsGroup, enemiesGroup, waypointsGroup, interactablesGroup,
                         notesGroup, thoughtsGroup, hidingGroup, lightsGroup, exitsGroup;
    }

    private static string BuildAct(ActSpec spec)
    {
        string sceneName = System.IO.Path.GetFileNameWithoutExtension(spec.scenePath);

        // 0. Карта рівня
        LevelData data = LoadLevelData(spec.layout);
        if (data == null)
        {
            string err = "Акт " + spec.number + ": не знайдено карту " + VesperContentTools.LevelsFolder + "/" +
                         spec.layout + ".json — збірку пропущено.";
            Debug.LogError("Vesper: " + err);
            return err;
        }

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

        BuildContext ctx = new BuildContext { spec = spec, sceneName = sceneName, data = data };
        ParseLogic(ctx);

        // 2. Беремо посилання зі старого ворога перед видаленням
        EnemyAi sandboxEnemy = FindFirstInScene<EnemyAi>(scene);
        if (sandboxEnemy != null)
        {
            ctx.gameOverPanel = sandboxEnemy.GameOverPanel;
            ctx.playerController = sandboxEnemy.playerController;
        }
        GameObject playerObj = FindPlayer();
        if (ctx.playerController == null && playerObj != null)
            ctx.playerController = playerObj.GetComponent<PlayerController>();
        if (playerObj != null)
        {
            SpriteRenderer psr = playerObj.GetComponent<SpriteRenderer>();
            if (psr != null) ctx.playerSortingOrder = psr.sortingOrder;
        }

        // 3. Видаляємо вміст пісочниці (старі тайлмапи, ворог, схованка)
        ClearSandboxContent(scene);

        // 4. Кореневий об'єкт і групи
        GameObject root = new GameObject(GeneratedRootName);
        Undo.RegisterCreatedObjectUndo(root, "Vesper: " + GeneratedRootName);
        ctx.environmentGroup = MakeGroup(root.transform, "Environment");
        ctx.propsGroup = MakeGroup(root.transform, "Props");
        ctx.enemiesGroup = MakeGroup(root.transform, "Enemies");
        ctx.waypointsGroup = MakeGroup(root.transform, "Waypoints");
        ctx.interactablesGroup = MakeGroup(root.transform, "Interactables");
        ctx.notesGroup = MakeGroup(root.transform, "Notes");
        ctx.thoughtsGroup = MakeGroup(root.transform, "Thoughts");
        ctx.hidingGroup = MakeGroup(root.transform, "HidingSpots");
        ctx.lightsGroup = MakeGroup(root.transform, "Lights");
        ctx.exitsGroup = MakeGroup(root.transform, "Exits");

        // 5. Підлога, стіни, колізії, предмети
        BuildEnvironment(ctx);
        BuildProps(ctx);

        // 6. Гравець, камери, точка входу
        PlacePlayer(ctx, root.transform);

        // 7. Вороги
        BuildEnemies(ctx);

        // 8. Ігрові об'єкти
        BuildSimpleObjects(ctx);
        BuildDoors(ctx);
        BuildExits(ctx);
        BuildAltar(ctx);

        // 9. Інтерфейс, світло, звук, режисер історії
        try { VesperUIBuilder.SetupLevelScene(); } catch (System.Exception e) { Debug.LogException(e); }
        try { VesperAtmosphereTools.SetupLighting(); } catch (System.Exception e) { Debug.LogException(e); }
        try { BuildLights(ctx); } catch (System.Exception e) { Debug.LogException(e); }
        try { SetupPlayerVisual(); } catch (System.Exception e) { Debug.LogException(e); }
        try { SetupCameraBackground(); } catch (System.Exception e) { Debug.LogException(e); }
        try { VesperAtmosphereTools.AddAudioManager(); } catch (System.Exception e) { Debug.LogException(e); }
        try { VesperStoryTools.AddStoryDirector(root.transform, spec.actTitle, spec.objective, spec.distortion); }
        catch (System.Exception e) { Debug.LogException(e); }
        try { VesperContentTools.ApplyToOpenScene(); } catch (System.Exception e) { Debug.LogException(e); }

        // 10. Зберігаємо
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        string summary = "Акт " + spec.number + " зібрано: ворогів " + ctx.enemies + ", важелів " + ctx.levers +
                         ", записок " + ctx.notes + ", думок " + ctx.thoughts + ", схованок " + ctx.hidings +
                         ", батарейок " + ctx.batteries + ", дверей " + ctx.doors + ", виходів " + ctx.exits +
                         ", предметів " + ctx.props + ", світильників " + ctx.lights + ".";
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

    // --- Крок 0: карта ---
    private static LevelData LoadLevelData(string layout)
    {
        string path = VesperContentTools.LevelsFolder + "/" + layout + ".json";
        if (!System.IO.File.Exists(path)) return null;
        LevelData data = JsonUtility.FromJson<LevelData>(System.IO.File.ReadAllText(path));
        if (data == null || data.logic == null || data.logic.Length == 0) return null;
        return data;
    }

    private static void ParseLogic(BuildContext ctx)
    {
        ctx.H = ctx.data.logic.Length;
        ctx.W = ctx.data.width;
        ctx.grid = new char[ctx.H][];
        for (int y = 0; y < ctx.H; y++)
            ctx.grid[y] = ctx.data.logic[y].PadRight(ctx.W, '#').ToCharArray();
    }

    // Центр клітинки у світі. Карта стоїть центром у (0, 0), 1 клітинка = 1 одиниця Unity
    private static Vector3 WorldOf(BuildContext ctx, int col, int row)
    {
        return new Vector3(col + 0.5f - ctx.W / 2f, ctx.H / 2f - row - 0.5f, 0f);
    }

    // Точка у світі для координат у клітинках (x вправо, y вниз від лівого верхнього кута)
    private static Vector3 WorldPoint(BuildContext ctx, float x, float y)
    {
        return new Vector3(x - ctx.W / 2f, ctx.H / 2f - y, 0f);
    }

    // --- Крок 3: очищення ---
    private static void ClearSandboxContent(Scene scene)
    {
        DestroyAllWith<EnemyAi>(scene);
        DestroyAllWith<HidingSpot>(scene);
        DestroyAllWith<SpumEnemyVisuals>(scene);

        // Старі тайлмапи пісочниці: прибираємо разом з їхнім Grid
        List<GameObject> grids = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (UnityEngine.Tilemaps.Tilemap map in root.GetComponentsInChildren<UnityEngine.Tilemaps.Tilemap>(true))
            {
                Grid grid = map.GetComponentInParent<Grid>();
                GameObject target = grid != null ? grid.gameObject : map.gameObject;
                if (!grids.Contains(target)) grids.Add(target);
            }
        foreach (GameObject g in grids)
            if (g != null) Object.DestroyImmediate(g);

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

    // --- Крок 5: підлога, стіни, колізії ---
    private static void BuildEnvironment(BuildContext ctx)
    {
        string folder = VesperContentTools.LevelsFolder + "/";
        Sprite back = AssetDatabase.LoadAssetAtPath<Sprite>(folder + ctx.spec.layout + "_back.png");
        Sprite front = AssetDatabase.LoadAssetAtPath<Sprite>(folder + ctx.spec.layout + "_front.png");
        if (back == null || front == null)
            Debug.LogError("Vesper: не знайдено картинки рівня " + folder + ctx.spec.layout +
                           "_back/_front.png (Vesper → Content → Reimport generated files).");

        MakeImage("Floor_and_Walls", back, BackSortingOrder, ctx.environmentGroup);
        MakeImage("Wall_Tops", front, FrontSortingOrder, ctx.environmentGroup);

        // Колізії стін: прямокутники з файлу карти, усі на одному об'єкті
        GameObject walls = new GameObject("Wall_Colliders");
        walls.layer = ObstaclesLayer();
        walls.transform.SetParent(ctx.environmentGroup, false);
        if (ctx.data.colliders != null)
        {
            foreach (RectData r in ctx.data.colliders)
            {
                BoxCollider2D box = walls.AddComponent<BoxCollider2D>();
                box.size = new Vector2(r.w, r.h);
                box.offset = (Vector2)WorldPoint(ctx, r.x + r.w / 2f, r.y + r.h / 2f);
            }
        }
    }

    private static void MakeImage(string name, Sprite sprite, int order, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = Vector3.zero;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
    }

    // --- Крок 5: предмети (лавки, колони, ящики, свічки...) ---
    private static void BuildProps(BuildContext ctx)
    {
        if (ctx.data.props == null) return;
        int obstacles = ObstaclesLayer();

        foreach (PropData p in ctx.data.props)
        {
            Sprite sprite = p.folder == "Sprites" ? VesperContentTools.LoadSprite(p.sprite)
                                                  : VesperContentTools.LoadProp(p.sprite);
            if (sprite == null)
            {
                Debug.LogWarning("Vesper: не знайдено спрайт предмета '" + p.sprite + "'.");
                continue;
            }

            SpriteRenderer sr = PlaceSprite(ctx, ctx.propsGroup, p.sprite, sprite, p.x, p.y, p.flip);
            switch (p.layer)
            {
                case "wall": sr.sortingOrder = WallPropSortingOrder; break;
                case "floor": sr.sortingOrder = FloorPropSortingOrder; break;
                case "overhead":
                    // Над персонажами, без колізії; коли Каїн під ним — стає напівпрозорим
                    sr.sortingOrder = OverheadSortingOrder;
                    sr.gameObject.AddComponent<OverheadFade>();
                    break;
                default:
                    // Стоїть на підлозі: гравець заходить за предмет, коли він вище (північніше)
                    sr.sortingOrder = ctx.playerSortingOrder;
                    sr.spriteSortPoint = SpriteSortPoint.Pivot;
                    break;
            }

            if (p.solidWidth > 0f && p.solidHeight > 0f)
            {
                // Колізія біля низу предмета (там, де він стоїть на підлозі)
                GameObject solid = new GameObject("Solid");
                solid.layer = obstacles;
                solid.transform.SetParent(sr.transform, false);
                solid.transform.position = WorldPoint(ctx, p.x, p.y - p.solidHeight / 2f);
                BoxCollider2D box = solid.AddComponent<BoxCollider2D>();
                box.size = new Vector2(p.solidWidth, p.solidHeight);
            }

            if (p.sprite.EndsWith("_closed")) ctx.doorRenderers.Add(sr);
            if (p.sprite == "altar_big") ctx.hasAltarProp = true;
            ctx.props++;
        }
    }

    // Ставить спрайт так, щоб його низ по центру був у точці (x, y) карти — з будь-якою точкою опори спрайта
    private static SpriteRenderer PlaceSprite(BuildContext ctx, Transform parent, string name, Sprite sprite,
                                              float x, float y, bool flip)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Vesper: " + name);
        go.transform.SetParent(parent, false);

        float ppu = sprite.pixelsPerUnit;
        float dx = (sprite.pivot.x - sprite.rect.width / 2f) / ppu;
        float dy = sprite.pivot.y / ppu;
        Vector3 bottom = WorldPoint(ctx, x, y);
        go.transform.position = bottom + new Vector3(flip ? -dx : dx, dy, 0f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipX = flip;
        return sr;
    }

    // --- Крок 9: світло з карти (кімнати, свічки, жаровні, вікна) ---
    private static void BuildLights(BuildContext ctx)
    {
        // Загальне світло рівня — дуже темне: світло лише в центрах кімнат і біля вогню
        Light2D global = VesperAtmosphereTools.FindGlobalLight();
        float[] a = ctx.data.ambient;
        if (global != null && a != null && a.Length >= 4)
        {
            Undo.RecordObject(global, "Vesper: ambient");
            global.color = new Color(a[0], a[1], a[2], 1f);
            global.intensity = Mathf.Max(MinimumAmbient, a[3]);
            EditorUtility.SetDirty(global);
        }

        if (ctx.data.lights == null) return;
        int n = 0;
        foreach (LightData l in ctx.data.lights)
        {
            n++;
            Color color = l.color != null && l.color.Length >= 3 ? new Color(l.color[0], l.color[1], l.color[2], 1f)
                                                                 : Color.white;
            string name = (string.IsNullOrEmpty(l.kind) ? "light" : l.kind) + "_" + n;
            VesperAtmosphereTools.CreatePointLight(ctx.lightsGroup, name, WorldPoint(ctx, l.x, l.y),
                                                   color, l.radius, l.intensity, l.flicker);
            ctx.lights++;
        }
    }

    // Гравець освітлюється 2D-світлом (у темних кутках його видно лише з ліхтарем) + слабке світло навколо
    private static void SetupPlayerVisual()
    {
        GameObject player = FindPlayer();
        if (player == null) return;

        SpriteRenderer sr = player.GetComponent<SpriteRenderer>();
        Material lit = AssetDatabase.LoadAssetAtPath<Material>(SpriteLitMaterialPath);
        if (sr != null && lit != null)
        {
            Undo.RecordObject(sr, "Vesper: player material");
            sr.sharedMaterial = lit;
            EditorUtility.SetDirty(sr);
        }

        if (player.transform.Find(PlayerAuraName) == null)
        {
            VesperAtmosphereTools.CreatePointLight(player.transform, PlayerAuraName, player.transform.position,
                                                   PlayerAuraColor, PlayerAuraRadius, PlayerAuraIntensity, false);
        }
    }

    // Поза картою — чорнота, а не синій фон Unity
    private static void SetupCameraBackground()
    {
        Camera cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
        if (cam == null) return;
        Undo.RecordObject(cam, "Vesper: camera background");
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        EditorUtility.SetDirty(cam);
    }

    // Предмети, що стоять на підлозі, сортуються за висотою (Y): нижчий об'єкт малюється попереду.
    // Це налаштування 2D Renderer (Transparency Sort Mode = Custom Axis, вісь 0, 1, 0).
    private static void EnableYSorting()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Renderer2DData"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Object asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null) continue;
            SerializedObject so = new SerializedObject(asset);
            SerializedProperty mode = so.FindProperty("m_TransparencySortMode");
            SerializedProperty axis = so.FindProperty("m_TransparencySortAxis");
            if (mode == null || axis == null) continue;
            mode.intValue = (int)TransparencySortMode.CustomAxis;
            axis.vector3Value = new Vector3(0f, 1f, 0f);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }
        AssetDatabase.SaveAssets();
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

    // --- Крок 6: гравець і камери ---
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

    // --- Крок 7: вороги ---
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

            // Напрямок погляду з карти (для тих, хто стоїть на місці). У карті y — вниз, у світі — вгору
            if (ctx.data.facings != null)
            {
                foreach (FacingData f in ctx.data.facings)
                {
                    if (f.enemy == digit.ToString() && (f.x != 0f || f.y != 0f))
                        ai.startFacing = new Vector2(f.x, -f.y).normalized;
                }
            }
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

        ApplyEnemySorting(go, ctx.playerSortingOrder);
        return go;
    }

    // Ворог сортується разом з гравцем і предметами (за висотою), а конус зору лежить на підлозі.
    // Частини SPUM-персонажа (тіло, руки, зброя) мають власний порядок усередині Sorting Group —
    // його не чіпаємо, міняємо лише порядок самої групи.
    private static void ApplyEnemySorting(GameObject go, int order)
    {
        SortingGroup[] groups = go.GetComponentsInChildren<SortingGroup>(true);
        foreach (SortingGroup g in groups) g.sortingOrder = order;

        foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.GetComponent<FieldOfView>() != null) sr.sortingOrder = VisionConeSortingOrder;
            else if (groups.Length == 0 || sr.gameObject == go) sr.sortingOrder = order;
        }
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

    // --- Крок 8: прості об'єкти ---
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
    // у справжньому розмірі; немає — кольоровий прямокутник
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

    // Записи культистів — журнал, оголошення й листівки — плакат, вирізки з газет — аркуш
    private static Sprite NoteSprite(string id)
    {
        string file = "note";
        if (!string.IsNullOrEmpty(id))
        {
            if (id.StartsWith("wanted") || id == "flyer") file = "poster";
            else if (id.StartsWith("journal") || id == "rite" || id == "cult_rules") file = "journal";
        }
        return VesperContentTools.LoadSprite(file);
    }

    private static string IdAt(IdCell[] list, int col, int row)
    {
        if (list == null) return "";
        foreach (IdCell c in list)
            if (c.x == col && c.y == row) return c.id;
        return "";
    }

    private static void BuildSimpleObjects(BuildContext ctx)
    {
        int leverN = 0, batteryN = 0, noteN = 0, thoughtN = 0, hideN = 0;
        Sprite hidingSprite = VesperContentTools.LoadProp(ctx.data.hidingSprite);
        Vector2 pickupZone = new Vector2(PickupZoneSize, PickupZoneSize);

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
                            pickupZone, true, new Color(0.8f, 0.6f, 0.2f, 1f), new Vector2(0.4f, 0.7f),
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
                            pickupZone, true, new Color(1f, 0.85f, 0.2f, 1f), new Vector2(0.35f, 0.2f),
                            VesperContentTools.LoadSprite("key"));
                        KeyPickup key = go.AddComponent<KeyPickup>();
                        key.keyID = "hall_key";
                        key.displayName = "Ключ від великої зали";
                        key.pickupMessage = "Знайдено: ключ від великої зали";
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
                            pickupZone, true, new Color(0.4f, 0.9f, 0.5f, 1f), new Vector2(0.25f, 0.35f),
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
                        string id = IdAt(ctx.data.notes, col, row);
                        noteN++;
                        string label = string.IsNullOrEmpty(id) ? noteN.ToString() : id;
                        GameObject go = MakeSimple("Note_" + label, ctx.notesGroup, pos, pickupZone, true,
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
                            Debug.LogWarning("Vesper: для записки в клітинці (" + col + ", " + row +
                                             ") не знайдено текст (id: '" + id + "').");
                            note.noteTitle = "Записка";
                            note.noteText = "...";
                        }
                        note.noteID = id;
                        note.promptText = "Прочитати";
                        note.saveID = ctx.sceneName + "/note_" + label;
                        EditorUtility.SetDirty(note);
                        ctx.notes++;
                        break;
                    }
                    case 'T':
                    {
                        string id = IdAt(ctx.data.thoughts, col, row);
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
                            Debug.LogWarning("Vesper: для думки в клітинці (" + col + ", " + row +
                                             ") не знайдено текст (id: '" + id + "').");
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
                        BuildHidingSpot(ctx, hidingSprite, col, row, hideN);
                        ctx.hidings++;
                        break;
                    }
                }
            }
        }
    }

    // Схованка: предмет (відчинена труна, ящики, зламана лавка), крізь який можна пройти, і зона E
    private static void BuildHidingSpot(BuildContext ctx, Sprite sprite, int col, int row, int number)
    {
        Vector3 pos = WorldOf(ctx, col, row);
        GameObject go = new GameObject("HidingSpot_" + number);
        Undo.RegisterCreatedObjectUndo(go, "Vesper: HidingSpot");
        go.transform.SetParent(ctx.hidingGroup, false);
        go.transform.position = pos;

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(HidingSpotSize, HidingSpotSize);
        go.AddComponent<HidingSpot>();

        if (sprite != null)
        {
            // Низ предмета — на нижньому краї клітинки
            SpriteRenderer sr = PlaceSprite(ctx, go.transform, "Visual", sprite, col + 0.5f, row + 1f, false);
            sr.sortingOrder = ctx.playerSortingOrder;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
        }
        else
        {
            MakeVisual(go.transform, new Color(0.3f, 0.22f, 0.15f, 1f), new Vector2(1.2f, 1.2f));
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

    // --- Крок 8: двері ---
    private static void BuildDoors(BuildContext ctx)
    {
        int obstacles = ObstaclesLayer();

        int doorN = 0;
        foreach (Vector3Int run in FindRuns(ctx, 'D'))
        {
            doorN++;
            Vector3 center = RunCenter(ctx, run);
            GameObject door = new GameObject("Door");
            Undo.RegisterCreatedObjectUndo(door, "Vesper: Door");
            door.layer = 0;
            door.transform.SetParent(ctx.interactablesGroup, false);
            door.transform.position = center;

            BoxCollider2D trigger = door.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(run.z + 2f, 3f);

            GameObject blocker = new GameObject("Blocker");
            blocker.layer = obstacles;
            blocker.transform.SetParent(door.transform, false);
            BoxCollider2D solid = blocker.AddComponent<BoxCollider2D>();
            solid.isTrigger = false;
            solid.size = new Vector2(run.z, 1f);

            // Вигляд дверей — найближчий предмет "*_closed" з карти (ґрати або дерев'яні двері).
            // Після відкриття він НЕ зникає, а міняється на "*_open": прохід видно.
            SpriteRenderer sr = NearestRenderer(ctx.doorRenderers, center);
            Sprite openSprite = null;
            if (sr != null)
            {
                ctx.doorRenderers.Remove(sr);
                openSprite = VesperContentTools.LoadProp(sr.sprite.name.Replace("_closed", "_open"));
            }
            else
            {
                // У карті немає дверей-предмета — проста дерев'яна смуга на весь прохід
                sr = blocker.AddComponent<SpriteRenderer>();
                sr.sortingOrder = VisualSortingOrder;
                Sprite doorSprite = VesperContentTools.LoadSprite("door");
                if (doorSprite != null)
                {
                    sr.sprite = doorSprite;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(run.z, 1f);
                }
                else
                {
                    sr.sprite = UiSprite();
                    sr.color = new Color(0.45f, 0.3f, 0.2f, 1f);
                    sr.drawMode = SpriteDrawMode.Sliced;
                    sr.size = new Vector2(run.z, 1f);
                }
            }

            // Світло в прорізі, яке вмикається, коли двері відчинено
            Light2D doorLight = VesperAtmosphereTools.CreatePointLight(door.transform, "OpenDoorLight",
                center + new Vector3(0f, 1.5f, 0f), DoorLightColor, DoorLightRadius, DoorLightIntensity, true);

            LockedDoor ld = door.AddComponent<LockedDoor>();
            ld.blockingCollider = solid;
            ld.spriteRenderer = sr;
            ld.openSprite = openSprite;
            ld.showWhenOpen = doorLight != null ? new[] { doorLight.gameObject } : new GameObject[0];
            if (doorLight != null) doorLight.gameObject.SetActive(false);
            ld.saveID = doorN == 1 ? ctx.sceneName + "/door" : ctx.sceneName + "/door_" + doorN;
            ld.promptText = "Відчинити двері";
            if (!string.IsNullOrEmpty(ctx.spec.doorOpenedMessage)) ld.openedMessage = ctx.spec.doorOpenedMessage;

            switch (ctx.spec.doorRule)
            {
                case DoorRule.Switches:
                    ld.requiredSwitches = ctx.leverList.ToArray();
                    ld.requiredKeyID = "";
                    ld.openAutomatically = true;
                    if (!string.IsNullOrEmpty(ctx.spec.doorLockedMessage)) ld.needSwitchesMessage = ctx.spec.doorLockedMessage;
                    break;
                case DoorRule.Key:
                    ld.requiredKeyID = "hall_key";
                    ld.requiredSwitches = new LeverSwitch[0];
                    if (!string.IsNullOrEmpty(ctx.spec.doorLockedMessage)) ld.needKeyMessage = ctx.spec.doorLockedMessage;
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

    private static SpriteRenderer NearestRenderer(List<SpriteRenderer> list, Vector3 point)
    {
        SpriteRenderer best = null;
        float bestDist = 4f;   // не далі 4 клітинок від проходу
        foreach (SpriteRenderer sr in list)
        {
            if (sr == null || sr.sprite == null) continue;
            float d = Vector2.Distance(sr.bounds.center, point);
            if (d < bestDist) { best = sr; bestDist = d; }
        }
        return best;
    }

    // --- Крок 8: виходи ---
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

    // --- Крок 8: вівтар ---
    private static void BuildAltar(BuildContext ctx)
    {
        List<Vector2Int> altars = FindChars(ctx, 'A');
        if (altars.Count == 0) return;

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

        // Великий вівтар уже стоїть на карті як предмет (зі своєю колізією)
        if (ctx.hasAltarProp) return;

        MakeVisual(go.transform, new Color(0.55f, 0.08f, 0.08f, 1f), new Vector2(2f, 0.8f),
                   VesperContentTools.LoadSprite("altar"));

        // Камінь вівтаря, щоб гравець не проходив крізь нього
        GameObject stone = new GameObject("AltarStone");
        stone.layer = ObstaclesLayer();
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
