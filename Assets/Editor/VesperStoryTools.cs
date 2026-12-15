using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Меню Vesper → Story: переносить сюжетні тексти (StoryTexts.cs) у сцени.
// Ілюстрації, звуки й кадри анімації, які вже стоять у слайдах, НЕ стираються —
// замінюється лише текст. У порожні слайди ставляться згенеровані ілюстрації
// з Assets/Art/Generated/Illustrations (назва — поле art у StoryTexts.cs).
public static class VesperStoryTools
{
    private const string StoryDocPath = "Docs/VESPER_Story_Texts.md";

    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string FinalScenePath = "Assets/Scenes/Final.unity";

    // ==================================================================
    // Усе одразу: відкриває MainMenu і Final, заповнює й зберігає їх
    // ==================================================================
    [MenuItem("Vesper/Story/Fill prologue AND endings (opens and saves both scenes)")]
    public static void FillAllStoryScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string current = SceneManager.GetActiveScene().path;
        int filled = 0;

        if (File.Exists(MainMenuScenePath))
        {
            Scene menu = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            if (FindInScene<SlideshowPrologue>() != null)
            {
                FillPrologue();
                EditorSceneManager.SaveScene(menu);
                filled++;
            }
        }

        if (File.Exists(FinalScenePath))
        {
            Scene final = EditorSceneManager.OpenScene(FinalScenePath, OpenSceneMode.Single);
            if (FindInScene<SlideshowEndingController>() != null)
            {
                FillEndings();
                EditorSceneManager.SaveScene(final);
                filled++;
            }
        }

        if (!string.IsNullOrEmpty(current) && File.Exists(current))
        {
            EditorSceneManager.OpenScene(current, OpenSceneMode.Single);
        }

        VesperDialogs.Show("Vesper Story",
            filled == 2 ? "Пролог (MainMenu) і три кінцівки (Final) заповнено текстами.\nПідказки, які ілюстрації куди поставити, — у Console."
                        : "Заповнено сцен: " + filled + " з 2. Перевірте, що в MainMenu є SlideshowPrologue, а у Final — SlideshowEndingController.",
            "OK");
    }

    // ==================================================================
    // Пролог (сцена MainMenu)
    // ==================================================================
    [MenuItem("Vesper/Story/Fill prologue slides (open MainMenu first)")]
    public static void FillPrologue()
    {
        SlideshowPrologue prologue = FindInScene<SlideshowPrologue>();
        if (prologue == null)
        {
            VesperDialogs.Show("Vesper Story", "У відкритій сцені немає SlideshowPrologue. Відкрийте сцену MainMenu.", "OK");
            return;
        }

        Undo.RecordObject(prologue, "Vesper: prologue slides");
        prologue.slides = BuildSlides(StoryTexts.Prologue, prologue.slides);
        EditorUtility.SetDirty(prologue);
        EditorSceneManager.MarkSceneDirty(prologue.gameObject.scene);

        Debug.Log("Vesper Story: пролог заповнено (" + prologue.slides.Length + " слайдів).\n" + IllustrationHints("Пролог", StoryTexts.Prologue), prologue);
        Selection.activeObject = prologue;
    }

    // ==================================================================
    // Кінцівки (сцена Final)
    // ==================================================================
    [MenuItem("Vesper/Story/Fill ending slides (open Final first)")]
    public static void FillEndings()
    {
        SlideshowEndingController ending = FindInScene<SlideshowEndingController>();
        if (ending == null)
        {
            VesperDialogs.Show("Vesper Story", "У відкритій сцені немає SlideshowEndingController. Відкрийте сцену Final.", "OK");
            return;
        }

        Undo.RecordObject(ending, "Vesper: ending slides");
        ending.acceptedCultEnding = FillRoute(ending.acceptedCultEnding, StoryTexts.AcceptedCultName, StoryTexts.AcceptedCultEnding);
        ending.punisherEnding = FillRoute(ending.punisherEnding, StoryTexts.PunisherName, StoryTexts.PunisherEnding);
        ending.asylumEnding = FillRoute(ending.asylumEnding, StoryTexts.AsylumName, StoryTexts.AsylumEnding);
        EditorUtility.SetDirty(ending);
        EditorSceneManager.MarkSceneDirty(ending.gameObject.scene);

        Debug.Log("Vesper Story: три кінцівки заповнено.\n"
                  + IllustrationHints(StoryTexts.AcceptedCultName, StoryTexts.AcceptedCultEnding)
                  + IllustrationHints(StoryTexts.PunisherName, StoryTexts.PunisherEnding)
                  + IllustrationHints(StoryTexts.AsylumName, StoryTexts.AsylumEnding), ending);
        Selection.activeObject = ending;
    }

    // ==================================================================
    // Режисер сцени (назва акту, думки після вбивств, спотворення)
    // ==================================================================
    [MenuItem("Vesper/Story/Add Story Director to current scene")]
    public static void AddStoryDirectorMenu()
    {
        StoryDirector director = AddStoryDirector(null, "", "", 0.5f);
        Selection.activeObject = director;
        Debug.Log("Vesper Story: StoryDirector додано. Заповніть Act Title і Objective Text в Inspector.", director);
    }

    // Створює (або знаходить) StoryDirector у відкритій сцені й налаштовує його.
    // Використовує й Vesper → Build Levels.
    public static StoryDirector AddStoryDirector(Transform parent, string actTitle, string objective, float distortionStrength)
    {
        StoryDirector director = FindInScene<StoryDirector>();
        if (director == null)
        {
            GameObject go = new GameObject("StoryDirector");
            Undo.RegisterCreatedObjectUndo(go, "Vesper: StoryDirector");
            if (parent != null) go.transform.SetParent(parent, false);
            director = go.AddComponent<StoryDirector>();
        }

        Undo.RecordObject(director, "Vesper: StoryDirector");
        if (!string.IsNullOrEmpty(actTitle)) director.actTitle = actTitle;
        if (!string.IsNullOrEmpty(objective)) director.objectiveText = objective;
        director.distortionStrength = distortionStrength;
        VesperAtmosphereTools.CreateDistortionVolumes(director);

        EditorUtility.SetDirty(director);
        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        return director;
    }

    // ==================================================================
    // Усі тексти одним документом (для пояснювальної записки до курсової)
    // ==================================================================
    [MenuItem("Vesper/Story/Export all story texts to Docs folder")]
    public static void ExportStoryDocument()
    {
        StringBuilder md = new StringBuilder();
        md.AppendLine("# VESPER (the sound of prayer) — тексти гри");
        md.AppendLine();
        md.AppendLine("Файл створено автоматично з `Assets/Scripts/StoryTexts.cs` (меню Vesper → Story → Export).");
        md.AppendLine();

        AppendSlides(md, "Пролог", StoryTexts.Prologue);
        AppendSlides(md, "Кінцівка «" + StoryTexts.AcceptedCultName + "» (убито < 20 %, лідер живий)", StoryTexts.AcceptedCultEnding);
        AppendSlides(md, "Кінцівка «" + StoryTexts.PunisherName + "» (убито > 80 %, лідер убитий)", StoryTexts.PunisherEnding);
        AppendSlides(md, "Кінцівка «" + StoryTexts.AsylumName + "» (усе інше)", StoryTexts.AsylumEnding);

        md.AppendLine("## Записки, оголошення, журнал культиста");
        md.AppendLine();
        foreach (StoryNote note in StoryTexts.Notes)
        {
            md.AppendLine("### " + note.title + " (`" + note.id + "`)");
            md.AppendLine();
            md.AppendLine(note.text.Replace("\n", "  \n"));
            md.AppendLine();
        }

        md.AppendLine("## Думки Каїна в певних місцях");
        md.AppendLine();
        md.AppendLine("| Місце | Нейтральний шлях | Шлях культу | Шлях божевілля |");
        md.AppendLine("|---|---|---|---|");
        foreach (StoryThought thought in StoryTexts.Thoughts)
        {
            string place = string.IsNullOrEmpty(thought.speaker) ? thought.id : thought.id + " (" + thought.speaker + ")";
            md.AppendLine("| " + place + " | " + thought.lines.neutral + " | " + thought.lines.cult + " | " + thought.lines.madness + " |");
        }
        md.AppendLine();

        md.AppendLine("## Думки після вбивства");
        md.AppendLine();
        AppendList(md, "Шлях культу", StoryTexts.KillThoughtsCult);
        AppendList(md, "Нейтральний шлях", StoryTexts.KillThoughtsNeutral);
        AppendList(md, "Шлях божевілля", StoryTexts.KillThoughtsMadness);
        md.AppendLine("Після вбивства лідера: " + StoryTexts.LeaderKilledThought);
        md.AppendLine();

        string fullPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, StoryDocPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        File.WriteAllText(fullPath, md.ToString(), new UTF8Encoding(false));
        Debug.Log("Vesper Story: тексти збережено у файл " + fullPath);
        if (!Application.isBatchMode) EditorUtility.RevealInFinder(fullPath);
    }

    // ==================================================================
    // Допоміжні методи
    // ==================================================================

    // Нові слайди з текстом; ілюстрації, кадри, звук і автоперехід беруться зі старих слайдів з тим самим номером
    private static CutsceneSlide[] BuildSlides(StorySlide[] texts, CutsceneSlide[] existing)
    {
        CutsceneSlide[] slides = new CutsceneSlide[texts.Length];
        for (int i = 0; i < texts.Length; i++)
        {
            CutsceneSlide slide = existing != null && i < existing.Length ? existing[i] : new CutsceneSlide();
            slide.storyText = texts[i].text;

            // Ілюстрацію ставимо, лише якщо слайд ще порожній (свої картинки не замінюються)
            bool hasPicture = slide.illustration != null || (slide.animationFrames != null && slide.animationFrames.Length > 0);
            if (!hasPicture && !string.IsNullOrEmpty(texts[i].art))
            {
                Sprite[] frames = VesperContentTools.LoadIllustrationFrames(texts[i].art);
                if (frames.Length > 1)
                {
                    slide.animationFrames = frames;
                    if (slide.framesPerSecond <= 0f) slide.framesPerSecond = 8f;
                }
                else
                {
                    slide.illustration = VesperContentTools.LoadIllustration(texts[i].art);
                }
            }
            slides[i] = slide;
        }
        return slides;
    }

    private static SlideshowEndingController.EndingRoute FillRoute(SlideshowEndingController.EndingRoute route, string name, StorySlide[] texts)
    {
        if (route == null) route = new SlideshowEndingController.EndingRoute();
        route.endingName = name;
        route.slides = BuildSlides(texts, route.slides);
        return route;
    }

    private static string IllustrationHints(string title, StorySlide[] slides)
    {
        StringBuilder text = new StringBuilder(title + " — які ілюстрації поставити:\n");
        for (int i = 0; i < slides.Length; i++)
        {
            string hint = string.IsNullOrEmpty(slides[i].illustrationHint) ? "чорний екран (можна лишити порожнім)" : slides[i].illustrationHint;
            text.AppendLine("  Element " + i + ": " + hint);
        }
        return text.ToString();
    }

    private static void AppendSlides(StringBuilder md, string title, StorySlide[] slides)
    {
        md.AppendLine("## " + title);
        md.AppendLine();
        for (int i = 0; i < slides.Length; i++)
        {
            string hint = string.IsNullOrEmpty(slides[i].illustrationHint) ? "чорний екран" : slides[i].illustrationHint;
            md.AppendLine((i + 1) + ". *[" + hint + "]*  ");
            md.AppendLine("   " + slides[i].text.Replace("\n", "  \n   "));
            md.AppendLine();
        }
    }

    private static void AppendList(StringBuilder md, string title, string[] lines)
    {
        md.AppendLine("**" + title + ":**");
        md.AppendLine();
        foreach (string line in lines) md.AppendLine("- " + line);
        md.AppendLine();
    }

    private static T FindInScene<T>() where T : Component
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null) return found;
        }
        return null;
    }
}
