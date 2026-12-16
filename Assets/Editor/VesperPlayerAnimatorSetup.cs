using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Додає до Player.controller анімації удару (Punch) і смерті (Death)
public static class VesperPlayerAnimatorSetup
{
    // ---- Налаштування (можна змінювати) ----
    private const string ControllerPath = "Assets/Character/Main/Idle/Player.controller";
    private const string ClipFolder = VesperAnimationTools.OutputRoot + "/Player";

    private const string PunchDown = "Assets/Character/Main/Punch/Character_down_punch-Sheet4.png";
    private const string PunchUp = "Assets/Character/Main/Punch/Character_up_punch-Sheet4.png";
    private const string PunchRight = "Assets/Character/Main/Punch/Character_side_punch-Sheet4.png";
    private const string PunchLeft = "Assets/Character/Main/Punch/Character_side-left_punch-Sheet4.png";

    private const string DeathRight = "Assets/Character/Main/Death/Character_side_death1-Sheet6.png";
    private const string DeathLeft = "Assets/Character/Main/Death/Character_side-left_death1-Sheet6.png";

    private const float PlayerPixelsPerUnit = 16f;   // як у спрайтів ходьби (Run, Idle)
    private const float PunchFps = 12f;
    private const float DeathFps = 10f;

    // Назви параметрів
    private const string PunchTrigger = "Punch";
    private const string DieTrigger = "Die";
    private const string MoveX = "moveX";
    private const string MoveY = "moveY";

    // Назви станів
    private const string PunchState = "Punch";
    private const string DeathState = "Death";
    private const string IdleStateName = "Idle Tree";

    [MenuItem("Vesper/Setup/Player combat animations (Punch, Death)")]
    public static void Setup()
    {
        // 1. Завантажуємо контролер
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError("Не знайдено Animator Controller: " + ControllerPath);
            VesperDialogs.Show("Vesper", "Не знайдено Animator Controller:\n" + ControllerPath, "OK");
            return;
        }

        // 2. Створюємо анімації
        AnimationClip punchDown = MakeClip(PunchDown, "Player_Punch_Down", PunchFps);
        AnimationClip punchUp = MakeClip(PunchUp, "Player_Punch_Up", PunchFps);
        AnimationClip punchRight = MakeClip(PunchRight, "Player_Punch_Right", PunchFps);
        AnimationClip punchLeft = MakeClip(PunchLeft, "Player_Punch_Left", PunchFps);
        AnimationClip deathRight = MakeClip(DeathRight, "Player_Death_Right", DeathFps);
        AnimationClip deathLeft = MakeClip(DeathLeft, "Player_Death_Left", DeathFps);

        if (punchDown == null || punchUp == null || punchRight == null || punchLeft == null ||
            deathRight == null || deathLeft == null)
        {
            Debug.LogError("Не вдалося створити всі анімації: перевірте шляхи до спрайт-листів.");
            VesperDialogs.Show("Vesper", "Не вдалося створити всі анімації. Дивіться Console.", "OK");
            return;
        }

        // 3. Параметри
        AddParameterIfMissing(controller, PunchTrigger, AnimatorControllerParameterType.Trigger);
        AddParameterIfMissing(controller, DieTrigger, AnimatorControllerParameterType.Trigger);
        AddParameterIfMissing(controller, MoveX, AnimatorControllerParameterType.Float);
        AddParameterIfMissing(controller, MoveY, AnimatorControllerParameterType.Float);

        // 4. Шукаємо стан Idle
        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState idleState = null;
        foreach (ChildAnimatorState child in stateMachine.states)
        {
            if (child.state.name == IdleStateName) idleState = child.state;
        }
        if (idleState == null) idleState = stateMachine.defaultState;
        if (idleState == null)
        {
            Debug.LogError("Не знайдено стан Idle у контролері.");
            VesperDialogs.Show("Vesper", "Не знайдено стан Idle у контролері.", "OK");
            return;
        }

        // 5. Видаляємо старі стани (щоб можна було запускати повторно)
        RemoveStateByName(controller, stateMachine, PunchState);
        RemoveStateByName(controller, stateMachine, DeathState);

        // 6. Punch: 2D Simple Directional
        BlendTree punchTree;
        AnimatorState punchState = controller.CreateBlendTreeInController(PunchState, out punchTree, 0);
        punchTree.blendType = BlendTreeType.SimpleDirectional2D;
        punchTree.blendParameter = MoveX;
        punchTree.blendParameterY = MoveY;
        punchTree.AddChild(punchDown, new Vector2(0, -1));
        punchTree.AddChild(punchUp, new Vector2(0, 1));
        punchTree.AddChild(punchLeft, new Vector2(-1, 0));
        punchTree.AddChild(punchRight, new Vector2(1, 0));

        // 7. Death: 1D (ліво/право)
        BlendTree deathTree;
        AnimatorState deathState = controller.CreateBlendTreeInController(DeathState, out deathTree, 0);
        deathTree.blendType = BlendTreeType.Simple1D;
        deathTree.blendParameter = MoveX;
        deathTree.useAutomaticThresholds = false;
        deathTree.AddChild(deathLeft, -1f);
        deathTree.AddChild(deathRight, 1f);

        // 8. Переходи
        AnimatorStateTransition toPunch = stateMachine.AddAnyStateTransition(punchState);
        toPunch.AddCondition(AnimatorConditionMode.If, 0, PunchTrigger);
        toPunch.hasExitTime = false;
        toPunch.duration = 0f;
        toPunch.hasFixedDuration = true;
        toPunch.canTransitionToSelf = false;

        AnimatorStateTransition punchToIdle = punchState.AddTransition(idleState);
        punchToIdle.hasExitTime = true;
        punchToIdle.exitTime = 1f;
        punchToIdle.duration = 0f;
        punchToIdle.hasFixedDuration = true;

        AnimatorStateTransition toDeath = stateMachine.AddAnyStateTransition(deathState);
        toDeath.AddCondition(AnimatorConditionMode.If, 0, DieTrigger);
        toDeath.hasExitTime = false;
        toDeath.duration = 0f;
        toDeath.hasFixedDuration = true;
        toDeath.canTransitionToSelf = false;
        // Зі стану Death виходів немає

        // 9. Розташування станів у графі
        ChildAnimatorState[] states = stateMachine.states;
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i].state == punchState) states[i].position = new Vector3(500, 250, 0);
            if (states[i].state == deathState) states[i].position = new Vector3(500, 350, 0);
        }
        stateMachine.states = states;

        // 10. Зберігаємо
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();

        Debug.Log("Анімації Punch і Death успішно додано до " + ControllerPath);
        VesperDialogs.Show("Vesper", "Готово! Анімації Punch і Death додано до Player.controller.", "OK");
    }

    // Створює кліп зі спрайт-листа (без зациклення)
    private static AnimationClip MakeClip(string sheetPath, string clipName, float fps)
    {
        EnsurePixelArtImport(sheetPath);
        Sprite[] frames = VesperAnimationTools.LoadSpritesSorted(sheetPath);
        if (frames.Length == 0)
        {
            Debug.LogError("Немає спрайтів у файлі: " + sheetPath);
            return null;
        }
        return VesperAnimationTools.CreateOrUpdateClip(frames, ClipFolder + "/" + clipName + ".anim", fps, false);
    }

    // Спрайти удару і смерті мають бути такі ж, як у ходьби: 16 пікселів на одиницю,
    // без розмиття. Інакше Каїн під час удару і смерті стає маленьким (100 PPU замість 16).
    // Нарізку кадрів і точку опори (pivot) вже виправлено в .meta (Tools/ContentGen/fix_player_sheets.py).
    private static void EnsurePixelArtImport(string sheetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
        if (importer == null) return;
        if (Mathf.Approximately(importer.spritePixelsToUnits, PlayerPixelsPerUnit)
            && importer.filterMode == FilterMode.Point
            && importer.textureCompression == TextureImporterCompression.Uncompressed)
        {
            return;
        }
        importer.spritePixelsToUnits = PlayerPixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    // Додає параметр, якщо його ще немає
    private static void AddParameterIfMissing(AnimatorController controller, string name, AnimatorControllerParameterType type)
    {
        foreach (AnimatorControllerParameter p in controller.parameters)
        {
            if (p.name == name) return;
        }
        controller.AddParameter(name, type);
    }

    // Видаляє стан разом з переходами з AnyState і старим BlendTree
    private static void RemoveStateByName(AnimatorController controller, AnimatorStateMachine stateMachine, string stateName)
    {
        AnimatorState found = null;
        foreach (ChildAnimatorState child in stateMachine.states)
        {
            if (child.state.name == stateName) found = child.state;
        }
        if (found == null) return;

        // Спочатку прибираємо переходи з AnyState
        foreach (AnimatorStateTransition t in stateMachine.anyStateTransitions)
        {
            if (t.destinationState == found) stateMachine.RemoveAnyStateTransition(t);
        }

        Motion oldMotion = found.motion;
        stateMachine.RemoveState(found);

        // Видаляємо старий BlendTree, який лежить усередині контролера (DestroyImmediate з allowDestroyingAssets)
        if (oldMotion is BlendTree && AssetDatabase.GetAssetPath(oldMotion) == ControllerPath)
        {
            Object.DestroyImmediate(oldMotion, true);
        }
    }
}
