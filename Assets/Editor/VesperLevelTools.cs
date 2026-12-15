using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Інструменти для швидкого створення об'єктів рівня: важелі, ключі, двері, записки, тригер фіналу.
// Усе робиться через меню Vesper/Level — компоненти налаштовуються автоматично.
public static class VesperLevelTools
{
    // ------------------------------------------------------------------
    // Назви об'єктів
    // ------------------------------------------------------------------
    private const string LeverName = "Lever";
    private const string KeyName = "Key";
    private const string DoorName = "Door";
    private const string NoteName = "Note";
    private const string EndingName = "EndingTrigger";

    // ------------------------------------------------------------------
    // Тексти підказок для гравця
    // ------------------------------------------------------------------
    private const string PromptLever = "Потягнути важіль";
    private const string PromptKey = "Підібрати ключ";
    private const string PromptDoor = "Відчинити двері";
    private const string PromptNote = "Прочитати";
    private const string DefaultNoteTitle = "Записка";
    private const string DefaultNoteText = "Текст записки...";
    private const string DefaultKeyId = "key";

    // ------------------------------------------------------------------
    // Кольори, розміри, порядок відображення
    // ------------------------------------------------------------------
    private static readonly Color LeverTint = new Color(0.8f, 0.6f, 0.2f, 1f);
    private static readonly Color KeyTint = new Color(1f, 0.85f, 0.2f, 1f);
    private static readonly Color DoorTint = new Color(0.45f, 0.3f, 0.2f, 1f);
    private static readonly Color NoteTint = new Color(0.95f, 0.95f, 0.85f, 1f);
    private static readonly Color EndingTint = Color.white;
    private static readonly Vector2 LeverTriggerSize = new Vector2(1.5f, 1.5f);
    private static readonly Vector2 KeyTriggerSize = new Vector2(1.2f, 1.2f);
    private static readonly Vector2 DoorSolidSize = new Vector2(1f, 1f);
    private static readonly Vector2 DoorTriggerSize = new Vector2(2f, 2f);
    private static readonly Vector2 NoteTriggerSize = new Vector2(1.2f, 1.2f);
    private static readonly Vector2 EndingTriggerSize = new Vector2(3f, 3f);
    private static readonly Vector3 SmallScale = new Vector3(0.5f, 0.5f, 1f);
    private const int PlaceholderSortingOrder = 5;
    private const string PlaceholderSpritePath = "UI/Skin/UISprite.psd";

    // ------------------------------------------------------------------
    // Повідомлення в консоль
    // ------------------------------------------------------------------
    private const string HintLever = "Створено важіль. Перетягніть спрайти Off/On Sprite.";
    private const string HintKey = "Створено ключ. Key ID має збігатися з Required Key ID у дверях.";
    private const string HintDoor = "Створено двері. У Inspector вкажіть Required Key ID або перетягніть важелі в Required Switches. Замініть спрайт у Sprite Renderer.";
    private const string HintNote = "Створено записку. Заповніть Note Title і Note Text.";
    private const string HintEnding = "Створено тригер фіналу. Перетягніть ворога-лідера в Cult Leader (необов'язково).";

    [MenuItem("Vesper/Level/Create Lever")]
    public static void CreateLever()
    {
        GameObject go = CreateObject(LeverName, LeverTint, true);
        AddTrigger(go, LeverTriggerSize);
        LeverSwitch lever = go.AddComponent<LeverSwitch>();
        lever.promptText = PromptLever;
        lever.spriteRenderer = go.GetComponent<SpriteRenderer>();
        Finish(go, HintLever);
    }

    [MenuItem("Vesper/Level/Create Key")]
    public static void CreateKey()
    {
        GameObject go = CreateObject(KeyName, KeyTint, true);
        go.transform.localScale = SmallScale;
        AddTrigger(go, KeyTriggerSize);
        KeyPickup key = go.AddComponent<KeyPickup>();
        key.promptText = PromptKey;
        key.keyID = DefaultKeyId;
        key.saveGameOnUse = true;
        Finish(go, HintKey);
    }

    [MenuItem("Vesper/Level/Create Locked Door")]
    public static void CreateLockedDoor()
    {
        GameObject go = CreateObject(DoorName, DoorTint, true);
        BoxCollider2D solid = go.AddComponent<BoxCollider2D>();
        solid.isTrigger = false;
        solid.size = DoorSolidSize;
        AddTrigger(go, DoorTriggerSize);
        LockedDoor door = go.AddComponent<LockedDoor>();
        door.promptText = PromptDoor;
        door.blockingCollider = solid;
        door.spriteRenderer = go.GetComponent<SpriteRenderer>();
        Finish(go, HintDoor);
    }

    [MenuItem("Vesper/Level/Create Note")]
    public static void CreateNote()
    {
        GameObject go = CreateObject(NoteName, NoteTint, true);
        go.transform.localScale = SmallScale;
        AddTrigger(go, NoteTriggerSize);
        NotePickup note = go.AddComponent<NotePickup>();
        note.promptText = PromptNote;
        note.noteTitle = DefaultNoteTitle;
        note.noteText = DefaultNoteText;
        Finish(go, HintNote);
    }

    [MenuItem("Vesper/Level/Create Ending Trigger")]
    public static void CreateEndingTrigger()
    {
        GameObject go = CreateObject(EndingName, EndingTint, false);
        AddTrigger(go, EndingTriggerSize);
        go.AddComponent<EndingTrigger>();
        Finish(go, HintEnding);
    }

    // Створює об'єкт у центрі Scene View з унікальним іменем серед коренів сцени
    // (імена важливі: ID збереження будуються зі шляху в ієрархії)
    private static GameObject CreateObject(string baseName, Color tint, bool withSprite)
    {
        Vector3 position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        position.z = 0f;

        GameObject go = new GameObject(GameObjectUtility.GetUniqueNameForSibling(null, baseName));
        go.transform.position = position;

        if (withSprite)
        {
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(PlaceholderSpritePath);
            sr.color = tint;
            sr.sortingOrder = PlaceholderSortingOrder;
        }
        return go;
    }

    private static BoxCollider2D AddTrigger(GameObject go, Vector2 size)
    {
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = size;
        return col;
    }

    private static void Finish(GameObject go, string hint)
    {
        Undo.RegisterCreatedObjectUndo(go, "Vesper: створити " + go.name);
        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log(hint);
    }
}
