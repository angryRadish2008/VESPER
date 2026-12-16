using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// ======================================================================
// Налаштування імпорту для згенерованого контенту (Tools/ContentGen).
// Спрацьовує саме, коли Unity імпортує файли з цих папок:
//   Assets/Art/Generated/Sprites        — піксельні спрайти (16 пікселів = 1 клітинка)
//   Assets/Art/Generated/Illustrations  — ілюстрації для меню й заставок
//   Assets/Art/Generated/Props          — предмети рівнів (точка опори — низ по центру)
//   Assets/Art/Generated/Levels         — підлога і стіни рівнів (actN_back / actN_front)
//   Assets/Audio/Generated              — музика (Music/music_*), фон (Ambient/amb_*), звуки (SFX)
// Свої файли кладіть в інші папки — їх цей скрипт не чіпає.
// ======================================================================
public class VesperContentImporter : AssetPostprocessor
{
    // Змініть число, якщо поміняли налаштування нижче, — Unity переімпортує файли
    public override uint GetVersion() { return 3; }

    private void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        bool prop = path.StartsWith(VesperContentTools.PropsFolder + "/");
        bool level = path.StartsWith(VesperContentTools.LevelsFolder + "/");
        bool sprite = prop || level || path.StartsWith(VesperContentTools.SpritesFolder + "/");
        bool illustration = path.StartsWith(VesperContentTools.IllustrationsFolder + "/");
        if (!sprite && !illustration) return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = sprite ? 16f : 100f;
        importer.filterMode = FilterMode.Point;              // піксель-арт без розмиття
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        if (level) importer.maxTextureSize = 4096;           // карти рівнів великі — без зменшення

        TextureImporterSettings settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;   // потрібно для режиму Tiled (двері)
        // Предмет стоїть на підлозі: точка опори внизу, тоді гравець правильно заходить за нього
        settings.spriteAlignment = (int)(prop ? SpriteAlignment.BottomCenter : SpriteAlignment.Center);
        importer.SetTextureSettings(settings);
    }

    private void OnPreprocessAudio()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.StartsWith(VesperContentTools.AudioFolder + "/")) return;

        string file = Path.GetFileName(path);
        bool music = file.StartsWith("music_");
        bool ambient = file.StartsWith("amb_");

        AudioImporter importer = (AudioImporter)assetImporter;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;

        if (music)
        {
            // Довгі треки читаються з диска частинами — не займають пам'ять
            settings.loadType = AudioClipLoadType.Streaming;
            settings.quality = 0.5f;
            importer.loadInBackground = true;
        }
        else if (ambient)
        {
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.quality = 0.5f;
            importer.loadInBackground = true;
        }
        else
        {
            // Короткі звуки: розпаковуються одразу, щоб грали без затримки
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.quality = 0.7f;
            importer.forceToMono = true;
            importer.loadInBackground = false;
        }
        importer.defaultSampleSettings = settings;
    }
}

// ======================================================================
// Меню Vesper → Content і Vesper → ★ Setup whole project
// Ставить згенеровані звуки й картинки в сцени. Те, що вже вибрано вручну
// (поле не порожнє), НЕ замінюється — свої файли можна ставити спокійно.
// ======================================================================
public static class VesperContentTools
{
    public const string SpritesFolder = "Assets/Art/Generated/Sprites";
    public const string IllustrationsFolder = "Assets/Art/Generated/Illustrations";
    public const string PropsFolder = "Assets/Art/Generated/Props";
    public const string LevelsFolder = "Assets/Art/Generated/Levels";
    public const string AudioFolder = "Assets/Audio/Generated";

    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string FinalScenePath = "Assets/Scenes/Final.unity";
    private const string Act1ScenePath = "Assets/Scenes/Church_Level1.unity";

    // Затемнення ілюстрації в меню, щоб кнопки добре читалися (1 = без затемнення)
    private const float MenuBackgroundBrightness = 1f;

    // Музика і фоновий звук для кожної сцени: назва сцени → (музика, фон)
    private static readonly Dictionary<string, string[]> SceneAudio = new Dictionary<string, string[]>
    {
        { "MainMenu",      new[] { "music_menu",   "amb_wind" } },
        { "Church_Level1", new[] { "music_act1",   "amb_rain" } },
        { "Level2",        new[] { "music_act2",   "amb_choir" } },
        { "Level3",        new[] { "music_act3",   "amb_dungeon" } },
        { "Final",         new[] { "music_ending", "amb_rain" } },
    };

    // ==================================================================
    // Завантаження файлів за назвою (без розширення)
    // ==================================================================
    public static Sprite LoadSprite(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpritesFolder + "/" + name + ".png");
    }

    public static Sprite LoadProp(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        return AssetDatabase.LoadAssetAtPath<Sprite>(PropsFolder + "/" + name + ".png");
    }

    public static Sprite LoadIllustration(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        return AssetDatabase.LoadAssetAtPath<Sprite>(IllustrationsFolder + "/" + name + ".png");
    }

    // Кадри анімації: name_0.png, name_1.png, ... Немає кадрів — порожній масив
    public static Sprite[] LoadIllustrationFrames(string name)
    {
        List<Sprite> frames = new List<Sprite>();
        if (string.IsNullOrEmpty(name)) return frames.ToArray();
        for (int i = 0; i < 64; i++)
        {
            Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(IllustrationsFolder + "/" + name + "_" + i + ".png");
            if (frame == null) break;
            frames.Add(frame);
        }
        return frames.ToArray();
    }

    // Звуки лежать у підпапках Music, Ambient, SFX (або просто в Generated)
    private static readonly string[] AudioSubfolders = { "Music", "Ambient", "SFX", "" };

    public static AudioClip LoadClip(string name)
    {
        foreach (string sub in AudioSubfolders)
        {
            string folder = sub.Length > 0 ? AudioFolder + "/" + sub : AudioFolder;
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "/" + name + ".ogg");
            if (clip != null) return clip;
        }
        return null;
    }

    // Кілька кліпів; ті, яких немає, пропускаються
    public static AudioClip[] LoadClips(params string[] names)
    {
        List<AudioClip> clips = new List<AudioClip>();
        foreach (string n in names)
        {
            AudioClip clip = LoadClip(n);
            if (clip != null) clips.Add(clip);
        }
        return clips.ToArray();
    }

    private static AudioClip[] LoadNumbered(string prefix)
    {
        List<AudioClip> clips = new List<AudioClip>();
        for (int i = 1; i <= 16; i++)
        {
            AudioClip clip = LoadClip(prefix + i);
            if (clip == null) break;
            clips.Add(clip);
        }
        return clips.ToArray();
    }

    // ==================================================================
    // Меню
    // ==================================================================
    [MenuItem("Vesper/Content/Apply generated sounds and pictures to current scene")]
    public static void ApplyToCurrentSceneMenu()
    {
        int changed = ApplyToOpenScene();
        changed += ApplyToAudioPrefab();
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        VesperDialogs.Show("Vesper Content",
            changed > 0 ? "Заповнено полів: " + changed + ". Збережіть сцену (Ctrl+S)."
                        : "Нічого не змінено: усі поля вже заповнені (або файлів немає в " + AudioFolder + ").",
            "OK");
    }

    [MenuItem("Vesper/Content/Reimport generated files")]
    public static void ReimportGenerated()
    {
        foreach (string folder in new[] { SpritesFolder, PropsFolder, LevelsFolder, IllustrationsFolder, AudioFolder })
        {
            if (AssetDatabase.IsValidFolder(folder))
                AssetDatabase.ImportAsset(folder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }
        AssetDatabase.Refresh();
        Debug.Log("Vesper Content: згенеровані файли переімпортовано.");
    }

    // ==================================================================
    // Звуки й картинки у відкритій сцені. Повертає, скільки полів заповнено.
    // ==================================================================
    public static int ApplyToOpenScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        int changed = 0;

        // Музика і фон сцени
        string[] audio;
        if (SceneAudio.TryGetValue(scene.name, out audio))
        {
            foreach (SceneMusic sm in FindAll<SceneMusic>(scene))
            {
                Undo.RecordObject(sm, "Vesper: music");
                if (sm.music == null && (sm.music = LoadClip(audio[0])) != null) changed++;
                if (sm.ambient == null && (sm.ambient = LoadClip(audio[1])) != null)
                {
                    changed++;
                    // Хор молитви має ледь чутися
                    if (audio[1] == "amb_choir") sm.ambientVolume = 0.35f;
                }
                EditorUtility.SetDirty(sm);
            }
        }

        // Кроки гравця
        foreach (Footsteps steps in FindAll<Footsteps>(scene))
        {
            Undo.RecordObject(steps, "Vesper: footsteps");
            if (IsEmpty(steps.walkClips))
            {
                steps.walkClips = LoadNumbered("step_walk_");
                if (!IsEmpty(steps.walkClips)) changed++;
            }
            if (IsEmpty(steps.crouchClips))
            {
                steps.crouchClips = LoadNumbered("step_crouch_");
                if (!IsEmpty(steps.crouchClips)) changed++;
            }
            EditorUtility.SetDirty(steps);
        }

        // Звуки предметів
        foreach (LeverSwitch lever in FindAll<LeverSwitch>(scene))
            changed += SetClip(lever, ref lever.useSound, "lever");
        foreach (LockedDoor door in FindAll<LockedDoor>(scene))
            changed += SetClip(door, ref door.openSound, "door_open");
        foreach (KeyPickup key in FindAll<KeyPickup>(scene))
            changed += SetClip(key, ref key.pickupSound, "key_pickup");
        foreach (NotePickup note in FindAll<NotePickup>(scene))
            changed += SetClip(note, ref note.readSound, "paper");
        foreach (BatteryPickup battery in FindAll<BatteryPickup>(scene))
            changed += SetClip(battery, ref battery.pickupSound, "battery");
        foreach (PlayerFlashlight light in FindAll<PlayerFlashlight>(scene))
            changed += SetClip(light, ref light.toggleSound, "flashlight_click");

        // Фон головного меню
        changed += ApplyMenuBackground(scene);

        if (changed > 0) EditorSceneManager.MarkSceneDirty(scene);
        return changed;
    }

    // Звуки в префабі AudioManager (помітили / тривога / удари / смерть)
    public static int ApplyToAudioPrefab()
    {
        GameObject prefab = VesperAtmosphereTools.EnsureAudioPrefab();
        if (prefab == null) return 0;
        string path = AssetDatabase.GetAssetPath(prefab);

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        int changed = 0;
        try
        {
            AudioManager manager = root.GetComponent<AudioManager>();
            if (manager == null) return 0;

            Dictionary<GameSound, string> files = new Dictionary<GameSound, string>
            {
                { GameSound.Spotted, "spotted" },
                { GameSound.Alarm, "alarm" },
                { GameSound.PlayerPunch, "punch" },
                { GameSound.EnemyAttack, "enemy_attack" },
                { GameSound.EnemyDeath, "enemy_death" },
                { GameSound.PlayerDeath, "player_death" },
            };

            List<AudioManager.SoundEntry> entries = new List<AudioManager.SoundEntry>(
                manager.sounds ?? new AudioManager.SoundEntry[0]);

            foreach (KeyValuePair<GameSound, string> pair in files)
            {
                int index = entries.FindIndex(e => e.sound == pair.Key);
                if (index < 0)
                {
                    entries.Add(new AudioManager.SoundEntry { sound = pair.Key, clips = new AudioClip[0], volume = 1f });
                    index = entries.Count - 1;
                }

                AudioManager.SoundEntry entry = entries[index];
                if (!IsEmpty(entry.clips)) continue;

                AudioClip clip = LoadClip(pair.Value);
                if (clip == null) continue;
                entry.clips = new[] { clip };
                if (entry.volume <= 0f) entry.volume = 1f;
                entries[index] = entry;
                changed++;
            }

            if (changed > 0)
            {
                manager.sounds = entries.ToArray();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return changed;
    }

    private static int ApplyMenuBackground(Scene scene)
    {
        List<MainMenuController> menus = FindAll<MainMenuController>(scene);
        if (menus.Count == 0 || menus[0].mainButtonsPanel == null) return 0;

        Canvas canvas = menus[0].mainButtonsPanel.GetComponentInParent<Canvas>();
        if (canvas == null) return 0;
        canvas = canvas.rootCanvas;

        // Об'єкт Background створює Vesper → UI → 2. Setup main menu scene
        Transform bg = canvas.transform.Find("Background");
        Image image = bg != null ? bg.GetComponent<Image>() : null;
        if (image == null || image.sprite != null) return 0;

        Sprite art = LoadIllustration("menu_background");
        if (art == null) return 0;

        Undo.RecordObject(image, "Vesper: menu background");
        image.sprite = art;
        image.color = new Color(MenuBackgroundBrightness, MenuBackgroundBrightness, MenuBackgroundBrightness, 1f);
        image.preserveAspect = false;
        EditorUtility.SetDirty(image);
        return 1;
    }

    private static int SetClip(Object owner, ref AudioClip field, string file)
    {
        if (field != null) return 0;
        AudioClip clip = LoadClip(file);
        if (clip == null) return 0;
        Undo.RecordObject(owner, "Vesper: sound");
        field = clip;
        EditorUtility.SetDirty(owner);
        return 1;
    }

    private static bool IsEmpty(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return true;
        foreach (AudioClip c in clips) if (c != null) return false;
        return true;
    }

    private static List<T> FindAll<T>(Scene scene) where T : Component
    {
        List<T> result = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects())
            result.AddRange(root.GetComponentsInChildren<T>(true));
        return result;
    }

    // ==================================================================
    // УСЕ ОДНІЄЮ КНОПКОЮ
    // ==================================================================
    [MenuItem("Vesper/★ Setup whole project (one click)", false, 0)]
    public static void SetupWholeProject()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!VesperDialogs.Show("Vesper — зібрати весь проєкт",
                "Буде зроблено все по черзі:\n\n" +
                "1. Анімації удару і смерті гравця\n" +
                "2. Префаби меню (пауза, налаштування, підказки)\n" +
                "3. ПЕРЕЗІБРАНО три акти: Church_Level1, Level2, Level3 (старий вміст цих сцен зникне; " +
                "оригінал лишається в Church_Level1_Sandbox)\n" +
                "4. Головне меню: кнопки, фон, музика, пролог\n" +
                "5. Сцена Final: три кінцівки з ілюстраціями\n" +
                "6. Звуки, Build Settings\n\n" +
                "Займе до хвилини. Продовжити?",
                "Так, зібрати", "Скасувати"))
            return;

        int errors = 0;
        Application.LogCallback counter = (condition, stackTrace, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
        };
        Application.logMessageReceived += counter;
        VesperDialogs.Silent = true;

        List<string> report = new List<string>();
        try
        {
            EditorUtility.DisplayProgressBar("Vesper", "Імпорт згенерованих файлів...", 0.05f);
            ReimportGenerated();

            EditorUtility.DisplayProgressBar("Vesper", "Анімації гравця...", 0.1f);
            Step(report, "Анімації гравця", () => VesperPlayerAnimatorSetup.Setup());

            EditorUtility.DisplayProgressBar("Vesper", "Префаби меню...", 0.2f);
            Step(report, "Префаби меню", () => VesperUIBuilder.CreateMenuPrefabs());

            EditorUtility.DisplayProgressBar("Vesper", "Звуки AudioManager...", 0.25f);
            Step(report, "Звуки AudioManager", () => ApplyToAudioPrefab());

            EditorUtility.DisplayProgressBar("Vesper", "Три акти (це найдовше)...", 0.3f);
            string levels = null;
            Step(report, "Рівні", () => { levels = VesperLevelBuilder.BuildAllWithoutQuestions(); });
            report.Add(levels ?? "Рівні: НЕ зібрано (немає шаблону Church_Level1 / Church_Level1_Sandbox)");

            EditorUtility.DisplayProgressBar("Vesper", "Головне меню і пролог...", 0.8f);
            if (File.Exists(MainMenuScenePath))
            {
                Scene menu = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
                Step(report, "Меню: кнопки і панелі", () => VesperUIBuilder.SetupMainMenuScene());
                Step(report, "Меню: звук", () => VesperAtmosphereTools.AddAudioManager());
                Step(report, "Меню: пролог", () => VesperStoryTools.FillPrologue());
                Step(report, "Меню: музика і фон", () => ApplyToOpenScene());
                EditorSceneManager.SaveScene(menu);
                report.Add("Головне меню готове.");
            }
            else report.Add("Немає сцени " + MainMenuScenePath);

            EditorUtility.DisplayProgressBar("Vesper", "Кінцівки...", 0.9f);
            if (File.Exists(FinalScenePath))
            {
                Scene final = EditorSceneManager.OpenScene(FinalScenePath, OpenSceneMode.Single);
                Step(report, "Final: панелі", () => VesperUIBuilder.SetupEndingScene());
                Step(report, "Final: звук", () => VesperAtmosphereTools.AddAudioManager());
                Step(report, "Final: кінцівки", () => VesperStoryTools.FillEndings());
                Step(report, "Final: музика", () => ApplyToOpenScene());
                EditorSceneManager.SaveScene(final);
                report.Add("Сцена Final готова.");
            }
            else report.Add("Немає сцени " + FinalScenePath);

            AssetDatabase.SaveAssets();
        }
        finally
        {
            VesperDialogs.Silent = false;
            Application.logMessageReceived -= counter;
            EditorUtility.ClearProgressBar();
        }

        if (File.Exists(MainMenuScenePath))
            EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

        string text = string.Join("\n", report.ToArray()) + "\n\n" +
                      (errors == 0
                          ? "Помилок немає. Натисніть Play — гра почнеться з головного меню."
                          : "Помилок у Console: " + errors + ". Відкрийте Window → General → Console і подивіться червоні рядки.");
        Debug.Log("Vesper — проєкт зібрано.\n" + text);
        VesperDialogs.Show("Vesper — проєкт зібрано", text, "Добре");
    }

    // Один крок: помилка в ньому не зупиняє решту
    private static void Step(List<string> report, string name, System.Action action)
    {
        try
        {
            action();
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            report.Add(name + ": ПОМИЛКА — " + e.Message);
        }
    }
}
