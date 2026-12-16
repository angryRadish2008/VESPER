using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using UnityEventTools = UnityEditor.Events.UnityEventTools;

// Інструменти для автоматичного створення UI меню/паузи та налаштування сцен.
// Усе робиться через меню Vesper/UI — вручну будувати інтерфейс не потрібно.
public static class VesperUIBuilder
{
    // ------------------------------------------------------------------
    // Шляхи та назви (легко змінювати)
    // ------------------------------------------------------------------
    private const string PrefabFolder = "Assets/Prefabs/UI";
    private const string SettingsPrefabPath = PrefabFolder + "/SettingsPanel.prefab";
    private const string ControlsPrefabPath = PrefabFolder + "/ControlsPanel.prefab";
    private const string PausePrefabPath = PrefabFolder + "/PauseMenu.prefab";
    private const string InteractionPrefabPath = PrefabFolder + "/InteractionUI.prefab";
    private const string BossUIPrefabPath = PrefabFolder + "/BossUI.prefab";
    private const string FontPath = "Assets/Nytrock/Global Nytrock Font/TMP/GNF.asset";
    private const int UILayer = 5;

    // ------------------------------------------------------------------
    // Тексти інтерфейсу
    // ------------------------------------------------------------------
    private const string TxtBack = "Назад";
    private const string TxtSettingsTitle = "Налаштування";
    private const string TxtMaster = "Загальна гучність";
    private const string TxtMusic = "Музика";
    private const string TxtSfx = "Звуки";
    private const string TxtFullscreen = "Повноекранний режим";
    private const string TxtControlsTitle = "Керування";
    private const string TxtControlsBody =
        "WASD / стрілки — рух\n" +
        "Ctrl або C — красться (тихіше)\n" +
        "E — убити ворога зі спини / сховатися / взаємодіяти\n" +
        "F — ліхтар (батарейка сідає — шукай нові)\n" +
        "I — інвентар (ключі, прочитані записи)\n" +
        "F5 — швидке збереження\n" +
        "P або Esc — пауза / назад\n" +
        "У бою з Наставником: E — удар, Shift або Пробіл — ривок\n" +
        "1 / 2 — вибір відповіді в розмові";
    private const string TxtPauseTitle = "Пауза";
    private const string TxtResume = "Продовжити";
    private const string TxtInventory = "Інвентар";
    private const string TxtInventoryTitle = "Інвентар";
    private const string TxtSave = "Зберегти гру";
    private const string TxtSettings = "Налаштування";
    private const string TxtMainMenu = "Головне меню";
    private const string TxtQuit = "Вихід";
    private const string TxtNewGame = "Нова гра";
    private const string TxtControls = "Керування";
    private const string TxtSkip = "Пропустити >";
    private const string TxtRespawn = "Відродитися";
    private const string TxtGameOverOld = "GAME OVER";
    private const string TxtGameOverNew = "ВИ ЗАГИНУЛИ";
    private const string TxtPromptDefault = "[E] Взаємодіяти";
    private const string TxtNoteClose = "Закрити";
    private const string TxtBattery = "Ліхтар: 100%";

    // ------------------------------------------------------------------
    // Імена об'єктів сцени (угода саме цієї сцени MainMenu)
    // ------------------------------------------------------------------
    private const string BtnContinue = "Btn_Continue";
    private const string BtnStartNew = "Btn_StartNewGame";
    private const string BtnSettings = "Btn_Settings";
    private const string BtnControls = "Btn_Controls";
    private const string BtnQuit = "Btn_Quit";
    private const string BtnSkip = "Btn_Skip";
    private const string BackgroundName = "Background";
    private const string ObstaclesLayerName = "Obstacles";
    private const string PlayerTag = "Player";

    // ------------------------------------------------------------------
    // Кольори та розміри
    // ------------------------------------------------------------------
    private static readonly Color PanelDark = new Color(0f, 0f, 0f, 0.85f);
    private static readonly Color PauseDark = new Color(0f, 0f, 0f, 0.75f);
    // Бордовий, як кнопки головного меню
    private static readonly Color ButtonColor = new Color(0.33f, 0.02f, 0.03f, 1f);
    private static readonly Color BackgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f);
    private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
    private static readonly Vector2 ContentBoxSize = new Vector2(1100f, 700f);
    private const float ButtonHeight = 80f;
    private const float ButtonWidth = 500f;
    private const float RowHeight = 60f;
    private const float RowWidth = 700f;
    private const float TitleFontSize = 60f;
    private const float ButtonFontSize = 40f;
    private const float LabelFontSize = 36f;
    private const float LayoutSpacing = 30f;

    // Інтерфейс взаємодії (підказка, повідомлення, записка)
    private static readonly Color PromptBackColor = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color MessageColor = new Color(1f, 0.9f, 0.6f, 1f);
    private static readonly Color NoteDimColor = new Color(0f, 0f, 0f, 0.7f);
    private static readonly Color PaperColor = new Color(0.85f, 0.8f, 0.68f, 1f);
    private static readonly Color InkColor = new Color(0.15f, 0.1f, 0.05f, 1f);
    private static readonly Vector2 PromptSize = new Vector2(900f, 70f);
    private static readonly Vector2 MessageSize = new Vector2(1400f, 130f);
    // Думки Каїна — вгорі по центру
    private static readonly Vector2 ThoughtSize = new Vector2(1500f, 170f);
    private const float ThoughtOffsetTop = 110f;
    private const float ThoughtFontSize = 38f;
    private static readonly Color ThoughtColor = new Color(0.86f, 0.84f, 0.8f, 1f);
    // Заряд ліхтаря — лівий верхній кут
    private static readonly Vector2 BatteryTextSize = new Vector2(420f, 60f);
    private static readonly Vector2 BatteryTextOffset = new Vector2(40f, -40f);
    private static readonly Vector2 PaperSize = new Vector2(1000f, 800f);
    private const float PromptOffsetY = 120f;
    private const float MessageOffsetY = 210f;
    private const int InteractionSortingOrder = 50;
    private const int PaperPadding = 40;
    private const float PaperSpacing = 20f;
    private const float NoteTitleFontSize = 48f;
    private const float NoteBodyFontSize = 32f;
    private const float NotePictureHeight = 300f;
    // Інвентар
    private static readonly Vector2 InventoryListSize = new Vector2(620f, 640f);
    private static readonly Vector2 InventoryPaperSize = new Vector2(980f, 640f);
    private const float InventoryListX = -510f;    // список ліворуч, папір праворуч, між ними 40 px
    private const float InventoryPaperX = 330f;
    private const float InventoryColumnsY = -20f;
    private const int InventoryPadding = 16;
    private const float InventoryListSpacing = 12f;
    private const float InventoryNoteButtonHeight = 64f;
    private const float InventoryNoteTitleHeight = 80f;
    private const float InventoryScrollSensitivity = 30f;
    private static readonly Color InventoryListBackColor = new Color(0f, 0f, 0f, 0.45f);
    // Кнопка "Пропустити" у заставках — невелика, у правому нижньому куті
    private static readonly Vector2 SkipButtonSize = new Vector2(220f, 50f);
    private static readonly Vector2 SkipButtonOffset = new Vector2(-40f, 32f);
    private const float SkipButtonFontMax = 24f;
    private const float SkipButtonFontMin = 14f;
    private const float SkipButtonTextPadding = 10f;
    // Підказка "Натисніть будь-де" вгорі заставки
    private const string TxtContinueHint = "Натисніть будь-де, щоб продовжити";
    private static readonly Vector2 ContinueHintSize = new Vector2(1400f, 60f);
    private const float ContinueHintOffsetTop = 50f;
    private const float ContinueHintFontSize = 30f;
    private static readonly Color ContinueHintColor = new Color(0.85f, 0.8f, 0.72f, 1f);
    // Екран смерті: кнопки під розмір напису, приглушені кольори, напівпрозорий фон
    private static readonly Vector2 GameOverButtonSize = new Vector2(300f, 56f);
    private const float GameOverButtonOffsetX = 180f;
    private const float GameOverButtonY = -110f;
    private const float GameOverButtonFontMax = 34f;
    private const float GameOverButtonTextPaddingY = 4f;
    private static readonly Color GameOverBackColor = new Color(0.06f, 0f, 0.01f, 0.55f);
    private static readonly Color GameOverTitleColor = new Color(0.45f, 0.04f, 0.06f, 1f);
    private static readonly Color GameOverButtonColor = new Color(0.2f, 0.02f, 0.03f, 0.95f);
    private static readonly Color GameOverButtonTextColor = new Color(0.74f, 0.66f, 0.58f, 1f);
    private static readonly Vector2 GameOverTitleSize = new Vector2(1400f, 160f);
    private const float GameOverTitleY = 80f;
    private const float GameOverTitleFontMax = 110f;
    private const float ButtonFontSizeMin = 18f;
    private const float ButtonTextPadding = 16f;
    private const float ButtonTextPaddingY = 6f;
    // Перемикач "Повноекранний режим"
    private const float ToggleBoxSize = 52f;
    private const float ToggleFrameWidth = 4f;
    private const float ToggleMarkInset = 11f;
    private static readonly Color ToggleMarkColor = new Color(0.95f, 0.86f, 0.74f, 1f);  // світла кістка
    private static readonly Color ToggleInnerColor = new Color(0.12f, 0.02f, 0.03f, 1f); // темно-бордовий
    // Розмова з Наставником і бій (BossUI)
    private const int BossUISortingOrder = 10;     // нижче за екран смерті, паузу й записки
    private static readonly Vector2 DialogueSize = new Vector2(1500f, 280f);
    private const float DialogueOffsetY = 40f;
    private static readonly Color DialogueBackColor = new Color(0.05f, 0.01f, 0.02f, 0.9f);
    private const float DialogueSpeakerFontSize = 34f;
    private const float DialogueBodyFontSize = 30f;
    private const float DialogueHintFontSize = 22f;
    private const float DialogueInset = 40f;
    private static readonly Color DialogueHintColor = new Color(0.65f, 0.6f, 0.55f, 1f);
    private static readonly Color DialogueBodyColor = new Color(0.92f, 0.88f, 0.82f, 1f);
    private static readonly Vector2 ChoiceButtonSize = new Vector2(560f, 58f);
    private const float ChoiceButtonOffsetX = 300f;
    private const float ChoiceButtonY = 22f;
    private static readonly Color ChoiceButtonColor = new Color(0.25f, 0.03f, 0.05f, 0.95f);
    private static readonly Color ChoiceButtonTextColor = new Color(0.9f, 0.84f, 0.76f, 1f);
    private static readonly Vector2 BossBarSize = new Vector2(900f, 26f);
    private const float BossBarY = -90f;
    private const float BossNameY = -30f;
    private static readonly Color BossBarBackColor = new Color(0.08f, 0.03f, 0.03f, 0.85f);
    private static readonly Color BossBarFillColor = new Color(0.6f, 0.06f, 0.08f, 1f);
    private static readonly Color BossNameColor = new Color(0.85f, 0.75f, 0.7f, 1f);
    private const int HeartCount = 5;
    private static readonly Vector2 HeartSize = new Vector2(54f, 48f);
    private const float HeartSpacing = 62f;
    private static readonly Vector2 HeartsOffset = new Vector2(40f, 40f);

    // ==================================================================
    // Пункт меню 1: створення префабів
    // ==================================================================
    [MenuItem("Vesper/UI/1. Create menu prefabs")]
    public static void CreateMenuPrefabs()
    {
        VesperAnimationTools.EnsureFolder(PrefabFolder);
        TMP_FontAsset font = LoadFont();

        // SettingsPanel має бути першою — PauseMenu вкладає її в себе
        BuildSettingsPrefab(font);
        BuildControlsPrefab(font);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        BuildPausePrefab(font);
        BuildInteractionPrefab(font);
        BuildBossUIPrefab(font);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Префаби меню створено в папці " + PrefabFolder + ": SettingsPanel, ControlsPanel, PauseMenu, InteractionUI, BossUI.");
    }

    private static void BuildSettingsPrefab(TMP_FontAsset font)
    {
        GameObject root = CreateFullScreenPanel("SettingsPanel", null, PanelDark);
        SettingsPanelUI panel = root.AddComponent<SettingsPanelUI>();

        GameObject box = CreateContentBox(root.transform);

        CreateLabel("Title", box.transform, TxtSettingsTitle, TitleFontSize, TextAlignmentOptions.Center, font, RowWidth, 90f);

        panel.masterSlider = CreateSliderRow(box.transform, TxtMaster, font);
        panel.musicSlider = CreateSliderRow(box.transform, TxtMusic, font);
        panel.sfxSlider = CreateSliderRow(box.transform, TxtSfx, font);
        panel.fullscreenToggle = CreateToggleRow(box.transform, TxtFullscreen, font);

        Button back = CreateButton("Btn_Back", box.transform, TxtBack, font);
        UnityEventTools.AddPersistentListener(back.onClick, new UnityAction(panel.Close));

        SetLayerRecursive(root, UILayer);
        SavePrefab(root, SettingsPrefabPath);
    }

    private static void BuildControlsPrefab(TMP_FontAsset font)
    {
        GameObject root = CreateFullScreenPanel("ControlsPanel", null, PanelDark);
        MenuPanel panel = root.AddComponent<MenuPanel>();

        GameObject box = CreateContentBox(root.transform);

        CreateLabel("Title", box.transform, TxtControlsTitle, TitleFontSize, TextAlignmentOptions.Center, font, RowWidth, 90f);
        CreateLabel("Body", box.transform, TxtControlsBody, LabelFontSize, TextAlignmentOptions.Left, font, 1050f, 400f);

        Button back = CreateButton("Btn_Back", box.transform, TxtBack, font);
        UnityEventTools.AddPersistentListener(back.onClick, new UnityAction(panel.Close));

        SetLayerRecursive(root, UILayer);
        SavePrefab(root, ControlsPrefabPath);
    }

    private static void BuildPausePrefab(TMP_FontAsset font)
    {
        GameObject root = new GameObject("PauseMenu", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        ConfigureScaler(scaler);
        root.AddComponent<GraphicRaycaster>();
        PauseMenu pause = root.AddComponent<PauseMenu>();

        GameObject pausePanel = CreateFullScreenPanel("PausePanel", root.transform, PauseDark);
        pause.pausePanel = pausePanel;

        GameObject group = new GameObject("ButtonsGroup", typeof(RectTransform));
        group.transform.SetParent(pausePanel.transform, false);
        RectTransform groupRect = (RectTransform)group.transform;
        groupRect.anchorMin = groupRect.anchorMax = groupRect.pivot = new Vector2(0.5f, 0.5f);
        groupRect.sizeDelta = new Vector2(700f, 900f);
        groupRect.anchoredPosition = Vector2.zero;
        VerticalLayoutGroup vlg = group.AddComponent<VerticalLayoutGroup>();
        ConfigureVertical(vlg);
        pause.buttonsGroup = group;

        CreateLabel("Title", group.transform, TxtPauseTitle, TitleFontSize, TextAlignmentOptions.Center, font, ButtonWidth, 100f);

        Button resume = CreateButton("Btn_Resume", group.transform, TxtResume, font);
        UnityEventTools.AddPersistentListener(resume.onClick, new UnityAction(pause.Resume));
        Button inventory = CreateButton("Btn_Inventory", group.transform, TxtInventory, font);
        UnityEventTools.AddPersistentListener(inventory.onClick, new UnityAction(pause.OnInventoryButton));
        Button save = CreateButton("Btn_Save", group.transform, TxtSave, font);
        UnityEventTools.AddPersistentListener(save.onClick, new UnityAction(pause.OnSaveButton));
        Button settings = CreateButton("Btn_Settings", group.transform, TxtSettings, font);
        UnityEventTools.AddPersistentListener(settings.onClick, new UnityAction(pause.OnSettingsButton));
        Button mainMenu = CreateButton("Btn_MainMenu", group.transform, TxtMainMenu, font);
        UnityEventTools.AddPersistentListener(mainMenu.onClick, new UnityAction(pause.OnMainMenuButton));
        Button quit = CreateButton("Btn_Quit", group.transform, TxtQuit, font);
        UnityEventTools.AddPersistentListener(quit.onClick, new UnityAction(pause.OnQuitButton));

        // Текст статусу ("Гру збережено") — внизу по центру
        TextMeshProUGUI status = CreateLabel("StatusText", pausePanel.transform, "", LabelFontSize, TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(status.GetComponent<LayoutElement>());
        RectTransform statusRect = (RectTransform)status.transform;
        statusRect.anchorMin = new Vector2(0.5f, 0f);
        statusRect.anchorMax = new Vector2(0.5f, 0f);
        statusRect.pivot = new Vector2(0.5f, 0f);
        statusRect.sizeDelta = new Vector2(1000f, 80f);
        statusRect.anchoredPosition = new Vector2(0f, 80f);
        pause.statusText = status;

        // Інвентар (вимкнений)
        pause.inventoryPanel = BuildInventoryPanel(pausePanel.transform, font);

        // Вкладена панель налаштувань (вимкнена)
        GameObject settingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPrefabPath);
        if (settingsPrefab != null)
        {
            GameObject settingsInstance = (GameObject)PrefabUtility.InstantiatePrefab(settingsPrefab, pausePanel.transform);
            settingsInstance.SetActive(false);
            pause.settingsPanel = settingsInstance.GetComponent<SettingsPanelUI>();
        }
        else
        {
            Debug.LogWarning("Не знайдено префаб " + SettingsPrefabPath + " — у паузі не буде панелі налаштувань.");
        }

        SetLayerRecursive(root, UILayer);
        SavePrefab(root, PausePrefabPath);
    }

    // Панель інвентаря всередині меню паузи:
    // зверху ключі й заряд ліхтаря, ліворуч список прочитаних записів (з прокруткою), праворуч — текст запису
    private static InventoryUI BuildInventoryPanel(Transform parent, TMP_FontAsset font)
    {
        GameObject root = CreateFullScreenPanel("InventoryPanel", parent, PanelDark);
        InventoryUI inventory = root.AddComponent<InventoryUI>();

        TextMeshProUGUI title = CreateLabel("Title", root.transform, TxtInventoryTitle, TitleFontSize, TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(title.GetComponent<LayoutElement>());
        PlaceTopCenter(title.rectTransform, new Vector2(1000f, 90f), -50f);

        TextMeshProUGUI summary = CreateLabel("Summary", root.transform, "", LabelFontSize, TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(summary.GetComponent<LayoutElement>());
        PlaceTopCenter(summary.rectTransform, new Vector2(1600f, 100f), -150f);
        summary.enableAutoSizing = true;
        summary.fontSizeMin = ButtonFontSizeMin;
        summary.fontSizeMax = LabelFontSize;
        inventory.summaryText = summary;

        // Список записів з прокруткою (колесо миші)
        GameObject viewport = new GameObject("NotesScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        viewport.transform.SetParent(root.transform, false);
        RectTransform viewRect = (RectTransform)viewport.transform;
        viewRect.anchorMin = viewRect.anchorMax = viewRect.pivot = new Vector2(0.5f, 0.5f);
        viewRect.sizeDelta = InventoryListSize;
        viewRect.anchoredPosition = new Vector2(InventoryListX, InventoryColumnsY);
        viewport.GetComponent<Image>().color = InventoryListBackColor;

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = (RectTransform)content.transform;
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.sizeDelta = Vector2.zero;
        contentRect.anchoredPosition = Vector2.zero;
        VerticalLayoutGroup list = content.GetComponent<VerticalLayoutGroup>();
        list.padding = new RectOffset(InventoryPadding, InventoryPadding, InventoryPadding, InventoryPadding);
        list.spacing = InventoryListSpacing;
        list.childAlignment = TextAnchor.UpperCenter;
        list.childControlWidth = true;
        list.childControlHeight = true;
        list.childForceExpandWidth = true;
        list.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = viewport.GetComponent<ScrollRect>();
        scroll.viewport = viewRect;
        scroll.content = contentRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = InventoryScrollSensitivity;

        Button template = CreateButton("NoteButtonTemplate", content.transform, "", font);
        LayoutElement templateLayout = template.GetComponent<LayoutElement>();
        templateLayout.preferredHeight = InventoryNoteButtonHeight;
        TMP_Text templateText = template.GetComponentInChildren<TMP_Text>(true);
        if (templateText != null) templateText.fontSizeMax = LabelFontSize;
        template.gameObject.SetActive(false);
        inventory.notesList = content.transform;
        inventory.noteButtonTemplate = template;

        // Текст вибраного запису — на "папері", як у записці
        GameObject paper = new GameObject("NoteView", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        paper.transform.SetParent(root.transform, false);
        RectTransform paperRect = (RectTransform)paper.transform;
        paperRect.anchorMin = paperRect.anchorMax = paperRect.pivot = new Vector2(0.5f, 0.5f);
        paperRect.sizeDelta = InventoryPaperSize;
        paperRect.anchoredPosition = new Vector2(InventoryPaperX, InventoryColumnsY);
        paper.GetComponent<Image>().color = PaperColor;
        VerticalLayoutGroup paperLayout = paper.GetComponent<VerticalLayoutGroup>();
        paperLayout.padding = new RectOffset(PaperPadding, PaperPadding, PaperPadding, PaperPadding);
        paperLayout.spacing = PaperSpacing;
        paperLayout.childControlWidth = true;
        paperLayout.childControlHeight = true;
        paperLayout.childForceExpandWidth = true;
        paperLayout.childForceExpandHeight = false;

        TextMeshProUGUI noteTitle = CreateLabel("NoteTitle", paper.transform, "", NoteTitleFontSize, TextAlignmentOptions.Center, font, 0f, 0f);
        noteTitle.color = InkColor;
        noteTitle.GetComponent<LayoutElement>().preferredHeight = InventoryNoteTitleHeight;
        noteTitle.enableAutoSizing = true;
        noteTitle.fontSizeMin = ButtonFontSizeMin;
        noteTitle.fontSizeMax = NoteTitleFontSize;
        inventory.noteTitleText = noteTitle;

        TextMeshProUGUI noteBody = CreateLabel("NoteBody", paper.transform, "", NoteBodyFontSize, TextAlignmentOptions.TopLeft, font, 0f, 0f);
        noteBody.color = InkColor;
        LayoutElement bodyLayout = noteBody.GetComponent<LayoutElement>();
        bodyLayout.preferredHeight = InventoryPaperSize.y - InventoryNoteTitleHeight - 2 * PaperPadding - PaperSpacing;
        noteBody.enableAutoSizing = true;   // довгий запис зменшиться, а не вилізе за папір
        noteBody.fontSizeMin = ButtonFontSizeMin;
        noteBody.fontSizeMax = NoteBodyFontSize;
        inventory.noteBodyText = noteBody;

        Button back = CreateButton("Btn_Back", root.transform, TxtBack, font);
        RectTransform backRect = (RectTransform)back.transform;
        backRect.anchorMin = backRect.anchorMax = backRect.pivot = new Vector2(0.5f, 0f);
        backRect.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
        backRect.anchoredPosition = new Vector2(0f, 50f);
        UnityEventTools.AddPersistentListener(back.onClick, new UnityAction(inventory.Close));

        root.SetActive(false);
        return inventory;
    }

    private static void PlaceTopCenter(RectTransform rect, Vector2 size, float y)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, y);
    }

    // Інтерфейс взаємодії: підказка "[E] ...", повідомлення і панель записки
    private static void BuildInteractionPrefab(TMP_FontAsset font)
    {
        GameObject root = new GameObject("InteractionUI", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = InteractionSortingOrder;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        ConfigureScaler(scaler);
        root.AddComponent<GraphicRaycaster>();
        InteractionPromptUI prompt = root.AddComponent<InteractionPromptUI>();
        NoteUI noteUI = root.AddComponent<NoteUI>();

        // Підказка внизу по центру
        GameObject promptGo = new GameObject("Prompt", typeof(RectTransform), typeof(Image));
        promptGo.transform.SetParent(root.transform, false);
        AnchorBottomCenter((RectTransform)promptGo.transform, PromptSize, PromptOffsetY);
        Image promptBack = promptGo.GetComponent<Image>();
        promptBack.color = PromptBackColor;
        promptBack.raycastTarget = false;
        TextMeshProUGUI promptText = CreateLabel("PromptText", promptGo.transform, TxtPromptDefault, LabelFontSize,
            TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(promptText.GetComponent<LayoutElement>());
        Stretch((RectTransform)promptText.transform);
        prompt.promptRoot = promptGo;
        prompt.promptText = promptText;

        // Повідомлення (поза підказкою, щоб не ховалося разом з нею)
        TextMeshProUGUI message = CreateLabel("MessageText", root.transform, "", LabelFontSize,
            TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(message.GetComponent<LayoutElement>());
        AnchorBottomCenter((RectTransform)message.transform, MessageSize, MessageOffsetY);
        message.color = MessageColor;
        prompt.messageText = message;

        // Думки Каїна й репліки персонажів — вгорі по центру
        TextMeshProUGUI thought = CreateLabel("ThoughtText", root.transform, "", ThoughtFontSize,
            TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(thought.GetComponent<LayoutElement>());
        RectTransform thoughtRect = (RectTransform)thought.transform;
        thoughtRect.anchorMin = thoughtRect.anchorMax = thoughtRect.pivot = new Vector2(0.5f, 1f);
        thoughtRect.sizeDelta = ThoughtSize;
        thoughtRect.anchoredPosition = new Vector2(0f, -ThoughtOffsetTop);
        thought.color = ThoughtColor;
        prompt.thoughtText = thought;

        // Заряд ліхтаря — лівий верхній кут
        TextMeshProUGUI battery = CreateLabel("BatteryText", root.transform, TxtBattery, LabelFontSize,
            TextAlignmentOptions.Left, font, 0f, 0f);
        Object.DestroyImmediate(battery.GetComponent<LayoutElement>());
        RectTransform batteryRect = (RectTransform)battery.transform;
        batteryRect.anchorMin = batteryRect.anchorMax = batteryRect.pivot = new Vector2(0f, 1f);
        batteryRect.sizeDelta = BatteryTextSize;
        batteryRect.anchoredPosition = BatteryTextOffset;
        BatteryHUD hud = root.AddComponent<BatteryHUD>();
        hud.chargeText = battery;

        // Панель записки
        GameObject notePanel = CreateFullScreenPanel("NotePanel", root.transform, NoteDimColor);
        noteUI.panel = notePanel;

        GameObject paper = new GameObject("Paper", typeof(RectTransform), typeof(Image));
        paper.transform.SetParent(notePanel.transform, false);
        RectTransform paperRect = (RectTransform)paper.transform;
        paperRect.anchorMin = paperRect.anchorMax = paperRect.pivot = new Vector2(0.5f, 0.5f);
        paperRect.sizeDelta = PaperSize;
        paperRect.anchoredPosition = Vector2.zero;
        paper.GetComponent<Image>().color = PaperColor;
        VerticalLayoutGroup vlg = paper.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(PaperPadding, PaperPadding, PaperPadding, PaperPadding);
        vlg.spacing = PaperSpacing;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TextMeshProUGUI title = CreateLabel("Title", paper.transform, "", NoteTitleFontSize,
            TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(title.GetComponent<LayoutElement>());
        title.color = InkColor;
        noteUI.titleText = title;

        GameObject picture = new GameObject("Picture", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        picture.transform.SetParent(paper.transform, false);
        Image pictureImage = picture.GetComponent<Image>();
        pictureImage.preserveAspect = true;
        pictureImage.raycastTarget = false;
        picture.GetComponent<LayoutElement>().preferredHeight = NotePictureHeight;
        noteUI.image = pictureImage;

        TextMeshProUGUI body = CreateLabel("Body", paper.transform, "", NoteBodyFontSize,
            TextAlignmentOptions.Left, font, 0f, 0f);
        body.GetComponent<LayoutElement>().flexibleHeight = 1f;
        body.color = InkColor;
        noteUI.bodyText = body;

        Button close = CreateButton("Btn_Close", paper.transform, TxtNoteClose, font);
        UnityEventTools.AddPersistentListener(close.onClick, new UnityAction(noteUI.Close));

        SetLayerRecursive(root, UILayer);
        SavePrefab(root, InteractionPrefabPath);
    }

    // Розмова з Наставником (DialogueUI) і бій (BossFightHUD) — для акту III
    private static void BuildBossUIPrefab(TMP_FontAsset font)
    {
        GameObject root = new GameObject("BossUI", typeof(RectTransform));
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = BossUISortingOrder;
        ConfigureScaler(root.AddComponent<CanvasScaler>());
        root.AddComponent<GraphicRaycaster>();
        DialogueUI dialogue = root.AddComponent<DialogueUI>();
        BossFightHUD hud = root.AddComponent<BossFightHUD>();

        // --- Вікно діалогу внизу ---
        GameObject panel = new GameObject("DialoguePanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root.transform, false);
        AnchorBottomCenter((RectTransform)panel.transform, DialogueSize, DialogueOffsetY);
        panel.GetComponent<Image>().color = DialogueBackColor;

        TextMeshProUGUI speaker = CreateLabel("Speaker", panel.transform, "", DialogueSpeakerFontSize,
            TextAlignmentOptions.TopLeft, font, 0f, 0f);
        Object.DestroyImmediate(speaker.GetComponent<LayoutElement>());
        RectTransform speakerRect = speaker.rectTransform;
        speakerRect.anchorMin = speakerRect.anchorMax = speakerRect.pivot = new Vector2(0f, 1f);
        speakerRect.sizeDelta = new Vector2(DialogueSize.x - DialogueInset * 2f, 50f);
        speakerRect.anchoredPosition = new Vector2(DialogueInset, -20f);

        TextMeshProUGUI body = CreateLabel("Body", panel.transform, "", DialogueBodyFontSize,
            TextAlignmentOptions.TopLeft, font, 0f, 0f);
        Object.DestroyImmediate(body.GetComponent<LayoutElement>());
        Stretch(body.rectTransform);
        body.rectTransform.offsetMin = new Vector2(DialogueInset, 70f);
        body.rectTransform.offsetMax = new Vector2(-DialogueInset, -75f);
        body.color = DialogueBodyColor;
        body.enableAutoSizing = true;
        body.fontSizeMin = ButtonFontSizeMin;
        body.fontSizeMax = DialogueBodyFontSize;

        TextMeshProUGUI hint = CreateLabel("ContinueHint", panel.transform, "", DialogueHintFontSize,
            TextAlignmentOptions.Right, font, 0f, 0f);
        Object.DestroyImmediate(hint.GetComponent<LayoutElement>());
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(1f, 0f);
        hintRect.sizeDelta = new Vector2(420f, 40f);
        hintRect.anchoredPosition = new Vector2(-30f, 16f);
        hint.color = DialogueHintColor;

        Button[] choices = new Button[2];
        for (int i = 0; i < 2; i++)
        {
            Button b = CreateButton("Choice_" + (i + 1), panel.transform, "", font);
            float x = i == 0 ? -ChoiceButtonOffsetX : ChoiceButtonOffsetX;
            RectTransform br = (RectTransform)b.transform;
            br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 0f);
            FitButton(b, ChoiceButtonSize, new Vector2(x, ChoiceButtonY), DialogueBodyFontSize,
                      ButtonFontSizeMin, ButtonTextPadding, ButtonTextPaddingY);
            br.anchorMin = br.anchorMax = br.pivot = new Vector2(0.5f, 0f);
            br.anchoredPosition = new Vector2(x, ChoiceButtonY);
            TintButton(b, ChoiceButtonColor, ChoiceButtonTextColor);
            b.gameObject.SetActive(false);
            choices[i] = b;
        }

        dialogue.panel = panel;
        dialogue.speakerText = speaker;
        dialogue.bodyText = body;
        dialogue.continueHint = hint;
        dialogue.choiceButtons = choices;
        panel.SetActive(false);

        // --- Бій: смуга здоров'я Наставника вгорі, сердечка Каїна внизу ліворуч ---
        GameObject hudRoot = new GameObject("BossHUD", typeof(RectTransform));
        hudRoot.transform.SetParent(root.transform, false);
        Stretch((RectTransform)hudRoot.transform);

        TextMeshProUGUI bossName = CreateLabel("BossName", hudRoot.transform, StoryTexts.LeaderName, DialogueSpeakerFontSize,
            TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(bossName.GetComponent<LayoutElement>());
        PlaceTopCenter(bossName.rectTransform, new Vector2(BossBarSize.x, 50f), BossNameY);
        bossName.color = BossNameColor;

        GameObject barBack = new GameObject("HealthBar", typeof(RectTransform), typeof(Image));
        barBack.transform.SetParent(hudRoot.transform, false);
        PlaceTopCenter((RectTransform)barBack.transform, BossBarSize, BossBarY);
        Image backImage = barBack.GetComponent<Image>();
        backImage.color = BossBarBackColor;
        backImage.raycastTarget = false;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(barBack.transform, false);
        StretchWithInset((RectTransform)fill.transform, 3f);
        Image fillImage = fill.GetComponent<Image>();
        fillImage.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = 0;   // заповнюється зліва
        fillImage.fillAmount = 1f;
        fillImage.color = BossBarFillColor;
        fillImage.raycastTarget = false;

        Sprite heartSprite = VesperContentTools.LoadSprite("fx_heart");
        Image[] hearts = new Image[HeartCount];
        for (int i = 0; i < HeartCount; i++)
        {
            GameObject heart = new GameObject("Heart_" + (i + 1), typeof(RectTransform), typeof(Image));
            heart.transform.SetParent(hudRoot.transform, false);
            RectTransform hr = (RectTransform)heart.transform;
            hr.anchorMin = hr.anchorMax = hr.pivot = Vector2.zero;
            hr.sizeDelta = HeartSize;
            hr.anchoredPosition = HeartsOffset + new Vector2(HeartSpacing * i, 0f);
            Image img = heart.GetComponent<Image>();
            img.sprite = heartSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            hearts[i] = img;
        }

        hud.root = hudRoot;
        hud.bossNameText = bossName;
        hud.bossHealthFill = fillImage;
        hud.hearts = hearts;
        hudRoot.SetActive(false);

        SetLayerRecursive(root, UILayer);
        SavePrefab(root, BossUIPrefabPath);
    }

    // Розмова і бій з Наставником: інтерфейс, здоров'я Каїна, посилання в BossEncounter
    private static void SetupBossEncounterUI(GameObject player, List<string> done)
    {
        List<BossEncounter> encounters = FindInScene<BossEncounter>();
        if (encounters.Count == 0) return;

        if (player.GetComponent<PlayerHealth>() == null)
        {
            Undo.AddComponent<PlayerHealth>(player);
            done.Add("PlayerHealth");
        }

        List<DialogueUI> dialogues = FindInScene<DialogueUI>();
        DialogueUI dialogue = dialogues.Count > 0 ? dialogues[0] : null;
        if (dialogue == null)
        {
            EnsurePrefabsExist();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossUIPrefabPath);
            if (prefab != null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(instance, "Vesper UI: BossUI");
                dialogue = instance.GetComponent<DialogueUI>();
                done.Add("BossUI");
            }
        }
        BossFightHUD hud = dialogue != null ? dialogue.GetComponent<BossFightHUD>() : null;

        foreach (BossEncounter encounter in encounters)
        {
            SerializedObject so = new SerializedObject(encounter);
            if (dialogue != null) so.FindProperty("dialogue").objectReferenceValue = dialogue;
            if (hud != null) so.FindProperty("hud").objectReferenceValue = hud;
            so.ApplyModifiedProperties();
        }
    }

    // Прямокутник, прив'язаний до низу по центру
    private static void AnchorBottomCenter(RectTransform rect, Vector2 size, float offsetY)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(0f, offsetY);
    }

    private static void SavePrefab(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    // ==================================================================
    // Пункт меню 2: налаштування сцени головного меню
    // ==================================================================
    [MenuItem("Vesper/UI/2. Setup main menu scene")]
    public static void SetupMainMenuScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        List<MainMenuController> controllers = FindInScene<MainMenuController>();
        if (controllers.Count == 0)
        {
            VesperDialogs.Show("Vesper UI", "У поточній сцені немає MainMenuController. Відкрийте сцену MainMenu і спробуйте ще раз.", "OK");
            return;
        }
        MainMenuController controller = controllers[0];

        if (controller.mainButtonsPanel == null)
        {
            VesperDialogs.Show("Vesper UI", "У MainMenuController не призначено поле Main Buttons Panel. Призначте його і спробуйте ще раз.", "OK");
            return;
        }

        EnsurePrefabsExist();

        Canvas canvas = controller.mainButtonsPanel.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            VesperDialogs.Show("Vesper UI", "Main Buttons Panel не лежить усередині Canvas.", "OK");
            return;
        }
        canvas = canvas.rootCanvas;

        TMP_FontAsset font = LoadFont();
        SerializedObject so = new SerializedObject(controller);

        // Панелі налаштувань і керування
        GameObject settingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPrefabPath);
        GameObject controlsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ControlsPrefabPath);
        EnsurePanel<SettingsPanelUI>(so, "settingsPanel", canvas, settingsPrefab);
        EnsurePanel<MenuPanel>(so, "controlsPanel", canvas, controlsPrefab);

        // Пролог
        if (controller.prologue == null)
        {
            List<SlideshowPrologue> prologues = FindInScene<SlideshowPrologue>();
            if (prologues.Count > 0)
            {
                so.Update();
                so.FindProperty("prologue").objectReferenceValue = prologues[0];
                so.ApplyModifiedProperties();
                Debug.Log("Призначено SlideshowPrologue: " + prologues[0].name);
            }
        }

        // Кнопки головного меню (імена кнопок — угода саме цієї сцени)
        string[] names = { BtnContinue, BtnStartNew, BtnSettings, BtnControls, BtnQuit };
        string[] labels = { TxtResume, TxtNewGame, TxtSettings, TxtControls, TxtQuit };
        UnityAction[] actions =
        {
            new UnityAction(controller.OnContinueGame),
            new UnityAction(controller.OnStartNewGame),
            new UnityAction(controller.OnSettingsButton),
            new UnityAction(controller.OnControlsButton),
            new UnityAction(controller.OnQuitGame),
        };
        Button[] buttons = controller.mainButtonsPanel.GetComponentsInChildren<Button>(true);
        for (int n = 0; n < names.Length; n++)
        {
            Button found = null;
            foreach (Button b in buttons)
            {
                if (b.gameObject.name == names[n]) { found = b; break; }
            }
            if (found == null)
            {
                Debug.LogWarning("Не знайдено кнопку \"" + names[n] + "\" у Main Buttons Panel — пропускаю.");
                continue;
            }

            Undo.RecordObject(found, "Vesper UI: кнопка " + names[n]);
            ClearPersistentListeners(found);
            UnityEventTools.AddPersistentListener(found.onClick, actions[n]);
            EditorUtility.SetDirty(found);
            SetButtonLabel(found, labels[n], font);

            if (names[n] == BtnContinue && controller.continueButton == null)
            {
                so.Update();
                so.FindProperty("continueButton").objectReferenceValue = found;
                so.ApplyModifiedProperties();
            }
        }

        // Кнопки стовпчиком: коли "Продовжити" схована, решта зсуваються без дірки
        ArrangeMenuButtons(controller.mainButtonsPanel);

        // Фон
        EnsureBackground(canvas);

        // Пролог: затемнення, джерело звуку, кнопка "Пропустити"
        List<SlideshowPrologue> allPrologues = FindInScene<SlideshowPrologue>();
        SlideshowPrologue prologueComp = controller.prologue != null ? controller.prologue
            : (allPrologues.Count > 0 ? allPrologues[0] : null);
        if (prologueComp != null) SetupSlideshow(prologueComp, prologueComp.prologuePanel, font);

        // Кнопка "Пропустити" (де б вона не була)
        foreach (Button b in FindInScene<Button>())
        {
            if (b.gameObject.name != BtnSkip) continue;
            Undo.RecordObject(b, "Vesper UI: кнопка Skip");
            ClearPersistentListeners(b);
            if (prologueComp != null)
            {
                UnityEventTools.AddPersistentListener(b.onClick, new UnityAction(prologueComp.SkipPrologue));
            }
            else
            {
                Debug.LogWarning("Не знайдено SlideshowPrologue — кнопку " + BtnSkip + " не підключено.");
            }
            EditorUtility.SetDirty(b);
            SetButtonLabel(b, TxtSkip, font);
            PlaceSkipButton(b);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Головне меню налаштовано. Збережіть сцену (Ctrl+S).");
    }

    // Створює (або замінює) панель на Canvas і призначає її в поле контролера
    private static void EnsurePanel<T>(SerializedObject controllerSo, string field, Canvas canvas, GameObject prefab) where T : Component
    {
        if (prefab == null)
        {
            Debug.LogWarning("Немає префаба для поля " + field + " — пропускаю.");
            return;
        }

        controllerSo.Update();
        SerializedProperty prop = controllerSo.FindProperty(field);
        GameObject old = prop.objectReferenceValue as GameObject;
        if (old != null && old.GetComponent<T>() != null) return;

        if (old != null)
        {
            if (old.transform.childCount == 0)
            {
                Undo.DestroyObjectImmediate(old);
            }
            else
            {
                // Стару панель не видаляємо, бо в ній можуть бути потрібні об'єкти
                Undo.RecordObject(old, "Vesper UI: стара панель");
                old.name = old.name + "_OLD";
                old.SetActive(false);
            }
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
        Undo.RegisterCreatedObjectUndo(instance, "Vesper UI: нова панель");
        instance.SetActive(false);

        controllerSo.Update();
        controllerSo.FindProperty(field).objectReferenceValue = instance;
        controllerSo.ApplyModifiedProperties();
        Debug.Log("Створено панель " + instance.name + " і призначено в поле " + field + ".");
    }

    // Додає заставці (пролог або кінцівка) затемнення (Fade) і AudioSource, якщо їх немає,
    // і ставить шрифт з кирилицею на текст слайдів
    private static void SetupSlideshow(SlideshowBase p, GameObject panel, TMP_FontAsset font)
    {
        SerializedObject pso = new SerializedObject(p);

        if (p.storyTextDisplay != null && font != null && p.storyTextDisplay.font != font)
        {
            Undo.RecordObject(p.storyTextDisplay, "Vesper UI: шрифт заставки");
            p.storyTextDisplay.font = font;
            EditorUtility.SetDirty(p.storyTextDisplay);
        }

        if (p.fadeOverlay == null && panel != null)
        {
            GameObject fade = new GameObject("Fade", typeof(RectTransform), typeof(Image));
            Undo.RegisterCreatedObjectUndo(fade, "Vesper UI: Fade");
            fade.transform.SetParent(panel.transform, false);
            fade.layer = UILayer;
            Stretch((RectTransform)fade.transform);
            Image img = fade.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
            fade.transform.SetAsLastSibling();
            pso.Update();
            pso.FindProperty("fadeOverlay").objectReferenceValue = img;
            pso.ApplyModifiedProperties();
            Debug.Log("Створено Fade у панелі " + panel.name + ".");
        }

        if (p.audioSource == null)
        {
            AudioSource src = Undo.AddComponent<AudioSource>(p.gameObject);
            src.playOnAwake = false;
            pso.Update();
            pso.FindProperty("audioSource").objectReferenceValue = src;
            pso.ApplyModifiedProperties();
            Debug.Log("Додано AudioSource до " + p.name + ".");
        }

        // Підказка вгорі: "Натисніть будь-де, щоб продовжити" (мерехтить, поки гравець не натисне)
        if (p.continueHint == null && panel != null)
        {
            GameObject hintGo = new GameObject("ContinueHint", typeof(RectTransform), typeof(TextMeshProUGUI));
            Undo.RegisterCreatedObjectUndo(hintGo, "Vesper UI: підказка заставки");
            hintGo.transform.SetParent(panel.transform, false);
            hintGo.layer = UILayer;
            TextMeshProUGUI hint = hintGo.GetComponent<TextMeshProUGUI>();
            hint.text = TxtContinueHint;
            hint.fontSize = ContinueHintFontSize;
            hint.alignment = TextAlignmentOptions.Center;
            hint.color = ContinueHintColor;
            hint.raycastTarget = false;
            if (font != null) hint.font = font;
            PlaceTopCenter(hint.rectTransform, ContinueHintSize, -ContinueHintOffsetTop);
            hintGo.transform.SetAsLastSibling();   // поверх затемнення
            pso.Update();
            pso.FindProperty("continueHint").objectReferenceValue = hint;
            pso.FindProperty("continueHintText").stringValue = TxtContinueHint;
            pso.ApplyModifiedProperties();
            Debug.Log("Створено підказку \"" + TxtContinueHint + "\" у панелі " + panel.name + ".");
        }
    }

    private static void EnsureBackground(Canvas canvas)
    {
        if (canvas.transform.Find(BackgroundName) != null) return;

        GameObject bg = new GameObject(BackgroundName, typeof(RectTransform), typeof(Image));
        Undo.RegisterCreatedObjectUndo(bg, "Vesper UI: фон");
        bg.transform.SetParent(canvas.transform, false);
        bg.layer = UILayer;
        Stretch((RectTransform)bg.transform);
        Image image = bg.GetComponent<Image>();
        image.color = BackgroundColor;
        image.preserveAspect = false;
        image.raycastTarget = false;
        bg.transform.SetAsFirstSibling();
        Debug.Log("Створено фон. Перетягніть ілюстрацію меню в поле Source Image об'єкта Background.");
    }

    // ==================================================================
    // Пункт меню 3: налаштування ігрового рівня
    // ==================================================================
    [MenuItem("Vesper/UI/3. Setup level scene (pause, player, enemies)")]
    public static void SetupLevelScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject player = GameObject.FindGameObjectWithTag(PlayerTag);
        if (player == null)
        {
            VesperDialogs.Show("Vesper UI", "У сцені немає об'єкта з тегом Player. Відкрийте ігрову сцену.", "OK");
            return;
        }

        TMP_FontAsset font = LoadFont();
        List<string> done = new List<string>();

        List<EnemyAi> enemies = FindInScene<EnemyAi>();

        // 2. Гравець
        PlayerStealthCombat combat = player.GetComponent<PlayerStealthCombat>();
        if (combat == null)
        {
            combat = Undo.AddComponent<PlayerStealthCombat>(player);
            done.Add("PlayerStealthCombat");
        }
        SerializedObject combatSo = new SerializedObject(combat);
        SerializedProperty maskProp = combatSo.FindProperty("obstacleMask");
        if (maskProp != null && maskProp.intValue == 0)
        {
            int mask = LayerMask.GetMask(ObstaclesLayerName);
            if (mask == 0)
            {
                Debug.LogWarning("Шар \"" + ObstaclesLayerName + "\" не існує — obstacleMask не призначено.");
            }
            else
            {
                maskProp.intValue = mask;
                combatSo.ApplyModifiedProperties();
                done.Add("obstacleMask");
            }
        }

        PlayerDeath death = player.GetComponent<PlayerDeath>();
        if (death == null)
        {
            death = Undo.AddComponent<PlayerDeath>(player);
            done.Add("PlayerDeath");
        }
        SerializedObject deathSo = new SerializedObject(death);
        SerializedProperty panelProp = deathSo.FindProperty("gameOverPanel");
        if (panelProp != null && panelProp.objectReferenceValue == null)
        {
            foreach (EnemyAi enemy in enemies)
            {
                if (enemy.GameOverPanel != null)
                {
                    panelProp.objectReferenceValue = enemy.GameOverPanel;
                    deathSo.ApplyModifiedProperties();
                    done.Add("gameOverPanel");
                    break;
                }
            }
        }

        // 3. Місця для схову
        int hidingFixed = 0;
        foreach (HidingSpot spot in FindInScene<HidingSpot>())
        {
            if (spot.GetComponent<Collider2D>() != null) continue;
            BoxCollider2D col = Undo.AddComponent<BoxCollider2D>(spot.gameObject);
            col.isTrigger = true;
            hidingFixed++;
        }
        if (hidingFixed > 0) done.Add("BoxCollider2D для HidingSpot x" + hidingFixed);
        Debug.Log("HidingSpot без коллайдера виправлено: " + hidingFixed);

        // 4. RoomInitializer
        if (FindInScene<RoomInitializer>().Count == 0)
        {
            GameObject go = new GameObject("RoomInitializer");
            Undo.RegisterCreatedObjectUndo(go, "Vesper UI: RoomInitializer");
            RoomInitializer init = go.AddComponent<RoomInitializer>();
            GameObject entry = new GameObject("EntryPoint");
            entry.transform.SetParent(go.transform, false);
            entry.transform.position = player.transform.position;
            init.entrySpawnPoint = entry.transform;
            EditorUtility.SetDirty(init);
            done.Add("RoomInitializer");
        }

        // 5. Пауза
        PauseMenu pauseMenu = null;
        List<PauseMenu> pauses = FindInScene<PauseMenu>();
        if (pauses.Count > 0)
        {
            pauseMenu = pauses[0];
        }
        else
        {
            EnsurePrefabsExist();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefabPath);
            if (prefab != null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(instance, "Vesper UI: PauseMenu");
                pauseMenu = instance.GetComponent<PauseMenu>();
                done.Add("PauseMenu");
            }
        }

        // 5б. Інтерфейс взаємодії (підказка, повідомлення, записки)
        if (FindInScene<InteractionPromptUI>().Count == 0)
        {
            EnsurePrefabsExist();
            GameObject interactionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPrefabPath);
            if (interactionPrefab != null)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(interactionPrefab);
                Undo.RegisterCreatedObjectUndo(instance, "Vesper UI: InteractionUI");
                done.Add("InteractionUI");
            }
        }
        // 5в. Фінал (акт III): розмова і бій з Наставником
        SetupBossEncounterUI(player, done);

        if (FindInScene<EventSystem>().Count == 0)
        {
            Debug.LogWarning("У сцені немає EventSystem — кнопки не реагуватимуть. Додайте його: Hierarchy → UI → Event System.");
        }

        // 6. Тексти панелі Game Over
        int texts = 0;
        foreach (Button b in FindInScene<Button>())
        {
            int count = b.onClick.GetPersistentEventCount();
            for (int i = 0; i < count; i++)
            {
                string method = b.onClick.GetPersistentMethodName(i);
                if (method == "Respawn")
                {
                    SetButtonLabel(b, TxtRespawn, font);
                    FitButton(b, GameOverButtonSize, new Vector2(-GameOverButtonOffsetX, GameOverButtonY), GameOverButtonFontMax,
                              ButtonFontSizeMin, ButtonTextPadding, GameOverButtonTextPaddingY);
                    TintButton(b, GameOverButtonColor, GameOverButtonTextColor);
                    texts++;
                    break;
                }
                if (method == "GoToMainMenu")
                {
                    SetButtonLabel(b, TxtMainMenu, font);
                    FitButton(b, GameOverButtonSize, new Vector2(GameOverButtonOffsetX, GameOverButtonY), GameOverButtonFontMax,
                              ButtonFontSizeMin, ButtonTextPadding, GameOverButtonTextPaddingY);
                    TintButton(b, GameOverButtonColor, GameOverButtonTextColor);
                    texts++;
                    break;
                }
            }
        }

        List<GameObject> panels = new List<GameObject>();
        foreach (EnemyAi enemy in enemies)
        {
            if (enemy.GameOverPanel != null && !panels.Contains(enemy.GameOverPanel)) panels.Add(enemy.GameOverPanel);
        }
        if (panelProp != null && panelProp.objectReferenceValue is GameObject)
        {
            GameObject p = (GameObject)panelProp.objectReferenceValue;
            if (!panels.Contains(p)) panels.Add(p);
        }
        foreach (GameObject panel in panels)
        {
            // Фон екрана смерті — темний і напівпрозорий (видно, де загинув)
            Image back = panel.GetComponent<Image>();
            if (back != null)
            {
                Undo.RecordObject(back, "Vesper UI: фон Game Over");
                back.color = GameOverBackColor;
                EditorUtility.SetDirty(back);
            }

            foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.GetComponentInParent<Button>() != null) continue;
                bool isTitle = string.Equals(text.text, TxtGameOverOld, System.StringComparison.OrdinalIgnoreCase)
                            || text.text == TxtGameOverNew;
                if (isTitle)
                {
                    Undo.RecordObject(text, "Vesper UI: заголовок Game Over");
                    text.text = TxtGameOverNew;
                    if (font != null) text.font = font;
                    // Заголовок ширший і з автопідбором розміру, щоб напис не вилазив за межі
                    Undo.RecordObject(text.rectTransform, "Vesper UI: заголовок Game Over");
                    text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    text.rectTransform.sizeDelta = GameOverTitleSize;
                    text.rectTransform.anchoredPosition = new Vector2(0f, GameOverTitleY);
                    text.enableAutoSizing = true;
                    text.fontSizeMin = ButtonFontSizeMin;
                    text.fontSizeMax = GameOverTitleFontMax;
                    text.alignment = TextAlignmentOptions.Center;
                    text.color = GameOverTitleColor;
                    EditorUtility.SetDirty(text);
                    EditorUtility.SetDirty(text.rectTransform);
                    texts++;
                }
            }
        }
        if (texts > 0) done.Add("тексти Game Over x" + texts);

        // 7. Canvas Scaler
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Canvas canvas = root.GetComponent<Canvas>();
            if (canvas == null) continue;
            if (pauseMenu != null && root == pauseMenu.gameObject) continue;
            if (root.GetComponent<InteractionPromptUI>() != null) continue;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ConstantPixelSize) continue;
            Undo.RecordObject(scaler, "Vesper UI: Canvas Scaler");
            ConfigureScaler(scaler);
            EditorUtility.SetDirty(scaler);
            Debug.Log("Canvas Scaler об'єкта " + root.name + " переведено на Scale With Screen Size 1920x1080.");
            done.Add("CanvasScaler: " + root.name);
        }

        // 8. Підсумок
        EditorSceneManager.MarkSceneDirty(scene);
        string summary = done.Count > 0 ? string.Join(", ", done.ToArray()) : "нічого нового не потрібно було додавати";
        Debug.Log("Ігрову сцену налаштовано. Додано/змінено: " + summary + ". Збережіть сцену (Ctrl+S).");
    }

    // ==================================================================
    // Пункт меню 4: сцена кінцівки (Final)
    // ==================================================================
    [MenuItem("Vesper/UI/4. Setup ending scene (Final)")]
    public static void SetupEndingScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        List<SlideshowEndingController> endings = FindInScene<SlideshowEndingController>();
        if (endings.Count == 0)
        {
            VesperDialogs.Show("Vesper UI", "У поточній сцені немає SlideshowEndingController. Відкрийте сцену Final і спробуйте ще раз.", "OK");
            return;
        }
        SlideshowEndingController ending = endings[0];
        TMP_FontAsset font = LoadFont();

        SetupSlideshow(ending, ending.endingPanel, font);

        // Кнопка "Пропустити" всередині панелі кінцівки
        if (ending.endingPanel != null)
        {
            foreach (Button b in ending.endingPanel.GetComponentsInChildren<Button>(true))
            {
                if (b.gameObject.name != BtnSkip) continue;
                Undo.RecordObject(b, "Vesper UI: кнопка Skip");
                ClearPersistentListeners(b);
                UnityEventTools.AddPersistentListener(b.onClick, new UnityAction(ending.FinishEnding));
                EditorUtility.SetDirty(b);
                SetButtonLabel(b, TxtSkip, font);
                PlaceSkipButton(b);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Сцену кінцівки налаштовано. Заповніть слайди трьох кінцівок в Inspector об'єкта "
            + ending.name + " і збережіть сцену (Ctrl+S).");
    }

    // ==================================================================
    // Допоміжні методи
    // ==================================================================

    // Знаходить усі компоненти типу T у активній сцені (разом з вимкненими)
    private static List<T> FindInScene<T>() where T : Component
    {
        List<T> result = new List<T>();
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            result.AddRange(root.GetComponentsInChildren<T>(true));
        }
        return result;
    }

    private static void EnsurePrefabsExist()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SettingsPrefabPath) == null
            || AssetDatabase.LoadAssetAtPath<GameObject>(ControlsPrefabPath) == null
            || AssetDatabase.LoadAssetAtPath<GameObject>(PausePrefabPath) == null
            || AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPrefabPath) == null)
        {
            CreateMenuPrefabs();
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BossUIPrefabPath) == null)
        {
            BuildBossUIPrefab(LoadFont());
            AssetDatabase.SaveAssets();
        }

        // Старий префаб InteractionUI (без думок Каїна і заряду ліхтаря) — перебудовуємо
        GameObject interaction = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionPrefabPath);
        if (interaction.GetComponent<BatteryHUD>() == null)
        {
            BuildInteractionPrefab(LoadFont());
            AssetDatabase.SaveAssets();
            Debug.Log("Префаб InteractionUI оновлено: додано думки Каїна і заряд ліхтаря.");
        }
    }

    private static TMP_FontAsset LoadFont()
    {
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
        {
            Debug.LogWarning("Шрифт " + FontPath + " не знайдено — використовую шрифт TMP за замовчуванням (кирилиці може не бути).");
            font = TMP_Settings.defaultFontAsset;
        }
        return font;
    }

    private static void ClearPersistentListeners(Button button)
    {
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEventTools.RemovePersistentListener(button.onClick, i);
        }
    }

    // Змінює текст і шрифт TMP усередині кнопки
    private static void SetButtonLabel(Button button, string label, TMP_FontAsset font)
    {
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null)
        {
            Debug.LogWarning("У кнопці " + button.name + " немає TMP-тексту — напис не змінено.");
            return;
        }
        Undo.RecordObject(text, "Vesper UI: напис кнопки");
        text.text = label;
        if (font != null) text.font = font;
        EditorUtility.SetDirty(text);
    }

    private static void ConfigureScaler(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    private static void ConfigureVertical(VerticalLayoutGroup vlg)
    {
        vlg.spacing = LayoutSpacing;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
        {
            SetLayerRecursive(child.gameObject, layer);
        }
    }

    // Повноекранна темна панель
    private static GameObject CreateFullScreenPanel(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        if (parent != null) go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform);
        go.GetComponent<Image>().color = color;
        return go;
    }

    // Центральний блок (ContentBoxSize) з вертикальним розкладом
    private static GameObject CreateContentBox(Transform parent)
    {
        GameObject box = new GameObject("Content", typeof(RectTransform));
        box.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)box.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = ContentBoxSize;
        rect.anchoredPosition = Vector2.zero;
        ConfigureVertical(box.AddComponent<VerticalLayoutGroup>());
        return box;
    }

    // Текстова мітка (TMP)
    private static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, float size,
        TextAlignmentOptions alignment, TMP_FontAsset font, float preferredWidth, float preferredHeight)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;

        LayoutElement le = go.AddComponent<LayoutElement>();
        le.preferredWidth = preferredWidth;
        le.preferredHeight = preferredHeight;
        return tmp;
    }

    // Кнопка вручну: Image + Button + текст
    private static Button CreateButton(string name, Transform parent, string label, TMP_FontAsset font)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        image.type = Image.Type.Sliced;
        image.color = ButtonColor;

        LayoutElement le = go.GetComponent<LayoutElement>();
        le.preferredHeight = ButtonHeight;
        le.preferredWidth = ButtonWidth;

        TextMeshProUGUI text = CreateLabel("Text (TMP)", go.transform, label, ButtonFontSize, TextAlignmentOptions.Center, font, 0f, 0f);
        Object.DestroyImmediate(text.GetComponent<LayoutElement>());
        Stretch((RectTransform)text.transform);
        text.rectTransform.offsetMin = new Vector2(ButtonTextPadding, ButtonTextPaddingY);
        text.rectTransform.offsetMax = new Vector2(-ButtonTextPadding, -ButtonTextPaddingY);
        text.enableAutoSizing = true;   // довгий напис зменшиться, а не вилізе за кнопку
        text.fontSizeMin = ButtonFontSizeMin;
        text.fontSizeMax = ButtonFontSize;

        return go.GetComponent<Button>();
    }

    private static DefaultControls.Resources GetResources()
    {
        DefaultControls.Resources r = new DefaultControls.Resources();
        r.standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        r.background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        r.inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd");
        r.knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        r.checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");
        r.dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd");
        r.mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd");
        return r;
    }

    private static GameObject CreateRow(string name, Transform parent)
    {
        GameObject row = new GameObject(name, typeof(RectTransform));
        row.transform.SetParent(parent, false);
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = LayoutSpacing;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        LayoutElement le = row.AddComponent<LayoutElement>();
        le.preferredHeight = RowHeight;
        le.preferredWidth = RowWidth;
        return row;
    }

    // Рядок: мітка + слайдер 0..1
    private static Slider CreateSliderRow(Transform parent, string label, TMP_FontAsset font)
    {
        GameObject row = CreateRow("Row_" + label, parent);
        CreateLabel("Label", row.transform, label, LabelFontSize, TextAlignmentOptions.Left, font, 320f, RowHeight);

        GameObject sliderGo = DefaultControls.CreateSlider(GetResources());
        sliderGo.name = "Slider";
        sliderGo.transform.SetParent(row.transform, false);
        LayoutElement le = sliderGo.AddComponent<LayoutElement>();
        le.preferredHeight = 30f;
        le.flexibleWidth = 1f;
        le.minWidth = 200f;

        Slider slider = sliderGo.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 1f;
        return slider;
    }

    // Рядок: перемикач + мітка
    // Кнопка "Пропустити" — у правому нижньому куті, достатньо широка для напису
    private static void PlaceSkipButton(Button button)
    {
        RectTransform rect = (RectTransform)button.transform;
        Undo.RecordObject(rect, "Vesper UI: кнопка Skip");
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        EditorUtility.SetDirty(rect);
        FitButton(button, SkipButtonSize, SkipButtonOffset, SkipButtonFontMax,
                  SkipButtonFontMin, SkipButtonTextPadding, ButtonTextPaddingY);
    }

    private static void TintButton(Button button, Color background, Color label)
    {
        Image image = button.GetComponent<Image>();
        if (image != null)
        {
            Undo.RecordObject(image, "Vesper UI: колір кнопки");
            image.color = background;
            EditorUtility.SetDirty(image);
        }
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            Undo.RecordObject(text, "Vesper UI: колір напису");
            text.color = label;
            EditorUtility.SetDirty(text);
        }
    }

    // Кнопки головного меню — стовпчиком у Vertical Layout Group (порядок — як стояли в сцені, зверху вниз).
    // Схована кнопка ("Продовжити" без збереження) не займає місця: інші зсуваються.
    private static void ArrangeMenuButtons(GameObject panel)
    {
        if (panel == null || panel.GetComponent<VerticalLayoutGroup>() != null) return;

        List<RectTransform> items = new List<RectTransform>();
        foreach (Transform child in panel.transform)
            if (child.GetComponent<Button>() != null) items.Add((RectTransform)child);
        if (items.Count == 0) return;
        items.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));

        float spacing = 10f;
        if (items.Count > 1)
        {
            RectTransform a = items[0], b = items[1];
            float gap = (a.anchoredPosition.y - a.sizeDelta.y * a.pivot.y)
                      - (b.anchoredPosition.y + b.sizeDelta.y * (1f - b.pivot.y));
            if (gap > 0f) spacing = gap;
        }
        RectTransform first = items[0];
        float top = first.anchoredPosition.y + first.sizeDelta.y * (1f - first.pivot.y);
        float width = 0f, height = spacing * (items.Count - 1);
        foreach (RectTransform r in items)
        {
            width = Mathf.Max(width, r.sizeDelta.x);
            height += r.sizeDelta.y;
        }

        RectTransform panelRect = (RectTransform)panel.transform;
        Undo.RecordObject(panelRect, "Vesper UI: кнопки меню");
        Vector2 center = panelRect.anchoredPosition;
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.anchoredPosition = new Vector2(center.x, center.y + top);
        panelRect.sizeDelta = new Vector2(width, height);
        EditorUtility.SetDirty(panelRect);

        for (int i = 0; i < items.Count; i++)
        {
            Undo.SetTransformParent(items[i], items[i].parent, "Vesper UI: порядок кнопок");
            items[i].SetSiblingIndex(i);
        }

        VerticalLayoutGroup vlg = Undo.AddComponent<VerticalLayoutGroup>(panel);
        vlg.spacing = spacing;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;
        EditorUtility.SetDirty(vlg);
        Debug.Log("Кнопки меню вишикувано стовпчиком (Vertical Layout Group, відступ " + spacing + ").");
    }

    // Задає кнопці розмір і місце, а напису — автопідбір розміру шрифту (Auto Size),
    // щоб український текст ніколи не вилазив за межі кнопки
    private static void FitButton(Button button, Vector2 size, Vector2 position, float fontSizeMax)
    {
        FitButton(button, size, position, fontSizeMax, ButtonFontSizeMin, ButtonTextPadding, ButtonTextPaddingY);
    }

    private static void FitButton(Button button, Vector2 size, Vector2 position, float fontSizeMax,
                                  float fontSizeMin, float paddingX, float paddingY)
    {
        RectTransform rect = (RectTransform)button.transform;
        Undo.RecordObject(rect, "Vesper UI: розмір кнопки");
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        EditorUtility.SetDirty(rect);

        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        Undo.RecordObject(text, "Vesper UI: напис кнопки");
        Undo.RecordObject(text.rectTransform, "Vesper UI: напис кнопки");
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(paddingX, paddingY);
        text.rectTransform.offsetMax = new Vector2(-paddingX, -paddingY);
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Min(fontSizeMin, fontSizeMax);
        text.fontSizeMax = fontSizeMax;
        text.alignment = TextAlignmentOptions.Center;
        EditorUtility.SetDirty(text);
        EditorUtility.SetDirty(text.rectTransform);
    }

    // Розтягує елемент на весь батьківський прямокутник з відступом inset з усіх боків
    private static void StretchWithInset(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Toggle CreateToggleRow(Transform parent, string label, TMP_FontAsset font)
    {
        GameObject row = CreateRow("Row_" + label, parent);

        GameObject toggleGo = DefaultControls.CreateToggle(GetResources());
        toggleGo.name = "Toggle";
        toggleGo.transform.SetParent(row.transform, false);

        // Стандартна легасі-мітка (Text) не підтримує кирилицю шрифту — прибираємо
        Transform oldLabel = toggleGo.transform.Find("Label");
        if (oldLabel != null) Object.DestroyImmediate(oldLabel.gameObject);

        LayoutElement le = toggleGo.AddComponent<LayoutElement>();
        le.preferredWidth = ToggleBoxSize;
        le.preferredHeight = ToggleBoxSize;

        // Квадратик: світла рамка, темна середина, а "галочка" — яскравий квадрат усередині.
        // Стандартна галочка Unity темно-сіра і на темному фоні майже не видна.
        Transform bg = toggleGo.transform.Find("Background");
        if (bg != null)
        {
            RectTransform bgRect = (RectTransform)bg;
            bgRect.anchorMin = bgRect.anchorMax = new Vector2(0.5f, 0.5f);
            bgRect.pivot = new Vector2(0.5f, 0.5f);
            bgRect.sizeDelta = new Vector2(ToggleBoxSize, ToggleBoxSize);
            bgRect.anchoredPosition = Vector2.zero;
            Image frame = bg.GetComponent<Image>();
            if (frame != null) frame.color = ToggleMarkColor;

            GameObject inner = new GameObject("Inner", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(bg, false);
            StretchWithInset((RectTransform)inner.transform, ToggleFrameWidth);
            Image innerImage = inner.GetComponent<Image>();
            innerImage.color = ToggleInnerColor;
            innerImage.raycastTarget = false;

            Transform check = bg.Find("Checkmark");
            if (check != null)
            {
                check.SetAsLastSibling(); // поверх темної середини
                StretchWithInset((RectTransform)check, ToggleMarkInset);
                Image checkImage = check.GetComponent<Image>();
                checkImage.sprite = null; // суцільний квадрат замість дрібної сірої галочки
                checkImage.color = ToggleMarkColor;
            }
        }

        CreateLabel("Label", row.transform, label, LabelFontSize, TextAlignmentOptions.Left, font, 560f, RowHeight);
        return toggleGo.GetComponent<Toggle>();
    }
}
