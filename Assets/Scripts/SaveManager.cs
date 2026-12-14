using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Зберігає прогрес у поточній ігровій сцені (вбивства, віра, активовані об'єкти)
// і застосовує збереження після завантаження сцени.
// Має бути в КОЖНІЙ ігровій сцені (у головному меню не потрібен).
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance;

    [Tooltip("Гравець. Якщо порожньо — буде знайдений за тегом Player.")]
    public Transform playerTransform;
    public HashSet<string> activatedIDs = new HashSet<string>();

    public int killedEnemies = 0;
    public int totalEnemies = 0;
    public float faithLevel = 50f;

    [Header("Швидке збереження (зручно для перевірки)")]
    public bool enableQuickSave = true;
    public KeyCode quickSaveKey = KeyCode.F5;

    // true — сцену відкрито із збереження, і гравця вже поставлено на збережену позицію.
    // RoomInitializer перевіряє цей прапорець, щоб не переносити гравця в точку входу
    // і не перезаписувати збереження.
    public bool RestoredFromSave { get; private set; }

    // Статичні поля не очищаються самі (вимкнено перезавантаження домену), очищаємо вручну.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        FindPlayerIfNeeded();
        ApplyPendingData();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        // На паузі / після смерті (timeScale = 0) швидке збереження не працює
        if (enableQuickSave && Time.timeScale > 0f && Input.GetKeyDown(quickSaveKey))
        {
            SaveGame();
        }
    }

    // Знімок поточного стану гри. Використовується для збереження у файл
    // і для передачі прогресу в наступну сцену (RoomTransitionTrigger).
    public GameSaveData CreateSnapshot()
    {
        FindPlayerIfNeeded();

        GameSaveData saveData = new GameSaveData
        {
            sceneName = SceneManager.GetActiveScene().name,
            hasPlayerPosition = playerTransform != null,
            playerX = playerTransform != null ? playerTransform.position.x : 0f,
            playerY = playerTransform != null ? playerTransform.position.y : 0f,
            killCount = killedEnemies,
            totalEnemiesCount = totalEnemies,
            faithLevel = faithLevel,
            activatedObjectIDs = new List<string>(activatedIDs)
        };
        return saveData;
    }

    public void SaveGame()
    {
        if (playerTransform == null)
        {
            Debug.LogWarning("SaveManager: гравця не знайдено, позицію не буде збережено.");
        }
        SaveSystem.SaveGame(CreateSnapshot());
    }

    // Перезавантажити останнє збереження (сцена завантажиться заново).
    public void LoadGame()
    {
        if (!SaveSystem.ContinueFromSave())
        {
            Debug.LogWarning("SaveManager: немає збереження для завантаження.");
        }
    }

    public void RegisterActivatedObject(string objectID)
    {
        if (!string.IsNullOrEmpty(objectID))
        {
            activatedIDs.Add(objectID);
        }
    }

    public bool IsObjectActivated(string objectID)
    {
        return activatedIDs.Contains(objectID);
    }

    private void FindPlayerIfNeeded()
    {
        if (playerTransform != null) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerTransform = player.transform;
        }
    }

    // Забираємо дані, які SaveSystem підготував перед завантаженням цієї сцени.
    private void ApplyPendingData()
    {
        GameSaveData saveData = SaveSystem.Pending;
        if (saveData == null) return;

        // Дані використовуються один раз
        SaveSystem.Pending = null;

        if (saveData.sceneName != gameObject.scene.name)
        {
            Debug.LogWarning("SaveManager: дані призначені для сцени \"" + saveData.sceneName + "\", а це \"" + gameObject.scene.name + "\". Пропускаю.");
            return;
        }

        killedEnemies = saveData.killCount;
        totalEnemies = saveData.totalEnemiesCount;
        faithLevel = saveData.faithLevel;
        activatedIDs = new HashSet<string>(saveData.activatedObjectIDs ?? new List<string>());

        if (saveData.hasPlayerPosition && playerTransform != null)
        {
            Vector2 savedPosition = new Vector2(saveData.playerX, saveData.playerY);
            playerTransform.position = new Vector3(savedPosition.x, savedPosition.y, playerTransform.position.z);

            Rigidbody2D playerRb = playerTransform.GetComponent<Rigidbody2D>();
            if (playerRb != null)
            {
                playerRb.position = savedPosition;
            }

            RestoredFromSave = true;
        }

        Debug.Log("SaveManager: прогрес застосовано (вбито " + killedEnemies + " з " + totalEnemies + ").");
    }
}
